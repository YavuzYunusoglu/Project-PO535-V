using System;
using DialogueSystem;
using UnityEngine;

namespace GameOptions
{
    // Player settings. Saved in PlayerPrefs, read by the systems that use them (UIAudio, RadioManager, UI feedback...).
    public static class GameSettings
    {
        //------------- Keys -------------\\
        private const string UIVolumeKey = "settings.uiVolume";
        private const string EffectVolumeKey = "settings.effectVolume";
        private const string MusicVolumeKey = "settings.musicVolume";
        private const string ResolutionWidthKey = "settings.resolutionWidth";
        private const string ResolutionHeightKey = "settings.resolutionHeight";
        private const string FpsLimitKey = "settings.fpsLimit";
        private const string VSyncKey = "settings.vsync";
        private const string AutoSkipDialoguesKey = "settings.autoSkipDialogues";
        private const string ReduceMotionKey = "settings.reduceMotion";
        private const string ShowTutorialKey = "settings.showTutorial";

        //------------- Values -------------\\
        public static float UIVolume { get; private set; } = 1f;
        public static float EffectVolume { get; private set; } = 1f;
        public static float MusicVolume { get; private set; } = 1f;
        public static int ResolutionWidth { get; private set; }
        public static int ResolutionHeight { get; private set; }
        public static int FpsLimit { get; private set; } // 0 = unlimited
        public static bool VSync { get; private set; } = true;
        public static bool AutoSkipDialogues { get; private set; }
        public static bool ReduceMotion { get; private set; }
        // On for a new player, switched off once the tutorial is finished.
        public static bool ShowTutorial { get; private set; } = true;

        public static event Action onChanged;

        //------------- Setup -------------\\
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Load();
            ApplyGraphics(false);
            ApplyDialogue();
        }

        private static void Load()
        {
            UIVolume = PlayerPrefs.GetFloat(UIVolumeKey, 1f);
            EffectVolume = PlayerPrefs.GetFloat(EffectVolumeKey, 1f);
            MusicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 1f);
            ResolutionWidth = PlayerPrefs.GetInt(ResolutionWidthKey, Screen.currentResolution.width);
            ResolutionHeight = PlayerPrefs.GetInt(ResolutionHeightKey, Screen.currentResolution.height);
            FpsLimit = PlayerPrefs.GetInt(FpsLimitKey, 0);
            VSync = PlayerPrefs.GetInt(VSyncKey, 1) == 1;
            AutoSkipDialogues = PlayerPrefs.GetInt(AutoSkipDialoguesKey, 0) == 1;
            ReduceMotion = PlayerPrefs.GetInt(ReduceMotionKey, 0) == 1;
            ShowTutorial = PlayerPrefs.GetInt(ShowTutorialKey, 1) == 1;
        }

        public static void Save() => PlayerPrefs.Save();

        //------------- Setters -------------\\
        public static void SetUIVolume(float value)
        {
            UIVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(UIVolumeKey, UIVolume);
            onChanged?.Invoke();
        }

        public static void SetEffectVolume(float value)
        {
            EffectVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(EffectVolumeKey, EffectVolume);
            ApplyDialogue();
            onChanged?.Invoke();
        }

        public static void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
            onChanged?.Invoke();
        }

        public static void SetResolution(int width, int height)
        {
            ResolutionWidth = width;
            ResolutionHeight = height;
            PlayerPrefs.SetInt(ResolutionWidthKey, width);
            PlayerPrefs.SetInt(ResolutionHeightKey, height);
            ApplyGraphics(true);
            onChanged?.Invoke();
        }

        public static void SetFpsLimit(int fps)
        {
            FpsLimit = Mathf.Max(0, fps);
            PlayerPrefs.SetInt(FpsLimitKey, FpsLimit);
            ApplyGraphics(false);
            onChanged?.Invoke();
        }

        public static void SetVSync(bool on)
        {
            VSync = on;
            PlayerPrefs.SetInt(VSyncKey, on ? 1 : 0);
            ApplyGraphics(false);
            onChanged?.Invoke();
        }

        public static void SetAutoSkipDialogues(bool on)
        {
            AutoSkipDialogues = on;
            PlayerPrefs.SetInt(AutoSkipDialoguesKey, on ? 1 : 0);
            ApplyDialogue();
            onChanged?.Invoke();
        }

        public static void SetReduceMotion(bool on)
        {
            ReduceMotion = on;
            PlayerPrefs.SetInt(ReduceMotionKey, on ? 1 : 0);
            onChanged?.Invoke();
        }

        public static void SetShowTutorial(bool on)
        {
            ShowTutorial = on;
            PlayerPrefs.SetInt(ShowTutorialKey, on ? 1 : 0);
            onChanged?.Invoke();
        }

        //------------- Apply -------------\\
        private static void ApplyGraphics(bool applyResolution)
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            // targetFrameRate is ignored while VSync is on.
            Application.targetFrameRate = FpsLimit > 0 ? FpsLimit : -1;

            if (applyResolution && ResolutionWidth > 0 && ResolutionHeight > 0)
                Screen.SetResolution(ResolutionWidth, ResolutionHeight, Screen.fullScreenMode);
        }

        // The dialogue package can't see this class, so it gets the values pushed.
        private static void ApplyDialogue()
        {
            DialogueView.AutoAdvance = AutoSkipDialogues;
            DialogueAudio.VolumeScale = EffectVolume;
        }
    }
}
