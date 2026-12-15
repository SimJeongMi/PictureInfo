using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using PictureInfo;

public static class TestDetect
{
    const string Dir = "C:/Users/PC/AppData/Local/Temp/claude/s/625364293625/scratchpad/test/";

    static List<Rect> Run(FaceDetector det, Texture2D tex, out float ms)
    {
        List<Rect> res = null;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        IEnumerator e = det.Detect(tex, r => res = r);
        while (e.MoveNext()) { }
        ms = sw.ElapsedMilliseconds;
        return res;
    }

    static string Fmt(List<Rect> rs, int W, int H)
    {
        var sb = new StringBuilder();
        foreach (var r in rs) sb.Append($"  [{r.x * W:0},{r.y * H:0} {r.width * W:0}x{r.height * H:0}]\n");
        return sb.ToString();
    }

    public static string Main()
    {
        var sb = new StringBuilder();
        // 1) anchors vs CSV
        var mi = typeof(FaceDetector).GetMethod("BuildAnchors", BindingFlags.NonPublic | BindingFlags.Static);
        var anchors = (float[])mi.Invoke(null, null);
        var lines = File.ReadAllLines(Dir + "anchors.csv");
        float maxErr = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            var p = lines[i].Split(',');
            maxErr = Mathf.Max(maxErr, Mathf.Abs(float.Parse(p[0]) - anchors[2 * i]), Mathf.Abs(float.Parse(p[1]) - anchors[2 * i + 1]));
        }
        sb.AppendLine($"anchors={anchors.Length / 2} csv={lines.Length} maxErr={maxErr}");

        var det = new FaceDetector();
        // 2) sample image
        var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
        tex.LoadImage(File.ReadAllBytes(Dir + "face.jpg"), false);
        var r1 = Run(det, tex, out var ms1);
        sb.AppendLine($"face.jpg {tex.width}x{tex.height}: {r1.Count} faces in {ms1}ms\n" + Fmt(r1, tex.width, tex.height));

        // 3) synthetic group photo: 12 small faces on a 3000x2000 canvas
        int W = 3000, H = 2000;
        var canvas = new Texture2D(W, H, TextureFormat.RGB24, false);
        var bg = new Color32[W * H];
        for (int i = 0; i < bg.Length; i++) bg[i] = new Color32(120, 110, 100, 255);
        canvas.SetPixels32(bg);
        Rect[] src = { new Rect(600, 360, 400, 400), new Rect(1100, 290, 400, 400) }; // around the two faces (top-left px)
        int k = 0;
        var truth = new StringBuilder();
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++, k++)
            {
                int size = 140 + 40 * ((row + col) % 3); // 140~220 px crops → faces ~90~150 px
                var crop = ImageUtil.Crop(tex, src[k % 2], size, size);
                int x = 250 + col * 680 + (row % 2) * 120, y = 250 + row * 600;
                canvas.SetPixels(x, H - y - size, size, size, crop.GetPixels());
                Object.DestroyImmediate(crop);
                truth.Append($"  crop@[{x},{y} {size}]\n");
            }
        canvas.Apply();
        File.WriteAllBytes(Dir + "group_test.jpg", canvas.EncodeToJPG(90));
        var r2 = Run(det, canvas, out var ms2);
        sb.AppendLine($"group {W}x{H}: {r2.Count} faces (expect 12) in {ms2}ms\n" + Fmt(r2, W, H) + "truth crops:\n" + truth);

        det.Dispose();
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(canvas);
        return sb.ToString();
    }
}
