using System.Collections.Generic;
using System.Text;
using Day;
using TMPro;
using UnityEngine;

namespace Book
{
    public class RuleBook : MonoBehaviour
    {
        //------------- Refs -------------\\
        [SerializeField]
        private TextMeshProUGUI leftPage;
        [SerializeField]
        private TextMeshProUGUI rightPage;
        [SerializeField]
        private PopupDocument document;
        [SerializeField]
        private float nudgeDelay = 0.8f;

        private const string RuleSeparator = "\n\n";

        //------------- Core Code -------------\\
        public void ShowRules(List<Rule> rules)
        {
            var blocks = new List<string>();
            foreach (var rule in rules)
            {
                if (rule == null) continue;
                blocks.Add($"<b>{rule.ruleName}</b>\n{rule.description}");
            }

            // Fill the left page rule by rule, a rule that doesn't fit moves to the right page as a whole.
            // So a header never stays alone at the bottom of the left page.
            var left = new StringBuilder();
            var index = 0;
            for (; index < blocks.Count; index++)
            {
                var candidate = left.Length == 0 ? blocks[index] : left + RuleSeparator + blocks[index];
                if (!Fits(leftPage, candidate)) break;
                left.Clear().Append(candidate);
            }

            if (left.Length == 0 && blocks.Count > 0)
            {
                // First rule alone is taller than a page, fall back to splitting it across pages.
                SetLinked(true);
                leftPage.text = string.Join(RuleSeparator, blocks);
                rightPage.text = string.Empty;
            }
            else
            {
                SetLinked(false);
                leftPage.text = left.ToString();
                rightPage.text = string.Join(RuleSeparator, blocks.GetRange(index, blocks.Count - index));
            }

            if (document != null) document.Nudge(nudgeDelay);
        }

        private void SetLinked(bool linked)
        {
            leftPage.linkedTextComponent = linked ? rightPage : null;
            leftPage.overflowMode = linked ? TextOverflowModes.Linked : TextOverflowModes.Truncate;
        }

        private static bool Fits(TextMeshProUGUI page, string text)
        {
            var rect = page.rectTransform.rect;
            var margin = page.margin; // x left, y top, z right, w bottom
            var width = rect.width - margin.x - margin.z;
            var height = rect.height - margin.y - margin.w;
            return page.GetPreferredValues(text, width, Mathf.Infinity).y <= height;
        }
    }
}
