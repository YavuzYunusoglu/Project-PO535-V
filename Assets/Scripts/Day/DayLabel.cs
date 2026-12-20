using Core;
using Localization;
using TMPro;
using UnityEngine;

namespace Day
{
    // Shows the current day number on a text (e.g. "DAY 2" on the home screen).
    // Before the door is clicked currentDay is empty, so the first day is shown.
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class DayLabel : MonoBehaviour
    {
        [Tooltip("{0} is replaced with the day number.")]
        [SerializeField] private string format = "DAY {0}";

        private TextMeshProUGUI label;
        private int shownDay = -1;

        private void Awake()
        {
            label = GetComponent<TextMeshProUGUI>();
        }

        private void OnEnable()
        {
            shownDay = -1;
            Refresh();
            Loc.onLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            Loc.onLanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged()
        {
            shownDay = -1;
            Refresh();
        }

        // Day can change while the label is visible (dev console), so it is checked every frame.
        private void Update()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (GameManager.Instance == null) return;
            var dayManager = GameManager.Instance.dayManager;
            var day = dayManager.currentDay != null ? dayManager.currentDay : dayManager.days.Count > 0 ? dayManager.days[0] : null;
            if (day == null || day.dayNumber == shownDay) return;

            shownDay = day.dayNumber;
            label.text = Loc.Format(format, shownDay);
        }
    }
}
