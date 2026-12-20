using System;
using System.Collections;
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
        // A decision made while a dialogue runs (e.g. from a choice event). Applied when the dialogue ends.
        private Action pendingDecision;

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
            if (Runner != null) Runner.OnDialogueEnded -= OnDialogueEndedWithDecision;
            pendingDecision = null;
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
            if (character == null) return;
            Decide(character, () => Play(character, playDecisionDialogues ? character.quarantineDialogue : null, _ => Characters.QuarantineCharacter()));
        }

        // Plays the reaction dialogue, then releases.
        public void RequestRelease()
        {
            var character = Characters.currentCharacter;
            if (character == null) return;
            Decide(character, () => Play(character, playDecisionDialogues ? character.releaseDialogue : null, _ => Characters.ReleaseCharacter()));
        }

        [DialogueEvent("arrest_character")]
        private void RequestArrest(DialogueEventContext context)
        {
            if (context.Runner != Runner || Characters.currentCharacter == null) return;
            Decide(Characters.currentCharacter, Characters.ArrestCharacter);
        }

        // Runs the decision now, or after the running dialogue ends (a choice event can request it mid dialogue).
        private void Decide(CharacterData character, Action decision)
        {
            if (!IsBusy)
            {
                decision();
                return;
            }
            if (pendingDecision != null)
            {
                Debug.LogWarning($"[Dialogue] A decision for {character.charName} is already waiting for the dialogue to end. Ignored.", this);
                return;
            }
            // Only if the same character is still there when the dialogue ends.
            pendingDecision = () =>
            {
                if (Characters.currentCharacter == character) decision();
            };
            Runner.OnDialogueEnded += OnDialogueEndedWithDecision;
        }

        private void OnDialogueEndedWithDecision(DialogueGraph graph, string result)
        {
            Runner.OnDialogueEnded -= OnDialogueEndedWithDecision;
            // Next frame: the ended dialogue still runs its result bindings and callback.
            StartCoroutine(RunPendingDecision());
        }

        private IEnumerator RunPendingDecision()
        {
            yield return null;
            var decision = pendingDecision;
            pendingDecision = null;
            decision?.Invoke();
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
            if (injectCharacterVariables) InjectVariables(target.Variables, character, dialogue);
            target.StartDialogue(dialogue, onComplete);
        }

        private static void InjectVariables(DialogueVariableStore variables, CharacterData character, DialogueGraph dialogue)
        {
            // Reset this speaker's disclosures when the case is replayed, including dev jumps.
            foreach (var node in dialogue.nodes)
                if (node is ActionNode action)
                    foreach (var item in action.actions)
                        if (item?.variable != null && item.variable.StartsWith(character.StoryKey + "_", StringComparison.Ordinal) && item.value == "true")
                            variables.Set(item.variable, false);
            variables.Set("charName", character.charName);
            variables.Set("surname", character.surname);
            variables.Set("gender", character.gender);
            variables.Set("isDiseased", character.isDiseased);
            var day = GameManager.Instance.dayManager.currentDay;
            variables.Set("day", day != null ? day.dayNumber : 0);
        }
    }
}
