using System;
using System.Collections.Generic;
using Core;
using UnityEngine;

namespace Inspect
{
    public class TestManager : MonoBehaviour
    {
        public void OnQuarantineRequested() // Triggers quarantine character event.
        {
            GameManager.Instance.characterManager.QuarantineCharacter();
        }

        public void OnReleaseRequested() // Triggers release character event.
        {
            GameManager.Instance.characterManager.ReleaseCharacter();
        }
        
        public void OnObservableTestRequested(string testName) // Triggers observable test request.
        {
            foreach (var item in GameManager.Instance.characterManager.currentCharacter.observableResults)
            {
                var result = GameManager.Instance.characterManager.currentCharacter.GetObservableResult(item.def); // Check if it's name equals with defination name
                if (result.def.testName == testName)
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
                if (result.def.testName == testName)
                {
                    GameManager.Instance.uiManager.OnValuableTestRequested(result); // Send the request to ui manager
                }
            }
        }

        public void OnCloseObservableTestRequested()
        {
            GameManager.Instance.uiManager.OnCloseObservableTestRequested(); // Close panel request
        }
        
        public void OnCloseValuableTestRequested()
        {
            GameManager.Instance.uiManager.OnCloseValuableTestRequested(); // Close panel request
        }
    }
}
