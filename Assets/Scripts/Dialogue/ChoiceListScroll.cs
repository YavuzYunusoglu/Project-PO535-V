using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Dialogue
{
    public class ChoiceListScroll : MonoBehaviour
    {
        //------------- Refs -------------\\
        [SerializeField]
        private ScrollRect scrollRect;

        private Coroutine reset;

        //------------- Core Code -------------\\
        private void OnTransformChildrenChanged()
        {
            if (!isActiveAndEnabled) return;
            if (reset != null)
                StopCoroutine(reset);
            reset = StartCoroutine(ScrollToTop());
        }

        private IEnumerator ScrollToTop()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            scrollRect.velocity = Vector2.zero;
            scrollRect.verticalNormalizedPosition = 1f;
            reset = null;
        }
    }
}
