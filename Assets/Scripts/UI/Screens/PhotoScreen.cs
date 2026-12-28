using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>
    /// 사진 한 장을 크게 보고, 얼굴 네모를 눌러 누구인지 보거나 이름을 넣는 화면.
    /// '얼굴 편집'에서는 빠진 얼굴 추가, 네모 옮기기, 잘못된 네모 지우기, 사진 지우기를 한다.
    /// 편집 중에 네모를 누르면 그 네모가 맨 앞으로 나온다. 겹친 곳을 한 번 더 누르면 뒤의 네모가 나온다.
    /// </summary>
    public class PhotoScreen : UIScreen
    {
        const float BottomBarHeight = 330;
        const float MinTapSize = 130;   // 작은 얼굴도 누르기 쉽게 터치 영역을 최소 이만큼
        const float TagMinScale = 0.6f; // 단체 사진에서 이름표가 얼굴을 가리지 않도록 줄이는 한계
        const float OutlineBase = 1.6f;
        const float SelectedOutline = 0.55f; // 고른 네모는 테두리를 이만큼 두껍게 (값이 작을수록 두꺼움)
        const string UnknownLabel = "이름 넣기";

        readonly PhotoEntry m_Photo;
        readonly string m_HighlightPersonId;
        bool m_JustAdded;

        Texture2D m_Tex;
        ZoomPanArea m_Zoom;
        RectTransform m_Faces, m_Deletes;
        bool m_Edit;
        TextMeshProUGUI m_Hint;
        Button m_EditButton;
        RectTransform m_ViewButtons, m_EditButtons;

        // 편집 중 고른 네모 (맨 앞에 보이고, 끌어서 옮길 수 있다)
        string m_SelectedId;
        Vector2 m_DragStartLocal;
        Rect m_DragStartRect;

        class FaceView
        {
            public FaceTag face;
            public Image box, fill;
            public RectTransform hit, tag, del;
            public TextMeshProUGUI label;
        }
        readonly List<FaceView> m_Views = new List<FaceView>();

        public PhotoScreen(PhotoEntry photo, string highlightPersonId = null, bool justAdded = false)
        {
            m_Photo = photo;
            m_HighlightPersonId = highlightPersonId;
            m_JustAdded = justAdded;
        }

        protected override void Build()
        {
            m_Tex = ImageUtil.LoadFile(DataStore.Abs(m_Photo.file), readable: false);

            // 위: 뒤로 / 날짜 / 얼굴 편집
            var top = UIKit.Box(Root, Theme.BarDark, null, "TopBar");
            top.raycastTarget = true;
            UIKit.DockTop(top.rectTransform, Theme.TopBarHeight);
            UIKit.HStack(top, 12, 8, 28, 22, 22);
            UIKit.TextButton(top.transform, "← 뒤로", Color.white, () => App.Back(), 250, Theme.LargeSize);
            var date = UIKit.Label(top.transform, UIKit.FormatDate(m_Photo.addedAt), Theme.SmallSize, new Color(1, 1, 1, 0.75f), false, TextAlignmentOptions.Center);
            UIKit.Size(date, flexW: 1);
            m_EditButton = UIKit.Button(top.transform, "얼굴 편집", Theme.BarButton, Color.white, ToggleEdit, -1, Theme.BodySize);
            UIKit.Size(m_EditButton, width: 270, flexH: 1);

            // 가운데: 사진
            var area = UIKit.Stretch(UIKit.Node("PhotoArea", Root), 0, Theme.TopBarHeight, 0, BottomBarHeight);
            var hit = area.gameObject.AddComponent<Image>();
            hit.color = Theme.PhotoBg;
            hit.raycastTarget = true;
            area.gameObject.AddComponent<RectMask2D>();
            var content = UIKit.Node("Content", area);
            var pic = UIKit.Picture(content, m_Tex, "Photo");
            UIKit.Stretch(pic.rectTransform);
            m_Faces = UIKit.Stretch(UIKit.Node("Faces", content));
            // 지우기(×) 버튼은 모든 네모 위에 따로 둔다: 네모가 겹쳐도 보이는 ×는 늘 눌린다.
            m_Deletes = UIKit.Stretch(UIKit.Node("Deletes", content));
            m_Deletes.gameObject.SetActive(false);

            m_Zoom = area.gameObject.AddComponent<ZoomPanArea>();
            m_Zoom.Content = content;
            m_Zoom.Aspect = m_Photo.height > 0 ? (float)m_Photo.width / m_Photo.height : 1f;
            m_Zoom.ZoomChanged += _ => ApplyZoomToViews();
            m_Zoom.Tapped += OnTapPhoto;

            // 아래: 안내 문구 + 버튼
            var bottom = UIKit.Box(Root, Theme.BarDark, null, "BottomBar");
            bottom.raycastTarget = true;
            UIKit.DockBottom(bottom.rectTransform, BottomBarHeight);
            UIKit.VStack(bottom, 22, 40, 40, 30, 36);
            m_Hint = UIKit.Label(bottom.transform, "", Theme.BodySize - 4, Color.white, false, TextAlignmentOptions.Center);
            m_Hint.enableAutoSizing = true; // 두 줄에 안 들어가면 조금 줄인다
            m_Hint.fontSizeMax = Theme.BodySize - 4;
            m_Hint.fontSizeMin = 34;
            UIKit.Size(m_Hint, 120);

            m_ViewButtons = UIKit.Row(bottom.transform, 28, "ViewButtons");
            UIKit.Size(UIKit.Button(m_ViewButtons, "+  크게", Theme.BarButton, Color.white, () => m_Zoom.ZoomBy(1.6f)), flexW: 1);
            UIKit.Size(UIKit.Button(m_ViewButtons, "-  작게", Theme.BarButton, Color.white, () => m_Zoom.ZoomBy(1f / 1.6f)), flexW: 1);

            m_EditButtons = UIKit.Row(bottom.transform, 28, "EditButtons");
            UIKit.Size(UIKit.Button(m_EditButtons, "사진 지우기", Theme.Danger, Color.white, ConfirmDeletePhoto), flexW: 1);
            UIKit.Size(UIKit.Button(m_EditButtons, "편집 끝내기", Theme.Accent, Theme.BrandNavy, ToggleEdit), flexW: 1);
            m_EditButtons.gameObject.SetActive(false);
        }

        public override void OnShow()
        {
            App.SetBackground(Theme.PhotoBg, Theme.BarDark, Theme.BarDark);
            m_Zoom.Fit();
            RefreshFaces();
            if (m_JustAdded)
            {
                m_JustAdded = false;
                int n = m_Photo.faces.Count;
                App.Toast(n > 0 ? $"얼굴 {n}개를 찾았어요." : "얼굴을 찾지 못했어요.\n'얼굴 편집'에서 직접 추가할 수 있어요.");
            }
        }

        public override bool OnBack()
        {
            if (!m_Edit) return false;
            ToggleEdit();
            return true;
        }

        public override void Dispose()
        {
            base.Dispose();
            if (m_Tex) Object.Destroy(m_Tex);
        }

        // ---------------- 얼굴 네모 ----------------

        FaceView Selected => m_SelectedId == null ? null : m_Views.FirstOrDefault(v => v.face.id == m_SelectedId);

        void RefreshFaces()
        {
            UIKit.DestroyChildren(m_Faces);
            UIKit.DestroyChildren(m_Deletes);
            m_Views.Clear();
            foreach (var f in m_Photo.faces) m_Views.Add(CreateFaceView(f));
            var sel = Selected;
            if (sel != null) BringToFront(sel);
            else m_SelectedId = null;
            ApplyZoomToViews();
            UpdateHint();
        }

        FaceView CreateFaceView(FaceTag f)
        {
            var person = DataStore.GetPerson(f.personId);
            bool highlight = person != null && person.id == m_HighlightPersonId;
            var color = highlight ? Theme.FaceHighlight : person != null ? Theme.FaceKnown : Theme.FaceUnknown;

            var box = UIKit.Box(m_Faces, color, SpriteFactory.Outline, "Face");
            box.raycastTarget = true;
            var view = new FaceView { face = f, box = box };

            // 편집 중 고른 네모에 깔리는 옅은 바탕
            view.fill = UIKit.Box(box.transform, new Color(color.r, color.g, color.b, 0.25f), SpriteFactory.Rounded, "Fill");
            UIKit.Stretch(view.fill.rectTransform);
            view.fill.gameObject.SetActive(false);

            var input = box.gameObject.AddComponent<FaceBoxInput>();
            input.CanMove = () => m_Edit;
            input.Clicked = e => OnFaceClicked(view, e);
            input.DragBegan = e => BeginMoveFace(view, e);
            input.Dragged = e => MoveFace(view, e);
            input.DragEnded = _ => DataStore.Save();

            // 작은 얼굴용 넓은 터치 영역 (보이지 않음)
            var hit = UIKit.Box(box.transform, new Color(0, 0, 0, 0), null, "Hit");
            hit.raycastTarget = true;
            UIKit.Stretch(hit.rectTransform);
            view.hit = hit.rectTransform;

            // 이름표 (네모 아래, 공간이 없으면 위 — ApplyZoom에서 정함)
            var tag = UIKit.Card(box.transform, person != null
                ? Theme.TagKnown
                : Theme.TagUnknown, 2.2f, "Tag");
            tag.raycastTarget = true;
            UIKit.HStack(tag, 0, 22, 22, 4, 6, TextAnchor.MiddleCenter);
            var fit = tag.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var label = UIKit.Label(tag.transform, person != null ? person.name : UnknownLabel, 42,
                person != null ? (highlight ? Theme.BrandOrange : Color.white) : Theme.BrandNavy, true, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            view.tag = tag.rectTransform;
            view.label = label;

            // 편집 모드의 지우기(×) 버튼: 네모 오른쪽 위 모서리, 모든 네모보다 위 층(m_Deletes)
            var del = UIKit.Box(m_Deletes, Theme.Danger, SpriteFactory.Circle, "Delete");
            del.raycastTarget = true;
            view.del = del.rectTransform;
            view.del.pivot = new Vector2(0.5f, 0.5f);
            view.del.sizeDelta = new Vector2(100, 100);
            var x = UIKit.Label(del.transform, "×", 100, Color.white, true, TextAlignmentOptions.Center);
            UIKit.Stretch(x.rectTransform, 0, 0, 0, 6);
            var delBtn = del.gameObject.AddComponent<Button>();
            delBtn.onClick.AddListener(() => ConfirmDeleteFace(view));

            PlaceBox(view);
            return view;
        }

        /// <summary>얼굴 좌표(사진 기준 0~1, 원점 왼쪽 위)에 맞춰 네모와 × 자리를 정한다.</summary>
        static void PlaceBox(FaceView v)
        {
            var f = v.face;
            var rt = v.box.rectTransform;
            rt.anchorMin = new Vector2(f.x, 1 - f.y - f.h);
            rt.anchorMax = new Vector2(f.x + f.w, 1 - f.y);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            v.del.anchorMin = v.del.anchorMax = new Vector2(f.x + f.w, 1 - f.y);
            v.del.anchoredPosition = Vector2.zero;
        }

        void ApplyZoomToViews()
        {
            foreach (var v in m_Views) ApplyZoom(v);
        }

        /// <summary>
        /// 확대해도 × 버튼·테두리 두께는 화면에서 같은 크기로 보이게 한다.
        /// 이름표는 얼굴이 작게 보일 때(단체 사진) 함께 작아지고, 크게 보기를 누르면 원래 크기로 돌아온다.
        /// </summary>
        void ApplyZoom(FaceView v)
        {
            if (!v.box) return;
            float z = m_Zoom ? m_Zoom.Zoom : 1f;
            float contentH = m_Zoom ? m_Zoom.Content.rect.height : 0f;
            bool selected = m_Edit && v.face.id == m_SelectedId;
            v.box.pixelsPerUnitMultiplier = OutlineBase * z * (selected ? SelectedOutline : 1f);
            v.fill.pixelsPerUnitMultiplier = v.box.pixelsPerUnitMultiplier * 4f / 3f; // 테두리와 같은 둥글기
            v.fill.gameObject.SetActive(selected);
            v.del.localScale = Vector3.one / z;

            // 이름표 크기: 화면에 보이는 얼굴 폭의 1.5배를 넘지 않게 (최소 60%)
            float faceW = v.box.rectTransform.rect.width * z;
            float tagW = v.label.preferredWidth + 44f, tagH = v.label.preferredHeight + 10f;
            float s = tagW > 0 ? Mathf.Clamp(faceW * 1.5f / tagW, TagMinScale, 1f) : 1f;
            v.tag.localScale = Vector3.one * (s / z);

            // 얼굴 아래에 이름표 들어갈 자리가 없으면 위에 단다
            float spaceBelow = (1f - v.face.y - v.face.h) * contentH * z;
            bool above = spaceBelow < tagH * s + 12f;
            v.tag.anchorMin = v.tag.anchorMax = new Vector2(0.5f, above ? 1 : 0);
            v.tag.pivot = new Vector2(0.5f, above ? 0 : 1);
            v.tag.anchoredPosition = new Vector2(0, (above ? 8f : -8f) / z);

            var size = v.box.rectTransform.rect.size;
            float target = MinTapSize / z;
            float px = Mathf.Max(0, (target - size.x) / 2f), py = Mathf.Max(0, (target - size.y) / 2f);
            v.hit.offsetMin = new Vector2(-px, -py);
            v.hit.offsetMax = new Vector2(px, py);
        }

        void UpdateHint()
        {
            if (m_Edit)
                m_Hint.text = Selected != null
                    ? "고른 네모는 끌어서 옮기고, × 로 지워요.\n겹친 곳을 또 누르면 뒤의 네모가 나와요."
                    : "빈 곳을 누르면 네모가 생겨요.\n네모는 끌어서 옮기고, × 로 지워요.";
            else if (m_Photo.faces.Count == 0)
                m_Hint.text = "얼굴을 찾지 못했어요.\n'얼굴 편집'을 눌러 직접 추가해 보세요.";
            else if (m_Photo.faces.Any(f => DataStore.GetPerson(f.personId) == null))
                m_Hint.text = "주황색 네모를 눌러\n누구인지 이름을 넣어 주세요.";
            else
                m_Hint.text = "얼굴을 누르면\n그 사람의 정보가 나와요.";
        }

        void ToggleEdit()
        {
            m_Edit = !m_Edit;
            if (!m_Edit) m_SelectedId = null;
            m_EditButton.GetComponentInChildren<TextMeshProUGUI>().text = m_Edit ? "완료" : "얼굴 편집";
            ((Image)m_EditButton.targetGraphic).color = m_Edit ? Theme.Accent : Theme.BarButton;
            m_EditButton.GetComponentInChildren<TextMeshProUGUI>().color = m_Edit ? Theme.BrandNavy : Color.white;
            m_ViewButtons.gameObject.SetActive(!m_Edit);
            m_EditButtons.gameObject.SetActive(m_Edit);
            m_Zoom.DoubleTapZoom = !m_Edit;
            m_Deletes.gameObject.SetActive(m_Edit);
            ApplyZoomToViews();
            UpdateHint();
        }

        void OnTapPhoto(Vector2 n)
        {
            if (!m_Edit) return;
            float W = m_Photo.width, H = m_Photo.height;
            // 새 네모 크기: 이 사진의 다른 얼굴 크기(중간값), 없으면 사진 짧은 변의 15%
            var sizes = m_Photo.faces.Select(f => Mathf.Max(f.w * W, f.h * H)).OrderBy(s => s).ToList();
            float side = sizes.Count > 0 ? sizes[sizes.Count / 2] : 0.15f * Mathf.Min(W, H);
            float w = side / W, h = side / H;
            float x = Mathf.Clamp(n.x - w / 2f, 0, 1 - w), y = Mathf.Clamp(n.y - h / 2f, 0, 1 - h);
            var face = DataStore.AddManualFace(m_Photo, new Rect(x, y, w, h));
            m_SelectedId = face.id;
            RefreshFaces();
            App.Toast("네모를 추가했어요.\n손가락으로 끌어서 얼굴에 맞춰 주세요.");
        }

        // ---------------- 편집 중 네모 고르기 / 옮기기 ----------------

        void OnFaceClicked(FaceView v, PointerEventData e)
        {
            if (!m_Edit)
            {
                OnFaceTap(v.face);
                return;
            }
            // 누른 자리에 겹쳐 있는 네모들(앞의 것부터). 고른 네모가 그 안에 있으면 바로 뒤의 네모를 고른다:
            // 겹친 곳을 누를 때마다 앞 → 뒤 → 다시 앞 순서로 돌아가며 맨 앞으로 나온다.
            var cam = e.pressEventCamera;
            var stack = m_Views
                .Where(o => o == v || RectTransformUtility.RectangleContainsScreenPoint(o.hit, e.position, cam))
                .OrderByDescending(o => o.box.transform.GetSiblingIndex())
                .ToList();
            int i = stack.FindIndex(o => o.face.id == m_SelectedId);
            Select(i >= 0 ? stack[(i + 1) % stack.Count] : v);
        }

        void Select(FaceView v)
        {
            m_SelectedId = v?.face.id;
            if (v != null) BringToFront(v);
            ApplyZoomToViews();
            UpdateHint();
        }

        static void BringToFront(FaceView v)
        {
            v.box.transform.SetAsLastSibling();
            v.del.SetAsLastSibling();
        }

        void BeginMoveFace(FaceView v, PointerEventData e)
        {
            if (m_SelectedId != v.face.id) Select(v);
            StartDragAt(v, e);
        }

        void StartDragAt(FaceView v, PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Faces, e.position, e.pressEventCamera, out m_DragStartLocal);
            m_DragStartRect = new Rect(v.face.x, v.face.y, v.face.w, v.face.h);
        }

        void MoveFace(FaceView v, PointerEventData e)
        {
            if (m_Zoom.IsPinching) { StartDragAt(v, e); return; } // 두 손가락으로 확대하는 동안은 옮기지 않는다
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Faces, e.position, e.pressEventCamera, out var local)) return;
            var size = m_Faces.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            var d = local - m_DragStartLocal;
            var f = v.face;
            f.x = Mathf.Clamp(m_DragStartRect.x + d.x / size.x, 0, 1 - f.w);
            f.y = Mathf.Clamp(m_DragStartRect.y - d.y / size.y, 0, 1 - f.h);
            PlaceBox(v);
            ApplyZoom(v);
        }

        void ConfirmDeleteFace(FaceView v)
        {
            Select(v); // 어느 네모를 지우는지 보이도록 앞으로
            var f = v.face;
            var p = DataStore.GetPerson(f.personId);
            App.Confirm("이 네모를 지울까요?",
                p != null ? $"{p.name}님 이름표도 이 사진에서 빠져요.\n(사람 정보는 그대로 남아요)" : "얼굴이 아닌 곳에 생긴 네모라면\n지워 주세요.",
                "지우기", Theme.Danger, () =>
                {
                    DataStore.RemoveFace(m_Photo, f);
                    if (m_SelectedId == f.id) m_SelectedId = null;
                    RefreshFaces();
                });
        }

        void ConfirmDeletePhoto()
        {
            App.Confirm("이 사진을 지울까요?",
                "이 앱에 넣은 사진만 지워져요.\n휴대폰 갤러리의 원래 사진과\n사람 정보는 그대로 남아요.",
                "지우기", Theme.Danger, () =>
                {
                    DataStore.DeletePhoto(m_Photo);
                    App.Pop();
                    App.Toast("사진을 지웠어요.");
                });
        }

        // ---------------- 얼굴을 눌렀을 때 ----------------

        void OnFaceTap(FaceTag face)
        {
            var person = DataStore.GetPerson(face.personId);
            if (person != null) ShowPersonCard(face, person);
            else ShowWhoIsThis(face);
        }

        void ShowPersonCard(FaceTag face, Person person)
        {
            var panel = App.OpenSheet(out var ov);
            var crop = m_Tex ? ImageUtil.CropFace(m_Tex, face, 360) : null;
            ov.Closed += () => { if (crop) Object.Destroy(crop); };

            var head = UIKit.Row(panel, 36, "Head");
            UIKit.Avatar(head, crop, person.name, 240);
            var col = UIKit.Column(head, 6);
            UIKit.Size(col, flexW: 1);
            UIKit.Label(col, person.name, 80, Theme.Text, true);
            if (!string.IsNullOrEmpty(person.relation))
                UIKit.Label(col, person.relation, Theme.LargeSize, Theme.SubText);

            if (!string.IsNullOrEmpty(person.phone))
            {
                UIKit.Label(panel, person.phone, Theme.TitleSize, Theme.Text, true, TextAlignmentOptions.Center);
                UIKit.Button(panel, "전화 걸기", Theme.Call, Color.white, () => App.CallPhone(person.phone),
                    Theme.BigButtonHeight, Theme.LargeSize);
            }
            else
            {
                UIKit.Label(panel, "저장된 전화번호가 없어요.", Theme.BodySize, Theme.SubText, false, TextAlignmentOptions.Center);
            }
            if (!string.IsNullOrEmpty(person.memo))
            {
                var memo = UIKit.Card(panel, Color.white, 1.6f, "Memo");
                UIKit.VStack(memo, 8, 36, 36, 28, 28);
                UIKit.Label(memo.transform, person.memo, Theme.BodySize, Theme.Text, false, TextAlignmentOptions.TopLeft);
            }

            PersonPhotosScreen.OpenButton(panel, person, ov.Close);

            var row = UIKit.Row(panel, 24);
            UIKit.Size(UIKit.Button(row, "정보 편집", Theme.PrimarySoft, Theme.Primary, () =>
            {
                ov.Close();
                App.Push(new PersonEditScreen(person));
            }), flexW: 1);
            UIKit.Size(UIKit.Button(row, "다른 사람이에요", Theme.Neutral, Theme.Text, () =>
            {
                ov.Close();
                ShowWhoIsThis(face);
            }), flexW: 1);
            UIKit.Button(panel, "닫기", Theme.Neutral, Theme.Text, ov.Close);
        }

        void ShowWhoIsThis(FaceTag face)
        {
            const float HeadH = 290, NewH = 210, SearchH = 170;
            var panel = App.OpenTallSheet(out var ov, 0.88f);
            var crop = m_Tex ? ImageUtil.CropFace(m_Tex, face, 300) : null;
            ov.Closed += () => { if (crop) Object.Destroy(crop); };

            var head = UIKit.DockTop(UIKit.Node("Head", panel), HeadH);
            UIKit.HStack(head, 36, 48, 48, 56, 20);
            UIKit.Avatar(head, crop, "?", 200);
            var title = UIKit.Label(head, "이 분은\n누구인가요?", 64, Theme.Text, true);
            UIKit.Size(title, flexW: 1);

            var newArea = UIKit.DockTop(UIKit.Node("New", panel), NewH, HeadH);
            var newBtn = UIKit.Button(newArea, "+  새로운 사람으로 등록", Theme.Primary, Color.white, () =>
            {
                ov.Close();
                var faceTex = m_Tex ? ImageUtil.CropFace(m_Tex, face, 320) : null;
                App.Push(new PersonEditScreen(null, faceTex, p =>
                {
                    DataStore.LinkFace(m_Photo, face, p, m_Tex);
                    App.Toast($"{p.name}님을 등록했어요.");
                }));
            }, -1, Theme.LargeSize);
            UIKit.Stretch((RectTransform)newBtn.transform, 48, 10, 48, 24);

            float listTop = HeadH + NewH;
            var people = DataStore.PeopleSorted();
            if (people.Count > 0)
            {
                var hint = UIKit.Label(panel, "이미 등록한 사람이면 아래에서 골라 주세요", Theme.SmallSize, Theme.SubText, false, TextAlignmentOptions.Center);
                UIKit.DockTop(hint.rectTransform, 60, listTop);
                listTop += 60;

                var searchArea = UIKit.DockTop(UIKit.Node("Search", panel), SearchH, listTop);
                var search = UIKit.Input(searchArea, "이름으로 찾기");
                UIKit.Stretch((RectTransform)search.transform, 48, 10, 48, 20);
                listTop += SearchH;

                var scroll = UIKit.Scroll(panel, out var list, 18, 48);
                float bottomInset = face.HasPerson ? 80 + Theme.ButtonHeight + 20 : 40;
                UIKit.Stretch((RectTransform)scroll.transform, 0, listTop, 0, bottomInset);
                list.GetComponent<VerticalLayoutGroup>().padding.top = 4;

                void Fill(string q)
                {
                    UIKit.DestroyChildren(list);
                    foreach (var p in people)
                    {
                        if (!string.IsNullOrEmpty(q) && !(p.name ?? "").Contains(q) && !(p.relation ?? "").Contains(q)) continue;
                        var row = UIKit.Card(list, Color.white, 1.6f, "Pick");
                        row.raycastTarget = true;
                        UIKit.Size(row, 190);
                        UIKit.HStack(row, 28, 24, 32, 16, 16);
                        var b = row.gameObject.AddComponent<Button>();
                        var chosen = p;
                        b.onClick.AddListener(() =>
                        {
                            DataStore.LinkFace(m_Photo, face, chosen, m_Tex);
                            ov.Close();
                            RefreshFaces();
                            App.Toast($"{chosen.name}님으로 저장했어요.");
                        });
                        UIKit.Avatar(row.transform, TextureCache.Get(p.thumbFile), p.name, 150);
                        var col = UIKit.Column(row.transform, 2);
                        UIKit.Size(col, flexW: 1);
                        var n = UIKit.Label(col, p.name, Theme.LargeSize, Theme.Text, true);
                        n.textWrappingMode = TextWrappingModes.NoWrap;
                        n.overflowMode = TextOverflowModes.Ellipsis;
                        if (!string.IsNullOrEmpty(p.relation)) UIKit.Label(col, p.relation, Theme.SmallSize, Theme.SubText);
                    }
                }
                search.onValueChanged.AddListener(s => Fill(s.Trim()));
                Fill("");
            }

            if (face.HasPerson)
            {
                // '다른 사람이에요'로 들어온 경우: 이름표만 떼기
                var unlink = UIKit.Button(panel, "이 얼굴의 이름표 떼기", Theme.Neutral, Theme.Danger, () =>
                {
                    DataStore.UnlinkFace(face);
                    ov.Close();
                    RefreshFaces();
                }, -1, Theme.BodySize);
                var urt = (RectTransform)unlink.transform;
                urt.anchorMin = new Vector2(0, 0);
                urt.anchorMax = new Vector2(1, 0);
                urt.pivot = new Vector2(0.5f, 0);
                urt.offsetMin = new Vector2(48, 80);
                urt.offsetMax = new Vector2(-48, 80 + Theme.ButtonHeight);
            }
        }
    }
}
