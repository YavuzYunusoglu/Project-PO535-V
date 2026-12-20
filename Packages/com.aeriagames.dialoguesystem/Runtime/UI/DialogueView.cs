using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if DIALOGUE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DialogueSystem
{
    // Default uGUI + TextMeshPro dialogue box. Create one with Tools > Dialogue System > Create Default Dialogue UI.
    // Every optional part (portrait, history, audio, typewriter) can be left empty or turned off in the settings.
    public class DialogueView : MonoBehaviour, IDialogueView
    {
        //------------- Refs -------------\\
        [Header("Root")]
        [Tooltip("Shown while a dialogue is open. Must be a child, not this object.")]
        [SerializeField]
        private GameObject root;
        [Tooltip("Full screen image that blocks clicks on the game UI.")]
        [SerializeField]
        private GameObject blocker;
        [Tooltip("Hidden until the dialogue shows its first line, so a dialogue that opens with choices shows no empty box (e.g. the text box and name bar).")]
        [SerializeField]
        private GameObject[] hideUntilFirstLine = new GameObject[0];

        [Header("Line")]
        [SerializeField]
        private GameObject speakerNamePanel;
        [SerializeField]
        private TMP_Text speakerNameText;
        [Tooltip("Off: every speaker name uses the fixed name color below.")]
        [SerializeField]
        private bool useSpeakerNameColors = true;
        [SerializeField]
        private Color fixedNameColor = Color.white;
        [SerializeField]
        private TMP_Text bodyText;
        [SerializeField]
        private GameObject continueIndicator;
        [Tooltip("Clickable area that advances the dialogue.")]
        [SerializeField]
        private Button advanceButton;

        [Header("Portrait")]
        [SerializeField]
        private GameObject portraitRoot;
        [SerializeField]
        private Image portraitImage;

        [Header("Choices")]
        [SerializeField]
        private RectTransform choiceContainer;
        [SerializeField]
        private ChoiceButton choicePrefab;
        [SerializeField]
        private TMP_Text answersLeftText;
        [SerializeField]
        private bool showChoiceNumbers = true;

        [Header("Optional Modules")]
        [SerializeField]
        private TypewriterEffect typewriter;
        [SerializeField]
        private DialogueAudio dialogueAudio;
        [SerializeField]
        private DialogueHistoryView history;

#if DIALOGUE_INPUT_SYSTEM
        [Header("Input")]
        [Tooltip("Optional. Empty uses Space / Enter.")]
        [SerializeField]
        private InputActionReference advanceAction;
#endif

        // Game side options (e.g. a settings menu). Auto advance moves on after a finished line, input lock ignores keys.
        public static bool AutoAdvance;
        // Wait after the line is fully shown: base + per word, clamped. The text was already read while typing.
        public static float AutoAdvanceDelay = 0.4f;
        public static float AutoAdvancePerWord = 0.12f;
        public static float AutoAdvanceMin = 0.8f;
        public static float AutoAdvanceMax = 2.5f;
        public static bool InputLocked;
        // Only the number key shortcuts for choices, e.g. while a tutorial wants a specific choice clicked.
        public static bool ChoiceKeysLocked;

        private DialogueRunner runner;
        private DialogueLine currentLine;
        private float autoAdvanceTimer;
        private readonly List<ChoiceButton> spawnedChoices = new();

        private DialogueSettings Settings => runner != null ? runner.Settings : DialogueSettings.Default;

        //------------- Setup -------------\\
        private void Awake()
        {
            if (advanceButton != null) advanceButton.onClick.AddListener(OnAdvancePressed);
            if (typewriter != null)
            {
                typewriter.OnCharacterRevealed += HandleCharacterRevealed;
                typewriter.OnFinished += HandleTypingFinished;
            }
            if (choicePrefab != null && choicePrefab.gameObject.scene.IsValid())
                choicePrefab.gameObject.SetActive(false); // Template inside the scene.
            SetVisible(false);
        }

#if DIALOGUE_INPUT_SYSTEM
        private void OnEnable()
        {
            if (advanceAction != null && advanceAction.action != null) advanceAction.action.Enable();
        }
#endif

        //------------- IDialogueView -------------\\
        public void Open(DialogueRunner dialogueRunner, DialogueGraph graph)
        {
            if (runner != dialogueRunner)
            {
                if (runner != null) runner.OnChoiceSelected -= HandleChoiceSelected;
                dialogueRunner.OnChoiceSelected += HandleChoiceSelected;
            }
            runner = dialogueRunner;
            var settings = Settings;
            SetVisible(true);
            if (blocker != null) blocker.SetActive(settings.blockInputBehindDialogue);
            ClearChoices();
            // The previous dialogue's speaker must not stay on screen if this one starts with choices.
            ClearSpeaker();
            SetLineAreaVisible(false);
            if (bodyText != null) bodyText.text = string.Empty;
            if (history != null)
            {
                history.SetAvailable(settings.enableHistory);
                if (settings.clearHistoryOnDialogueStart) history.Clear();
            }

            // A selected game button could be re-submitted with Space/Enter.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void ShowLine(DialogueLine line)
        {
            var settings = Settings;
            currentLine = line;
            autoAdvanceTimer = 0f;
            SetLineAreaVisible(true);
            ClearChoices();
            if (answersLeftText != null) answersLeftText.gameObject.SetActive(false);
            if (continueIndicator != null) continueIndicator.SetActive(false);
            if (advanceButton != null) advanceButton.interactable = true;

            // Speaker
            var hasName = settings.showSpeakerName && !string.IsNullOrEmpty(line.speakerName);
            if (speakerNamePanel != null) speakerNamePanel.SetActive(hasName);
            if (speakerNameText != null)
            {
                speakerNameText.text = hasName ? line.speakerName : string.Empty;
                speakerNameText.color = useSpeakerNameColors ? line.nameColor : fixedNameColor;
            }

            // Portrait
            var hasPortrait = settings.showPortraits && line.portrait != null && portraitImage != null;
            if (portraitRoot != null) portraitRoot.SetActive(hasPortrait);
            if (hasPortrait) portraitImage.sprite = line.portrait;

            // Text
            if (typewriter != null && settings.useTypewriter)
            {
                typewriter.Play(line.text, settings.charactersPerSecond, settings.punctuationPause);
            }
            else
            {
                if (typewriter != null) typewriter.ShowInstant(line.text);
                else if (bodyText != null) bodyText.text = line.text;
                HandleTypingFinished();
            }

            if (line.isRefresh) return;
            if (dialogueAudio != null) dialogueAudio.PlayVoice(line, settings);
            if (history != null && settings.enableHistory) history.AddLine(line.speakerName, line.text, settings.maxHistoryEntries);
        }

        public void ShowChoices(DialogueChoiceSet choices)
        {
            var settings = Settings;
            if (typewriter != null) typewriter.Complete();
            if (continueIndicator != null) continueIndicator.SetActive(false);
            if (advanceButton != null) advanceButton.interactable = false;
            ClearChoices();

            if (choicePrefab != null && choiceContainer != null)
            {
                for (var i = 0; i < choices.choices.Count; i++)
                {
                    var button = Instantiate(choicePrefab, choiceContainer);
                    button.gameObject.SetActive(true);
                    button.Setup(choices.choices[i], i + 1, showChoiceNumbers, OnChoiceClicked);
                    spawnedChoices.Add(button);
                }
            }

            if (answersLeftText != null)
            {
                var show = settings.showAnswersLeft && choices.HasLimit;
                answersLeftText.gameObject.SetActive(show);
                if (show) answersLeftText.text = string.Format(settings.GetAnswersLeftFormat(choices.language), choices.answersLeft);
            }
        }

        public void SetWaiting(bool waiting)
        {
            var settings = Settings;
            if (waiting)
            {
                ClearChoices();
                if (answersLeftText != null) answersLeftText.gameObject.SetActive(false);
                if (continueIndicator != null) continueIndicator.SetActive(false);
                if (settings.hideViewWhileWaiting) SetVisible(false);
                return;
            }
            if (runner == null || !runner.IsRunning) return;
            SetVisible(true);
            if (blocker != null) blocker.SetActive(settings.blockInputBehindDialogue);
        }

        public void Close()
        {
            ClearChoices();
            ClearSpeaker();
            if (typewriter != null) typewriter.ShowInstant(string.Empty);
            if (dialogueAudio != null) dialogueAudio.StopAll();
            if (history != null) history.Hide();
            currentLine = null;
            SetVisible(false);
        }

        //------------- Input -------------\\
        public void OnAdvancePressed()
        {
            if (runner == null || runner.Processor.State != DialogueState.ShowingLine) return;
            if (history != null && history.IsOpen) return;
            if (typewriter != null && typewriter.IsTyping)
            {
                if (Settings.clickCompletesLine) typewriter.Complete();
                return;
            }
            runner.Advance();
        }

        private void OnChoiceClicked(DialogueChoice choice)
        {
            if (runner != null) runner.Choose(choice.optionIndex);
        }

        // Logs picks made from any source (buttons, number keys, code).
        private void HandleChoiceSelected(DialogueChoice choice)
        {
            var settings = Settings;
            if (history != null && settings.enableHistory) history.AddChoice(choice.text, settings.maxHistoryEntries);
        }

        private void OnDestroy()
        {
            if (runner != null) runner.OnChoiceSelected -= HandleChoiceSelected;
        }

        private void Update()
        {
            if (runner == null || !runner.IsRunning) return;
            UpdateAutoAdvance();
            if (InputLocked) return;
#if DIALOGUE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            var advance = advanceAction != null && advanceAction.action != null
                ? advanceAction.action.WasPressedThisFrame()
                : keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
            if (advance) AdvanceFromInput();

            if (keyboard != null && Settings.numberKeysSelectChoices && !ChoiceKeysLocked && runner.Processor.State == DialogueState.WaitingForChoice)
            {
                for (var i = 0; i < 9 && i < spawnedChoices.Count; i++)
                {
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                    {
                        PickVisible(i);
                        break;
                    }
                }
            }
#else
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) AdvanceFromInput();
            if (Settings.numberKeysSelectChoices && !ChoiceKeysLocked && runner.Processor.State == DialogueState.WaitingForChoice)
            {
                for (var i = 0; i < 9 && i < spawnedChoices.Count; i++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                    {
                        PickVisible(i);
                        break;
                    }
                }
            }
#endif
        }

        // Share the button's feedback with shortcuts, including non-pointer input.
        private void AdvanceFromInput()
        {
            if (runner.Processor.State != DialogueState.ShowingLine || (history != null && history.IsOpen)) return;
            if (advanceButton != null && advanceButton.isActiveAndEnabled && advanceButton.IsInteractable())
                advanceButton.onClick.Invoke();
            else
                OnAdvancePressed();
        }

        private void PickVisible(int visibleIndex)
        {
            var choices = runner.CurrentChoices;
            if (choices == null || visibleIndex >= choices.choices.Count || visibleIndex >= spawnedChoices.Count) return;
            spawnedChoices[visibleIndex].Submit();
        }

        //------------- Helpers -------------\\
        // Scaled time, so a paused game (timeScale 0) doesn't skip lines.
        private void UpdateAutoAdvance()
        {
            if (!AutoAdvance || currentLine == null || runner.Processor.State != DialogueState.ShowingLine) return;
            if ((typewriter != null && typewriter.IsTyping) || (history != null && history.IsOpen)) return;

            autoAdvanceTimer += Time.deltaTime;
            if (autoAdvanceTimer < AutoAdvanceWait(currentLine.text)) return;
            autoAdvanceTimer = 0f;
            runner.Advance();
        }

        private static float AutoAdvanceWait(string text)
        {
            var words = 0;
            var inWord = false;
            foreach (var c in text ?? string.Empty)
            {
                var letter = !char.IsWhiteSpace(c);
                if (letter && !inWord) words++;
                inWord = letter;
            }
            return Mathf.Clamp(AutoAdvanceDelay + words * AutoAdvancePerWord, AutoAdvanceMin, AutoAdvanceMax);
        }

        private void HandleCharacterRevealed(char character, int revealedCount)
        {
            if (dialogueAudio != null && currentLine != null)
                dialogueAudio.PlayBlip(currentLine, Settings, character, revealedCount);
        }

        private void HandleTypingFinished()
        {
            if (continueIndicator != null && runner != null && runner.Processor.State == DialogueState.ShowingLine)
                continueIndicator.SetActive(true);
        }

        private void ClearChoices()
        {
            foreach (var choice in spawnedChoices)
            {
                if (choice != null) Destroy(choice.gameObject);
            }
            spawnedChoices.Clear();
        }

        private void SetLineAreaVisible(bool visible)
        {
            foreach (var item in hideUntilFirstLine)
                if (item != null && item != root) item.SetActive(visible);
        }

        private void ClearSpeaker()
        {
            if (speakerNamePanel != null) speakerNamePanel.SetActive(false);
            if (speakerNameText != null) speakerNameText.text = string.Empty;
        }

        private void SetVisible(bool visible)
        {
            if (root != null && root != gameObject) root.SetActive(visible);
            if (blocker != null && !visible) blocker.SetActive(false);
        }
    }
}
