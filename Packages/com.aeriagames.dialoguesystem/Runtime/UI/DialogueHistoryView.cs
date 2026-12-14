using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DialogueSystem
{
    // Scrollable log of the lines and picked choices.
    public class DialogueHistoryView : MonoBehaviour
    {
        [SerializeField]
        private GameObject panel;
        [SerializeField]
        private ScrollRect scrollRect;
        [SerializeField]
        private RectTransform content;
        [SerializeField]
        private TMP_Text entryPrefab;
        [SerializeField]
        private Button toggleButton;
        [SerializeField]
        private Button closeButton;

        [Header("Format")]
        [SerializeField]
        private string lineFormat = "<b>{0}:</b> {1}";
        [SerializeField]
        private string narratorFormat = "{0}";
        [SerializeField]
        private string choiceFormat = "<color=#8FC4FF>> {0}</color>";

        private readonly List<TMP_Text> entries = new();

        public bool IsOpen => panel != null && panel.activeSelf && (Transition == null || !Transition.IsHiding);

        private IPanelTransition Transition => panel != null ? panel.GetComponent<IPanelTransition>() : null;

        private void Awake()
        {
            if (toggleButton != null) toggleButton.onClick.AddListener(Toggle);
            if (closeButton != null) closeButton.onClick.AddListener(Hide);
            if (entryPrefab != null) entryPrefab.gameObject.SetActive(false);
            Hide();
        }

        public void SetAvailable(bool available)
        {
            if (toggleButton != null) toggleButton.gameObject.SetActive(available);
            if (!available) Hide();
        }

        public void AddLine(string speaker, string text, int maxEntries)
            => AddEntry(string.IsNullOrEmpty(speaker) ? string.Format(narratorFormat, text) : string.Format(lineFormat, speaker, text), maxEntries);

        public void AddChoice(string text, int maxEntries)
            => AddEntry(string.Format(choiceFormat, text), maxEntries);

        private void AddEntry(string text, int maxEntries)
        {
            if (entryPrefab == null || content == null) return;
            var entry = Instantiate(entryPrefab, content);
            entry.gameObject.SetActive(true);
            entry.text = text;
            entries.Add(entry);

            while (entries.Count > Mathf.Max(1, maxEntries))
            {
                Destroy(entries[0].gameObject);
                entries.RemoveAt(0);
            }

            if (IsOpen) ScrollToBottom();
        }

        public void Clear()
        {
            foreach (var entry in entries)
            {
                if (entry != null) Destroy(entry.gameObject);
            }
            entries.Clear();
        }

        public void Toggle()
        {
            if (IsOpen) Hide();
            else Show();
        }

        public void Show()
        {
            if (panel == null) return;
            var transition = Transition;
            if (transition != null && panel.activeSelf) transition.Show();
            else panel.SetActive(true);
            ScrollToBottom();
        }

        public void Hide()
        {
            if (panel == null) return;
            var transition = Transition;
            if (transition != null && panel.activeInHierarchy) transition.Hide();
            else panel.SetActive(false);
        }

        private void ScrollToBottom()
        {
            if (scrollRect == null) return;
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }
}
