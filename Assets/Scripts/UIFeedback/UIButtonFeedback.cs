using GameOptions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIFeedback
{
    public class UIButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, ISelectHandler
    {
        //------------- Settings -------------\\
        [Header("Motion")]
        [Tooltip("Empty uses this object.")]
        [SerializeField]
        private RectTransform target;
        [SerializeField]
        private float hoverScale = 1.05f;
        [SerializeField]
        private float pressScale = 0.95f;
        [SerializeField]
        private float stiffness = 420f;
        [SerializeField]
        private float damping = 22f;

        [Header("Pop In")]
        [SerializeField]
        private bool popInOnEnable;
        [SerializeField]
        private float popInScale = 0.85f;
        [SerializeField]
        private float popInFadeDuration = 0.18f;
        [SerializeField]
        private float popInStagger = 0.045f;
        [SerializeField]
        private UISound popInSound = UISound.None;

        [Header("Sound")]
        [SerializeField]
        private UISound hoverSound = UISound.Hover;
        [SerializeField]
        private UISound clickSound = UISound.Click;

        private Selectable selectable;
        private Button button;
        private CanvasGroup canvasGroup;
        private Vector3 baseScale;
        private Spring scale;
        private float popInDelay;
        private bool isHovered;
        private bool isPressed;

        private bool Interactable => selectable == null || selectable.IsInteractable();

        //------------- Setup -------------\\
        private void Awake()
        {
            if (target == null) target = (RectTransform)transform;
            selectable = GetComponent<Selectable>();
            button = selectable as Button;
            baseScale = target.localScale;
            scale.value = 1f;

            if (button != null)
                button.onClick.AddListener(PlayClick);
        }

        private void OnDestroy()
        {
            if (button != null)
                button.onClick.RemoveListener(PlayClick);
        }

        private void OnEnable()
        {
            isHovered = false;
            isPressed = false;
            scale.velocity = 0f;
            scale.value = 1f;

            if (popInOnEnable)
            {
                if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();

                var index = transform.GetSiblingIndex();
                popInDelay = index * popInStagger;
                scale.value = GameSettings.ReduceMotion ? 1f : popInScale;
                canvasGroup.alpha = 0f;
                if (index == 0) UIAudio.Play(popInSound);
            }
            Apply();
        }

        private void OnDisable()
        {
            scale.value = 1f;
            scale.velocity = 0f;
            Apply();
            if (canvasGroup != null) canvasGroup.alpha = 1f;
        }

        private void Update()
        {
            var deltaTime = UITween.DeltaTime;

            if (popInOnEnable)
            {
                if (popInDelay > 0f)
                {
                    popInDelay -= deltaTime;
                    return;
                }
                if (canvasGroup.alpha < 1f)
                    canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 1f, deltaTime / Mathf.Max(0.01f, popInFadeDuration));
            }

            scale.Step(TargetScale(), stiffness, damping, deltaTime);
            Apply();
        }

        //------------- Core Code -------------\\
        public void Punch(float strength = 3f)
        {
            if (GameSettings.ReduceMotion) return;
            scale.velocity += strength;
        }

        private float TargetScale()
        {
            if (!Interactable || GameSettings.ReduceMotion) return 1f;
            if (isPressed) return pressScale;
            return isHovered ? hoverScale : 1f;
        }

        private void Apply()
        {
            if (target != null)
                target.localScale = baseScale * scale.value;
        }

        private void PlayClick()
        {
            UIAudio.Play(clickSound);
        }

        //------------- Pointer Events -------------\\
        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            if (Interactable && !eventData.dragging)
                UIAudio.Play(hoverSound);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (Interactable && eventData is AxisEventData)
                UIAudio.Play(hoverSound);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                isPressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                isPressed = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (button != null || eventData.button != PointerEventData.InputButton.Left || !Interactable) return;
            PlayClick();
        }
    }
}
