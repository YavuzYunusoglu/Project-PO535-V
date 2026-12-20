using System.Collections;
using System.Collections.Generic;
using Character;
using GameOptions;
using Inspect;
using Localization;
using TMPro;
using UIFeedback;
using UnityEngine;
using UnityEngine.UI;

namespace Book
{
    // Fills the case history document from the current character and the tests run on them.
    // Layout lives in the scene: each row is a CaseHistoryField, so it can be edited by hand.
    public class CaseHistoryView : MonoBehaviour
    {
        //------------- Refs -------------\\
        [SerializeField]
        private ScrollRect scrollRect;
        [SerializeField]
        private TMP_Text nameLabel;
        [SerializeField]
        private Image portraitImage;
        [Tooltip("Hidden when the character has no photo.")]
        [SerializeField]
        private GameObject portraitFrame;

        [Header("Examination Findings")]
        [Tooltip("Inactive row that is copied for every test result.")]
        [SerializeField]
        private CaseHistoryField findingTemplate;
        [Tooltip("Shown while no test has been performed.")]
        [SerializeField]
        private GameObject noFindingsLabel;

        [Header("New Finding Reveal")]
        [Tooltip("The document this view lives in. When it opens, unseen findings are scrolled to and highlighted.")]
        [SerializeField]
        private PopupDocument document;
        [SerializeField]
        private Color highlightColor = new Color32(0x9A, 0x4A, 0x2E, 0xFF);
        [SerializeField]
        private float highlightDuration = 1.6f;
        [SerializeField]
        private float revealDelay = 0.1f;
        [SerializeField]
        private float scrollDuration = 0.6f;

        [Header("Test Locked Rows")]
        [Tooltip("Test (testName) that unlocks the regular and recent medication rows.")]
        [SerializeField]
        private string medicationTest = "BloodTest";
        [Tooltip("Tests (testName) that all must run before the substance use row unlocks.")]
        [SerializeField]
        private string[] substanceTests = { "BloodTest", "UrineTest" };

        private readonly List<KeyValuePair<string, string>> findings = new();
        private readonly HashSet<string> testsRun = new();
        private readonly HashSet<CaseField> unseenUnlocks = new();
        private readonly List<CaseHistoryField> findingRows = new();
        private readonly HashSet<int> unseenFindings = new();
        private Coroutine reveal;
        private CaseHistoryField[] fields;
        private CharacterData character;

        //------------- Setup -------------\\
        private void Awake()
        {
            CacheFields();
            if (findingTemplate != null) findingTemplate.gameObject.SetActive(false);
            if (document != null) document.onOpened += OnDocumentOpened;
            Loc.onLanguageChanged += OnLanguageChanged;
        }

        private void OnDestroy()
        {
            if (document != null) document.onOpened -= OnDocumentOpened;
            Loc.onLanguageChanged -= OnLanguageChanged;
        }

        // Findings keep their English text, so the whole card can be shown again in the new language.
        private void OnLanguageChanged()
        {
            if (character == null) return;
            Refresh();
        }

        //------------- Core Code -------------\\
        public void Show(CharacterData data)
        {
            if (data != character)
            {
                findings.Clear();
                unseenFindings.Clear();
                testsRun.Clear();
                unseenUnlocks.Clear();
                StopReveal();
            }
            character = data;
            ShowPortrait();
            Refresh();
            ScrollToTop();
        }

        // Adds a test result once per character; running the same test again updates it.
        // Medication and substance rows stay locked until the tests that reveal them have run.
        public void AddFinding(TestData test, string result)
        {
            var wasMedicationOpen = IsMedicationUnlocked();
            var wasSubstanceOpen = IsSubstanceUnlocked();
            if (test != null && testsRun.Add(test.testName))
            {
                if (!wasMedicationOpen && IsMedicationUnlocked())
                {
                    unseenUnlocks.Add(CaseField.RegularMedication);
                    unseenUnlocks.Add(CaseField.RecentMedication);
                }
                if (!wasSubstanceOpen && IsSubstanceUnlocked())
                    unseenUnlocks.Add(CaseField.SubstanceUse);
                RefreshFields();
            }

            var testName = test != null ? test.DisplayName : string.Empty;
            var index = findings.FindIndex(f => f.Key == testName);
            var entry = new KeyValuePair<string, string>(testName, result);
            if (index >= 0)
            {
                findings[index] = entry;
            }
            else
            {
                index = findings.Count;
                findings.Add(entry);
            }
            unseenFindings.Add(index);
            RefreshFindings();
            RebuildLayout();
        }

        // Visible row that shows this field, null when hidden. Used by the tutorial spotlight.
        public RectTransform FindRow(CaseField field)
        {
            CacheFields();
            foreach (var row in fields)
                if (row != findingTemplate && row.Field == field && row.gameObject.activeInHierarchy)
                    return (RectTransform)row.transform;
            return null;
        }

        // Highlighter marks on the given fields, every other row unmarked. Empty clears them all.
        public void MarkRows(ICollection<CaseField> marked, Color color)
        {
            CacheFields();
            foreach (var row in fields)
                if (row != findingTemplate)
                    row.SetMarked(marked != null && marked.Contains(row.Field), color);
        }

        // Scrolls right away so the given rows are as centered as the content allows.
        public void ScrollTo(List<RectTransform> rows)
        {
            if (scrollRect == null || rows == null || rows.Count == 0) return;
            StopReveal();
            RebuildLayout();
            var content = scrollRect.content;
            var viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            var scrollable = content.rect.height - viewport.rect.height;
            if (scrollable <= 0f) return;

            var top = float.MinValue;
            var bottom = float.MaxValue;
            foreach (var row in rows)
            {
                var corners = new Vector3[4];
                row.GetWorldCorners(corners);
                top = Mathf.Max(top, content.InverseTransformPoint(corners[1]).y);
                bottom = Mathf.Min(bottom, content.InverseTransformPoint(corners[0]).y);
            }
            // Distance of the rows' middle from the content top, then the scroll that puts it mid viewport.
            var middleFromTop = content.rect.yMax - (top + bottom) * 0.5f;
            var offset = Mathf.Clamp(middleFromTop - viewport.rect.height * 0.5f, 0f, scrollable);
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 1f - offset / scrollable;
        }

        // Call once the player is free to look (e.g. the test result closed).
        // If the card is closed, the reveal waits until it is opened instead.
        public void RevealIfOpen()
        {
            if (unseenFindings.Count > 0 && (document == null || document.IsOpen))
                StartReveal();
        }

        private void OnDocumentOpened()
        {
            if (unseenFindings.Count > 0)
                StartReveal();
        }

        private void StartReveal()
        {
            StopReveal();
            if (isActiveAndEnabled)
                reveal = StartCoroutine(RevealRoutine());
        }

        private void StopReveal()
        {
            if (reveal != null) StopCoroutine(reveal);
            reveal = null;
        }

        // Scrolls down to the newest findings and highlights them.
        private IEnumerator RevealRoutine()
        {
            if (revealDelay > 0f)
                yield return new WaitForSecondsRealtime(revealDelay);

            RebuildLayout();
            foreach (var index in unseenFindings)
            {
                if (index < findingRows.Count)
                    findingRows[index].Highlight(highlightColor, highlightDuration);
            }
            unseenFindings.Clear();
            foreach (var row in fields)
            {
                if (row != findingTemplate && unseenUnlocks.Contains(row.Field))
                    row.Highlight(highlightColor, highlightDuration);
            }
            unseenUnlocks.Clear();

            if (scrollRect != null)
            {
                scrollRect.StopMovement();
                var start = scrollRect.verticalNormalizedPosition;
                var duration = GameSettings.ReduceMotion ? 0f : scrollDuration;
                for (var time = 0f; time < duration; time += UITween.DeltaTime)
                {
                    scrollRect.verticalNormalizedPosition = Mathf.Lerp(start, 0f, UITween.InOutCubic(time / duration));
                    yield return null;
                }
                scrollRect.verticalNormalizedPosition = 0f;
            }
            reveal = null;
        }

        private void Refresh()
        {
            CacheFields();
            if (nameLabel != null) nameLabel.text = character != null ? character.FullName : string.Empty;

            RefreshFields();
            RefreshFindings();
            RebuildLayout();
        }

        private void RefreshFields()
        {
            CacheFields();
            foreach (var field in fields)
            {
                if (field == findingTemplate || field.Field == CaseField.None) continue;
                if (character != null && IsLocked(field.Field))
                    field.SetBlank();
                else
                    field.Set(character != null ? GetValue(character, field.Field) : null);
            }
            HideEmptySections();
        }

        private void RefreshFindings()
        {
            if (noFindingsLabel != null) noFindingsLabel.SetActive(findings.Count == 0);
            if (findingTemplate == null) return;

            var parent = findingTemplate.transform.parent;
            while (findingRows.Count < findings.Count)
            {
                var row = Instantiate(findingTemplate, parent);
                row.name = $"Finding{findingRows.Count + 1}";
                findingRows.Add(row);
            }

            for (var i = 0; i < findingRows.Count; i++)
            {
                if (i < findings.Count)
                    findingRows[i].Set(Loc.T(findings[i].Key), Loc.T(findings[i].Value));
                else
                    findingRows[i].gameObject.SetActive(false);
            }
        }

        private static string GetValue(CharacterData c, CaseField field) => field switch
        {
            CaseField.ChronicIllness => Loc.T(c.chronicIllness),
            CaseField.Allergies => Loc.T(c.allergies),
            CaseField.SleepPattern => Loc.T(c.sleepPattern),
            CaseField.RegularMedication => Loc.T(c.regularMedication),
            CaseField.RecentMedication => Loc.T(c.recentMedication),
            CaseField.HeartCondition => Loc.T(c.heartCondition),
            CaseField.Age => c.age > 0 ? c.age.ToString() : null,
            CaseField.Weight => c.weight > 0 ? $"{c.weight} kg" : null,
            CaseField.Height => c.height > 0 ? $"{c.height} cm" : null,
            CaseField.Gender => Loc.T(c.gender),
            CaseField.Occupation => Loc.T(c.occupation),
            CaseField.SubstanceUse => Loc.T(c.substanceUse),
            _ => null
        };

        // Locked rows stay blank for every character, so they never hint at what a test will find.
        private bool IsLocked(CaseField field) => field switch
        {
            CaseField.RegularMedication or CaseField.RecentMedication => !IsMedicationUnlocked(),
            CaseField.SubstanceUse => !IsSubstanceUnlocked(),
            _ => false
        };

        private bool IsMedicationUnlocked() => string.IsNullOrEmpty(medicationTest) || testsRun.Contains(medicationTest);

        private bool IsSubstanceUnlocked()
        {
            foreach (var test in substanceTests)
                if (!string.IsNullOrEmpty(test) && !testsRun.Contains(test)) return false;
            return true;
        }

        private void ShowPortrait()
        {
            if (portraitImage == null) return;
            var sprite = character != null ? character.Portrait : null;
            portraitImage.sprite = sprite;
            portraitImage.enabled = sprite != null;
            if (portraitFrame != null) portraitFrame.SetActive(sprite != null);
        }

        private void ScrollToTop()
        {
            if (scrollRect == null) return;
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 1f;
        }

        //------------- Helpers -------------\\
        private void CacheFields()
        {
            if (fields == null && scrollRect != null)
                fields = scrollRect.content.GetComponentsInChildren<CaseHistoryField>(true);
            fields ??= new CaseHistoryField[0];
        }

        // A section (direct child of the content) is hidden when all of its rows hid themselves.
        private void HideEmptySections()
        {
            if (scrollRect == null) return;
            foreach (Transform section in scrollRect.content)
            {
                var rows = section.GetComponentsInChildren<CaseHistoryField>(true);
                if (rows.Length == 0 || System.Array.IndexOf(rows, findingTemplate) >= 0) continue;
                var anyVisible = false;
                foreach (var row in rows)
                    anyVisible |= row.gameObject.activeSelf;
                section.gameObject.SetActive(anyVisible);
            }
        }

        private void RebuildLayout()
        {
            if (scrollRect != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
        }
    }
}
