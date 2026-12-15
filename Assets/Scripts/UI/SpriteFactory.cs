using UnityEngine;

namespace PictureInfo
{
    /// <summary>둥근 사각형/테두리/원 스프라이트를 코드로 만든다 (이미지 파일 없이 9-slice 사용).</summary>
    public static class SpriteFactory
    {
        static Sprite s_Rounded, s_Outline, s_Circle;

        /// <summary>채워진 둥근 사각형 (9-slice).</summary>
        public static Sprite Rounded => s_Rounded ? s_Rounded : (s_Rounded = MakeRounded(128, 40, 0));

        /// <summary>둥근 테두리만 (9-slice). 얼굴 박스용.</summary>
        public static Sprite Outline => s_Outline ? s_Outline : (s_Outline = MakeRounded(128, 30, 10));

        /// <summary>원 (Simple). 동그란 프로필/버튼용.</summary>
        public static Sprite Circle => s_Circle ? s_Circle : (s_Circle = MakeCircle(256));

        static Sprite MakeRounded(int size, float radius, float stroke)
        {
            var tex = NewTex(size);
            var px = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // 둥근 사각형 부호 거리 (안쪽이 음수)
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
                    float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (stroke > 0) a *= Mathf.Clamp01(0.5f + d + stroke);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = radius + 2;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeCircle(int size)
        {
            var tex = NewTex(size);
            var px = new Color32[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude - (r - 1);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        static Texture2D NewTex(int size) => new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "Generated UI Sprite",
        };
    }
}
