using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>
    /// 사진 한 장을 크게 보고, 얼굴 네모를 눌러 누구인지 보거나 이름을 넣는 화면.
    /// '얼굴 편집'에서는 빠진 얼굴 추가, 잘못된 네모 지우기, 사진 지우기를 한다.
    /// </summary>
    public class PhotoScreen : UIScreen
    {
        const float BottomBarHeight = 330;
        const float MinTapSize = 130;
        const float TagMinScale = 0.6f; // 단체 사진에서 이름표가 얼굴을 가리지 않도록 줄이는 한계   // 작은 얼굴도 누르기 쉽게 터치 영역을 최소 이만큼
        const float OutlineBase = 1.6f;

        readonly PhotoEntry m_Photo;
        readonly string m_HighlightPersonId;
        bool m_JustAdded;

        Texture2D m_Tex;
        ZoomPanArea m_Zoom;
        RectTransform m_Faces;
        bool m_Edit;
        TextMeshProUGUI m_Hint;
        Button m_EditButton;
        RectTransform m_ViewButtons, m_EditButtons;

        class FaceView
        {
            public FaceTag face;
            public Image box;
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
            m_EditButton = UIKit.Button(top.transform, "얼굴 편집", Theme.Hex(0x3C3C3C), Color.white, ToggleEdit, -1, Theme.BodySize);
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
            UIKit.Size(m_Hint, 120);

            m_ViewButtons = UIKit.Row(bottom.transform, 28, "ViewButtons");
            UIKit.Size(UIKit.Button(m_ViewButtons, "+  크게", Theme.Hex(0x3C3C3C), Color.white, () => m_Zoom.ZoomBy(1.6f)), flexW: 1);
            UIKit.Size(UIKit.Button(m_ViewButtons, "-  작게", Theme.Hex(0x3C3C3C), Color.white, () => m_Zoom.ZoomBy(1f / 1.6f)), flexW: 1);

            m_EditButtons = UIKit.Row(bottom.transform, 28, "EditButtons");
            UIKit.Size(UIKit.Button(m_EditButtons, "사진 지우기", Theme.Danger, Color.white, ConfirmDeletePhoto), flexW: 1);
            UIKit.Size(UIKit.Button(m_EditButtons, "편집 끝내기", Theme.Primary, Color.white, ToggleEdit), flexW: 1);
            m_EditButtons.gameObject.SetActive(false);
        }

        public override void OnShow()
        {
            App.SetBackground(Theme.PhotoBg);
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

        void RefreshFaces()
        {
            UIKit.DestroyChildren(m_Faces);
            m_Views.Clear();
            foreach (var f in m_Photo.faces) m_Views.Add(CreateFaceView(f));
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
            var rt = box.rectTransform;
            rt.anchorMin = new Vector2(f.x, 1 - f.y - f.h);
            rt.anchorMax = new Vector2(f.x + f.w, 1 - f.y);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var btn = box.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OnFaceTap(f));

            // 작은 얼굴용 넓은 터치 영역 (보이지 않음)
            var hit = UIKit.Box(box.transform, new Color(0, 0, 0, 0), null, "Hit");
            hit.raycastTarget = true;
            UIKit.Stretch(hit.rectTransform);

            // 이름표 (네모 아래, 공간이 없으면 위 — ApplyZoomToViews에서 정함)
            var tag = UIKit.Card(box.transform, person != null
                ? (highlight ? new Color(0.05f, 0.35f, 0.55f, 0.95f) : new Color(0.06f, 0.36f, 0.18f, 0.95f))
                : new Color(1f, 0.70f, 0f, 0.97f), 2.2f, "Tag");
            tag.raycastTarget = true;
            var trt = tag.rectTransform;
            UIKit.HStack(tag, 0, 22, 22, 4, 6, TextAnchor.MiddleCenter);
            var fit = tag.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var label = UIKit.Label(tag.transform, person != null ? person.name : "누구?", 42,
                person != null ? Color.white : Theme.Text, true, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;

            // 편집 모드의 지우기(×) 버튼
            var del = UIKit.Box(box.transform, Theme.Danger, SpriteFactory.Circle, "Delete");
            del.raycastTarget = true;
            var drt = del.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(1, 1);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(100, 100);
            var x = UIKit.Label(del.transform, "×", 76, Color.white, true, TextAlignmentOptions.Center);
            UIKit.Stretch(x.rectTransform, 0, 0, 0, 6);
            var delBtn = del.gameObject.AddComponent<Button>();
            delBtn.onClick.AddListener(() => ConfirmDeleteFace(f));
            del.gameObject.SetActive(m_Edit);

            return new FaceView { face = f, box = box, hit = hit.rectTransform, tag = trt, del = drt, label = label };
        }

        /// <summary>
        /// 확대해도 × 버튼·테두리 두께는 화면에서 같은 크기로 보이게 한다.
        /// 이름표는 얼굴이 작게 보일 때(단체 사진) 함께 작아지고, 크게 보기를 누르면 원래 크기로 돌아온다.
        /// </summary>
        void ApplyZoomToViews()
        {
            float z = m_Zoom ? m_Zoom.Zoom : 1f;
            float contentH = m_Zoom ? m_Zoom.Content.rect.height : 0f;
            foreach (var v in m_Views)
            {
                if (!v.box) continue;
                v.box.pixelsPerUnitMultiplier = OutlineBase * z;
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
        }

        void UpdateHint()
        {
            if (m_Edit)
                m_Hint.text = "빠진 얼굴은 그 자리를 누르면 네모가 생겨요.\n잘못된 네모는 빨간 × 를 눌러 지워요.";
            else if (m_Photo.faces.Count == 0)
                m_Hint.text = "얼굴을 찾지 못했어요.\n'얼굴 편집'을 눌러 직접 추가해 보세요.";
            else if (m_Photo.faces.Any(f => DataStore.GetPerson(f.personId) == null))
                m_Hint.text = "노란 네모를 눌러\n누구인지 이름을 넣어 주세요.";
            else
                m_Hint.text = "얼굴을 누르면\n그 사람의 정보가 나와요.";
        }

        void ToggleEdit()
        {
            m_Edit = !m_Edit;
            m_EditButton.GetComponentInChildren<TextMeshProUGUI>().text = m_Edit ? "완료" : "얼굴 편집";
            ((Image)m_EditButton.targetGraphic).color = m_Edit ? Theme.Primary : Theme.Hex(0x3C3C3C);
            m_ViewButtons.gameObject.SetActive(!m_Edit);
            m_EditButtons.gameObject.SetActive(m_Edit);
            m_Zoom.DoubleTapZoom = !m_Edit;
            foreach (var v in m_Views) if (v.del) v.del.gameObject.SetActive(m_Edit);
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
            DataStore.AddManualFace(m_Photo, new Rect(x, y, w, h));
            RefreshFaces();
            App.Toast("네모를 추가했어요.\n'완료'를 누른 뒤 네모를 눌러 이름을 넣어요.");
        }

        void ConfirmDeleteFace(FaceTag f)
        {
            var p = DataStore.GetPerson(f.personId);
            App.Confirm("이 네모를 지울까요?",
                p != null ? $"{p.name}님 이름표도 이 사진에서 빠져요.\n(사람 정보는 그대로 남아요)" : "얼굴이 아닌 곳에 생긴 네모라면\n지워 주세요.",
                "지우기", Theme.Danger, () => { DataStore.RemoveFace(m_Photo, f); RefreshFaces(); });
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
            if (!string.IsNullOrEmpty(person.memo))
            {
                var memo = UIKit.Card(panel, Color.white, 1.6f, "Memo");
                UIKit.VStack(memo, 8, 36, 36, 28, 28);
                UIKit.Label(memo.transform, person.memo, Theme.BodySize, Theme.Text, false, TextAlignmentOptions.TopLeft);
            }

            var row = UIKit.Row(panel, 24);
            UIKit.Size(UIKit.Button(row, "자세히 보기", Theme.PrimarySoft, Theme.Primary, () =>
            {
                ov.Close();
                App.Push(new PersonDetailScreen(person));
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
