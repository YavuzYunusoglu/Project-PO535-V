using System.Collections.Generic;
using Book;
using DialogueSystem;
using Localization;
using TMPro;
using UIFeedback;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameOptions
{
    // Settings window. Controls call the public Set... methods from their inspector events (OnValueChanged),
    // so the wiring can be changed by hand. This script only fills the controls and handles open / close.
    public class SettingsMenu : MonoBehaviour
    {
        //------------- Refs -------------\\
        [Tooltip("Shown / hidden object. Keep it inactive in the scene.")]
        [SerializeField]
        private GameObject window;

        [Header("Sounds")]
        [SerializeField]
        private Slider uiVolumeSlider;
        [SerializeField]
        private Slider effectVolumeSlider;
        [SerializeField]
        private Slider musicVolumeSlider;

        [Header("Graphics")]
        [SerializeField]
        private TMP_Dropdown resolutionDropdown;
        [SerializeField]
        private TMP_Dropdown fpsDropdown;
        [Tooltip("FPS limit options. 0 = unlimited.")]
        [SerializeField]
        private List<int> fpsOptions = new List<int> { 30, 60, 120, 144, 165, 240, 300, 0 };
        [SerializeField]
        private Toggle vSyncToggle;

        [Header("Gameplay & Accessibility")]
        [SerializeField]
        private Toggle autoSkipDialoguesToggle;
        [SerializeField]
        private Toggle reduceMotionToggle;
        [SerializeField]
        private Toggle showTutorialToggle;
        [Tooltip("Filled with the languages of the Dialogue Settings (English, Türkçe). Wired in code.")]
        [SerializeField]
        private TMP_Dropdown languageDropdown;

        [Header("Behaviour")]
        [SerializeField]
        private bool toggleWithEscape = true;
        [Tooltip("Stops game time while open.")]
        [SerializeField]
        private bool pauseGame = true;
        [SerializeField]
        private UISound openSound = UISound.None;

        public event System.Action onEscape;
        public event System.Action onClosed;
        public static bool IsOpen { get; private set; }
        public static bool MenuActive { get; private set; }
        // Also true on the frame it closed, so the same Esc press doesn't reach other UI.
        public static bool BlocksInput => IsOpen || MenuActive || closedFrame == Time.frameCount;

        private static int closedFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsOpen = false;
            MenuActive = false;
            closedFrame = -1;
        }

        private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
        private readonly List<string> languageCodes = new List<string>();
        private float previousTimeScale = 1f;
        private bool paused;
        private bool previousAudioPause;
        private bool unlockPending;

        //------------- Setup -------------\\
        private void Awake()
        {
            if (window != null) window.SetActive(false);
            BuildResolutionOptions();
            BuildFpsOptions();
            BuildLanguageOptions();
            if (languageDropdown != null) languageDropdown.onValueChanged.AddListener(SetLanguage);
            Loc.onLanguageChanged += OnLanguageChanged;
        }

        private void OnDestroy()
        {
            if (languageDropdown != null) languageDropdown.onValueChanged.RemoveListener(SetLanguage);
            Loc.onLanguageChanged -= OnLanguageChanged;
        }

        private void OnDisable()
        {
            IsOpen = false;
            SetMenuActive(false);
        }

        // Option texts made in code follow the language, the labels in the window do it themselves (LocalizedLabel).
        private void OnLanguageChanged()
        {
            BuildFpsOptions();
            RefreshControls();
        }

        private void Update()
        {
            if (!toggleWithEscape || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (Dev.DevConsole.BlocksInput) return; // Esc closes the dev console first.
            if (IsOpen)
            {
                // The input module cancels an expanded dropdown first.
                if (resolutionDropdown != null && resolutionDropdown.IsExpanded ||
                    fpsDropdown != null && fpsDropdown.IsExpanded ||
                    languageDropdown != null && languageDropdown.IsExpanded) return;
                Close();
                return;
            }
            if (closedFrame == Time.frameCount || PopupDocument.AnyOpen || PopupDocument.ClosedThisFrame || UIModalWindow.BlocksEscape) return;
            if (onEscape != null) onEscape();
            else Open();
        }

        // A submit that resumes the game must not advance a dialogue during the same Update.
        private void LateUpdate()
        {
            if (!unlockPending) return;
            unlockPending = false;
            DialogueView.InputLocked = Dev.DevConsole.BlocksInput;
        }

        //------------- Open / Close -------------\\
        public void Open()
        {
            if (window == null || IsOpen) return;
            RefreshControls();
            SetOpenState(true);
            UIAudio.Play(openSound);
            UIPanelAnimator.ShowPanel(window);
            if (MenuActive && uiVolumeSlider != null) uiVolumeSlider.Select();
        }

        public void Close()
        {
            if (window == null || !IsOpen) return;
            GameSettings.Save();
            SetOpenState(false);
            UIPanelAnimator.HidePanel(window);
            onClosed?.Invoke();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        private void SetOpenState(bool open)
        {
            IsOpen = open;
            UpdatePause();
        }

        public void SetMenuActive(bool active)
        {
            MenuActive = active;
            UpdatePause();
        }

        private void UpdatePause()
        {
            var open = IsOpen || MenuActive;
            if (!open) closedFrame = Time.frameCount;
            unlockPending = !open && isActiveAndEnabled;
            DialogueView.InputLocked = open || unlockPending || Dev.DevConsole.BlocksInput;

            if (!pauseGame) return;
            if (open && !paused)
            {
                previousTimeScale = Time.timeScale;
                previousAudioPause = AudioListener.pause;
                if (MenuActive) AudioListener.pause = true;
                Time.timeScale = 0f;
                paused = true;
            }
            else if (!open && paused)
            {
                Time.timeScale = previousTimeScale;
                AudioListener.pause = previousAudioPause;
                paused = false;
            }
        }

        //------------- Event Targets -------------\\
        public void SetUIVolume(float value) => GameSettings.SetUIVolume(value);
        public void SetEffectVolume(float value) => GameSettings.SetEffectVolume(value);
        public void SetMusicVolume(float value) => GameSettings.SetMusicVolume(value);

        public void SetResolution(int index)
        {
            if (index < 0 || index >= resolutions.Count) return;
            GameSettings.SetResolution(resolutions[index].x, resolutions[index].y);
        }

        public void SetFpsLimit(int index)
        {
            if (index < 0 || index >= fpsOptions.Count) return;
            GameSettings.SetFpsLimit(fpsOptions[index]);
        }

        public void SetVSync(bool on)
        {
            GameSettings.SetVSync(on);
            RefreshFpsDropdown();
        }

        public void SetAutoSkipDialogues(bool on) => GameSettings.SetAutoSkipDialogues(on);
        public void SetReduceMotion(bool on) => GameSettings.SetReduceMotion(on);
        public void SetShowTutorial(bool on) => GameSettings.SetShowTutorial(on);

        public void SetLanguage(int index)
        {
            if (index < 0 || index >= languageCodes.Count) return;
            Loc.SetLanguage(languageCodes[index]);
        }

        //------------- Controls -------------\\
        // Shows saved values without firing the events.
        private void RefreshControls()
        {
            if (uiVolumeSlider != null) uiVolumeSlider.SetValueWithoutNotify(GameSettings.UIVolume);
            if (effectVolumeSlider != null) effectVolumeSlider.SetValueWithoutNotify(GameSettings.EffectVolume);
            if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(GameSettings.MusicVolume);

            if (resolutionDropdown != null)
            {
                var index = resolutions.IndexOf(new Vector2Int(GameSettings.ResolutionWidth, GameSettings.ResolutionHeight));
                resolutionDropdown.SetValueWithoutNotify(index >= 0 ? index : resolutions.Count - 1);
            }

            RefreshFpsDropdown();

            if (vSyncToggle != null) vSyncToggle.SetIsOnWithoutNotify(GameSettings.VSync);
            if (autoSkipDialoguesToggle != null) autoSkipDialoguesToggle.SetIsOnWithoutNotify(GameSettings.AutoSkipDialogues);
            if (reduceMotionToggle != null) reduceMotionToggle.SetIsOnWithoutNotify(GameSettings.ReduceMotion);
            if (showTutorialToggle != null) showTutorialToggle.SetIsOnWithoutNotify(GameSettings.ShowTutorial);

            if (languageDropdown != null)
            {
                var index = languageCodes.FindIndex(code => DialogueTranslations.SameLanguage(code, Loc.Language));
                languageDropdown.SetValueWithoutNotify(Mathf.Max(0, index));
            }
        }

        // VSync locks the frame rate to the screen, so the box shows the refresh rate instead of the saved limit.
        private void RefreshFpsDropdown()
        {
            if (fpsDropdown == null) return;
            var index = fpsOptions.IndexOf(GameSettings.FpsLimit);
            fpsDropdown.SetValueWithoutNotify(index >= 0 ? index : fpsOptions.Count - 1);
            fpsDropdown.RefreshShownValue(); // Same value skips the refresh, this brings the option text back after VSync.
            fpsDropdown.interactable = !GameSettings.VSync;
            if (GameSettings.VSync && fpsDropdown.captionText != null)
                fpsDropdown.captionText.text = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value).ToString();
        }

        private void BuildResolutionOptions()
        {
            resolutions.Clear();
            foreach (var resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (!resolutions.Contains(size)) resolutions.Add(size); // Same size with other refresh rates.
            }
            if (resolutions.Count == 0) resolutions.Add(new Vector2Int(Screen.width, Screen.height));

            if (resolutionDropdown == null) return;
            var options = new List<string>();
            foreach (var size in resolutions) options.Add($"{size.x}x{size.y}");
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(options);
        }

        private void BuildFpsOptions()
        {
            if (fpsDropdown == null) return;
            var options = new List<string>();
            foreach (var fps in fpsOptions) options.Add(fps > 0 ? fps.ToString() : Loc.T("UNLIMITED"));
            fpsDropdown.ClearOptions();
            fpsDropdown.AddOptions(options);
        }

        // Each language is shown in its own name (English, Türkçe), so it is never translated.
        private void BuildLanguageOptions()
        {
            languageCodes.Clear();
            var names = new List<string>();
            foreach (var language in DialogueLocalization.Languages)
            {
                if (language == null || string.IsNullOrWhiteSpace(language.code)) continue;
                languageCodes.Add(language.code);
                names.Add(language.DisplayName);
            }
            if (languageDropdown == null) return;
            languageDropdown.ClearOptions();
            languageDropdown.AddOptions(names);
        }
    }
}
