using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace DialogueSystem.Editor
{
    //------------- Style Helpers -------------\\
    internal static class NodeStyle
    {
        public static readonly Color Start = new(0.18f, 0.45f, 0.25f);
        public static readonly Color Line = new(0.20f, 0.33f, 0.52f);
        public static readonly Color Choice = new(0.55f, 0.38f, 0.15f);
        public static readonly Color Action = new(0.42f, 0.25f, 0.52f);
        public static readonly Color Condition = new(0.15f, 0.45f, 0.48f);
        public static readonly Color End = new(0.55f, 0.20f, 0.20f);
        public static readonly Color Unknown = new(0.35f, 0.35f, 0.35f);
        public static readonly Color ErrorBorder = new(0.95f, 0.3f, 0.3f);
        public static readonly Color WarningBorder = new(0.95f, 0.75f, 0.2f);
        public static readonly Color LiveBorder = new(0.3f, 0.95f, 0.45f);

        public static void SetBorder(VisualElement node, Color? color)
        {
            var border = node.Q("node-border") ?? node;
            var width = color.HasValue ? 2f : 0f;
            var c = color ?? Color.clear;
            border.style.borderTopWidth = border.style.borderBottomWidth = border.style.borderLeftWidth = border.style.borderRightWidth = width;
            border.style.borderTopColor = border.style.borderBottomColor = border.style.borderLeftColor = border.style.borderRightColor = c;
        }

        public static TextField Field(string label, string value, bool multiline = false)
        {
            var field = new TextField(label) { value = value ?? string.Empty, multiline = multiline };
            field.labelElement.style.minWidth = 52;
            field.labelElement.style.width = 52;
            if (multiline)
            {
                field.style.whiteSpace = WhiteSpace.Normal;
                var input = field.Q(TextField.textInputUssName);
                if (input != null)
                {
                    input.style.whiteSpace = WhiteSpace.Normal;
                    input.style.minHeight = 48;
                }
            }
            return field;
        }

        public static readonly Color EventColor = new(1f, 0.85f, 0.4f);
        public static readonly Color TranslationColor = new(0.6f, 0.85f, 1f);

        // Shows the source text as a hint while translating.
        public static void SetHint(TextField field, string hint)
        {
            field.textEdition.placeholder = hint ?? string.Empty;
            field.textEdition.hidePlaceholderOnFocus = false;
        }

        public static Label Small(string text, Color color)
        {
            var label = new Label(text);
            label.style.fontSize = 10;
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginLeft = 4;
            label.style.marginRight = 4;
            return label;
        }
    }

    //------------- Start -------------\\
    public class StartNodeView : Node
    {
        public DialoguePort Output { get; }

        public StartNodeView(DialogueGraphView graphView, DialogueGraph graph)
        {
            title = "Start";
            viewDataKey = "__start";
            capabilities &= ~(Capabilities.Deletable | Capabilities.Copiable);
            titleContainer.style.backgroundColor = NodeStyle.Start;
            Output = DialoguePort.Create(graphView, Direction.Output, Port.Capacity.Single, 0);
            Output.portName = string.Empty;
            outputContainer.Add(Output);
            RefreshExpandedState();
            RefreshPorts();
            SetPosition(new Rect(graph.startNodePosition, Vector2.zero));
        }
    }

    //------------- Base -------------\\
    public abstract class DialogueNodeView : Node
    {
        public DialogueNode Data { get; }
        public DialoguePort InputPort { get; }
        public List<DialoguePort> Outputs { get; } = new();

        protected readonly DialogueGraphView graphView;
        private readonly Label issueLabel;

        protected virtual Color Accent => NodeStyle.Unknown;
        protected virtual string TitleText => Data.TypeName;
        protected virtual float Width => 280f;

        public static DialogueNodeView Create(DialogueNode node, DialogueGraphView graphView) => node switch
        {
            LineNode line => new LineNodeView(line, graphView),
            ChoiceNode choice => new ChoiceNodeView(choice, graphView),
            ActionNode action => new ActionNodeView(action, graphView),
            ConditionNode condition => new ConditionNodeView(condition, graphView),
            EndNode end => new EndNodeView(end, graphView),
            _ => new UnknownNodeView(node, graphView)
        };

        protected DialogueNodeView(DialogueNode node, DialogueGraphView _graphView)
        {
            Data = node;
            graphView = _graphView;
            viewDataKey = node.id;
            title = TitleText;
            tooltip = $"id: {node.id}";
            titleContainer.style.backgroundColor = Accent;
            style.width = Width;

            InputPort = DialoguePort.Create(graphView, Direction.Input, Port.Capacity.Multi);
            InputPort.portName = string.Empty;
            inputContainer.Add(InputPort);

            var body = new VisualElement();
            body.style.paddingLeft = body.style.paddingRight = 4;
            body.style.paddingTop = body.style.paddingBottom = 4;
            body.style.backgroundColor = new Color(0.22f, 0.22f, 0.22f, 0.95f);
            BuildBody(body);
            if (!string.IsNullOrEmpty(node.onEnterEventKey))
                body.Add(NodeStyle.Small($"⚡ on enter: {node.onEnterEventKey}{(node.waitForEnterEvent ? "  (waits)" : string.Empty)}", NodeStyle.EventColor));
            extensionContainer.Add(body);

            BuildOutputs();

            issueLabel = NodeStyle.Small(string.Empty, NodeStyle.ErrorBorder);
            issueLabel.style.display = DisplayStyle.None;
            extensionContainer.Add(issueLabel);

            RefreshExpandedState();
            RefreshPorts();
            SetPosition(new Rect(node.editorPosition, Vector2.zero));
        }

        protected virtual void BuildBody(VisualElement body) { }

        protected virtual void BuildOutputs()
        {
            for (var i = 0; i < Data.OutputCount; i++)
                AddOutput(i, Data.GetOutputLabel(i));
        }

        protected DialoguePort AddOutput(int index, string label)
        {
            var port = DialoguePort.Create(graphView, Direction.Output, Port.Capacity.Single, index);
            port.portName = label;
            outputContainer.Add(port);
            Outputs.Add(port);
            return port;
        }

        // Applies a data change made from this node with undo support.
        protected void Edit(string undoName, Action change)
        {
            graphView.RecordUndo(undoName);
            change();
            graphView.NotifyNodeChanged(this);
        }

        // Updates the fields after the data changed elsewhere (inspector). False = needs a rebuild.
        public virtual bool RefreshFields() => true;

        public void SetIssues(List<DialogueIssue> issues)
        {
            if (issues == null || issues.Count == 0)
            {
                issueLabel.style.display = DisplayStyle.None;
                NodeStyle.SetBorder(this, null);
                return;
            }
            var hasError = issues.Any(i => i.severity == IssueSeverity.Error);
            issueLabel.text = string.Join("\n", issues.Select(i => (i.severity == IssueSeverity.Error ? "✖ " : "⚠ ") + i.message));
            issueLabel.style.color = hasError ? NodeStyle.ErrorBorder : NodeStyle.WarningBorder;
            issueLabel.style.display = DisplayStyle.Flex;
            NodeStyle.SetBorder(this, hasError ? NodeStyle.ErrorBorder : NodeStyle.WarningBorder);
        }

        public void SetLive(bool live)
        {
            if (live) NodeStyle.SetBorder(this, NodeStyle.LiveBorder);
        }
    }

    //------------- Line -------------\\
    public class LineNodeView : DialogueNodeView
    {
        private LineNode Line => (LineNode)Data;
        private TextField speakerField;
        private TextField textField;

        protected override Color Accent => NodeStyle.Line;
        protected override string TitleText => "Line";

        public LineNodeView(LineNode node, DialogueGraphView graphView) : base(node, graphView) { }

        protected override void BuildBody(VisualElement body)
        {
            speakerField = NodeStyle.Field("Speaker", Line.speaker);
            speakerField.RegisterValueChangedCallback(e => Edit("Edit Speaker", () => Line.speaker = e.newValue));
            body.Add(speakerField);

            if (graphView.IsTranslating)
            {
                var language = graphView.EditLanguage;
                var translation = DialogueTranslations.Find(Line.translations, language);
                textField = NodeStyle.Field(language, translation?.text, true);
                textField.labelElement.style.color = NodeStyle.TranslationColor;
                textField.tooltip = $"Source: {Line.text}";
                NodeStyle.SetHint(textField, Line.text);
                textField.RegisterValueChangedCallback(e => Edit("Edit Translation", () => DialogueTranslations.Set(Line.translations, language, e.newValue, Line.text)));
                body.Add(textField);
                if (DialogueTranslations.IsOutdated(translation, Line.text))
                    body.Add(NodeStyle.Small("⚠ Source text changed after this translation.", NodeStyle.WarningBorder));
            }
            else
            {
                textField = NodeStyle.Field("Text", Line.text, true);
                textField.RegisterValueChangedCallback(e => Edit("Edit Line", () => Line.text = e.newValue));
                body.Add(textField);
            }

            var extras = new List<string>();
            if (!string.IsNullOrEmpty(Line.emotion)) extras.Add($"emotion: {Line.emotion}");
            if (Line.voiceClip != null) extras.Add($"voice: {Line.voiceClip.name}");
            if (extras.Count > 0) body.Add(NodeStyle.Small(string.Join("  •  ", extras), new Color(0.7f, 0.8f, 1f)));
        }

        protected override void BuildOutputs()
        {
            var port = AddOutput(0, "Next");
            port.tooltip = "Empty = dialogue ends after this line.";
        }

        public override bool RefreshFields()
        {
            speakerField.SetValueWithoutNotify(Line.speaker ?? string.Empty);
            if (graphView.IsTranslating) return false;
            textField.SetValueWithoutNotify(Line.text ?? string.Empty);
            return true;
        }
    }

    //------------- Choice -------------\\
    public class ChoiceNodeView : DialogueNodeView
    {
        private ChoiceNode Choice => (ChoiceNode)Data;
        private readonly List<TextField> optionFields = new();
        private IntegerField limitField;
        private int builtOptionCount;

        protected override Color Accent => NodeStyle.Choice;
        protected override string TitleText => "Choice";
        protected override float Width => 330f;

        public ChoiceNodeView(ChoiceNode node, DialogueGraphView graphView) : base(node, graphView)
        {
            var addButton = new Button(() => graphView.AddChoiceOption(Choice)) { text = "+ Option", tooltip = "Add an option" };
            titleButtonContainer.Add(addButton);
        }

        protected override void BuildBody(VisualElement body)
        {
            limitField = new IntegerField("Answer limit") { value = Choice.maxTotalPicks, tooltip = "Total answers the player can pick here (exit options excluded). 0 = unlimited." };
            limitField.labelElement.style.minWidth = 90;
            limitField.RegisterValueChangedCallback(e => Edit("Edit Answer Limit", () => Choice.maxTotalPicks = Mathf.Max(0, e.newValue)));
            body.Add(limitField);
        }

        protected override void BuildOutputs()
        {
            optionFields.Clear();
            builtOptionCount = Choice.choices.Count;
            for (var i = 0; i < Choice.choices.Count; i++)
            {
                var index = i;
                var option = Choice.choices[i];
                var port = AddOutput(i, string.Empty);

                // Output ports are row-reverse: the first added child sits next to the connector.
                var remove = new Button(() => graphView.RemoveChoiceOption(Choice, index)) { text = "×", tooltip = "Remove option" };
                remove.style.width = 18;
                port.contentContainer.Add(remove);

                var badge = NodeStyle.Small(Badge(option), new Color(1f, 0.85f, 0.55f));
                badge.style.whiteSpace = WhiteSpace.NoWrap;
                if (!string.IsNullOrEmpty(option.eventKey))
                    badge.tooltip = $"Event: {option.eventKey}{(option.waitForEvent ? " (dialogue waits)" : string.Empty)}";
                port.contentContainer.Add(badge);

                TextField field;
                if (graphView.IsTranslating)
                {
                    var language = graphView.EditLanguage;
                    var translation = DialogueTranslations.Find(option.translations, language);
                    field = new TextField { value = translation?.text ?? string.Empty, tooltip = $"Source: {option.text}" };
                    NodeStyle.SetHint(field, option.text);
                    if (DialogueTranslations.IsOutdated(translation, option.text))
                        NodeStyle.SetBorder(field, NodeStyle.WarningBorder);
                    field.RegisterValueChangedCallback(e => Edit("Edit Translation", () =>
                    {
                        var target = Choice.choices[index];
                        DialogueTranslations.Set(target.translations, language, e.newValue, target.text);
                    }));
                }
                else
                {
                    field = new TextField { value = option.text ?? string.Empty };
                    field.RegisterValueChangedCallback(e => Edit("Edit Option", () => Choice.choices[index].text = e.newValue));
                }
                field.style.flexGrow = 1;
                field.style.width = 190;
                port.contentContainer.Add(field);
                optionFields.Add(field);
            }

            var limit = AddOutput(Choice.LimitOutputIndex, "Limit / Empty");
            limit.tooltip = "Used when the answer limit is reached or no option is available. Empty ends the dialogue.";
            limit.portColor = new Color(0.9f, 0.5f, 0.3f);
        }

        private static string Badge(ChoiceOption option)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(option.eventKey)) parts.Add(option.waitForEvent ? "⚡⏸" : "⚡");
            if (option.isExit) parts.Add("exit");
            if (option.maxPicks > 0) parts.Add($"×{option.maxPicks}");
            if (!string.IsNullOrWhiteSpace(option.condition)) parts.Add("if");
            return string.Join(" ", parts);
        }

        public override bool RefreshFields()
        {
            if (builtOptionCount != Choice.choices.Count) return false;
            for (var i = 0; i < optionFields.Count; i++)
                optionFields[i].SetValueWithoutNotify(Choice.choices[i].text ?? string.Empty);
            limitField.SetValueWithoutNotify(Choice.maxTotalPicks);
            // Badges / options detail changed: cheap enough to rebuild.
            return false;
        }
    }

    //------------- Action -------------\\
    public class ActionNodeView : DialogueNodeView
    {
        private ActionNode Action => (ActionNode)Data;
        private VisualElement list;

        protected override Color Accent => NodeStyle.Action;
        protected override string TitleText => "Action";

        public ActionNodeView(ActionNode node, DialogueGraphView graphView) : base(node, graphView) { }

        protected override void BuildBody(VisualElement body)
        {
            list = new VisualElement();
            body.Add(list);
            FillList();
        }

        private void FillList()
        {
            list.Clear();
            if (Action.actions.Count == 0)
                list.Add(NodeStyle.Small("No actions. Add them in the inspector.", Color.gray));
            foreach (var action in Action.actions)
            {
                var label = new Label(action.ToString());
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
                label.style.whiteSpace = WhiteSpace.Normal;
                list.Add(label);
            }
        }

        public override bool RefreshFields()
        {
            FillList();
            return true;
        }
    }

    //------------- Condition -------------\\
    public class ConditionNodeView : DialogueNodeView
    {
        private ConditionNode Condition => (ConditionNode)Data;
        private TextField conditionField;

        protected override Color Accent => NodeStyle.Condition;
        protected override string TitleText => "Condition";

        public ConditionNodeView(ConditionNode node, DialogueGraphView graphView) : base(node, graphView) { }

        protected override void BuildBody(VisualElement body)
        {
            conditionField = NodeStyle.Field("If", Condition.condition);
            conditionField.tooltip = "Example: status == \"Government\" && trust > 2";
            conditionField.RegisterValueChangedCallback(e => Edit("Edit Condition", () => Condition.condition = e.newValue));
            body.Add(conditionField);
        }

        protected override void BuildOutputs()
        {
            AddOutput(0, "True").portColor = new Color(0.4f, 0.9f, 0.4f);
            AddOutput(1, "False").portColor = new Color(0.95f, 0.4f, 0.4f);
        }

        public override bool RefreshFields()
        {
            conditionField.SetValueWithoutNotify(Condition.condition ?? string.Empty);
            return true;
        }
    }

    //------------- End -------------\\
    public class EndNodeView : DialogueNodeView
    {
        private EndNode End => (EndNode)Data;
        private TextField resultField;

        protected override Color Accent => NodeStyle.End;
        protected override string TitleText => "End";
        protected override float Width => 230f;

        public EndNodeView(EndNode node, DialogueGraphView graphView) : base(node, graphView) { }

        protected override void BuildBody(VisualElement body)
        {
            resultField = NodeStyle.Field("Result", End.result);
            resultField.tooltip = "Bind this key on the DialogueRunner (like Button OnClick).";
            resultField.RegisterValueChangedCallback(e => Edit("Edit Result", () => End.result = e.newValue));
            body.Add(resultField);
        }

        public override bool RefreshFields()
        {
            resultField.SetValueWithoutNotify(End.result ?? string.Empty);
            return true;
        }
    }

    //------------- Unknown -------------\\
    public class UnknownNodeView : DialogueNodeView
    {
        protected override string TitleText => $"Unknown: {Data.TypeName}";

        public UnknownNodeView(DialogueNode node, DialogueGraphView graphView) : base(node, graphView) { }

        protected override void BuildBody(VisualElement body)
            => body.Add(NodeStyle.Small("Not supported by this add-on. Kept as-is for export and skipped at runtime.", Color.gray));
    }
}
