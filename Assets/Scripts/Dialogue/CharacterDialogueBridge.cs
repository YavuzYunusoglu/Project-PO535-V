using System;
using Character;
using Core;
using DialogueSystem;
using UnityEngine;

namespace Dialogue
{
    // Connects the dialogue system to the character flow: arrival, interrogation and decision dialogues.
    public class CharacterDialogueBridge : MonoBehaviour
    {
        //------------- Refs -------------\\
        [Tooltip("Empty uses DialogueRunner.Main.")]
        [SerializeField]
        private DialogueRunner runner;

        [Header("Triggers")]
        [SerializeField]
        private bool playArrivalDialogue = true;
        [SerializeField]
        private bool playDecisionDialogues = true;

        [Header("Variables")]
        [Tooltip("Sets charName, surname, gender, isDiseased and day before every dialogue so graphs can branch on them.")]
        [SerializeField]
        private bool injectCharacterVariables = true;

        private CoreEventManager events;

        private DialogueRunner Runner => runner != null ? runner : DialogueRunner.Main;
        private CharacterManager Characters => GameManager.Instance.characterManager;
        // Starting a dialogue over a running one would end it early and fire its decision.
        private bool IsBusy => Runner != null && Runner.IsRunning;

        //------------- Events Setup -------------\\
        private void OnEnable()
        {
            events = CoreEventManager.Instance != null ? CoreEventManager.Instance : FindAnyObjectByType<CoreEventManager>();
            if (events != null) events.onCharacterArrived += OnCharacterArrived;
        }

        private void OnDisable()
        {
            if (events != null) events.onCharacterArrived -= OnCharacterArrived;
        }

        //------------- Triggers -------------\\
        private void OnCharacterArrived(CharacterData character)
        {
            if (playArrivalDialogue && character != null)
                Play(character, character.arrivalDialogue, null);
        }

        // Interrogate test button.
        public void Interrogate()
        {
            var character = Characters.currentCharacter;
            if (character == null || IsBusy) return;
            if (character.interrogationDialogue == null)
            {
                Debug.LogWarning($"[Dialogue] {character.charName} has no interrogation dialogue.", character);
                return;
            }
            Play(character, character.interrogationDialogue, null);
        }

        // Plays the reaction dialogue, then quarantines.
        public void RequestQuarantine()
        {
            var character = Characters.currentCharacter;
            if (character == null || IsBusy) return;
            Play(character, playDecisionDialogues ? character.quarantineDialogue : null, _ => Characters.QuarantineCharacter());
        }

        // Plays the reaction dialogue, then releases.
        public void RequestRelease()
        {
            var character = Characters.currentCharacter;
            if (character == null || IsBusy) return;
            Play(character, playDecisionDialogues ? character.releaseDialogue : null, _ => Characters.ReleaseCharacter());
        }

        // For result bindings (e.g. passed_gate -> ReleaseWithoutReaction). Skips the reaction dialogue.
        public void QuarantineWithoutReaction()
        {
            if (Characters.currentCharacter != null) Characters.QuarantineCharacter();
        }

        public void ReleaseWithoutReaction()
        {
            if (Characters.currentCharacter != null) Characters.ReleaseCharacter();
        }

        //------------- Core -------------\\
        private void Play(CharacterData character, DialogueGraph dialogue, Action<string> onComplete)
        {
            var target = Runner;
            if (dialogue == null || target == null)
            {
                onComplete?.Invoke(null);
                return;
            }
            if (injectCharacterVariables) InjectVariables(target.Variables, character);
            target.StartDialogue(dialogue, onComplete);
        }

        private static void InjectVariables(DialogueVariableStore variables, CharacterData character)
        {
            variables.Set("charName", character.charName);
            variables.Set("surname", character.surname);
            variables.Set("gender", character.gender);
            variables.Set("isDiseased", character.isDiseased);
            var day = GameManager.Instance.dayManager.currentDay;
            variables.Set("day", day != null ? day.dayNumber : 0);
        }
    }
}
