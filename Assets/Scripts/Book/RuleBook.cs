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

        //------------- Setup -------------\\
        private void Awake()
        {
            leftPage.overflowMode = TextOverflowModes.Linked;
            leftPage.linkedTextComponent = rightPage;
        }

        //------------- Core Code -------------\\
        public void ShowRules(List<Rule> rules)
        {
            var text = new StringBuilder();
            foreach (var rule in rules)
            {
                if (rule == null) continue;
                text.Append("<b>").Append(rule.ruleName).Append("</b>\n");
                text.Append(rule.description).Append("\n\n");
            }
            leftPage.text = text.ToString().TrimEnd();
            if (document != null) document.Nudge(nudgeDelay);
        }
    }
}
