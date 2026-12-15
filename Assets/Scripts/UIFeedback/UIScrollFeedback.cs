using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIFeedback
{
    [RequireComponent(typeof(ScrollRect))]
    public class UIScrollFeedback : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        //------------- Settings -------------\\
        [SerializeField]
        private UISound sound = UISound.SliderTick;
        [Tooltip("Content distance in pixels between two ticks.")]
        [SerializeField]
        private float tickDistance = 28f;
        [Tooltip("Ticks keep playing this long after the last wheel or drag input (inertia).")]
        [SerializeField]
        private float inputGrace = 0.35f;

        private ScrollRect scroll;
        private int lastStep;
        private float lastInputTime = float.MinValue;
        private bool isDragging;

        //------------- Setup -------------\\
        private void Awake()
        {
            scroll = GetComponent<ScrollRect>();
        }

        private void OnEnable()
        {
            lastStep = CurrentStep();
            scroll.onValueChanged.AddListener(OnValueChanged);
        }

        private void OnDisable()
        {
            scroll.onValueChanged.RemoveListener(OnValueChanged);
            isDragging = false;
        }

        //------------- Input -------------\\
        public void OnScroll(PointerEventData eventData) => lastInputTime = Time.unscaledTime;

        public void OnBeginDrag(PointerEventData eventData) => isDragging = true;

        public void OnDrag(PointerEventData eventData) => lastInputTime = Time.unscaledTime;

        public void OnEndDrag(PointerEventData eventData)
        {
            isDragging = false;
            lastInputTime = Time.unscaledTime;
        }

        //------------- Core Code -------------\\
        private void OnValueChanged(Vector2 _)
        {
            var step = CurrentStep();
            if (step == lastStep) return;
            lastStep = step;

            var fromUser = isDragging || Time.unscaledTime - lastInputTime <= inputGrace;
            if (fromUser && CanScroll())
                UIAudio.Play(sound);
        }

        private int CurrentStep()
        {
            if (scroll == null || scroll.content == null) return 0;
            return Mathf.FloorToInt(scroll.content.anchoredPosition.y / Mathf.Max(1f, tickDistance));
        }

        private bool CanScroll()
        {
            var viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)transform;
            return scroll.vertical && scroll.content != null && scroll.content.rect.height > viewport.rect.height;
        }
    }
}
