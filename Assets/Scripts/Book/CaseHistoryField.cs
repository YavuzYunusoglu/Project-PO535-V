using System.Collections;
using TMPro;
using UIFeedback;
using UnityEngine;
using UnityEngine.UI;

namespace Book
{
    public enum CaseField
    {
        // Explicit values: rows in the scene store these numbers. 6 was PastSurgeries, 8-9 were Family / FinancialStatus.
        None = 0,
        ChronicIllness = 1,
        Allergies = 2,
        SleepPattern = 3,
        RegularMedication = 4,
        RecentMedication = 5,
        HeartCondition = 7,
        Age = 10,
        Weight = 11,
        Height = 12,
        Gender = 13,
        Occupation = 14,
        SubstanceUse = 15
    }

    // One editable row of the case history. CaseHistoryView fills the value from CharacterData.
    public class CaseHistoryField : MonoBehaviour
    {
        //------------- Refs -------------\\
        [SerializeField]
        private CaseField field;
        [Tooltip("Optional. Only set at runtime for examination findings.")]
        [SerializeField]
        private TMP_Text label;
        [SerializeField]
        private TMP_Text value;

        [Header("Empty Value")]
        [Tooltip("Hides the whole row when the value is empty, otherwise shows the placeholder.")]
        [SerializeField]
        private bool hideWhenEmpty;
        [SerializeField]
        private string emptyText = "-";

        private Color labelColor;
        private Color valueColor;
        private bool colorsCached;
        private Coroutine highlight;
        private Image marker;

        public CaseField Field => field;

        // Highlighter pen stroke behind the row, stays until turned off. Used by the tutorial.
        public void SetMarked(bool marked, Color color)
        {
            if (marker == null)
            {
                if (!marked) return;
                var markerObject = new GameObject("Marker", typeof(RectTransform));
                markerObject.layer = gameObject.layer;
                var markerRect = (RectTransform)markerObject.transform;
                markerRect.SetParent(transform, false);
                markerRect.SetAsFirstSibling(); // Behind the texts.
                markerRect.anchorMin = Vector2.zero;
                markerRect.anchorMax = Vector2.one;
                markerRect.offsetMin = new Vector2(-6f, -2f);
                markerRect.offsetMax = new Vector2(6f, 2f);
                markerObject.AddComponent<LayoutElement>().ignoreLayout = true;
                marker = markerObject.AddComponent<Image>();
                marker.raycastTarget = false;
            }
            marker.color = color;
            marker.gameObject.SetActive(marked);
        }

        //------------- Core Code -------------\\
        public void Set(string text)
        {
            var isEmpty = string.IsNullOrWhiteSpace(text);
            gameObject.SetActive(!(isEmpty && hideWhenEmpty));
            if (value != null) value.text = isEmpty ? emptyText : text;
        }

        // Row stays on screen with nothing written in it, not even the empty placeholder.
        public void SetBlank()
        {
            gameObject.SetActive(true);
            if (value != null) value.text = string.Empty;
        }

        public void Set(string labelText, string text)
        {
            if (label != null) label.text = labelText;
            Set(text);
        }

        // Fades in and tints the row, then settles back to its own colors.
        public void Highlight(Color color, float duration)
        {
            if (!isActiveAndEnabled) return;
            if (!colorsCached)
            {
                colorsCached = true;
                if (label != null) labelColor = label.color;
                if (value != null) valueColor = value.color;
            }
            if (highlight != null) StopCoroutine(highlight);
            highlight = StartCoroutine(HighlightRoutine(color, duration));
        }

        private IEnumerator HighlightRoutine(Color color, float duration)
        {
            for (var time = 0f; time < duration; time += UITween.DeltaTime)
            {
                var t = time / duration;
                var fadeIn = UITween.OutCubic(Mathf.Clamp01(t * 4f));
                var tint = UITween.InCubic(t);
                ApplyColor(label, Color.Lerp(color, labelColor, tint), fadeIn);
                ApplyColor(value, Color.Lerp(color, valueColor, tint), fadeIn);
                yield return null;
            }
            ApplyColor(label, labelColor, 1f);
            ApplyColor(value, valueColor, 1f);
            highlight = null;
        }

        private void OnDisable()
        {
            if (highlight == null) return;
            highlight = null;
            ApplyColor(label, labelColor, 1f);
            ApplyColor(value, valueColor, 1f);
        }

        //------------- Helpers -------------\\
        private static void ApplyColor(TMP_Text text, Color color, float alpha)
        {
            if (text == null) return;
            color.a *= alpha;
            text.color = color;
        }
    }
}
