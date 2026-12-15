using UnityEngine;
using UnityEngine.EventSystems;

namespace UIFeedback
{
    // Consumes clicks on this object and its children, so they don't bubble up to a parent button
    // (e.g. a "click outside to close" backdrop).
    public class UIClickBlocker : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
        }
    }
}
