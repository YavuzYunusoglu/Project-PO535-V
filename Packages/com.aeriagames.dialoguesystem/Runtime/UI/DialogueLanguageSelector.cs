using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DialogueSystem
{
    // Lets the player pick the dialogue language. Use it with a TMP_Dropdown, or call SetLanguage / NextLanguage from buttons.
    public class DialogueLanguageSelector : MonoBehaviour
    {
        [Tooltip("Optional. Filled with the languages of the Dialogue Settings.")]
        [SerializeField]
        private TMP_Dropdown dropdown;

        private readonly List<string> codes = new();

        private void OnEnable()
        {
            Fill();
            DialogueLocalization.LanguageChanged += HandleLanguageChanged;
            if (dropdown != null) dropdown.onValueChanged.AddListener(HandleDropdownChanged);
        }

        private void OnDisable()
        {
            DialogueLocalization.LanguageChanged -= HandleLanguageChanged;
            if (dropdown != null) dropdown.onValueChanged.RemoveListener(HandleDropdownChanged);
        }

        //------------- Public -------------\\
        public void SetLanguage(string code) => DialogueLocalization.SetLanguage(code);

        public void NextLanguage()
        {
            var languages = DialogueLocalization.Languages;
            if (languages.Count == 0) return;
            var index = IndexOf(DialogueLocalization.CurrentLanguage);
            DialogueLocalization.SetLanguage(languages[(index + 1) % languages.Count].code);
        }

        //------------- Dropdown -------------\\
        private void Fill()
        {
            codes.Clear();
            var names = new List<string>();
            foreach (var language in DialogueLocalization.Languages)
            {
                if (language == null || string.IsNullOrWhiteSpace(language.code)) continue;
                codes.Add(language.code);
                names.Add(language.DisplayName);
            }
            if (dropdown == null) return;
            dropdown.ClearOptions();
            dropdown.AddOptions(names);
            dropdown.SetValueWithoutNotify(Mathf.Max(0, IndexOf(DialogueLocalization.CurrentLanguage)));
        }

        private void HandleDropdownChanged(int index)
        {
            if (index >= 0 && index < codes.Count) DialogueLocalization.SetLanguage(codes[index]);
        }

        private void HandleLanguageChanged(string language)
        {
            if (dropdown != null) dropdown.SetValueWithoutNotify(Mathf.Max(0, IndexOf(language)));
        }

        private int IndexOf(string code)
        {
            var languages = DialogueLocalization.Languages;
            for (var i = 0; i < languages.Count; i++)
            {
                if (languages[i] != null && DialogueTranslations.SameLanguage(languages[i].code, code)) return i;
            }
            return -1;
        }
    }
}
