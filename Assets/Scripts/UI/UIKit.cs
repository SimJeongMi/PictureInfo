using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>uGUI 요소를 코드로 만드는 도우미. 모든 화면이 같은 글꼴/크기/색을 쓰도록 여기서만 만든다.</summary>
    public static class UIKit
    {
        public static TMP_FontAsset Regular { get; private set; }
        public static TMP_FontAsset Bold { get; private set; }

        public static void Init()
        {
            Regular = Resources.Load<TMP_FontAsset>($"Fonts/{Theme.FontFamily}-Regular SDF");
            Bold = Resources.Load<TMP_FontAsset>($"Fonts/{Theme.FontFamily}-Bold SDF");
            if (Regular == null)
            {
                Debug.LogError($"한글 글꼴(Resources/Fonts/{Theme.FontFamily}-Regular SDF)이 없습니다. 메뉴 PictureInfo > Setup Project 를 실행하세요.");
                Regular = TMP_Settings.defaultFontAsset;
            }
            if (Bold == null) Bold = Regular;
        }

        // ---------- 기본 노드/배치 ----------

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform DockTop(RectTransform rt, float height, float top = 0)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(0, -top - height);
            rt.offsetMax = new Vector2(0, -top);
            return rt;
        }

        public static RectTransform DockBottom(RectTransform rt, float height, float bottom = 0)
        {
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = new Vector2(0, bottom);
            rt.offsetMax = new Vector2(0, bottom + height);
            return rt;
        }

        public static LayoutElement Size(Component c, float height = -1, float width = -1, float flexW = -1, float flexH = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (!le) le = c.gameObject.AddComponent<LayoutElement>();
            if (height >= 0) { le.minHeight = height; le.preferredHeight = height; }
            if (width >= 0) { le.minWidth = width; le.preferredWidth = width; }
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            return le;
        }

        public static VerticalLayoutGroup VStack(Component c, float spacing = 20, int padL = 0, int padR = 0, int padT = 0, int padB = 0,
            TextAnchor align = TextAnchor.UpperLeft)
        {
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padL, padR, padT, padB);
            v.childAlignment = align;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HStack(Component c, float spacing = 20, int padL = 0, int padR = 0, int padT = 0, int padB = 0,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            var h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padL, padR, padT, padB);
            h.childAlignment = align;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return h;
        }

        public static ContentSizeFitter FitHeight(Component c)
        {
            var f = c.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return f;
        }

        public static RectTransform Row(Transform parent, float spacing = 24, string name = "Row")
        {
            var rt = Node(name, parent);
            HStack(rt, spacing);
            return rt;
        }

        public static RectTransform Column(Transform parent, float spacing = 12, string name = "Column")
        {
            var rt = Node(name, parent);
            VStack(rt, spacing);
            return rt;
        }

        /// <summary>세로 스크롤 목록. content에 자식을 넣으면 위에서부터 쌓이고 높이가 자동으로 늘어난다.</summary>
        public static ScrollRect Scroll(Transform parent, out RectTransform content, float spacing = 24, int pad = 40)
        {
            var root = Node("Scroll", parent);
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0); // 빈 곳을 끌어도 스크롤되도록
            var sr = root.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 40;

            var viewport = Stretch(Node("Viewport", root));
            viewport.gameObject.AddComponent<RectMask2D>();

            content = Node("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            VStack(content, spacing, pad, pad, pad, pad + 60);
            FitHeight(content);

            sr.viewport = viewport;
            sr.content = content;
            return sr;
        }

        public static RectTransform Flex(Transform parent)
        {
            var rt = Node("Flex", parent);
            Size(rt, flexW: 1);
            return rt;
        }

        // ---------- 그림 요소 ----------

        public static Image Box(Transform parent, Color color, Sprite sprite = null, string name = "Box")
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (sprite)
            {
                img.sprite = sprite;
                img.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            }
            img.raycastTarget = false;
            return img;
        }

        /// <summary>둥근 카드. cornerScale이 클수록 모서리가 작아진다.</summary>
        public static Image Card(Transform parent, Color color, float cornerScale = 1.4f, string name = "Card")
        {
            var img = Box(parent, color, SpriteFactory.Rounded, name);
            img.pixelsPerUnitMultiplier = cornerScale;
            return img;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color color, bool bold = false,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, string name = "Label")
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = bold ? Bold : Regular;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = false;
            t.text = text ?? "";
            return t;
        }

        public static RawImage Picture(Transform parent, Texture tex, string name = "Picture")
        {
            var rt = Node(name, parent);
            var ri = rt.gameObject.AddComponent<RawImage>();
            ri.texture = tex;
            ri.raycastTarget = false;
            return ri;
        }

        /// <summary>사진을 칸에 꽉 차게(가운데 잘라서) 보이도록 uvRect를 맞춘다.</summary>
        public static void Cover(RawImage ri, float boxAspect)
        {
            var tex = ri.texture;
            if (tex == null) return;
            float texAspect = (float)tex.width / tex.height;
            if (texAspect > boxAspect)
            {
                float w = boxAspect / texAspect;
                ri.uvRect = new Rect((1 - w) / 2f, 0, w, 1);
            }
            else
            {
                float h = texAspect / boxAspect;
                ri.uvRect = new Rect(0, (1 - h) / 2f, 1, h);
            }
        }

        /// <summary>동그란 얼굴 사진. 사진이 없으면 이름 첫 글자를 보여준다.</summary>
        public static RectTransform Avatar(Transform parent, Texture tex, string name, float size)
        {
            var bg = Box(parent, Theme.Neutral, SpriteFactory.Circle, "Avatar");
            Size(bg, size, size);
            bg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            if (tex != null)
            {
                var ri = Picture(bg.transform, tex, "Face");
                Stretch(ri.rectTransform);
                Cover(ri, 1f);
            }
            else
            {
                var initial = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);
                var t = Label(bg.transform, initial, size * 0.42f, Theme.SubText, true, TextAlignmentOptions.Center);
                Stretch(t.rectTransform);
            }
            return bg.rectTransform;
        }

        // ---------- 버튼/입력 ----------

        public static Button Button(Transform parent, string text, Color bg, Color fg, Action onClick,
            float height = Theme.ButtonHeight, float fontSize = Theme.BodySize, bool bold = true, string name = "Button")
        {
            var img = Card(parent, bg, 1.4f, name);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f);
            colors.fadeDuration = 0.05f;
            btn.colors = colors;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            if (!string.IsNullOrEmpty(text))
            {
                var label = Label(img.transform, text, fontSize, fg, bold, TextAlignmentOptions.Center, "Text");
                Stretch(label.rectTransform, 16, 0, 16, 0);
            }
            if (height > 0) Size(img, height);
            return btn;
        }

        /// <summary>글자만 있는 버튼 (상단 바의 '뒤로' 등).</summary>
        public static Button TextButton(Transform parent, string text, Color fg, Action onClick, float width, float fontSize = Theme.BodySize)
        {
            var btn = Button(parent, text, new Color(1, 1, 1, 0), fg, onClick, 0, fontSize, true, "TextButton");
            Size(btn, width: width, flexH: 1);
            return btn;
        }

        public static TMP_InputField Input(Transform parent, string placeholder, bool multiline = false, float height = 140, float fontSize = Theme.BodySize)
        {
            var bg = Card(parent, Color.white, 1.6f, "Input");
            bg.raycastTarget = true;
            Size(bg, height);
            var border = Box(bg.transform, Theme.Line, SpriteFactory.Outline, "Border");
            border.pixelsPerUnitMultiplier = 2.2f;
            Stretch(border.rectTransform);

            bg.gameObject.SetActive(false); // 구성이 끝난 뒤 켜서 OnEnable에서 빈 참조가 없도록

            var area = Node("TextArea", bg.transform);
            Stretch(area, 32, multiline ? 26 : 8, 32, multiline ? 26 : 8);
            area.gameObject.AddComponent<RectMask2D>();
            var align = multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
            var ph = Label(area, placeholder, fontSize, new Color(0.6f, 0.58f, 0.55f), false, align, "Placeholder");
            Stretch(ph.rectTransform);
            var txt = Label(area, "", fontSize, Theme.Text, false, align, "Text");
            Stretch(txt.rectTransform);
            if (!multiline)
            {
                ph.textWrappingMode = TextWrappingModes.NoWrap;
                txt.textWrappingMode = TextWrappingModes.NoWrap;
            }

            var input = bg.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = txt;
            input.placeholder = ph;
            input.targetGraphic = bg;
            input.fontAsset = Regular;
            input.pointSize = fontSize;
            input.richText = false;
            input.lineType = multiline ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            input.caretWidth = 4;
            input.customCaretColor = true;
            input.caretColor = Theme.Primary;
            input.selectionColor = new Color(0.91f, 0.64f, 0.23f, 0.35f); // 주황
            input.navigation = new Navigation { mode = Navigation.Mode.None };

            bg.gameObject.SetActive(true);
            return input;
        }

        public static void DestroyChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        public static string FormatDate(long unixSeconds)
        {
            var d = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToLocalTime();
            return $"{d.Year}년 {d.Month}월 {d.Day}일";
        }
    }
}
