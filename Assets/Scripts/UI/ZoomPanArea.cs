using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PictureInfo
{
    /// <summary>
    /// 사진 확대/이동. 두 손가락 벌리기, 두 번 누르기, 마우스 휠, 확대/축소 버튼(ZoomBy)을 지원한다.
    /// 이 오브젝트(보이는 영역)의 자식 Content를 움직이고 키운다. Content 안의 얼굴 버튼도 함께 따라간다.
    /// </summary>
    public class ZoomPanArea : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IPointerClickHandler
    {
        public RectTransform Content;
        public float Aspect = 1f;   // 사진 가로/세로
        public float MaxZoom = 6f;
        public bool DoubleTapZoom = true;

        public float Zoom { get; private set; } = 1f;

        /// <summary>두 손가락으로 확대/축소하는 중.</summary>
        public bool IsPinching => m_Pinching;

        /// <summary>확대 배율이 바뀔 때.</summary>
        public event Action<float> ZoomChanged;
        /// <summary>얼굴이 아닌 곳을 한 번 눌렀을 때. 사진 기준 0~1 좌표(원점 왼쪽 위).</summary>
        public event Action<Vector2> Tapped;

        RectTransform m_Rect;
        Vector2 m_BaseSize;
        bool m_Pinching;
        float m_PinchStartDist, m_PinchStartZoom;
        Vector2 m_LastPinchMid;

        RectTransform Rect => m_Rect ? m_Rect : (m_Rect = (RectTransform)transform);

        void OnRectTransformDimensionsChange() => Fit();

        /// <summary>사진이 보이는 영역 안에 다 들어오도록 기본 크기를 맞춘다.</summary>
        public void Fit()
        {
            if (Content == null) return;
            var vs = Rect.rect.size;
            if (vs.x <= 1 || vs.y <= 1) return;
            float w = vs.x, h = w / Aspect;
            if (h > vs.y) { h = vs.y; w = h * Aspect; }
            m_BaseSize = new Vector2(w, h);
            Content.anchorMin = Content.anchorMax = new Vector2(0.5f, 0.5f);
            Content.pivot = new Vector2(0.5f, 0.5f);
            Content.sizeDelta = m_BaseSize;
            Content.localScale = Vector3.one * Zoom;
            Clamp();
            ZoomChanged?.Invoke(Zoom);
        }

        public void ResetZoom()
        {
            Zoom = 1f;
            if (Content == null) return;
            Content.localScale = Vector3.one;
            Content.anchoredPosition = Vector2.zero;
            ZoomChanged?.Invoke(Zoom);
        }

        /// <summary>화면 가운데를 기준으로 확대/축소.</summary>
        public void ZoomBy(float factor) => ZoomAround(Vector2.zero, Zoom * factor);

        void ZoomAround(Vector2 viewportLocal, float newZoom)
        {
            newZoom = Mathf.Clamp(newZoom, 1f, MaxZoom);
            if (Content == null || Mathf.Abs(newZoom - Zoom) < 0.0001f) return;
            var pos = Content.anchoredPosition;
            Content.anchoredPosition = viewportLocal - (viewportLocal - pos) * (newZoom / Zoom);
            Zoom = newZoom;
            Content.localScale = Vector3.one * Zoom;
            Clamp();
            ZoomChanged?.Invoke(Zoom);
        }

        void Clamp()
        {
            var vs = Rect.rect.size;
            var cs = m_BaseSize * Zoom;
            float mx = Mathf.Max(0, (cs.x - vs.x) / 2f), my = Mathf.Max(0, (cs.y - vs.y) / 2f);
            var p = Content.anchoredPosition;
            Content.anchoredPosition = new Vector2(Mathf.Clamp(p.x, -mx, mx), Mathf.Clamp(p.y, -my, my));
        }

        bool ToLocal(Vector2 screen, Camera cam, out Vector2 local) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, screen, cam, out local);

        float CanvasScale => AppController.Instance ? AppController.Instance.CanvasScale : 1f;

        void Update()
        {
            var ts = Touchscreen.current;
            if (ts == null || Content == null) { m_Pinching = false; return; }

            int count = 0;
            Vector2 a = default, b = default;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                if (count == 0) a = t.position.ReadValue();
                else if (count == 1) b = t.position.ReadValue();
                count++;
            }

            if (count < 2 || (AppController.Instance && AppController.Instance.HasOverlay)) { m_Pinching = false; return; }

            var mid = (a + b) / 2f;
            float dist = Mathf.Max(Vector2.Distance(a, b), 1f);
            if (!m_Pinching)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(Rect, mid, null)) return;
                m_Pinching = true;
                m_PinchStartDist = dist;
                m_PinchStartZoom = Zoom;
                m_LastPinchMid = mid;
                return;
            }

            Content.anchoredPosition += (mid - m_LastPinchMid) / CanvasScale;
            m_LastPinchMid = mid;
            if (ToLocal(mid, null, out var local))
                ZoomAround(local, m_PinchStartZoom * dist / m_PinchStartDist);
            Clamp();
        }

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            if (m_Pinching || Zoom <= 1.001f || Content == null) return;
            Content.anchoredPosition += e.delta / CanvasScale;
            Clamp();
        }

        public void OnEndDrag(PointerEventData e) { }

        public void OnScroll(PointerEventData e)
        {
            if (Mathf.Abs(e.scrollDelta.y) < 0.01f) return;
            if (ToLocal(e.position, e.enterEventCamera, out var local))
                ZoomAround(local, Zoom * (e.scrollDelta.y > 0 ? 1.15f : 1f / 1.15f));
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (Content == null || !ToLocal(e.position, e.pressEventCamera, out var local)) return;

            if (e.clickCount >= 2 && DoubleTapZoom)
            {
                if (Zoom > 1.3f) ResetZoom();
                else ZoomAround(local, 2.5f);
                return;
            }

            var c = (local - Content.anchoredPosition) / Zoom; // Content 가운데 기준
            if (m_BaseSize.x <= 0 || m_BaseSize.y <= 0) return;
            var n = new Vector2(c.x / m_BaseSize.x + 0.5f, 0.5f - c.y / m_BaseSize.y);
            if (n.x >= 0 && n.x <= 1 && n.y >= 0 && n.y <= 1) Tapped?.Invoke(n);
        }
    }
}
