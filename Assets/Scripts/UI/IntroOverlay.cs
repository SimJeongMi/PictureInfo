using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PictureInfo
{
    /// <summary>
    /// 앱을 켤 때 잠깐 보이는 시작 화면. 크림 바탕에 앨범 로고가 떠오르고, 앱 이름과 한 줄 소개가 이어서 나온 뒤
    /// 홈 화면으로 부드럽게 넘어간다. 화면을 누르면 바로 넘어간다.
    /// 로고가 나오기 전, 바탕만 보이는 순간에 얼굴 찾기 모델을 미리 불러 둔다 (잠깐 멈춰도 티가 안 나게).
    /// </summary>
    public class IntroOverlay
    {
        const float MinShowTime = 2.3f;  // 로고가 나오기 시작한 뒤 최소한 이만큼은 보여 준다
        const float FadeOutTime = 0.45f;

        readonly CanvasGroup m_Group;
        readonly RectTransform m_Logo;
        readonly CanvasGroup m_LogoGroup, m_TitleGroup, m_TagGroup, m_DotsGroup;
        readonly RectTransform m_Title;
        readonly Image[] m_Dots = new Image[3];
        bool m_Skip, m_Playing;

        /// <summary>재생 중인지. 화면이 어떤 이유로든 사라졌으면 false (그래야 '뒤로' 버튼이 막힌 채로 남지 않는다).</summary>
        public bool IsPlaying => m_Playing && m_Group != null;

        public IntroOverlay(Transform canvas)
        {
            var root = UIKit.Stretch(UIKit.Node("Intro", canvas));
            root.SetAsLastSibling(); // 홈 화면, 창, 알림보다 위
            m_Group = root.gameObject.AddComponent<CanvasGroup>();

            // 바탕 (뒤쪽 홈 화면을 누르지 못하게 막고, 누르면 건너뛰기)
            var bg = UIKit.Box(root, Theme.BrandCream, null, "Background");
            UIKit.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            var skip = bg.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(() => m_Skip = true);

            // 로고: 화면 가운데보다 조금 위
            var tex = Resources.Load<Texture2D>("Splash/AppLogo");
            var logo = UIKit.Picture(root, tex, "Logo");
            logo.raycastTarget = false;
            m_Logo = logo.rectTransform;
            m_Logo.anchorMin = m_Logo.anchorMax = new Vector2(0.5f, 0.56f);
            m_Logo.sizeDelta = new Vector2(440, 440);
            m_LogoGroup = logo.gameObject.AddComponent<CanvasGroup>();

            // 앱 이름
            var title = UIKit.Label(root, Theme.AppName, 104, Theme.BrandNavy, true, TextAlignmentOptions.Center);
            title.raycastTarget = false;
            m_Title = title.rectTransform;
            m_Title.anchorMin = m_Title.anchorMax = new Vector2(0.5f, 0.56f);
            m_Title.sizeDelta = new Vector2(1000, 150);
            m_Title.anchoredPosition = new Vector2(0, -330);
            m_TitleGroup = title.gameObject.AddComponent<CanvasGroup>();

            // 한 줄 소개
            var tag = UIKit.Label(root, "사진 속 얼굴로\n소중한 사람을 기억해요", Theme.BodySize, Theme.SubText, false, TextAlignmentOptions.Center);
            tag.raycastTarget = false;
            tag.lineSpacing = 8;
            var trt = tag.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.56f);
            trt.sizeDelta = new Vector2(1000, 160);
            trt.anchoredPosition = new Vector2(0, -500);
            m_TagGroup = tag.gameObject.AddComponent<CanvasGroup>();

            // 아래쪽 점 세 개 (준비 중 표시)
            var dots = UIKit.Node("Dots", root);
            dots.anchorMin = dots.anchorMax = new Vector2(0.5f, 0.12f);
            dots.sizeDelta = new Vector2(200, 40);
            m_DotsGroup = dots.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < 3; i++)
            {
                var d = UIKit.Box(dots, i == 1 ? Theme.BrandOrange : Theme.BrandNavy, SpriteFactory.Circle, "Dot");
                d.raycastTarget = false;
                var r = d.rectTransform;
                r.sizeDelta = new Vector2(26, 26);
                r.anchoredPosition = new Vector2((i - 1) * 56, 0);
                m_Dots[i] = d;
            }

            m_LogoGroup.alpha = m_TitleGroup.alpha = m_TagGroup.alpha = m_DotsGroup.alpha = 0f;
        }

        /// <summary>시작 화면을 보여 주고, 끝나면 스스로 사라진다. warmUp은 로고가 나오기 전에 한 번 부른다.</summary>
        public IEnumerator Play(Action warmUp, Action onDone)
        {
            m_Playing = true;

            // 첫 화면(바탕만 있는 상태)이 그려질 때까지 기다린 뒤, 무거운 준비를 이때 해 둔다.
            yield return null;
            yield return null;
            try { warmUp?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); } // 준비가 실패해도 앱은 연다 (사진을 넣을 때 다시 시도)

            float t = 0f;
            while (!(m_Skip && t > 0.2f) && t < MinShowTime)
            {
                if (m_Group == null) { Finish(onDone); yield break; }
                Animate(t);
                yield return null;
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f); // 한 프레임이 길어도 애니메이션이 건너뛰지 않게
            }
            Animate(Mathf.Max(t, 1.4f)); // 건너뛰었으면 다 나타난 모습에서 사라진다

            for (float f = 0f; f < FadeOutTime; f += Time.unscaledDeltaTime)
            {
                if (m_Group == null) break;
                m_Group.alpha = 1f - EaseInOut(f / FadeOutTime);
                yield return null;
            }

            Finish(onDone);
        }

        void Finish(Action onDone)
        {
            m_Playing = false;
            if (m_Group != null) UnityEngine.Object.Destroy(m_Group.gameObject);
            onDone?.Invoke();
        }

        void Animate(float t)
        {
            // 로고: 0.0~0.8초 동안 살짝 커지며 떠오른다
            float a = EaseOut(Mathf.InverseLerp(0.0f, 0.8f, t));
            m_LogoGroup.alpha = a;
            m_Logo.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, a);
            m_Logo.anchoredPosition = new Vector2(0, Mathf.Lerp(-30f, 0f, a));

            // 앱 이름: 0.45~1.05초
            float b = EaseOut(Mathf.InverseLerp(0.45f, 1.05f, t));
            m_TitleGroup.alpha = b;
            m_Title.anchoredPosition = new Vector2(0, -330 - 24f * (1f - b));

            // 소개 문구: 0.75~1.35초
            m_TagGroup.alpha = EaseOut(Mathf.InverseLerp(0.75f, 1.35f, t));

            // 점 세 개: 1.0초부터 차례로 깜빡인다
            m_DotsGroup.alpha = EaseOut(Mathf.InverseLerp(1.0f, 1.4f, t));
            for (int i = 0; i < 3; i++)
            {
                float phase = Mathf.Repeat(t * 1.6f - i * 0.22f, 1f);
                float pulse = Mathf.Sin(Mathf.Clamp01(phase / 0.5f) * Mathf.PI); // 0→1→0 후 쉼
                m_Dots[i].rectTransform.localScale = Vector3.one * (0.8f + 0.4f * pulse);
                var c = m_Dots[i].color;
                c.a = 0.35f + 0.65f * pulse;
                m_Dots[i].color = c;
            }
        }

        static float EaseOut(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), 3f);
        static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
