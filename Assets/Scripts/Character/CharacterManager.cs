using System;
using System.Collections.Generic;
using Core;
using Unity.VisualScripting;
using UnityEngine;

namespace Character
{
    public class CharacterManager : MonoBehaviour
    {
        //------------- Refs -------------\\
        public List<CharacterScript> characters;
        public List<CharacterData> quarantinedCharacters;
        public List<CharacterData> queueCharacters = new List<CharacterData>();
        
        public int diseasedQuarantined = 0;
        public int undiseasedQuarantined = 0;
        public int diseasedReleased = 0;
        public int undiseasedReleased = 0;
        
        public int currentCharacterIndex;
        public CharacterData currentCharacter;
        
        //------------- Events Setup -------------\\
        private void OnEnable()
        {
            EventManager.Instance.onGameStarted += SetupManager;
            
        }


        private void OnDisable()
        {
            EventManager.Instance.onGameStarted -= SetupManager;
        }

        private void Awake()
        {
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
           Destroy(selectedCharacter.gameObject);
           
           // Day over if it is last character
           if (GameManager.Instance.characterManager.queueCharacters.Count <= 0)
           {
               GameManager.Instance.DayOver();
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
           Destroy(selectedCharacter.gameObject);
           
           
           // Day over if it is last character
           if (GameManager.Instance.characterManager.queueCharacters.Count <= 0)
           {
               GameManager.Instance.DayOver();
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
       }
       
       
        private void InstantiateCharacter()
        {
            if(queueCharacters.Count == 0) return;
            var data = queueCharacters[0];
            var instCharacter = GameObject.Instantiate(data.prefab, GameObject.Find("Characters").transform);
            
            characters.Add(instCharacter.GetComponent<CharacterScript>());
            instCharacter.gameObject.SetActive(true);
            if(queueCharacters[0] != currentCharacter && queueCharacters[0] != null)
            {
                currentCharacter = queueCharacters[0];
            }
        }
    }
}
