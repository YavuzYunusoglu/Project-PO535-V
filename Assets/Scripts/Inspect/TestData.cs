using System;
using UnityEngine;
using UnityEngine.UI;

namespace Inspect
{
    [CreateAssetMenu(fileName = "TestData", menuName = "Scriptable Objects/TestData")]
    public class TestData : ScriptableObject
    {
        public string testName;
        [Tooltip("Hand test: the result image moves with the character's hand tremor.")]
        public bool animatesHandTremor;

        [Header("Medical Reference")]
        [Tooltip("Name shown in the rule book and the choice tooltip. Empty uses testName.")]
        public string displayName;
        [Tooltip("Dialogue event key that runs this test (e.g. blood_test). The choice with this key shows the hint.")]
        public string dialogueEventKey;
        [TextArea]
        public string revealedData;
        [TextArea]
        public string triggeredSymptoms;
        [Tooltip("What else can cause the same symptoms.")]
        [TextArea]
        public string confusionNote;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? testName : displayName;
        public bool HasReference => !string.IsNullOrEmpty(revealedData) || !string.IsNullOrEmpty(confusionNote);

        public bool MatchesEvent(string eventKey)
            => !string.IsNullOrEmpty(dialogueEventKey) && string.Equals(dialogueEventKey, eventKey, StringComparison.OrdinalIgnoreCase);
    }

    [Serializable]
    public class ValuableResult
    {
        public TestData def;
        public string result;
    }

    [Serializable]
    public class ObservableResult
    {
        public TestData def;
        public Sprite result;
        [Tooltip("Finding written into the case history. Empty writes \"Inspected\".")]
        [TextArea]
        public string description;
    }
}