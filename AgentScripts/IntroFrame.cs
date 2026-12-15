using System.Reflection;
using UnityEngine;

// 테스트용: 시작 화면을 만들어 애니메이션의 t초 시점 모습으로 멈춰 둔다 (화면 캡처용). t < 0 이면 지운다.
public static class IntroFrame
{
    public static string Show(float t)
    {
        var canvas = GameObject.Find("Canvas").transform;
        var old = canvas.Find("Intro");
        if (old) Object.DestroyImmediate(old.gameObject);
        if (t < 0) return "removed";
        var intro = new PictureInfo.IntroOverlay(canvas);
        typeof(PictureInfo.IntroOverlay).GetMethod("Animate", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(intro, new object[] { t });
        return "t=" + t;
    }
}
