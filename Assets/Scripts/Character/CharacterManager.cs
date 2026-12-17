using System;
using System.Collections;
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
        
        [Tooltip("Seconds to wait between one character leaving and the next arriving.")]
        public float nextCharacterDelay = 1f;
        public Vector2 characterPosition = new Vector2(-225f, 168.15f);
        
        private const string ExitAnimState = "ExitAnim";
        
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
           if (currentCharacter == null) return;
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
           StartCoroutine(SwitchCharacter(selectedCharacter));
       }
       
       public void ReleaseCharacter()
       {
           if (currentCharacter == null) return;
           // Collect data for day over
           if (currentCharacter.isDiseased)
               diseasedReleased++;
           else
               undiseasedReleased++;
           
           // Remove character
           queueCharacters.Remove(currentCharacter);
           var selectedCharacter =  characters.Find(c => c.data == currentCharacter);
           characters.Remove(selectedCharacter);
           StartCoroutine(SwitchCharacter(selectedCharacter));
       }

       private IEnumerator SwitchCharacter(CharacterScript leavingCharacter)
       {
           currentCharacter = null;

           if (leavingCharacter != null)
           {
               var animator = leavingCharacter.GetComponent<Animator>();
               if (animator != null)
               {
                   animator.Play(ExitAnimState);
                   yield return new WaitForSeconds(GetClipLength(animator, ExitAnimState));
               }
               Destroy(leavingCharacter.gameObject);
           }

           // Day over if it is last character
           if (queueCharacters.Count <= 0)
           {
               var results = new DayResults(diseasedQuarantined, undiseasedQuarantined, diseasedReleased, undiseasedReleased);
               GameManager.Instance.dayManager.DayOver(results);
               yield break;
           }
           
           //Contunie if it is not
           yield return new WaitForSeconds(nextCharacterDelay);
           currentCharacter = queueCharacters[0];
           InstantiateCharacter();
           GameManager.Instance.uiManager.ShowCharacterInformations();
       }

       // Dev console: removes the current day's people so another day can start cleanly.
       public void ClearForDayJump()
       {
           StopAllCoroutines();
           foreach (var character in characters)
               if (character != null) Destroy(character.gameObject);
           characters.Clear();
           queueCharacters.Clear();
           currentCharacter = null;
       }

       private static float GetClipLength(Animator animator, string clipName)
       {
           if (animator.runtimeAnimatorController == null) return 0f;
           foreach (var clip in animator.runtimeAnimatorController.animationClips)
           {
               if (clip.name == clipName)
                   return clip.length;
           }
           return 0f;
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
            instCharacter.GetComponent<RectTransform>().anchoredPosition = characterPosition;
            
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
