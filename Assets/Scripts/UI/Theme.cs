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

        // 글꼴: 프리텐다드 (OFL). Assets/Fonts/{FontFamily}-Regular/Bold.otf 로
        // 메뉴 PictureInfo > Setup Project 가 Resources/Fonts 에 TMP 글꼴 에셋을 만든다.
        public const string FontFamily = "Pretendard";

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

        // 앱 아이콘 색: 크림 바탕 · 남색 · 주황. 화면 색은 모두 이 세 가지에서 나온다.
        public static readonly Color BrandCream = Hex(0xF4ECDD);
        public static readonly Color BrandNavy = Hex(0x1B2A4A);
        public static readonly Color BrandOrange = Hex(0xE8A23A);

        // 색
        public static readonly Color Bg = Hex(0xF6F0E5);           // 아이콘 크림을 조금 밝게
        public static readonly Color Card = Color.white;
        public static readonly Color Text = Hex(0x1A2233);         // 남색 기운이 도는 검정
        public static readonly Color SubText = Hex(0x5B5650);
        public static readonly Color Line = Hex(0xE2D8C6);
        public static readonly Color Primary = BrandNavy;          // 주요 버튼 · 선택된 탭 · 강조 글자
        public static readonly Color PrimarySoft = Hex(0xF9E7C8);  // 연한 주황 바탕 + 남색 글자 버튼
        public static readonly Color Accent = BrandOrange;         // 남색 바탕 위에서 눈에 띄어야 하는 버튼 (글자는 남색)
        public static readonly Color Call = Hex(0x1E8E4E);         // 전화는 누구나 아는 초록 그대로
        public static readonly Color Danger = Hex(0xC62828);
        public static readonly Color Neutral = Hex(0xECE4D6);
        public static readonly Color PhotoBg = Hex(0x0F1626);       // 사진 화면: 아주 짙은 남색
        public static readonly Color BarDark = BrandNavy;
        public static readonly Color BarButton = Hex(0x2E4068);     // 남색 막대 위의 보통 버튼
        public static readonly Color Toast = new Color(0.106f, 0.165f, 0.29f, 0.95f);

        // 사진 속 얼굴 네모와 이름표
        public static readonly Color FaceUnknown = Hex(0xF5AA3C);   // 이름 없는 얼굴: 주황 (사진 위에서 잘 보이게 조금 밝게)
        public static readonly Color FaceKnown = Hex(0xFFF6E6);     // 이름 붙은 얼굴: 크림
        public static readonly Color FaceHighlight = BrandOrange;   // 사람 화면에서 넘어왔을 때 그 사람
        public static readonly Color TagUnknown = Hex(0xF5AA3C, 0.97f);
        public static readonly Color TagKnown = Hex(0x1B2A4A, 0.94f);
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);

        public static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
    }
}
