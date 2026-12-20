using System;
using GameOptions;
using Localization;
using Playtest;
using TMPro;
using UIFeedback;
using UnityEngine;
using UnityEngine.EventSystems;
using Button = UnityEngine.UI.Button;

namespace Core
{
    // One modal at a time. The settings canvas sits above this canvas and shares its pause.
    public class GameMenus : MonoBehaviour
    {
        [Header("Pause")]
        [SerializeField] private SettingsMenu settings;
        [Tooltip("Keep automatic navigation in Settings from reaching the scene behind it.")]
        [SerializeField] private CanvasGroup gameplay;
        [SerializeField] private GameObject backdrop;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private TMP_Text dayLabel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button returnButton;

        [Header("Confirmation")]
        [SerializeField] private GameObject confirmPanel;
        [SerializeField] private TMP_Text question;
        [SerializeField] private TMP_Text explanation;
        [SerializeField] private Button yesButton;
        [SerializeField] private Button noButton;

        [Header("Ending")]
        [SerializeField] private GameObject endingScreen;
        [SerializeField] private UnityEngine.UI.Image bedroom;
        [SerializeField] private Color morningLight = new Color32(255, 218, 172, 255);
        [SerializeField] private Color coldLight = new Color32(133, 161, 193, 255);
        [SerializeField] private TMP_Text endingTitle;
        [SerializeField] private TMP_Text outcome;
        [SerializeField] private TMP_Text summary;
        [SerializeField] private Color goodColor;
        [SerializeField] private Color badColor;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Button saveDataButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private TMP_Text saveStatus;

        private Action finalDoorAction;
        private GameObject previousSelection;
        private bool wasInteractable;
        private bool goodEnding;
        private bool forcedEnding;
        private int admitted;
        private int total;
        private string savedFolder;
        private bool saveAttempted;

        private static bool Transitioning => UIScreenFader.Instance != null && UIScreenFader.Instance.IsBusy;

        private void Awake()
        {
            // Panels may be visible in the prefab while editing their text and layout.
            backdrop.SetActive(false);
            pausePanel.SetActive(false);
            confirmPanel.SetActive(false);
            endingScreen.SetActive(false);

            resumeButton.onClick.AddListener(Resume);
            settingsButton.onClick.AddListener(OpenSettings);
            returnButton.onClick.AddListener(() => ShowConfirmation(null));
            yesButton.onClick.AddListener(Confirm);
            noButton.onClick.AddListener(Cancel);
            mainMenuButton.onClick.AddListener(ReturnToMenu);
            saveDataButton.onClick.AddListener(SavePlaytestData);
            quitButton.onClick.AddListener(() =>
            {
                if (!Transitioning) GameManager.Instance.QuitGame();
            });
        }

        private void OnEnable()
        {
            settings.onEscape += HandleEscape;
            settings.onClosed += BackFromSettings;
            Loc.onLanguageChanged += RefreshText;
        }

        private void OnDisable()
        {
            Loc.onLanguageChanged -= RefreshText;
            if (gameplay != null && backdrop != null && backdrop.activeSelf) gameplay.interactable = wasInteractable;
            if (settings == null) return;
            settings.onEscape -= HandleEscape;
            settings.onClosed -= BackFromSettings;
            settings.SetMenuActive(false);
        }

        //------------- Pause -------------\\
        public void HandleEscape()
        {
            if (Transitioning || endingScreen.activeSelf) return;
            if (confirmPanel.activeSelf) Cancel();
            else if (pausePanel.activeSelf) Resume();
            else ShowPause(resumeButton);
        }

        private void BlockGame()
        {
            if (backdrop.activeSelf) return;
            previousSelection = EventSystem.current.currentSelectedGameObject;
            wasInteractable = gameplay.interactable;
            gameplay.interactable = false;
            settings.SetMenuActive(true);
            backdrop.SetActive(true);
        }

        private void ShowPause(Button focus)
        {
            BlockGame();
            confirmPanel.SetActive(false);
            pausePanel.SetActive(true);
            RefreshText();
            focus.Select();
            UIAudio.Play(UISound.PanelOpen);
        }

        private void OpenSettings()
        {
            pausePanel.SetActive(false);
            settings.Open();
        }

        private void BackFromSettings()
        {
            if (backdrop.activeSelf && !endingScreen.activeSelf && !confirmPanel.activeSelf)
                ShowPause(settingsButton);
        }

        private void Resume()
        {
            UIAudio.Play(UISound.Back);
            Clear();
        }

        //------------- Confirmation -------------\\
        public void ShowFinalDoorConfirm(Action onConfirm)
        {
            if (!backdrop.activeSelf && !Transitioning) ShowConfirmation(onConfirm);
        }

        private void ShowConfirmation(Action doorAction)
        {
            BlockGame();
            finalDoorAction = doorAction;
            pausePanel.SetActive(false);
            confirmPanel.SetActive(true);
            RefreshText();
            noButton.Select();
            UIAudio.Play(UISound.PopupOpen);
        }

        private void Cancel()
        {
            if (Transitioning) return;
            if (finalDoorAction != null) Resume();
            else ShowPause(returnButton);
        }

        private void Confirm()
        {
            if (Transitioning) return;
            if (finalDoorAction != null) finalDoorAction();
            else ReturnToMenu();
        }

        private void ReturnToMenu()
        {
            if (!Transitioning) GameManager.Instance.ReturnToMainMenu();
        }

        //------------- Ending -------------\\
        public void ShowEndingScreen(bool good, int diseasedLetIn, int totalDiseased, bool forced = false)
        {
            BlockGame();
            finalDoorAction = null;
            goodEnding = good;
            if (bedroom != null) bedroom.color = good ? morningLight : coldLight;
            endingTitle.color = good ? goodColor : badColor;
            forcedEnding = forced;
            admitted = diseasedLetIn;
            total = totalDiseased;
            saveAttempted = false;
            pausePanel.SetActive(false);
            confirmPanel.SetActive(false);
            endingScreen.SetActive(true);
            if (SettingsMenu.IsOpen) settings.Close();
            RefreshText();
            mainMenuButton.Select();
        }

        private void SavePlaytestData()
        {
            saveAttempted = true;
            if (!PlaytestRecorder.Save(out savedFolder)) savedFolder = null;
            RefreshText();
        }

        private void RefreshText()
        {
            if (pausePanel.activeSelf)
            {
                var days = GameManager.Instance.dayManager;
                var day = days.currentDay != null ? days.currentDay : days.days[0];
                dayLabel.text = Loc.Format("DAY {0}", day.dayNumber);
            }
            if (confirmPanel.activeSelf)
            {
                var final = finalDoorAction != null;
                question.text = Loc.T(final ? "Are you sure?" : "Return to the main menu?");
                explanation.text = Loc.T(final ? "There is no turning back." :
                    "If you continue later, this day will start over.");
            }
            if (!endingScreen.activeSelf) return;
            endingTitle.text = Loc.T(goodEnding ? "Good Ending" : "Bad Ending");
            outcome.text = Loc.T(goodEnding ? "The truth got out. The quarantine lie fell apart." :
                "The gates were sealed. The town went silent.");
            summary.text = forcedEnding ? Loc.T("(Ending forced from dev console)") :
                Loc.Format("You let {0} of the {1} diseased people in.", admitted, total);
            saveStatus.text = !saveAttempted ? string.Empty : savedFolder != null
                ? Loc.Format("Data saved to:\n{0}", savedFolder)
                : Loc.T("The data could not be saved.");
        }

        public void Clear()
        {
            if (!backdrop.activeSelf) return;
            finalDoorAction = null;
            gameplay.interactable = wasInteractable;
            backdrop.SetActive(false);
            pausePanel.SetActive(false);
            confirmPanel.SetActive(false);
            endingScreen.SetActive(false);
            if (SettingsMenu.IsOpen) settings.Close();
            settings.SetMenuActive(false);
            EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy
                ? previousSelection : null);
            previousSelection = null;
        }
    }
}
