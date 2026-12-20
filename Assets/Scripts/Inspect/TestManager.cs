using System;
using System.Collections.Generic;
using Core;
using Dialogue;
using UnityEngine;

namespace Inspect
{
    public class TestManager : MonoBehaviour
    {
        //------------- Refs -------------\\
        [Tooltip("Optional. Plays reaction dialogues before decisions and runs the interrogation.")]
        [SerializeField]
        private CharacterDialogueBridge dialogueBridge;

        public void OnQuarantineRequested() // Triggers quarantine character event.
        {
            if (dialogueBridge != null)
                dialogueBridge.RequestQuarantine(); // Reaction dialogue first, then quarantine.
            else
                GameManager.Instance.characterManager.QuarantineCharacter();
        }

        public void OnReleaseRequested() // Triggers release character event.
        {
            if (dialogueBridge != null)
                dialogueBridge.RequestRelease(); // Reaction dialogue first, then release.
            else
                GameManager.Instance.characterManager.ReleaseCharacter();
        }

        public void OnInterrogateRequested() // Starts the interrogation dialogue of the current character.
        {
            if (dialogueBridge != null)
                dialogueBridge.Interrogate();
        }

        private static bool IsAvailable(TestData test)
        {
            var day = GameManager.Instance.dayManager.currentDay;
            return test != null && day?.disabledTests?.Contains(test) != true;
        }

        public void OnObservableTestRequested(string testName) // Triggers observable test request.
        {
            foreach (var item in GameManager.Instance.characterManager.currentCharacter.observableResults)
            {
                var result = GameManager.Instance.characterManager.currentCharacter.GetObservableResult(item.def); // Check if it's name equals with defination name
                if (result.def.testName == testName && IsAvailable(result.def))
                {
                    GameManager.Instance.uiManager.OnObservableTestRequested(result); // Send the request to ui manager
                }
            }
        }
        public void OnValuableTestRequested(string testName)// Triggers valuable test request.
        {
            foreach (var item in GameManager.Instance.characterManager.currentCharacter.valuableResults)
            {
                var result = GameManager.Instance.characterManager.currentCharacter.GetValuableResult(item.def); // Check if it's name equals with defination name
                if (result.def.testName == testName && IsAvailable(result.def))
                {
                    GameManager.Instance.uiManager.OnValuableTestRequested(result); // Send the request to ui manager
                }
            }
        }

        public void OnCloseObservableTestRequested()
        {
        }

        public void OnCloseResultsRequested()
        {
            GameManager.Instance.uiManager.OnCloseObservableTestRequested(); // Close panel request
            GameManager.Instance.uiManager.OnCloseValuableTestRequested(); // Close panel request
        }
        public void OnCloseValuableTestRequested()
        {
        }
    }
}
