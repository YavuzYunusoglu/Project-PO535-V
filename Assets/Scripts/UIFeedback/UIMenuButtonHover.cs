using GameOptions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIFeedback
{
    // Text menu button hover: color change and a small slide of the text (via margin, so the RectTransform stays free).
    [RequireComponent(typeof(TMP_Text))]
    public class UIMenuButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        //------------- Settings -------------\\
        [SerializeField]
        private Color hoverColor = new Color32(0xCE, 0x88, 0x2D, 0xFF);
        [SerializeField]
        private float slideDistance = 18f;
        [SerializeField]
        private float speed = 14f;

        private TMP_Text text;
        private Selectable selectable;
        private Color baseColor;
        private Vector4 baseMargin;
        private float amount;
        private bool isHovered;
        private bool isSelected;

        //------------- Setup -------------\\
        private void Awake()
        {
            text = GetComponent<TMP_Text>();
            selectable = GetComponent<Selectable>();
            baseColor = text.color;
            baseMargin = text.margin;
        }

        private void OnDisable()
        {
            isHovered = isSelected = false;
            amount = 0f;
            Apply();
        }

        private void Update()
        {
            var active = (isHovered || isSelected) && (selectable == null || selectable.IsInteractable());
            var target = active ? 1f : 0f;
            if (Mathf.Approximately(amount, target)) return;
            amount = Mathf.Lerp(amount, target, UITween.Damp(speed, UITween.DeltaTime));
            if (Mathf.Abs(amount - target) < 0.001f) amount = target;
            Apply();
        }

        private void Apply()
        {
            text.color = Color.Lerp(baseColor, hoverColor, amount);
            var slide = GameSettings.ReduceMotion ? 0f : slideDistance * amount;
            text.margin = baseMargin + new Vector4(slide, 0f, -slide, 0f);
        }

        //------------- Events -------------\\
        public void OnPointerEnter(PointerEventData eventData) => isHovered = true;
        public void OnPointerExit(PointerEventData eventData) => isHovered = false;
        public void OnSelect(BaseEventData eventData) => isSelected = eventData is AxisEventData;
        public void OnDeselect(BaseEventData eventData) => isSelected = false;
    }
}
