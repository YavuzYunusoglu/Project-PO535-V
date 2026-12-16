using TMPro;
using UnityEngine;

namespace Book
{
    public enum CaseField
    {
        None,
        ChronicIllness,
        Allergies,
        SleepPattern,
        RegularMedication,
        RecentMedication,
        PastSurgeries,
        HeartCondition,
        Family,
        FinancialStatus,
        Age,
        Weight,
        Height,
        Gender,
        Occupation,
        SubstanceUse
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

        public CaseField Field => field;

        //------------- Core Code -------------\\
        public void Set(string text)
        {
            var isEmpty = string.IsNullOrWhiteSpace(text);
            gameObject.SetActive(!(isEmpty && hideWhenEmpty));
            if (value != null) value.text = isEmpty ? emptyText : text;
        }

        public void Set(string labelText, string text)
        {
            if (label != null) label.text = labelText;
            Set(text);
        }
    }
}
