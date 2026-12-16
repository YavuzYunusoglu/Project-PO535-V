using System.Collections.Generic;
using DialogueSystem;
using Inspect;
using UnityEngine;

namespace Character
{
    [CreateAssetMenu(fileName = "CharacterData", menuName = "Scriptable Objects/CharacterData")]
    public class CharacterData : ScriptableObject
    {

        public string charName;
        public string surname;
        public string gender;
        public GameObject prefab;
        public bool isDiseased;

        [Header("Case History - Profile")]
        [Tooltip("Photo in the case history. Empty uses the prefab's image.")]
        public Sprite portrait;
        public int age;
        [Tooltip("Kilograms.")]
        public int weight;
        [Tooltip("Centimeters.")]
        public int height;
        public string occupation;

        [Header("Case History - Medical Record")]
        public string chronicIllness = "None";
        public string allergies = "None";
        public string sleepPattern = "Normal";
        public string regularMedication = "None";
        public string recentMedication = "None";
        public string pastSurgeries = "None";
        public string heartCondition = "None";
        [Tooltip("Medication / substance use. Leave empty to hide.")]
        public string substanceUse;

        [Header("Case History - Background")]
        public string family;
        public string financialStatus;

        [Header("Designer Notes (not shown in Case History)")]
        public string speechStyle;
        public string symptoms;

        public string FullName => string.IsNullOrEmpty(surname) ? charName : $"{charName} {surname}";

        public Sprite Portrait
        {
            get
            {
                if (portrait != null || prefab == null) return portrait;
                var image = prefab.GetComponentInChildren<UnityEngine.UI.Image>(true);
                return image != null ? image.sprite : null;
            }
        }

        public List<ObservableResult> observableResults = new();
        public List<ValuableResult> valuableResults = new();

        [Header("Dialogues")]
        [Tooltip("Plays when the character arrives.")]
        public DialogueGraph arrivalDialogue;
        [Tooltip("Plays with the Interrogate test button.")]
        public DialogueGraph interrogationDialogue;
        [Tooltip("Reaction before the character is quarantined.")]
        public DialogueGraph quarantineDialogue;
        [Tooltip("Reaction before the character is released.")]
        public DialogueGraph releaseDialogue;

        public ValuableResult GetValuableResult(TestData _testName)  // Finds valuable results.
            => valuableResults.Find(r => r.def == _testName);
        
            //=> valuableResults.Find(r => r.def == def);
        public ObservableResult GetObservableResult(TestData testData) // Finds observable results.
            => observableResults.Find(r => r.def == testData);
    }
}
