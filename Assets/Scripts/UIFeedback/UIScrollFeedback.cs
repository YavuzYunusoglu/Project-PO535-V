using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIFeedback
{
    [RequireComponent(typeof(ScrollRect))]
    public class UIScrollFeedback : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler
    {
        private ScrollRect scroll;
        private float dragDistance;

        private void Awake() => scroll = GetComponent<ScrollRect>();

        public void OnScroll(PointerEventData eventData)
        {
            if (eventData.scrollDelta.y != 0f && CanScroll())
                UIAudio.Play(UISound.Rustle);
        }

        public void OnBeginDrag(PointerEventData eventData) => dragDistance = 0f;

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !CanScroll()) return;
            dragDistance += Mathf.Abs(eventData.delta.y);
            if (dragDistance < 45f) return;
            dragDistance = 0f;
            UIAudio.Play(UISound.Rustle);
        }

        private bool CanScroll()
        {
            var viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)transform;
            return scroll.isActiveAndEnabled && scroll.vertical && scroll.content != null &&
                   scroll.content.rect.height > viewport.rect.height;
        }
    }
}
