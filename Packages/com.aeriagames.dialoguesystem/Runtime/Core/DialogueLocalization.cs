using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    // Current dialogue language of the game. Change it from an options menu with SetLanguage("en").
    public static class DialogueLocalization
    {
        public const string PlayerPrefsKey = "DialogueSystem.Language";

        private static string current;

        public static event Action<string> LanguageChanged;

        public static string CurrentLanguage
        {
            get
            {
                if (string.IsNullOrEmpty(current)) current = GetStartLanguage(DialogueSettings.Default);
                return current;
            }
            set => SetLanguage(value);
        }

        public static IReadOnlyList<DialogueLanguage> Languages => DialogueSettings.Default.languages;

        //------------- Change -------------\\
        public static void SetLanguage(string language)
        {
            if (string.IsNullOrWhiteSpace(language)) return;
            language = language.Trim();
            if (DialogueTranslations.SameLanguage(language, CurrentLanguage)) return;

            current = language;
            if (DialogueSettings.Default.rememberLanguage)
            {
                PlayerPrefs.SetString(PlayerPrefsKey, language);
                PlayerPrefs.Save();
            }
            LanguageChanged?.Invoke(language);
        }

        // Forgets the saved choice and goes back to the start language.
        public static void ResetLanguage()
        {
            PlayerPrefs.DeleteKey(PlayerPrefsKey);
            var language = GetStartLanguage(DialogueSettings.Default);
            var changed = !DialogueTranslations.SameLanguage(language, current);
            current = language;
            if (changed) LanguageChanged?.Invoke(language);
        }

        //------------- Start Language -------------\\
        // Saved choice, then system language (if listed), then the default language.
        public static string GetStartLanguage(DialogueSettings settings)
        {
            if (settings.rememberLanguage && PlayerPrefs.HasKey(PlayerPrefsKey))
            {
                var saved = PlayerPrefs.GetString(PlayerPrefsKey);
                if (!string.IsNullOrWhiteSpace(saved)) return saved;
            }
            if (settings.useSystemLanguage)
            {
                var system = SystemLanguageCode(Application.systemLanguage);
                if (system != null && settings.FindLanguage(system) != null) return system;
            }
            return string.IsNullOrWhiteSpace(settings.defaultLanguage) ? "en" : settings.defaultLanguage.Trim();
        }

        public static string SystemLanguageCode(SystemLanguage language) => language switch
        {
            SystemLanguage.English => "en",
            SystemLanguage.Turkish => "tr",
            SystemLanguage.German => "de",
            SystemLanguage.French => "fr",
            SystemLanguage.Spanish => "es",
            SystemLanguage.Italian => "it",
            SystemLanguage.Portuguese => "pt",
            SystemLanguage.Russian => "ru",
            SystemLanguage.Ukrainian => "uk",
            SystemLanguage.Polish => "pl",
            SystemLanguage.Dutch => "nl",
            SystemLanguage.Swedish => "sv",
            SystemLanguage.Norwegian => "no",
            SystemLanguage.Danish => "da",
            SystemLanguage.Finnish => "fi",
            SystemLanguage.Czech => "cs",
            SystemLanguage.Hungarian => "hu",
            SystemLanguage.Romanian => "ro",
            SystemLanguage.Greek => "el",
            SystemLanguage.Arabic => "ar",
            SystemLanguage.Hebrew => "he",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Korean => "ko",
            SystemLanguage.Chinese or SystemLanguage.ChineseSimplified => "zh",
            SystemLanguage.ChineseTraditional => "zh-Hant",
            SystemLanguage.Indonesian => "id",
            SystemLanguage.Vietnamese => "vi",
            SystemLanguage.Thai => "th",
            _ => null
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            current = null;
            LanguageChanged = null;
        }
    }
}
