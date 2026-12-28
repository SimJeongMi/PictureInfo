using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>위에 겹쳐 뜨는 창 (아래에서 올라오는 시트, 확인 창, 로딩).</summary>
    public class Overlay
    {
        public RectTransform Root;
        public bool Dismissable = true;
        public event Action Closed;
        public void Close() => AppController.Instance.CloseOverlay(this);
        internal void RaiseClosed() => Closed?.Invoke();
    }

    public class LoadingPanel
    {
        public Overlay Overlay;
        public TextMeshProUGUI Message;
        public TextMeshProUGUI Percent;
        public void SetMessage(string m) { if (Message) Message.text = m; }
        public void SetProgress(float p) { if (Percent) Percent.text = $"{Mathf.RoundToInt(Mathf.Clamp01(p) * 100)}%"; }
        public void Close() => Overlay.Close();
    }

    /// <summary>
    /// 앱 전체의 시작점. 씬에 이 컴포넌트 하나만 있으면 캔버스, 이벤트 시스템, 화면을 모두 코드로 만든다.
    /// </summary>
    public class AppController : MonoBehaviour
    {
        public static AppController Instance { get; private set; }

        const int MaxPhotoSize = 2048;

        Canvas m_Canvas;
        CanvasScaler m_Scaler;
        Image m_Background, m_TopFill, m_BottomFill;
        RectTransform m_SafeRoot, m_ScreenLayer, m_OverlayLayer, m_ToastLayer;
        float m_NextBarPoll;
        readonly List<UIScreen> m_Stack = new List<UIScreen>();
        readonly List<Overlay> m_Overlays = new List<Overlay>();
        FaceDetector m_Detector;
        Rect m_LastSafeArea;
        Vector2Int m_LastScreenSize;
        Coroutine m_ToastRoutine;
        IntroOverlay m_Intro;

        public FaceDetector Detector => m_Detector ??= new FaceDetector();
        public float CanvasScale => m_Canvas ? m_Canvas.scaleFactor : 1f;
        public UIScreen Top => m_Stack.Count > 0 ? m_Stack[m_Stack.Count - 1] : null;
        public bool HasOverlay => m_Overlays.Count > 0;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.targetFrameRate = 60;
            SystemBars.Init();
            DataStore.Load();
            UIKit.Init();
            BuildRoot();
            new GameObject("BackupManager", typeof(BackupManager)).transform.SetParent(transform, false);
        }

        void Start()
        {
            Push(new HomeScreen());
            // 홈 화면을 뒤에 미리 만들어 두고, 그 위에 시작 화면을 띄웠다가 걷어낸다.
            m_Intro = new IntroOverlay(m_Canvas.transform);
            StartCoroutine(m_Intro.Play(warmUp: () => _ = Detector, onDone: () => m_Intro = null));
        }

        void OnDestroy()
        {
            m_Detector?.Dispose();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var kb = Keyboard.current; // 안드로이드 '뒤로' 버튼은 Escape로 들어온다
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Back();

            bool barsChanged = false;
            if (Time.unscaledTime >= m_NextBarPoll)
            {
                m_NextBarPoll = Time.unscaledTime + 0.5f; // 내비게이션 방식(버튼/제스처)을 바꾸면 막대 높이도 바뀐다
                barsChanged = SystemBars.Poll();
            }
            if (barsChanged || Screen.safeArea != m_LastSafeArea || m_LastScreenSize.x != Screen.width || m_LastScreenSize.y != Screen.height)
                ApplySafeArea();
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus) SystemBars.Reapply();
        }

        // ---------------- 뼈대 ----------------

        void BuildRoot()
        {
            var cam = Camera.main;
            if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Theme.Bg; }

            var es = FindAnyObjectByType<EventSystem>();
            if (!es)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                go.transform.SetParent(transform, false);
                es = go.GetComponent<EventSystem>();
            }
            // 손 떨림에도 '누르기'가 '끌기'로 바뀌지 않도록 기준을 넉넉하게
            float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
            es.pixelDragThreshold = Mathf.RoundToInt(Mathf.Max(10f, dpi * 0.09f));

            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            m_Canvas = canvasGo.GetComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Scaler = canvasGo.GetComponent<CanvasScaler>();
            m_Scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            m_Scaler.referenceResolution = Theme.ReferenceResolution;
            m_Scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;

            m_Background = UIKit.Box(canvasGo.transform, Theme.Bg, null, "Background");
            UIKit.Stretch(m_Background.rectTransform);
            // 상태 표시줄 / 내비게이션 바 뒤에 비치는 색 (화면의 위·아래 막대 색과 이어지게)
            m_TopFill = UIKit.Box(canvasGo.transform, Theme.Bg, null, "StatusBarFill");
            m_BottomFill = UIKit.Box(canvasGo.transform, Theme.Bg, null, "NavBarFill");
#if UNITY_EDITOR
            BuildEditorBarMock();
#endif

            m_SafeRoot = UIKit.Stretch(UIKit.Node("SafeArea", canvasGo.transform));
            m_ScreenLayer = UIKit.Stretch(UIKit.Node("Screens", m_SafeRoot));
            m_OverlayLayer = UIKit.Stretch(UIKit.Node("Overlays", m_SafeRoot));
            m_ToastLayer = UIKit.Stretch(UIKit.Node("Toasts", m_SafeRoot));
            ApplySafeArea();
        }

        void ApplySafeArea()
        {
            m_LastSafeArea = Screen.safeArea;
            m_LastScreenSize = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            float w = Screen.width, h = Screen.height;
            var sa = m_LastSafeArea;
            // 노치 등 안전 영역과 상태 표시줄/내비게이션 바 중 더 많이 가리는 쪽을 피한다.
            float top = Mathf.Clamp(Mathf.Max(h - sa.yMax, SystemBars.TopPx), 0, h * 0.25f);
            float bottom = Mathf.Clamp(Mathf.Max(sa.yMin, SystemBars.BottomPx), 0, h * 0.25f);
            m_SafeRoot.anchorMin = new Vector2(sa.xMin / w, bottom / h);
            m_SafeRoot.anchorMax = new Vector2(sa.xMax / w, 1f - top / h);
            m_SafeRoot.offsetMin = m_SafeRoot.offsetMax = Vector2.zero;
            PlaceFill(m_TopFill.rectTransform, 1f - top / h, 1f);
            PlaceFill(m_BottomFill.rectTransform, 0f, bottom / h);
            // 세로 화면은 폭 기준, (에디터 등) 가로 화면은 높이 기준으로 맞춘다.
            m_Scaler.matchWidthOrHeight = Screen.width > Screen.height ? 1f : 0f;
        }

        static void PlaceFill(RectTransform rt, float yMin, float yMax)
        {
            rt.anchorMin = new Vector2(0, yMin);
            rt.anchorMax = new Vector2(1, yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>화면 바탕색. top/bottom은 상태 표시줄·내비게이션 바 뒤 색 (보통 그 화면의 위·아래 막대 색).</summary>
        public void SetBackground(Color c, Color? top = null, Color? bottom = null)
        {
            if (m_Background) m_Background.color = c;
            var t = top ?? c;
            var b = bottom ?? c;
            if (m_TopFill) m_TopFill.color = t;
            if (m_BottomFill) m_BottomFill.color = b;
            SystemBars.SetColors(t, b);
#if UNITY_EDITOR
            TintEditorBarMock(t, b);
#endif
        }

#if UNITY_EDITOR
        // 에디터 Game 창 미리보기: 폰의 상태 표시줄(시계·배터리)과 내비게이션 바(최근·홈·뒤로) 흉내.
        // 폰에서는 이 자리에 진짜 막대가 보이므로 빌드에는 넣지 않는다.
        readonly List<Graphic> m_MockTop = new List<Graphic>(), m_MockBottom = new List<Graphic>();

        void BuildEditorBarMock()
        {
            var clock = UIKit.Label(m_TopFill.transform, "12:30", 34, Color.black, bold: true, name: "MockClock");
            UIKit.Stretch(clock.rectTransform, 48, 0, 0, 0);
            m_MockTop.Add(clock);
            var battery = UIKit.Card(m_TopFill.transform, Color.black, 4f, "MockBattery");
            Place(battery.rectTransform, 1f, -80, 44, 22);
            m_MockTop.Add(battery);

            var recent = UIKit.Label(m_BottomFill.transform, "|||", 40, Color.black, align: TextAlignmentOptions.Center, name: "MockRecent");
            Place(recent.rectTransform, 0.5f, -300, 120, 80);
            var home = UIKit.Box(m_BottomFill.transform, Color.black, SpriteFactory.Outline, "MockHome");
            home.pixelsPerUnitMultiplier = 4f;
            Place(home.rectTransform, 0.5f, 0, 46, 46);
            var back = UIKit.Label(m_BottomFill.transform, "<", 52, Color.black, align: TextAlignmentOptions.Center, name: "MockBack");
            Place(back.rectTransform, 0.5f, 300, 120, 80);
            m_MockBottom.AddRange(new Graphic[] { recent, home, back });

            static void Place(RectTransform rt, float anchorX, float x, float w, float h)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(anchorX, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(w, h);
                rt.anchoredPosition = new Vector2(x, 0);
            }
        }

        void TintEditorBarMock(Color top, Color bottom)
        {
            var dark = new Color(0.13f, 0.13f, 0.15f);
            var light = new Color(0.96f, 0.96f, 0.96f);
            foreach (var g in m_MockTop) g.color = SystemBars.IsLight(top) ? dark : light;
            foreach (var g in m_MockBottom) g.color = SystemBars.IsLight(bottom) ? dark : light;
        }
#endif

        // ---------------- 화면 이동 ----------------

        public void Push(UIScreen screen)
        {
            var top = Top;
            if (top != null)
            {
                top.OnHide();
                top.Root.gameObject.SetActive(false);
            }
            screen.Create(m_ScreenLayer);
            m_Stack.Add(screen);
            screen.OnShow();
        }

        public void Pop()
        {
            if (m_Stack.Count <= 1) return;
            var s = m_Stack[m_Stack.Count - 1];
            m_Stack.RemoveAt(m_Stack.Count - 1);
            s.OnHide();
            s.Dispose();
            var t = Top;
            t.Root.gameObject.SetActive(true);
            t.OnShow();
        }

        public void Back()
        {
            if (m_Intro != null && m_Intro.IsPlaying) return; // 시작 화면 중에는 '뒤로'를 무시
            if (m_Overlays.Count > 0)
            {
                var o = m_Overlays[m_Overlays.Count - 1];
                if (o.Dismissable) o.Close();
                return;
            }
            if (Top != null && Top.OnBack()) return;
            if (m_Stack.Count > 1) Pop();
            else MoveTaskToBack();
        }

        static void MoveTaskToBack()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                activity.Call<bool>("moveTaskToBack", true);
#endif
        }

        // ---------------- 겹쳐 뜨는 창 ----------------

        public Overlay OpenOverlay(bool dismissable, bool dim = true)
        {
            var root = UIKit.Stretch(UIKit.Node("Overlay", m_OverlayLayer));
            var ov = new Overlay { Root = root, Dismissable = dismissable };

            // 어두운 배경은 패널의 '형제'로 둬야 패널을 눌러도 닫히지 않는다.
            var dimImg = UIKit.Box(root, dim ? Theme.Dim : new Color(0, 0, 0, 0), null, "Dim");
            // 상태 표시줄·내비게이션 바 뒤까지 어둡게 (안전 영역 밖으로 넉넉히)
            UIKit.Stretch(dimImg.rectTransform, -OffscreenPad, -OffscreenPad, -OffscreenPad, -OffscreenPad);
            dimImg.raycastTarget = true;
            if (dismissable)
            {
                var b = dimImg.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(ov.Close);
            }
            m_Overlays.Add(ov);
            return ov;
        }

        public void CloseOverlay(Overlay ov)
        {
            if (!m_Overlays.Remove(ov)) return;
            if (ov.Root) Destroy(ov.Root.gameObject);
            ov.RaiseClosed();
        }

        public void CloseAllOverlays()
        {
            for (int i = m_Overlays.Count - 1; i >= 0; i--) CloseOverlay(m_Overlays[i]);
        }

        /// <summary>아래에서 올라오는 시트. 반환값(패널)에 세로로 내용을 채우면 높이가 자동으로 맞춰진다.</summary>
        public RectTransform OpenSheet(out Overlay overlay, bool dismissable = true)
        {
            overlay = OpenOverlay(dismissable);
            var panel = UIKit.Card(overlay.Root, Theme.Bg, 1.0f, "Sheet");
            panel.raycastTarget = true;
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.anchoredPosition = new Vector2(0, -40); // 아래쪽 둥근 모서리는 화면 밖으로
            rt.sizeDelta = new Vector2(0, 0);
            AddSheetSkirt(panel);
            UIKit.VStack(panel, 28, 48, 48, 56, 96);
            UIKit.FitHeight(panel);
            return rt;
        }

        const float OffscreenPad = 600;

        /// <summary>시트 아래에 같은 색을 덧대서 내비게이션 바 뒤까지 시트가 이어져 보이게 한다.</summary>
        static void AddSheetSkirt(Image panel)
        {
            var skirt = UIKit.Box(panel.transform, panel.color, null, "Skirt");
            skirt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var rt = skirt.rectTransform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.offsetMin = new Vector2(0, -OffscreenPad);
            rt.offsetMax = new Vector2(0, 40); // 둥근 모서리 부분까지 덮는다
        }

        /// <summary>높이가 고정된 큰 시트 (목록용). 내용 배치는 호출한 쪽에서 한다.</summary>
        public RectTransform OpenTallSheet(out Overlay overlay, float heightRatio = 0.85f)
        {
            overlay = OpenOverlay(true);
            var panel = UIKit.Card(overlay.Root, Theme.Bg, 1.0f, "TallSheet");
            panel.raycastTarget = true;
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, heightRatio);
            rt.offsetMin = new Vector2(0, -40);
            rt.offsetMax = Vector2.zero;
            AddSheetSkirt(panel);
            return rt;
        }

        public void Confirm(string title, string message, string okText, Color okColor, Action onOk, string cancelText = "취소")
        {
            var ov = OpenOverlay(true);
            var card = UIKit.Card(ov.Root, Color.white, 1.2f, "Dialog");
            card.raycastTarget = true;
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(0, 0.5f);
            rt.anchorMax = new Vector2(1, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(-120, 0);
            rt.anchoredPosition = Vector2.zero;
            UIKit.VStack(card, 36, 56, 56, 64, 56);
            UIKit.FitHeight(card);

            UIKit.Label(card.transform, title, Theme.LargeSize, Theme.Text, true, TextAlignmentOptions.Center);
            if (!string.IsNullOrEmpty(message))
                UIKit.Label(card.transform, message, Theme.BodySize, Theme.SubText, false, TextAlignmentOptions.Center);

            var row = UIKit.Row(card.transform, 28);
            var cancel = UIKit.Button(row, cancelText, Theme.Neutral, Theme.Text, ov.Close);
            UIKit.Size(cancel, flexW: 1);
            var ok = UIKit.Button(row, okText, okColor, Color.white, () => { ov.Close(); onOk?.Invoke(); });
            UIKit.Size(ok, flexW: 1);
        }

        public LoadingPanel ShowLoading(string message)
        {
            var ov = OpenOverlay(false);
            var card = UIKit.Card(ov.Root, Color.white, 1.2f, "Loading");
            card.raycastTarget = true;
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(0, 0.5f);
            rt.anchorMax = new Vector2(1, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(-160, 0);
            UIKit.VStack(card, 24, 56, 56, 72, 72);
            UIKit.FitHeight(card);
            var msg = UIKit.Label(card.transform, message, Theme.LargeSize, Theme.Text, true, TextAlignmentOptions.Center);
            var pct = UIKit.Label(card.transform, "", Theme.TitleSize, Theme.Primary, true, TextAlignmentOptions.Center);
            UIKit.Label(card.transform, "잠시만 기다려 주세요", Theme.BodySize, Theme.SubText, false, TextAlignmentOptions.Center);
            return new LoadingPanel { Overlay = ov, Message = msg, Percent = pct };
        }

        public void Toast(string message, float seconds = 2.6f)
        {
            if (m_ToastRoutine != null) StopCoroutine(m_ToastRoutine);
            UIKit.DestroyChildren(m_ToastLayer);
            m_ToastRoutine = StartCoroutine(ToastRoutine(message, seconds));
        }

        IEnumerator ToastRoutine(string message, float seconds)
        {
            var card = UIKit.Card(m_ToastLayer, Theme.Toast, 1.2f, "Toast");
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(-120, 0);
            rt.anchoredPosition = new Vector2(0, 460); // 아래쪽 버튼/안내문 위에 뜨도록
            UIKit.VStack(card, 0, 48, 48, 40, 40);
            UIKit.FitHeight(card);
            UIKit.Label(card.transform, message, Theme.BodySize, Color.white, false, TextAlignmentOptions.Center);
            var cg = card.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            yield return new WaitForSecondsRealtime(seconds);
            for (float t = 0; t < 0.3f && card; t += Time.unscaledDeltaTime)
            {
                cg.alpha = 1 - t / 0.3f;
                yield return null;
            }
            if (card) Destroy(card.gameObject);
            m_ToastRoutine = null;
        }

        // ---------------- 기능 ----------------

        public void ImportPhotoFromGallery()
        {
            if (NativeGallery.IsMediaPickerBusy()) return;
            NativeGallery.GetImageFromGallery(path =>
            {
                if (!string.IsNullOrEmpty(path)) ImportPhotoFromPath(path);
            }, "사진 선택", "image/*");
        }

        public void ImportPhotoFromPath(string path) => StartCoroutine(ImportRoutine(path));

        IEnumerator ImportRoutine(string path)
        {
            var loading = ShowLoading("사진을 불러오고 있어요");
            yield return null;

            Texture2D tex = null;
            try
            {
                tex = NativeGallery.LoadImageAtPath(path, MaxPhotoSize, markTextureNonReadable: false, generateMipmaps: false);
                if (tex != null && Mathf.Max(tex.width, tex.height) > MaxPhotoSize)
                {
                    var small = ImageUtil.ResizeToFit(tex, MaxPhotoSize);
                    Destroy(tex);
                    tex = small;
                }
            }
            catch (Exception e) { Debug.LogException(e); }

            if (tex == null)
            {
                loading.Close();
                Toast("사진을 열 수 없어요.\n다른 사진을 골라 주세요.");
                yield break;
            }

            loading.SetMessage("얼굴을 찾고 있어요");
            loading.SetProgress(0);
            List<Rect> faces = null;
            IEnumerator detect = null;
            try { detect = Detector.Detect(tex, r => faces = r, loading.SetProgress); }
            catch (Exception e) { Debug.LogException(e); }
            while (detect != null)
            {
                bool next;
                try { next = detect.MoveNext(); }
                catch (Exception e) { Debug.LogException(e); break; }
                if (!next) break;
                yield return detect.Current;
            }

            PhotoEntry entry = null;
            try { entry = DataStore.AddPhoto(tex, faces ?? new List<Rect>()); }
            catch (Exception e) { Debug.LogException(e); }
            Destroy(tex);
            loading.Close();

            if (entry == null)
            {
                Toast("사진을 저장하지 못했어요.");
                yield break;
            }
            Push(new PhotoScreen(entry, null, justAdded: true));
        }

        public void CallPhone(string phone)
        {
            var digits = Regex.Replace(phone ?? "", "[^0-9+]", "");
            if (digits.Length == 0) return;
            Application.OpenURL("tel:" + digits);
        }
    }
}
