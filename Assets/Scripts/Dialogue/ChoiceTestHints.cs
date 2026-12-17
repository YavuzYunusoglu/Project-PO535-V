using System.Collections;
using System.Collections.Generic;
using DialogueSystem;
using Inspect;
using TMPro;
using UnityEngine;

namespace Dialogue
{
    // Shows what a test examines when the player hovers a dialogue choice that runs it.
    public class ChoiceTestHints : MonoBehaviour
    {
        //------------- Refs -------------\\
        [Tooltip("Empty uses DialogueRunner.Main.")]
        [SerializeField]
        private DialogueRunner runner;
        [Tooltip("Parent the dialogue view spawns choice buttons into.")]
        [SerializeField]
        private RectTransform choiceContainer;
        [Tooltip("Tests with a dialogue event key and reference text.")]
        [SerializeField]
        private List<TestData> tests = new();

        [Header("Tooltip")]
        [Tooltip("The tooltip panel. Its width is kept, its height follows the text.")]
        [SerializeField]
        private RectTransform tooltip;
        [Tooltip("Fades the tooltip. Added to the panel if empty.")]
        [SerializeField]
        private CanvasGroup tooltipGroup;
        [Tooltip("Text inside the panel. Its offsets from the panel are the padding.")]
        [SerializeField]
        private TMP_Text tooltipText;
        [SerializeField]
        private float gap = 8f;
        [SerializeField]
        private float fadeDuration = 0.12f;

        private DialogueRunner subscribed;
        private Coroutine attach;
        private ChoiceHintTarget owner;
        private float targetAlpha;

        private DialogueRunner Runner => runner != null ? runner : DialogueRunner.Main;

        //------------- Setup -------------\
        private void Awake()
        {
            if (tooltip == null) return;
            if (tooltipGroup == null) tooltipGroup = tooltip.GetComponent<CanvasGroup>();
            if (tooltipGroup == null) tooltipGroup = tooltip.gameObject.AddComponent<CanvasGroup>();
            // Visible in the editor for layout work, hidden until a choice is hovered.
            tooltipGroup.alpha = 0f;
            tooltipGroup.blocksRaycasts = false;
            tooltipGroup.interactable = false;
        }

        //------------- Events Setup -------------\\
        // Start, not OnEnable: DialogueRunner.Main is set in the runner's own Awake/OnEnable.
        private void Start()
        {
            subscribed = Runner;
            if (subscribed == null)
            {
                Debug.LogWarning("[ChoiceTestHints] No DialogueRunner found.", this);
                return;
            }
            subscribed.OnChoices += OnChoices;
            subscribed.OnChoiceSelected += OnChoiceSelected;
            subscribed.OnDialogueEnded += OnDialogueEnded;
        }

        private void OnDestroy()
        {
            if (subscribed == null) return;
            subscribed.OnChoices -= OnChoices;
            subscribed.OnChoiceSelected -= OnChoiceSelected;
            subscribed.OnDialogueEnded -= OnDialogueEnded;
        }

        private void OnChoices(DialogueChoiceSet set)
        {
            Hide(null);
            // Read the node now, the processor moves on once a choice is picked.
            var node = subscribed.Processor.CurrentNode as ChoiceNode;
            if (node == null || choiceContainer == null) return;
            if (attach != null) StopCoroutine(attach);
            attach = StartCoroutine(Attach(set, node));
        }

        private void OnChoiceSelected(DialogueChoice choice) => Hide(null);
        private void OnDialogueEnded(DialogueGraph graph, string result) => Hide(null);

        // Waits a frame so the old buttons are destroyed and only this set's buttons remain, in order.
        private IEnumerator Attach(DialogueChoiceSet set, ChoiceNode node)
        {
            yield return null;
            attach = null;

            var buttons = choiceContainer.GetComponentsInChildren<ChoiceButton>();
            for (var i = 0; i < buttons.Length && i < set.choices.Count; i++)
            {
                var optionIndex = set.choices[i].optionIndex;
                if (optionIndex < 0 || optionIndex >= node.choices.Count) continue;
                var test = FindTest(node.choices[optionIndex].eventKey);
                if (test == null) continue;

                var target = buttons[i].GetComponent<ChoiceHintTarget>();
                if (target == null) target = buttons[i].gameObject.AddComponent<ChoiceHintTarget>();
                target.Bind(this, test);
            }
        }

        private TestData FindTest(string eventKey)
        {
            if (string.IsNullOrEmpty(eventKey)) return null;
            foreach (var test in tests)
                if (test != null && test.HasReference && test.MatchesEvent(eventKey))
                    return test;
            return null;
        }

        //------------- Tooltip -------------\\
        public void Show(ChoiceHintTarget target, TestData test)
        {
            if (tooltip == null || tooltipText == null) return;
            owner = target;
            if (!tooltip.gameObject.activeSelf) tooltip.gameObject.SetActive(true);

            tooltipText.text = HintText(test);
            // Panel height = text height + the text's vertical offsets inside the panel.
            var textRect = tooltipText.rectTransform;
            var verticalPadding = tooltip.rect.height - textRect.rect.height;
            var height = tooltipText.GetPreferredValues(tooltipText.text, textRect.rect.width, Mathf.Infinity).y + verticalPadding;
            tooltip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            tooltip.SetAsLastSibling();
            Place((RectTransform)target.transform);
            targetAlpha = 1f;
        }

        public void Hide(ChoiceHintTarget target)
        {
            // A late exit from the old button must not hide the new one's hint.
            if (target != null && target != owner) return;
            owner = null;
            targetAlpha = 0f;
        }

        private void Update()
        {
            if (tooltipGroup == null) return;
            tooltipGroup.alpha = Mathf.MoveTowards(tooltipGroup.alpha, targetAlpha, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeDuration));
            if (owner != null && !owner.isActiveAndEnabled) Hide(owner);
        }

        private string HintText(TestData test)
        {
            var text = $"<b>{test.DisplayName}</b>";
            if (!string.IsNullOrEmpty(test.revealedData))
                text += $"\n<size=90%>{test.revealedData}</size>";
            return text;
        }

        // Left of the hovered choice (choices sit on the right), above it if there is no room, kept inside the parent.
        private void Place(RectTransform choice)
        {
            var area = (RectTransform)tooltip.parent;
            var corners = new Vector3[4];
            choice.GetWorldCorners(corners); // 0 bottom left, 1 top left, 2 top right, 3 bottom right
            var leftEdge = (Vector2)area.InverseTransformPoint((corners[0] + corners[1]) * 0.5f);
            var top = (Vector2)area.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);

            var rect = area.rect;
            var size = tooltip.rect.size;
            // Bottom left corner of the tooltip in the parent's space.
            Vector2 corner;
            if (leftEdge.x - gap - size.x >= rect.xMin)
                corner = new Vector2(leftEdge.x - gap - size.x, leftEdge.y - size.y * 0.5f);
            else
                corner = new Vector2(top.x - size.x * 0.5f, top.y + gap);
            corner.x = Mathf.Clamp(corner.x, rect.xMin, rect.xMax - size.x);
            corner.y = Mathf.Clamp(corner.y, rect.yMin, rect.yMax - size.y);
            tooltip.localPosition = corner + Vector2.Scale(tooltip.pivot, size); // Works with any pivot.
        }
    }
}
