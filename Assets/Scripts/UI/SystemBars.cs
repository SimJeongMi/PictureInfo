using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace PictureInfo
{
    /// <summary>
    /// 안드로이드 위쪽 상태 표시줄(시계·배터리)과 아래쪽 내비게이션 바(뒤로·홈)를 늘 보이게 둔다.
    /// 전체 화면이면 뒤로/홈을 쓰려고 화면 아래를 밀어 올려야 하고, 그때 나온 막대가 앱 버튼을 가린다.
    ///
    /// 안드로이드 15부터는 앱이 막대 뒤까지 그려지므로(edge-to-edge) 막대에 가려지는 높이를 직접 재서
    /// AppController가 화면 내용을 그만큼 비켜 놓는다. 막대 아이콘 색(밝게/어둡게)도 화면 색에 맞춘다.
    /// </summary>
    public static class SystemBars
    {
        /// <summary>Unity 화면 픽셀 기준, 위/아래 막대에 가려지는 높이.</summary>
        public static float TopPx { get; private set; }
        public static float BottomPx { get; private set; }

        internal static Color s_TopColor = Theme.Bg, s_BottomColor = Theme.Bg;

#if UNITY_ANDROID && !UNITY_EDITOR
        // UI 스레드에서 잰 값 (안드로이드 뷰 픽셀)
        static volatile int s_Top, s_Bottom, s_ViewH;
        static int s_Sdk;
#endif

        public static void Init()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.fullScreen = false;
            try
            {
                using (var v = new AndroidJavaClass("android.os.Build$VERSION")) s_Sdk = v.GetStatic<int>("SDK_INT");
            }
            catch (Exception e) { Debug.LogWarning(e); }
            ApplyColors();
            AndroidApplication.InvokeOnUIThread(Measure);
#endif
        }

        /// <summary>막대 뒤 색을 화면에 맞춘다. 밝은 바탕이면 아이콘을 어둡게, 어두운 바탕이면 밝게.</summary>
        public static void SetColors(Color top, Color bottom)
        {
            s_TopColor = top;
            s_BottomColor = bottom;
#if UNITY_ANDROID && !UNITY_EDITOR
            ApplyColors();
#endif
        }

        /// <summary>앱으로 돌아왔을 때 등, 시스템이 바꿔 놓았을 수 있는 막대 모양을 다시 맞춘다.</summary>
        public static void Reapply()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Screen.fullScreen) Screen.fullScreen = false;
            ApplyColors();
#endif
        }

        /// <summary>가려지는 높이를 다시 잰다. 앞서 잰 값이 바뀌었으면 true (재는 일은 UI 스레드에서 조금 뒤에 끝난다).</summary>
        public static bool Poll()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidApplication.InvokeOnUIThread(Measure);
            int viewH = s_ViewH;
            float scale = viewH > 0 ? (float)Screen.height / viewH : 1f;
            float top = s_Top * scale, bottom = s_Bottom * scale;
            if (Mathf.Abs(top - TopPx) < 0.5f && Mathf.Abs(bottom - BottomPx) < 0.5f) return false;
            TopPx = top;
            BottomPx = bottom;
            return true;
#elif UNITY_EDITOR
            bool changed = s_Simulated;
            s_Simulated = false;
            return changed;
#else
            return false;
#endif
        }

#if UNITY_EDITOR
        static bool s_Simulated;

        /// <summary>에디터에서 화면 배치를 확인할 때 막대 높이를 흉내 낸다 (화면 픽셀).</summary>
        public static void Simulate(float topPx, float bottomPx)
        {
            TopPx = topPx;
            BottomPx = bottomPx;
            s_Simulated = true;
        }
#endif

        static bool IsLight(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.6f;

#if UNITY_ANDROID && !UNITY_EDITOR
        static int ToArgb(Color c)
        {
            Color32 k = c;
            return unchecked((255 << 24) | (k.r << 16) | (k.g << 8) | k.b);
        }

        static void Measure()
        {
            try
            {
                var activity = AndroidApplication.currentActivity;
                if (activity == null) return;
                using var window = activity.Call<AndroidJavaObject>("getWindow");
                using var decor = window.Call<AndroidJavaObject>("getDecorView");
                using var insets = decor.Call<AndroidJavaObject>("getRootWindowInsets");
                if (insets == null) return;

                int top, bottom;
                if (s_Sdk >= 30)
                {
                    using var type = new AndroidJavaClass("android.view.WindowInsets$Type");
                    int mask = type.CallStatic<int>("systemBars") | type.CallStatic<int>("displayCutout");
                    using var i = insets.Call<AndroidJavaObject>("getInsets", mask);
                    top = i.Get<int>("top");
                    bottom = i.Get<int>("bottom");
                }
                else
                {
                    top = insets.Call<int>("getSystemWindowInsetTop");
                    bottom = insets.Call<int>("getSystemWindowInsetBottom");
                }

                // Unity 화면이 창 안에서 차지하는 자리. 막대와 겹치는 만큼만 비켜 놓으면 된다
                // (안드로이드 14 이하에서는 보통 처음부터 막대 사이에 놓여 겹침이 0).
                const int ContentId = 0x01020002; // android.R.id.content
                using var content = activity.Call<AndroidJavaObject>("findViewById", ContentId);
                if (content == null) return;
                using var r = new AndroidJavaObject("android.graphics.Rect");
                content.Call<bool>("getGlobalVisibleRect", r);
                int vTop = r.Get<int>("top"), vBottom = r.Get<int>("bottom");
                int decorH = decor.Call<int>("getHeight");
                if (vBottom <= vTop || decorH <= 0) return;

                s_Top = Math.Max(0, top - vTop);
                s_Bottom = Math.Max(0, vBottom - (decorH - bottom));
                s_ViewH = vBottom - vTop;
            }
            catch (Exception e) { Debug.LogWarning("[SystemBars] " + e.Message); }
        }

        static void ApplyColors()
        {
            var top = s_TopColor;
            var bottom = s_BottomColor;
            AndroidApplication.InvokeOnUIThread(() =>
            {
                try
                {
                    var activity = AndroidApplication.currentActivity;
                    if (activity == null) return;
                    using var window = activity.Call<AndroidJavaObject>("getWindow");
                    bool lightTop = IsLight(top), lightBottom = IsLight(bottom);

                    // 안드로이드 14 이하: 막대 자체에 색을 칠한다 (15부터는 막대가 투명하고 앱 화면이 비친다).
                    if (s_Sdk < 35)
                    {
                        const int TranslucentStatus = 0x04000000, TranslucentNav = 0x08000000;
                        const int DrawsBarBackgrounds = unchecked((int)0x80000000);
                        window.Call("clearFlags", TranslucentStatus | TranslucentNav);
                        window.Call("addFlags", DrawsBarBackgrounds);
                        window.Call("setStatusBarColor", ToArgb(top));
                        window.Call("setNavigationBarColor", ToArgb(bottom));
                    }

                    if (s_Sdk >= 30)
                    {
                        const int LightStatus = 8, LightNav = 16; // WindowInsetsController.APPEARANCE_LIGHT_*
                        using var ctl = window.Call<AndroidJavaObject>("getInsetsController");
                        ctl?.Call("setSystemBarsAppearance", (lightTop ? LightStatus : 0) | (lightBottom ? LightNav : 0), LightStatus | LightNav);
                    }
                    else if (s_Sdk >= 23)
                    {
                        const int LightStatus = 0x2000, LightNav = 0x10; // View.SYSTEM_UI_FLAG_LIGHT_*
                        using var decor = window.Call<AndroidJavaObject>("getDecorView");
                        int f = decor.Call<int>("getSystemUiVisibility");
                        f = lightTop ? f | LightStatus : f & ~LightStatus;
                        if (s_Sdk >= 26) f = lightBottom ? f | LightNav : f & ~LightNav;
                        decor.Call("setSystemUiVisibility", f);
                    }
                }
                catch (Exception e) { Debug.LogWarning("[SystemBars] " + e.Message); }
            });
        }
#endif
    }
}
