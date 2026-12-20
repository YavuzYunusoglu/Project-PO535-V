using System;
using System.Collections.Generic;
using DialogueSystem;
using UnityEngine;

namespace Localization
{
    // The game ships in two languages: English (source) and Turkish.
    // Texts are written in English (assets, inspector fields, code) and looked up here by that English text.
    // Turkish versions live in Resources/Localization/Turkish.json. Dialogue lines and choices are the exception:
    // their Turkish is stored in the dialogue nodes themselves (graph editor language menu).
    // The current language is shared with the dialogue system, so both always switch together.
    public static class Loc
    {
        public const string English = "en";
        public const string Turkish = "tr";
        private const string TablePath = "Localization/Turkish";

        private static Dictionary<string, string> turkish;
        private static HashSet<string> reportedMissing;

        public static event Action onLanguageChanged;

        public static string Language => DialogueLocalization.CurrentLanguage;
        public static bool IsTurkish => DialogueTranslations.SameLanguage(Language, Turkish);

        //------------- Setup -------------\\
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            turkish = null;
            reportedMissing = null;
            onLanguageChanged = null;
        }

        // After SubsystemRegistration, where the dialogue system clears its own event.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            DialogueLocalization.LanguageChanged += _ => onLanguageChanged?.Invoke();
        }

        //------------- Public -------------\\
        public static void SetLanguage(string code) => DialogueLocalization.SetLanguage(code);

        // English text in the current language. Unknown texts are returned as they are.
        public static string T(string source)
        {
            if (string.IsNullOrEmpty(source) || !IsTurkish) return source;
            if (TryGetTurkish(source, out var text)) return text;
            ReportMissing(source);
            return source;
        }

        // Translates the format first, then fills it (e.g. Loc.Format("DAY {0}", 2)).
        public static string Format(string sourceFormat, params object[] args) => string.Format(T(sourceFormat), args);

        // True when the English text has a Turkish version.
        public static bool Has(string source) => TryGetTurkish(source, out _);

        //------------- Table -------------\\
        private static bool TryGetTurkish(string source, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(source)) return false;
            if (turkish == null) LoadTable();
            return turkish.TryGetValue(Normalize(source), out text);
        }

        private static void LoadTable()
        {
            turkish = new Dictionary<string, string>();
            var asset = Resources.Load<TextAsset>(TablePath);
            if (asset == null)
            {
                Debug.LogWarning($"[Loc] Resources/{TablePath}.json not found, Turkish texts are missing.");
                return;
            }

            var table = JsonUtility.FromJson<Table>(asset.text);
            if (table?.entries == null) return;
            foreach (var entry in table.entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.en) || string.IsNullOrEmpty(entry.tr)) continue;
                turkish[Normalize(entry.en)] = entry.tr;
            }
        }

        // Inspector text areas may carry \r\n or stray spaces at the ends.
        private static string Normalize(string text) => text.Replace("\r\n", "\n").Trim();

        // Logged once per text, only in the editor, so missing translations are easy to spot while playing in Turkish.
        private static void ReportMissing(string source)
        {
            if (!Application.isEditor || !HasLetters(source)) return;
            reportedMissing ??= new HashSet<string>();
            if (reportedMissing.Add(source))
                Debug.LogWarning($"[Loc] Missing Turkish text for: \"{source}\" (add it to Resources/{TablePath}.json)");
        }

        private static bool HasLetters(string text)
        {
            foreach (var c in text)
                if (char.IsLetter(c)) return true;
            return false;
        }

        [Serializable]
        private class Table
        {
            public List<Entry> entries = new();
        }

        [Serializable]
        private class Entry
        {
            public string en;
            public string tr;
        }
    }
}
