using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PictureInfo
{
    /// <summary>
    /// 사진 위 얼굴 네모의 터치. 누르면 Clicked, 편집 중에 끌면 네모를 옮긴다(Drag*).
    /// 편집 중이 아닐 때 끌기는 부모(ZoomPanArea)로 넘겨서 확대한 사진을 움직인다.
    /// </summary>
    public class FaceBoxInput : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Func<bool> CanMove;
        public Action<PointerEventData> Clicked, DragBegan, Dragged, DragEnded;

        bool m_Moving;

        public void OnPointerClick(PointerEventData e) => Clicked?.Invoke(e);

        public void OnBeginDrag(PointerEventData e)
        {
            e.eligibleForClick = false; // 끌고 나서 손을 떼도 '누르기'로 치지 않는다
            m_Moving = CanMove != null && CanMove();
            if (m_Moving) DragBegan?.Invoke(e);
            else Forward(e, ExecuteEvents.beginDragHandler);
        }

        public void OnDrag(PointerEventData e)
        {
            if (m_Moving) Dragged?.Invoke(e);
            else Forward(e, ExecuteEvents.dragHandler);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (m_Moving)
            {
                m_Moving = false;
                DragEnded?.Invoke(e);
            }
            else Forward(e, ExecuteEvents.endDragHandler);
        }

        void OnDisable()
        {
            if (m_Moving) DragEnded?.Invoke(null);
            m_Moving = false;
        }

        void Forward<T>(PointerEventData e, ExecuteEvents.EventFunction<T> fn) where T : IEventSystemHandler
        {
            if (transform.parent) ExecuteEvents.ExecuteHierarchy(transform.parent.gameObject, e, fn);
        }
    }
}
