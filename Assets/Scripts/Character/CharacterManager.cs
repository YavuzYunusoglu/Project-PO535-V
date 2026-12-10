using System;
using System.Collections.Generic;
using Core;
using Day;
using UnityEngine;
using UnityEngine.UIElements;

namespace Character
{
    public class CharacterManager : MonoBehaviour
    {
        //------------- Refs -------------\\
        public List<CharacterScript> characters;
        public List<CharacterData> quarantinedCharacters;
        public List<CharacterData> queueCharacters = new List<CharacterData>();
        
        private int diseasedQuarantined = 0;
        private int undiseasedQuarantined = 0;
        private int diseasedReleased = 0;
        private int undiseasedReleased = 0;
        
        public int currentCharacterIndex;
        public CharacterData currentCharacter;
        
        //------------- Events Setup -------------\\
        private void OnEnable()
        {
            CoreEventManager.Instance.onGameStarted += SetupManager;
            CoreEventManager.Instance.onSkippedDay += SetupManager;
            
        }


        private void OnDisable()
        {
            CoreEventManager.Instance.onGameStarted -= SetupManager;
            CoreEventManager.Instance.onSkippedDay -= SetupManager;
        }

        

       public void QuarantineCharacter()
       {
           // Collect data for day over
           if (currentCharacter.isDiseased)
               diseasedQuarantined++;
           else
            undiseasedQuarantined++;
           
           // Remove and add to quarantine list character
           quarantinedCharacters.Add(currentCharacter);
           queueCharacters.Remove(currentCharacter);
           var selectedCharacter =  characters.Find(c => c.data == currentCharacter);
           characters.Remove(selectedCharacter);
           if (selectedCharacter != null)
               Destroy(selectedCharacter.gameObject);

           // Day over if it is last character
           if (GameManager.Instance.characterManager.queueCharacters.Count <= 0)
           {
               var results = new DayResults(diseasedQuarantined, undiseasedQuarantined, diseasedReleased, undiseasedReleased);
               currentCharacter = null;
               GameManager.Instance.dayManager.DayOver(results);
               return;
           }
           //Contunie if it is not
           currentCharacter =  GameManager.Instance.characterManager.queueCharacters[0];
           InstantiateCharacter();
           GameManager.Instance.uiManager.ShowCharacterInformations();
       }
       
       public void ReleaseCharacter()
       {
           // Collect data for day over
           if (currentCharacter.isDiseased)
               diseasedReleased++;
           else
               undiseasedReleased++;
           
           // Remove character
           queueCharacters.Remove(currentCharacter);
           var selectedCharacter =  characters.Find(c => c.data == currentCharacter);
           characters.Remove(selectedCharacter);
           if (selectedCharacter != null)
               Destroy(selectedCharacter.gameObject);


           // Day over if it is last character
           if (GameManager.Instance.characterManager.queueCharacters.Count <= 0)
           {
               var results = new DayResults(diseasedQuarantined, undiseasedQuarantined, diseasedReleased, undiseasedReleased);
               currentCharacter = null;
               GameManager.Instance.dayManager.DayOver(results);
               return;
           }
           
           //Contunie if it is not
           currentCharacter =  GameManager.Instance.characterManager.queueCharacters[0];
           InstantiateCharacter();
           GameManager.Instance.uiManager.ShowCharacterInformations();
       }

       private void SetupManager() // Setup the class
       {
           InstantiateCharacter();
           GameManager.Instance.uiManager.ShowCharacterInformations();
           diseasedQuarantined = 0;
           undiseasedQuarantined = 0;
           diseasedReleased = 0;
           undiseasedReleased = 0;
       }
       
       
        private void InstantiateCharacter()
        {
            if(queueCharacters.Count == 0) return;
            var data = queueCharacters[0];
            var instCharacter = GameObject.Instantiate(data.prefab, GameObject.Find("Characters").transform);
            instCharacter.GetComponent<RectTransform>().sizeDelta = new Vector2(584.3449f, 584.3449f);
            instCharacter.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 168.15f);
            
            // Prefabs can be shared between characters, so bind the instance to its queue data
            var characterScript = instCharacter.GetComponent<CharacterScript>();
            characterScript.data = data;
            characters.Add(characterScript);
            instCharacter.gameObject.SetActive(true);
            if(queueCharacters[0] != currentCharacter && queueCharacters[0] != null)
            {
                currentCharacter = queueCharacters[0];
            }
            CoreEventManager.Instance.CharacterArrived(currentCharacter); // Arrival dialogue etc.
            GameManager.Instance.testManager.OnInterrogateRequested();
        }
    }
}
