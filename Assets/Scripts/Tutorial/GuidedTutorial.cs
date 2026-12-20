using System.Collections.Generic;
using Book;
using Character;
using Core;
using DialogueSystem;
using GameOptions;
using Inspect;
using Localization;
using UIFeedback;
using UnityEngine;

namespace Tutorial
{
    // Step by step first case: the screen goes dark except for what the player has to do next.
    // The doctor's own voice explains each step. The steps and their texts live in a TutorialSequence asset.
    public class GuidedTutorial : MonoBehaviour
    {
        //------------- Refs -------------\\
        [SerializeField]
        private TutorialSequence sequence;
        [SerializeField]
        private TutorialSpotlight spotlight;
        [Tooltip("The tutorial runs for this character.")]
        [SerializeField]
        private CharacterData tutorialCharacter;
        [SerializeField]
        private int dayNumber = 1;
        [Tooltip("Editor only: runs every time in Play mode, even after it was finished or skipped. Builds always follow the setting.")]
        [SerializeField]
        private bool alwaysShowInEditor = true;

        [Header("Scene")]
        [Tooltip("Empty uses DialogueRunner.Main.")]
        [SerializeField]
        private DialogueRunner runner;
        [Tooltip("Parts lit together for the Dialogue Area target. The choice buttons on screen are added to these.")]
        [SerializeField]
        private List<RectTransform> dialogueArea = new();
        [SerializeField]
        private RectTransform choiceContainer;
        [SerializeField]
        private PopupDocument caseHistory;
        [SerializeField]
        private RectTransform caseHistoryIcon;
        [SerializeField]
        private CaseHistoryView caseHistoryView;
        [SerializeField]
        private RuleBook ruleBook;
        [SerializeField]
        private RectTransform ruleBookIcon;
        [SerializeField]
        private RectTransform nextPageButton;
        [SerializeField]
        private GameObject observableResult;
        [SerializeField]
        private GameObject valuableResult;
        [Tooltip("All tests, to know when the test menu is on screen.")]
        [SerializeField]
        private List<TestData> tests = new();

        [Header("Feedback")]
        [SerializeField]
        private UISound stepSound = UISound.Notification;
        [Tooltip("Highlighter on the file rows a step points at. Same yellow as the marked note in the book.")]
        [SerializeField]
        private Color rowMarkColor = new Color(0.95f, 0.8f, 0.3f, 0.28f);

        private enum Phase { Idle, Steps, WaitingForLeave, Closing }

        private Phase phase;
        private int stepIndex;
        private DialogueRunner subscribed;
        // Set by events, read by the current step.
        private bool testMenuShown, notesShown, resultWasOpen;
        private string lastEvent;
        private readonly Vector3[] corners = new Vector3[4];

        private DialogueRunner Runner => runner != null ? runner : DialogueRunner.Main;
#if UNITY_EDITOR
        private bool ShouldShow => alwaysShowInEditor || GameSettings.ShowTutorial;
#else
        private bool ShouldShow => GameSettings.ShowTutorial;
#endif
        private TutorialStep Step => phase == Phase.Steps && stepIndex < sequence.steps.Count ? sequence.steps[stepIndex] : null;

        //------------- Events Setup -------------\\
        // Start, not OnEnable: CoreEventManager and DialogueRunner.Main are set in their own Awake.
        private void Start()
        {
            CoreEventManager.Instance.onCharacterArrived += OnCharacterArrived;
            CoreEventManager.Instance.onSkippedDay += Finish;
            if (ruleBook != null) ruleBook.onNotesShown += OnNotesShown;
            if (spotlight != null)
            {
                spotlight.onClicked += OnSpotlightClicked;
                spotlight.onSkip += Finish;
            }
            subscribed = Runner;
            if (subscribed != null)
            {
                subscribed.OnChoices += OnChoices;
                subscribed.OnEventTriggered += OnDialogueEvent;
            }
            Loc.onLanguageChanged += OnLanguageChanged;
        }

        private void OnDestroy()
        {
            if (CoreEventManager.Instance != null)
            {
                CoreEventManager.Instance.onCharacterArrived -= OnCharacterArrived;
                CoreEventManager.Instance.onSkippedDay -= Finish;
            }
            if (ruleBook != null) ruleBook.onNotesShown -= OnNotesShown;
            if (spotlight != null)
            {
                spotlight.onClicked -= OnSpotlightClicked;
                spotlight.onSkip -= Finish;
            }
            if (subscribed != null)
            {
                subscribed.OnChoices -= OnChoices;
                subscribed.OnEventTriggered -= OnDialogueEvent;
            }
            if (phase != Phase.Idle) Unlock();
            Loc.onLanguageChanged -= OnLanguageChanged;
        }

        // The language can be changed from the settings while a step is on screen.
        private void OnLanguageChanged()
        {
            if (phase == Phase.Closing)
            {
                spotlight.SetText(Loc.T(sequence.closingText), Loc.T(sequence.continueHint), true);
                return;
            }
            var step = Step;
            if (step == null) return;
            var waitsForClick = step.completeWhen == TutorialCompletion.Click;
            var hint = !string.IsNullOrEmpty(step.hint) ? step.hint : waitsForClick ? sequence.continueHint : null;
            spotlight.SetText(Loc.T(step.text), Loc.T(hint), waitsForClick);
        }

        //------------- Flow -------------\\
        private void OnCharacterArrived(CharacterData character)
        {
            if (phase == Phase.WaitingForLeave)
            {
                ShowClosing();
                return;
            }
            if (phase != Phase.Idle) return;

            var day = GameManager.Instance.dayManager.currentDay;
            if (!ShouldShow || sequence == null || sequence.steps.Count == 0 || spotlight == null) return;
            if (character != tutorialCharacter || day == null || day.dayNumber != dayNumber) return;

            phase = Phase.Steps;
            Playtest.PlaytestRecorder.TutorialStarted(sequence.steps.Count);
            TutorialGate.Begin();
            spotlight.Show();
            EnterStep(0);
        }

        private void EnterStep(int index)
        {
            stepIndex = index;
            if (stepIndex >= sequence.steps.Count)
            {
                // Last step done (the verdict). The reaction plays freely, the closing comes when the next person arrives.
                phase = Phase.WaitingForLeave;
                Playtest.PlaytestRecorder.TutorialStepsDone();
                spotlight.Hide();
                Unlock();
                TutorialGate.Begin(); // Shortcuts stay off until the closing is read.
                if (ruleBook != null) ruleBook.HighlightNote(null);
                return;
            }

            var step = Step;
            Playtest.PlaytestRecorder.TutorialStepEntered(stepIndex, step.text);
            testMenuShown = notesShown = resultWasOpen = false;
            lastEvent = null;

            var waitsForClick = step.completeWhen == TutorialCompletion.Click;
            var hint = !string.IsNullOrEmpty(step.hint) ? step.hint : waitsForClick ? sequence.continueHint : null;
            spotlight.SetText(Loc.T(step.text), Loc.T(hint), waitsForClick);
            UIAudio.Play(stepSound);

            // Only the lit thing answers to its keyboard shortcut. Choices are picked by mouse, except while chatting.
            // Page steps also allow the book's own key, in case it gets closed and has to be opened again.
            TutorialGate.Allow(ShortcutOwner(step.target), step.target == TutorialTarget.NextPageButton && ruleBook != null ? ruleBook.Document : null);
            DialogueView.ChoiceKeysLocked = step.target != TutorialTarget.DialogueArea;

            if (ruleBook != null) ruleBook.HighlightNote(step.target == TutorialTarget.Note ? step.noteTest : null);
            // The whole file is lit so a click anywhere closes it, the rows that matter get a highlighter mark.
            var rowsStep = step.target == TutorialTarget.CaseHistoryRows;
            if (caseHistoryView != null) caseHistoryView.MarkRows(rowsStep ? CaseFields(step.targetKey) : null, rowMarkColor);
            if (rowsStep && caseHistory != null && caseHistory.IsOpen)
                caseHistoryView.ScrollTo(CaseRows(step.targetKey));
        }

        private void LateUpdate()
        {
            var step = Step;
            if (step == null) return;

            if (IsComplete(step))
            {
                EnterStep(stepIndex + 1);
                return;
            }
            UpdateHole(step);
        }

        private bool IsComplete(TutorialStep step)
        {
            switch (step.completeWhen)
            {
                case TutorialCompletion.TestMenuShown: return testMenuShown;
                case TutorialCompletion.CaseHistoryOpened: return caseHistory != null && caseHistory.IsOpen;
                case TutorialCompletion.CaseHistoryClosed: return caseHistory != null && !caseHistory.IsOpen;
                case TutorialCompletion.BookOpened: return ruleBook != null && ruleBook.Document.IsOpen;
                case TutorialCompletion.BookClosed: return ruleBook != null && !ruleBook.Document.IsOpen;
                case TutorialCompletion.NotesShown: return notesShown;
                case TutorialCompletion.DialogueEvent: return lastEvent != null && KeyIn(lastEvent, step.completeKey);
                case TutorialCompletion.ResultClosed:
                    // Waits for the result to show up first, then for it to go away.
                    var result = step.target == TutorialTarget.ValuableResult ? valuableResult : observableResult;
                    if (result == null) return true;
                    if (result.activeInHierarchy) resultWasOpen = true;
                    return resultWasOpen && !result.activeInHierarchy;
                default: return false; // Click, handled by OnSpotlightClicked.
            }
        }

        private void ShowClosing()
        {
            phase = Phase.Closing;
            spotlight.SetText(Loc.T(sequence.closingText), Loc.T(sequence.continueHint), true);
            spotlight.ClearHole();
            spotlight.Show();
            UIAudio.Play(stepSound);
        }

        // Skip button, the closing click or a skipped day. Never shows again unless turned on in the settings.
        private void Finish()
        {
            if (phase == Phase.Idle) return;
            phase = Phase.Idle;
            Playtest.PlaytestRecorder.TutorialFinished();
            spotlight.Hide();
            if (ruleBook != null) ruleBook.HighlightNote(null);
            if (caseHistoryView != null) caseHistoryView.MarkRows(null, rowMarkColor);
            Unlock();
            GameSettings.SetShowTutorial(false);
            GameSettings.Save();
        }

        private static void Unlock()
        {
            TutorialGate.End();
            DialogueView.ChoiceKeysLocked = false;
        }

        //------------- Events -------------\\
        private void OnSpotlightClicked()
        {
            if (phase == Phase.Closing)
            {
                Finish();
                return;
            }
            var step = Step;
            if (step != null && step.completeWhen == TutorialCompletion.Click)
                EnterStep(stepIndex + 1);
        }

        private void OnChoices(DialogueChoiceSet set)
        {
            if (phase != Phase.Steps) return;
            var node = subscribed.Processor.CurrentNode as ChoiceNode;
            if (node == null) return;
            foreach (var choice in node.choices)
                if (IsTestKey(choice.eventKey)) testMenuShown = true;
        }

        private void OnDialogueEvent(string key)
        {
            if (phase == Phase.Steps) lastEvent = key;
        }

        private void OnNotesShown()
        {
            if (phase == Phase.Steps) notesShown = true;
        }

        //------------- Hole -------------\\
        private void UpdateHole(TutorialStep step)
        {
            if (step.target == TutorialTarget.Note)
            {
                if (ruleBook != null && ruleBook.Document.IsOpen && ruleBook.TryGetNoteBounds(step.noteTest, out var noteMin, out var noteMax))
                    spotlight.SetHole(noteMin, noteMax, step.padding);
                else
                    spotlight.ClearHole();
                return;
            }

            var parts = Targets(step);
            // A choice that isn't on screen yet: the dialogue is still talking, so light the dialogue to let it be advanced.
            if (parts.Count == 0 && IsChoiceTarget(step.target)) parts = DialogueParts();

            if (parts.Count == 0)
            {
                spotlight.ClearHole();
                return;
            }

            var min = new Vector3(float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue);
            foreach (var part in parts)
            {
                part.GetWorldCorners(corners);
                Encapsulate(ref min, ref max, corners[0]);
                Encapsulate(ref min, ref max, corners[2]);
            }
            spotlight.SetHole(min, max, step.padding);
        }

        private List<RectTransform> Targets(TutorialStep step)
        {
            switch (step.target)
            {
                case TutorialTarget.DialogueArea:
                    // The person is lit too, the player is meant to look at them while they talk.
                    var parts = DialogueParts();
                    var person = CurrentCharacterRect();
                    if (person != null) parts.Add(person);
                    return parts;
                case TutorialTarget.CaseHistoryIcon: return Live(caseHistoryIcon);
                case TutorialTarget.CaseHistoryRows: return caseHistory != null && caseHistory.IsOpen ? Live(caseHistory.OpenView) : new List<RectTransform>();
                case TutorialTarget.RuleBookIcon: return Live(ruleBookIcon);
                // A stray click on the open book closes it; then the book icon is lit so it can be opened again.
                case TutorialTarget.NextPageButton: return BookClosed ? Live(ruleBookIcon) : Live(nextPageButton);
                case TutorialTarget.ChoiceByEventKey: return FindChoices(option => KeyIn(option.eventKey, step.targetKey), null);
                case TutorialTarget.ChoiceByText: return FindChoices(null, step.targetKey);
                case TutorialTarget.ObservableResult: return Live(observableResult != null ? (RectTransform)observableResult.transform : null);
                case TutorialTarget.ValuableResult: return Live(valuableResult != null ? (RectTransform)valuableResult.transform : null);
                default: return new List<RectTransform>();
            }
        }

        private static RectTransform CurrentCharacterRect()
        {
            var characters = GameManager.Instance.characterManager;
            if (characters.currentCharacter == null) return null;
            foreach (var character in characters.characters)
                if (character != null && character.data == characters.currentCharacter && character.gameObject.activeInHierarchy)
                    return character.transform as RectTransform;
            return null;
        }

        // The dialogue box plus the choice buttons on screen, not their whole scroll area.
        private List<RectTransform> DialogueParts()
        {
            var parts = Live(dialogueArea);
            if (choiceContainer != null)
                foreach (var button in choiceContainer.GetComponentsInChildren<ChoiceButton>())
                    parts.Add((RectTransform)button.transform);
            return parts;
        }

        // Choice buttons are spawned in the order of the current choice set.
        private List<RectTransform> FindChoices(System.Predicate<ChoiceOption> matches, string text)
        {
            var found = new List<RectTransform>();
            if (subscribed == null || choiceContainer == null || subscribed.Processor.State != DialogueState.WaitingForChoice) return found;
            var set = subscribed.Processor.CurrentChoices;
            var node = subscribed.Processor.CurrentNode as ChoiceNode;
            var buttons = choiceContainer.GetComponentsInChildren<ChoiceButton>();
            if (set == null || node == null || buttons.Length != set.choices.Count) return found; // Old buttons not gone yet.

            for (var i = 0; i < buttons.Length; i++)
            {
                var option = set.choices[i].optionIndex < node.choices.Count ? node.choices[set.choices[i].optionIndex] : null;
                var hit = matches != null ? option != null && matches(option)
                    : !string.IsNullOrEmpty(text) && (Contains(set.choices[i].text, text) || option != null && Contains(option.text, text));
                if (hit) found.Add((RectTransform)buttons[i].transform);
            }
            return found;
        }

        // Target keys are English, the shown choice may be Turkish, so both texts are checked.
        private static bool Contains(string choiceText, string part)
            => !string.IsNullOrEmpty(choiceText) && choiceText.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;

        private List<RectTransform> CaseRows(string fields)
        {
            var rows = new List<RectTransform>();
            if (caseHistoryView == null || caseHistory == null || !caseHistory.IsOpen) return rows;
            foreach (var field in CaseFields(fields))
            {
                var row = caseHistoryView.FindRow(field);
                if (row != null) rows.Add(row);
            }
            return rows;
        }

        private static List<CaseField> CaseFields(string fields)
        {
            var parsed = new List<CaseField>();
            if (string.IsNullOrEmpty(fields)) return parsed;
            foreach (var name in fields.Split(','))
                if (System.Enum.TryParse<CaseField>(name.Trim(), out var field)) parsed.Add(field);
            return parsed;
        }

        //------------- Helpers -------------\\
        private object ShortcutOwner(TutorialTarget target) => target switch
        {
            TutorialTarget.CaseHistoryIcon or TutorialTarget.CaseHistoryRows => caseHistory,
            TutorialTarget.RuleBookIcon or TutorialTarget.Note => ruleBook != null ? ruleBook.Document : null,
            TutorialTarget.NextPageButton => ruleBook,
            _ => null
        };

        private bool BookClosed => ruleBook != null && !ruleBook.Document.IsOpen;

        private static bool IsChoiceTarget(TutorialTarget target)
            => target is TutorialTarget.ChoiceByEventKey or TutorialTarget.ChoiceByText;

        private bool IsTestKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            foreach (var test in tests)
                if (test != null && test.MatchesEvent(key)) return true;
            return false;
        }

        private static bool KeyIn(string key, string list)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(list)) return false;
            foreach (var item in list.Split(','))
                if (string.Equals(item.Trim(), key, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static List<RectTransform> Live(params RectTransform[] parts)
        {
            var live = new List<RectTransform>();
            foreach (var part in parts)
                if (part != null && part.gameObject.activeInHierarchy) live.Add(part);
            return live;
        }

        private static List<RectTransform> Live(List<RectTransform> parts) => Live(parts.ToArray());

        private static void Encapsulate(ref Vector3 min, ref Vector3 max, Vector3 point)
        {
            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
        }
    }
}
