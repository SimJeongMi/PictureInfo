using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PictureInfo
{
    public static class ImageUtil
    {
        /// <summary>
        /// 원본의 일부(픽셀 좌표, 원점 왼쪽 위)를 잘라 지정 크기로 만든다. GPU로 처리하므로 원본이 읽기 불가여도 된다.
        /// 결과는 읽기 가능한 RGB24 텍스처.
        /// </summary>
        public static Texture2D Crop(Texture src, Rect pxTopLeft, int outW, int outH)
        {
            var scale = new Vector2(pxTopLeft.width / src.width, pxTopLeft.height / src.height);
            var offset = new Vector2(pxTopLeft.x / src.width, 1f - (pxTopLeft.y + pxTopLeft.height) / src.height);

            var rt = RenderTexture.GetTemporary(outW, outH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prevWrap = src.wrapMode;
            src.wrapMode = TextureWrapMode.Clamp;
            Graphics.Blit(src, rt, scale, offset);
            src.wrapMode = prevWrap;

            var prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(outW, outH, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, outW, outH), 0, 0);
            tex.Apply();
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        /// <summary>긴 변이 maxSize가 되도록 줄인 복사본 (이미 작으면 같은 크기 복사본).</summary>
        public static Texture2D ResizeToFit(Texture src, int maxSize)
        {
            float k = Mathf.Min(1f, (float)maxSize / Mathf.Max(src.width, src.height));
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k));
            int h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
            return Crop(src, new Rect(0, 0, src.width, src.height), w, h);
        }

        /// <summary>얼굴 주변을 넉넉하게 정사각형으로 잘라낸다 (대표 사진/카드용).</summary>
        public static Texture2D CropFace(Texture photo, FaceTag face, int size, float margin = 1.5f)
        {
            float fx = face.x * photo.width, fy = face.y * photo.height;
            float fw = face.w * photo.width, fh = face.h * photo.height;
            float side = Mathf.Max(fw, fh) * margin;
            side = Mathf.Min(side, Mathf.Min(photo.width, photo.height));
            float cx = fx + fw / 2f, cy = fy + fh / 2f;
            float x = Mathf.Clamp(cx - side / 2f, 0, photo.width - side);
            float y = Mathf.Clamp(cy - side / 2f, 0, photo.height - side);
            return Crop(photo, new Rect(x, y, side, side), size, size);
        }

        /// <summary>저장된 JPG를 화면 표시용 텍스처로 읽는다.</summary>
        public static Texture2D LoadFile(string absPath, bool readable)
        {
            if (!File.Exists(absPath)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, true);
            if (!tex.LoadImage(File.ReadAllBytes(absPath), !readable))
            {
                Object.Destroy(tex);
                return null;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }
    }

    /// <summary>목록 화면용 작은 이미지(썸네일, 얼굴) 캐시.</summary>
    public static class TextureCache
    {
        static readonly Dictionary<string, Texture2D> s_Map = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return null;
            if (s_Map.TryGetValue(relativePath, out var t) && t != null) return t;
            t = ImageUtil.LoadFile(DataStore.Abs(relativePath), readable: false);
            if (t != null) s_Map[relativePath] = t;
            return t;
        }

        public static void Invalidate(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return;
            if (s_Map.TryGetValue(relativePath, out var t))
            {
                s_Map.Remove(relativePath);
                if (t != null) Object.Destroy(t);
            }
        }
    }
}
