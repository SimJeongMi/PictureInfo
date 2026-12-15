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
            // 에디터 Game 창에서도 폰처럼 위아래 막대 자리를 비워 둔다 (갤럭시 FHD+ 기준 높이, 폭에 비례).
            float unit = Mathf.Min(Screen.width, Screen.height) / 1080f;
            float top = s_SimTop >= 0 ? s_SimTop : EditorStatusBar * unit;
            float bottom = s_SimBottom >= 0 ? s_SimBottom : EditorNavBar * unit;
            if (Mathf.Abs(top - TopPx) < 0.5f && Mathf.Abs(bottom - BottomPx) < 0.5f) return false;
            TopPx = top;
            BottomPx = bottom;
            return true;
#else
            return false;
#endif
        }

#if UNITY_EDITOR
        /// <summary>에디터 미리보기용 막대 높이 (폭 1080 기준 화면 픽셀).</summary>
        public const float EditorStatusBar = 84, EditorNavBar = 132;

        static float s_SimTop = -1, s_SimBottom = -1;

        /// <summary>에디터에서 막대 높이를 직접 정한다 (화면 픽셀). 음수면 기본 미리보기 높이로 돌아간다.</summary>
        public static void Simulate(float topPx, float bottomPx)
        {
            s_SimTop = topPx;
            s_SimBottom = bottomPx;
        }
#endif

        internal static bool IsLight(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.6f;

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

                // Unity 화면이 창 안에서 차지하는 자리. 막대와 겹치는 만큼만 비켜 놓으면 된다.
                // Unity는 자기 틀(content의 첫 자식)에 막대 높이만큼 안쪽 여백을 주고 그 안에 그리므로,
                // 여백을 뺀 자리로 잰다. 보통 겹침이 0이고, Unity가 막대를 덮어 그릴 때만 0보다 크다.
                const int ContentId = 0x01020002; // android.R.id.content
                using var content = activity.Call<AndroidJavaObject>("findViewById", ContentId);
                if (content == null) return;
                using var frame = content.Call<int>("getChildCount") > 0 ? content.Call<AndroidJavaObject>("getChildAt", 0) : null;
                var view = frame ?? content;
                using var r = new AndroidJavaObject("android.graphics.Rect");
                view.Call<bool>("getGlobalVisibleRect", r);
                int vTop = r.Get<int>("top") + view.Call<int>("getPaddingTop");
                int vBottom = r.Get<int>("bottom") - view.Call<int>("getPaddingBottom");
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

                    // Unity 기본 테마는 전체 화면(상태 표시줄 숨김)이다. 두 막대를 다시 보이게 한다.
                    const int FlagFullscreen = 0x400; // WindowManager.LayoutParams.FLAG_FULLSCREEN
                    window.Call("clearFlags", FlagFullscreen);
                    if (s_Sdk >= 30)
                    {
                        using var type = new AndroidJavaClass("android.view.WindowInsets$Type");
                        using var ctl = window.Call<AndroidJavaObject>("getInsetsController");
                        ctl?.Call("show", type.CallStatic<int>("systemBars"));
                    }

                    // 막대 뒤 창 바탕: 위는 top, 아래는 bottom 색 (가운데는 Unity 화면이 덮는다).
                    // 안드로이드 15부터는 막대가 투명해서 이 바탕이 막대 색이 된다.
                    using (var orient = new AndroidJavaClass("android.graphics.drawable.GradientDrawable$Orientation"))
                    using (var tb = orient.GetStatic<AndroidJavaObject>("TOP_BOTTOM"))
                    using (var bg = new AndroidJavaObject("android.graphics.drawable.GradientDrawable", tb,
                               new[] { ToArgb(top), ToArgb(top), ToArgb(bottom), ToArgb(bottom) }))
                        window.Call("setBackgroundDrawable", bg);
                    // 3버튼 내비게이션 바에 시스템이 덧씌우는 반투명 막을 없애 바탕색이 그대로 보이게
                    if (s_Sdk >= 29) window.Call("setNavigationBarContrastEnforced", false);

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
