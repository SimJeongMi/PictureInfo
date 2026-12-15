using UnityEngine;

namespace PictureInfo
{
    /// <summary>
    /// 어르신용 화면 기준값. 기준 해상도 1080x1920(세로)에서 글자는 크게, 버튼은 손가락보다 넉넉하게,
    /// 색은 대비가 강하게 잡는다.
    /// </summary>
    public static class Theme
    {
        public const string AppName = "기억앨범";

        public static readonly Vector2 ReferenceResolution = new Vector2(1080, 1920);

        // 글자 크기 (기준 해상도 픽셀)
        public const float TitleSize = 68;
        public const float LargeSize = 58;
        public const float BodySize = 48;
        public const float SmallSize = 40;

        // 크기
        public const float ButtonHeight = 150;
        public const float BigButtonHeight = 176;
        public const float TopBarHeight = 170;
        public const float Pad = 40;

        // 색
        public static readonly Color Bg = Hex(0xF7F4EE);
        public static readonly Color Card = Color.white;
        public static readonly Color Text = Hex(0x1B1B1B);
        public static readonly Color SubText = Hex(0x55524C);
        public static readonly Color Line = Hex(0xDDD6CA);
        public static readonly Color Primary = Hex(0x2457A6);
        public static readonly Color PrimarySoft = Hex(0xE3ECF8);
        public static readonly Color Call = Hex(0x1E8E4E);
        public static readonly Color Danger = Hex(0xC62828);
        public static readonly Color Neutral = Hex(0xE9E4DA);
        public static readonly Color PhotoBg = Hex(0x111111);
        public static readonly Color BarDark = Hex(0x1E1E1E);
        public static readonly Color FaceUnknown = Hex(0xFFB300);
        public static readonly Color FaceKnown = Hex(0x2ECC71);
        public static readonly Color FaceHighlight = Hex(0x4FC3F7);
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);

        public static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
    }
}
