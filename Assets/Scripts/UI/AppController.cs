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
        Image m_Background;
        RectTransform m_SafeRoot, m_ScreenLayer, m_OverlayLayer, m_ToastLayer;
        readonly List<UIScreen> m_Stack = new List<UIScreen>();
        readonly List<Overlay> m_Overlays = new List<Overlay>();
        FaceDetector m_Detector;
        Rect m_LastSafeArea;
        Vector2Int m_LastScreenSize;
        Coroutine m_ToastRoutine;

        public FaceDetector Detector => m_Detector ??= new FaceDetector();
        public float CanvasScale => m_Canvas ? m_Canvas.scaleFactor : 1f;
        public UIScreen Top => m_Stack.Count > 0 ? m_Stack[m_Stack.Count - 1] : null;
        public bool HasOverlay => m_Overlays.Count > 0;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.targetFrameRate = 60;
            DataStore.Load();
            UIKit.Init();
            BuildRoot();
        }

        void Start() => Push(new HomeScreen());

        void OnDestroy()
        {
            m_Detector?.Dispose();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var kb = Keyboard.current; // 안드로이드 '뒤로' 버튼은 Escape로 들어온다
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Back();

            if (Screen.safeArea != m_LastSafeArea || m_LastScreenSize.x != Screen.width || m_LastScreenSize.y != Screen.height)
                ApplySafeArea();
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
            var size = new Vector2(Screen.width, Screen.height);
            m_SafeRoot.anchorMin = m_LastSafeArea.position / size;
            m_SafeRoot.anchorMax = (m_LastSafeArea.position + m_LastSafeArea.size) / size;
            m_SafeRoot.offsetMin = m_SafeRoot.offsetMax = Vector2.zero;
            // 세로 화면은 폭 기준, (에디터 등) 가로 화면은 높이 기준으로 맞춘다.
            m_Scaler.matchWidthOrHeight = Screen.width > Screen.height ? 1f : 0f;
        }

        public void SetBackground(Color c)
        {
            if (m_Background) m_Background.color = c;
        }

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
            UIKit.Stretch(dimImg.rectTransform);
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
            UIKit.VStack(panel, 28, 48, 48, 56, 96);
            UIKit.FitHeight(panel);
            return rt;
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
            var card = UIKit.Card(m_ToastLayer, new Color(0.12f, 0.12f, 0.12f, 0.94f), 1.2f, "Toast");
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
