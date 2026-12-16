using System.Collections.Generic;
using Character;
using TMPro;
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

        private readonly List<KeyValuePair<string, string>> findings = new();
        private readonly List<CaseHistoryField> findingRows = new();
        private CaseHistoryField[] fields;
        private CharacterData character;

        //------------- Setup -------------\\
        private void Awake()
        {
            CacheFields();
            if (findingTemplate != null) findingTemplate.gameObject.SetActive(false);
        }

        //------------- Core Code -------------\\
        public void Show(CharacterData data)
        {
            if (data != character)
                findings.Clear();
            character = data;
            ShowPortrait();
            Refresh();
            ScrollToTop();
        }

        // Adds a test result once per character; running the same test again updates it.
        public void AddFinding(string testName, string result)
        {
            var index = findings.FindIndex(f => f.Key == testName);
            var entry = new KeyValuePair<string, string>(testName, result);
            if (index >= 0)
                findings[index] = entry;
            else
                findings.Add(entry);
            RefreshFindings();
            RebuildLayout();
        }

        private void Refresh()
        {
            CacheFields();
            if (nameLabel != null) nameLabel.text = character != null ? character.FullName : string.Empty;

            foreach (var field in fields)
            {
                if (field == findingTemplate || field.Field == CaseField.None) continue;
                field.Set(character != null ? GetValue(character, field.Field) : null);
            }

            HideEmptySections();
            RefreshFindings();
            RebuildLayout();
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
                    findingRows[i].Set(findings[i].Key, findings[i].Value);
                else
                    findingRows[i].gameObject.SetActive(false);
            }
        }

        private static string GetValue(CharacterData c, CaseField field) => field switch
        {
            CaseField.ChronicIllness => c.chronicIllness,
            CaseField.Allergies => c.allergies,
            CaseField.SleepPattern => c.sleepPattern,
            CaseField.RegularMedication => c.regularMedication,
            CaseField.RecentMedication => c.recentMedication,
            CaseField.PastSurgeries => c.pastSurgeries,
            CaseField.HeartCondition => c.heartCondition,
            CaseField.Family => c.family,
            CaseField.FinancialStatus => c.financialStatus,
            CaseField.Age => c.age > 0 ? c.age.ToString() : null,
            CaseField.Weight => c.weight > 0 ? $"{c.weight} kg" : null,
            CaseField.Height => c.height > 0 ? $"{c.height} cm" : null,
            CaseField.Gender => c.gender,
            CaseField.Occupation => c.occupation,
            CaseField.SubstanceUse => c.substanceUse,
            _ => null
        };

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
