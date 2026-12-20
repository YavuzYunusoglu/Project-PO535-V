using Inspect;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Dialogue
{
    // Added at runtime to a test choice button by ChoiceTestHints. Mouse hover and keyboard selection both show the hint.
    public class ChoiceHintTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private ChoiceTestHints hints;
        private TestData test;
        private bool disabled;

        public void Bind(ChoiceTestHints owner, TestData data, bool isDisabled)
        {
            hints = owner;
            test = data;
            disabled = isDisabled;
        }

        public void OnPointerEnter(PointerEventData eventData) => Show();
        public void OnSelect(BaseEventData eventData) => Show();
        public void OnPointerExit(PointerEventData eventData) => Hide();
        public void OnDeselect(BaseEventData eventData) => Hide();

        private void OnDisable() => Hide();

        private void Show()
        {
            if (hints != null && test != null) hints.Show(this, test, disabled);
        }

        private void Hide()
        {
            if (hints != null) hints.Hide(this);
        }
    }
}
