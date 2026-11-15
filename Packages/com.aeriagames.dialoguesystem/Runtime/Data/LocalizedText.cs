using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    // Translation of a text into one language. The original text is the node's own text (source language).
    [Serializable]
    public class LocalizedText
    {
        [Tooltip("Language code, e.g. en, tr, de.")]
        public string language;
        [TextArea(1, 6)]
        public string text;
        [Tooltip("Source text when this translation was written. If the source changes, the translation is marked as outdated.")]
        public string sourceText;
    }

    public static class DialogueTranslations
    {
        public static bool SameLanguage(string a, string b)
            => string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);

        public static LocalizedText Find(List<LocalizedText> translations, string language)
        {
            if (translations == null || string.IsNullOrEmpty(language)) return null;
            return translations.Find(t => t != null && SameLanguage(t.language, language));
        }

        // Translation for the language, or the source text when there is none.
        public static string Resolve(List<LocalizedText> translations, string sourceText, string language)
        {
            var translation = Find(translations, language);
            return translation != null && !string.IsNullOrEmpty(translation.text) ? translation.text : sourceText;
        }

        // Empty text removes the translation.
        public static void Set(List<LocalizedText> translations, string language, string text, string sourceText)
        {
            if (translations == null || string.IsNullOrEmpty(language)) return;
            var translation = Find(translations, language);
            if (string.IsNullOrEmpty(text))
            {
                if (translation != null) translations.Remove(translation);
                return;
            }
            if (translation == null)
            {
                translation = new LocalizedText { language = language };
                translations.Add(translation);
            }
            translation.text = text;
            translation.sourceText = sourceText;
        }

        public static bool IsOutdated(LocalizedText translation, string sourceText)
            => translation != null && !string.IsNullOrEmpty(translation.text) && (translation.sourceText ?? string.Empty) != (sourceText ?? string.Empty);

        public static List<LocalizedText> Copy(List<LocalizedText> translations)
        {
            var copy = new List<LocalizedText>();
            if (translations == null) return copy;
            foreach (var t in translations)
            {
                if (t != null) copy.Add(new LocalizedText { language = t.language, text = t.text, sourceText = t.sourceText });
            }
            return copy;
        }
    }
}
