using System;
using System.Collections;
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;

namespace PictureInfo
{
    /// <summary>
    /// MediaPipe BlazeFace(short range, 128x128)를 Unity Inference Engine으로 기기 안에서 실행한다.
    /// 이 모델은 화면을 크게 차지하는 얼굴용이라, 단체 사진의 작은 얼굴도 찾도록
    /// 사진 전체 + 여러 크기의 겹치는 조각(타일)에 각각 돌린 뒤 결과를 합친다.
    /// </summary>
    public class FaceDetector : IDisposable
    {
        const int N = 128;               // 모델 입력 크기
        const int NumAnchors = 896;
        const int Coords = 16;           // box(4) + keypoints(6x2)

        /// <summary>타일 크기 = 사진 긴 변 x 이 비율들 (전체 사진 1회는 별도).</summary>
        static readonly float[] TileFractions = { 0.6f, 0.36f, 0.22f };

        public float ScoreThreshold = 0.6f;
        public float NmsIoU = 0.3f;

        readonly Worker m_Worker;
        readonly float[] m_Anchors;
        readonly float[] m_Input = new float[N * N * 3];

        public FaceDetector()
        {
            var asset = Resources.Load<ModelAsset>("Models/blaze_face_short_range");
            if (asset == null) throw new InvalidOperationException("얼굴 감지 모델(Resources/Models/blaze_face_short_range)을 찾을 수 없습니다.");
            var model = ModelLoader.Load(asset);
            m_Worker = new Worker(model, BackendType.CPU);
            m_Anchors = BuildAnchors();
        }

        public void Dispose() => m_Worker?.Dispose();

        struct Detection
        {
            public Rect rect;   // 원본 픽셀 좌표, 원점 왼쪽 위
            public float score;
        }

        /// <summary>
        /// 읽기 가능한 텍스처에서 얼굴을 찾는다. 결과는 사진 기준 0~1 좌표(원점 왼쪽 위)의 표시용 박스.
        /// 여러 프레임에 나눠 실행되며 onProgress(0~1)로 진행률을 알린다.
        /// </summary>
        public IEnumerator Detect(Texture2D readable, Action<List<Rect>> onDone, Action<float> onProgress = null)
        {
            int W = readable.width, H = readable.height;
            var pyramid = BuildPyramid(readable.GetPixels32(), W, H);
            var windows = BuildWindows(W, H);

            var all = new List<Detection>();
            float sliceStart = Time.realtimeSinceStartup;
            for (int i = 0; i < windows.Count; i++)
            {
                RunWindow(pyramid, W, H, windows[i], all);
                if (Time.realtimeSinceStartup - sliceStart > 0.025f)
                {
                    onProgress?.Invoke((i + 1f) / windows.Count);
                    yield return null;
                    sliceStart = Time.realtimeSinceStartup;
                }
            }
            onProgress?.Invoke(1f);

            var merged = Merge(all);
            var result = new List<Rect>(merged.Count);
            foreach (var d in merged) result.Add(ToDisplayBox(d.rect, W, H));
            // 위→아래, 왼→오른 순서로 정렬해 두면 화면에서 다루기 편하다.
            result.Sort((a, b) => Mathf.Abs(a.y - b.y) > 0.05f ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            onDone?.Invoke(result);
        }

        // ---------------- 전처리 ----------------

        /// <summary>절반씩 줄인 이미지 피라미드. [0]이 원본. 큰 축소에서도 계단 현상이 덜하다.</summary>
        static List<(Color32[] px, int w, int h)> BuildPyramid(Color32[] px, int w, int h)
        {
            var levels = new List<(Color32[], int, int)> { (px, w, h) };
            while (Mathf.Max(w, h) > N * 2 && w >= 2 && h >= 2)
            {
                int nw = w / 2, nh = h / 2;
                var dst = new Color32[nw * nh];
                for (int y = 0; y < nh; y++)
                {
                    int r0 = (2 * y) * w, r1 = (2 * y + 1) * w;
                    for (int x = 0; x < nw; x++)
                    {
                        var a = px[r0 + 2 * x]; var b = px[r0 + 2 * x + 1];
                        var c = px[r1 + 2 * x]; var d = px[r1 + 2 * x + 1];
                        dst[y * nw + x] = new Color32(
                            (byte)((a.r + b.r + c.r + d.r) >> 2),
                            (byte)((a.g + b.g + c.g + d.g) >> 2),
                            (byte)((a.b + b.b + c.b + d.b) >> 2), 255);
                    }
                }
                px = dst; w = nw; h = nh;
                levels.Add((px, w, h));
            }
            return levels;
        }

        /// <summary>(x, y, 한 변) — 원본 픽셀 좌표, 사진 밖으로 나갈 수 있음(검은색으로 채움).</summary>
        static List<Vector3> BuildWindows(int W, int H)
        {
            var list = new List<Vector3>();
            float L = Mathf.Max(W, H);
            list.Add(new Vector3((W - L) / 2f, (H - L) / 2f, L)); // 전체 사진 (정사각형 여백)

            foreach (var f in TileFractions)
            {
                float s = f * L;
                if (s < 64f) continue; // 너무 작은 사진
                var xs = Positions(W, s);
                var ys = Positions(H, s);
                foreach (var y in ys)
                    foreach (var x in xs)
                        list.Add(new Vector3(x, y, s));
            }
            return list;
        }

        static List<float> Positions(float length, float s)
        {
            var pos = new List<float>();
            if (length <= s) { pos.Add((length - s) / 2f); return pos; }
            int n = Mathf.CeilToInt((length - s) / (s * 0.5f)) + 1;
            for (int i = 0; i < n; i++) pos.Add(i * (length - s) / (n - 1));
            return pos;
        }

        void RunWindow(List<(Color32[] px, int w, int h)> pyramid, int W, int H, Vector3 win, List<Detection> output)
        {
            float wx = win.x, wy = win.y, ws = win.z;
            float scale = ws / N; // 원본 픽셀 / 입력 픽셀

            // 축소 배율에 맞는 피라미드 단계 선택 (단계 k는 2^k배 축소)
            int level = Mathf.Clamp(Mathf.FloorToInt(Mathf.Log(Mathf.Max(scale, 1f), 2f)), 0, pyramid.Count - 1);
            var (px, lw, lh) = pyramid[level];
            float lk = (float)lw / W; // 원본 → 해당 단계 좌표 배율

            for (int j = 0; j < N; j++)
            {
                float syTop = (wy + (j + 0.5f) * scale) * lk - 0.5f; // 위에서부터의 y
                for (int i = 0; i < N; i++)
                {
                    float sx = (wx + (i + 0.5f) * scale) * lk - 0.5f;
                    SampleBilinear(px, lw, lh, sx, syTop, out float r, out float g, out float b);
                    int o = (j * N + i) * 3;
                    m_Input[o] = r / 127.5f - 1f;
                    m_Input[o + 1] = g / 127.5f - 1f;
                    m_Input[o + 2] = b / 127.5f - 1f;
                }
            }

            float[] boxes, scores;
            using (var input = new Tensor<float>(new TensorShape(1, N, N, 3), m_Input))
            {
                m_Worker.Schedule(input);
                boxes = (m_Worker.PeekOutput("regressors") as Tensor<float>).DownloadToArray();
                scores = (m_Worker.PeekOutput("classificators") as Tensor<float>).DownloadToArray();
            }

            float margin = 0.02f * ws;
            bool innerL = wx > 0.5f, innerT = wy > 0.5f, innerR = wx + ws < W - 0.5f, innerB = wy + ws < H - 0.5f;

            for (int k = 0; k < NumAnchors; k++)
            {
                float s = Sigmoid(Mathf.Clamp(scores[k], -100f, 100f));
                if (s < ScoreThreshold) continue;

                int o = k * Coords;
                float cx = boxes[o] / N + m_Anchors[2 * k];
                float cy = boxes[o + 1] / N + m_Anchors[2 * k + 1];
                float bw = boxes[o + 2] / N;
                float bh = boxes[o + 3] / N;
                if (bw <= 0 || bh <= 0) continue;

                var r = new Rect(wx + (cx - bw / 2f) * ws, wy + (cy - bh / 2f) * ws, bw * ws, bh * ws);

                // 타일 경계(사진 안쪽 경계)에 걸려 잘린 얼굴은 버린다 — 옆 타일이 온전히 잡는다.
                if (innerL && r.xMin < wx + margin) continue;
                if (innerT && r.yMin < wy + margin) continue;
                if (innerR && r.xMax > wx + ws - margin) continue;
                if (innerB && r.yMax > wy + ws - margin) continue;

                output.Add(new Detection { rect = r, score = s });
            }
        }

        static void SampleBilinear(Color32[] px, int w, int h, float x, float yTop, out float r, out float g, out float b)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(yTop);
            float fx = x - x0, fy = yTop - y0;
            Fetch(px, w, h, x0, y0, out var c00);
            Fetch(px, w, h, x0 + 1, y0, out var c10);
            Fetch(px, w, h, x0, y0 + 1, out var c01);
            Fetch(px, w, h, x0 + 1, y0 + 1, out var c11);
            float w00 = (1 - fx) * (1 - fy), w10 = fx * (1 - fy), w01 = (1 - fx) * fy, w11 = fx * fy;
            r = c00.x * w00 + c10.x * w10 + c01.x * w01 + c11.x * w11;
            g = c00.y * w00 + c10.y * w10 + c01.y * w01 + c11.y * w11;
            b = c00.z * w00 + c10.z * w10 + c01.z * w01 + c11.z * w11;
        }

        static void Fetch(Color32[] px, int w, int h, int x, int yTop, out Vector3 c)
        {
            if (x < 0 || yTop < 0 || x >= w || yTop >= h) { c = Vector3.zero; return; }
            var p = px[(h - 1 - yTop) * w + x]; // GetPixels32는 아래 행부터
            c = new Vector3(p.r, p.g, p.b);
        }

        static float Sigmoid(float v) => 1f / (1f + Mathf.Exp(-v));

        // ---------------- 후처리 ----------------

        /// <summary>MediaPipe SSD anchors (short range): stride 8 → 16x16x2, stride 16 x3 → 8x8x6, 모두 크기 1 고정.</summary>
        static float[] BuildAnchors()
        {
            int[] strides = { 8, 16, 16, 16 };
            var a = new List<float>(NumAnchors * 2);
            int layer = 0;
            while (layer < strides.Length)
            {
                int perCell = 0, last = layer;
                while (last < strides.Length && strides[last] == strides[layer]) { perCell += 2; last++; }
                int fm = Mathf.CeilToInt((float)N / strides[layer]);
                for (int y = 0; y < fm; y++)
                    for (int x = 0; x < fm; x++)
                        for (int n = 0; n < perCell; n++) { a.Add((x + 0.5f) / fm); a.Add((y + 0.5f) / fm); }
                layer = last;
            }
            return a.ToArray();
        }

        /// <summary>겹치는 결과를 점수 가중 평균으로 합치고(weighted NMS), 큰 얼굴 안에 들어간 작은 오검출을 없앤다.</summary>
        List<Detection> Merge(List<Detection> dets)
        {
            dets.Sort((p, q) => q.score.CompareTo(p.score));
            var used = new bool[dets.Count];
            var merged = new List<Detection>();
            for (int i = 0; i < dets.Count; i++)
            {
                if (used[i]) continue;
                var top = dets[i];
                float sw = 0, x = 0, y = 0, w = 0, h = 0;
                for (int j = i; j < dets.Count; j++)
                {
                    if (used[j] || IoU(top.rect, dets[j].rect) < NmsIoU) continue;
                    used[j] = true;
                    var d = dets[j];
                    sw += d.score; x += d.rect.x * d.score; y += d.rect.y * d.score;
                    w += d.rect.width * d.score; h += d.rect.height * d.score;
                }
                merged.Add(new Detection { rect = new Rect(x / sw, y / sw, w / sw, h / sw), score = top.score });
            }

            var keep = new List<Detection>();
            foreach (var d in merged)
            {
                bool inside = false;
                foreach (var other in merged)
                {
                    if (other.rect == d.rect) continue;
                    float inter = Intersection(d.rect, other.rect);
                    float smallArea = Mathf.Min(Area(d.rect), Area(other.rect));
                    // 두 박스가 크게 포개지면 점수가 낮은 쪽을 버린다.
                    if (inter > 0.6f * smallArea && (other.score > d.score || (other.score == d.score && Area(other.rect) > Area(d.rect))))
                    { inside = true; break; }
                }
                if (!inside) keep.Add(d);
            }
            return keep;
        }

        static float Area(Rect r) => r.width * r.height;

        static float Intersection(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return (w > 0 && h > 0) ? w * h : 0f;
        }

        static float IoU(Rect a, Rect b)
        {
            float inter = Intersection(a, b);
            return inter <= 0 ? 0 : inter / (Area(a) + Area(b) - inter);
        }

        /// <summary>BlazeFace 박스(눈썹~턱)를 이마까지 조금 넓혀 정사각형으로 만들고 0~1 좌표로 바꾼다.</summary>
        static Rect ToDisplayBox(Rect r, int W, int H)
        {
            float side = Mathf.Max(r.width, r.height) * 1.25f;
            float cx = r.center.x, cy = r.center.y - r.height * 0.08f;
            float x0 = Mathf.Clamp(cx - side / 2f, 0, W), y0 = Mathf.Clamp(cy - side / 2f, 0, H);
            float x1 = Mathf.Clamp(cx + side / 2f, 0, W), y1 = Mathf.Clamp(cy + side / 2f, 0, H);
            return new Rect(x0 / W, y0 / H, (x1 - x0) / W, (y1 - y0) / H);
        }
    }
}
