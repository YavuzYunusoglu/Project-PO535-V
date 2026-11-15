using System.Collections.Generic;
using System.Linq;
using DialogueSystem.Expressions;

namespace DialogueSystem.Editor
{
    public enum IssueSeverity
    {
        Warning,
        Error
    }

    public class DialogueIssue
    {
        public string nodeId; // Null for graph level issues.
        public IssueSeverity severity;
        public string message;

        public DialogueIssue(string _nodeId, IssueSeverity _severity, string _message)
        {
            nodeId = _nodeId;
            severity = _severity;
            message = _message;
        }
    }

    // Finds broken links, unreachable nodes, bad expressions and unknown variables.
    public static class DialogueGraphValidator
    {
        private static readonly string[] validOps = { "=", "+=", "-=", "*=", "/=" };

        public static List<DialogueIssue> Validate(DialogueGraph graph)
        {
            var issues = new List<DialogueIssue>();
            if (graph == null) return issues;

            graph.RebuildLookup();
            var declared = new HashSet<string>(graph.database != null ? graph.database.variables.Select(v => v.name) : Enumerable.Empty<string>());

            // Start
            if (string.IsNullOrEmpty(graph.startNodeId))
                issues.Add(new DialogueIssue(null, IssueSeverity.Error, "Start is not connected to a node."));
            else if (graph.FindNode(graph.startNodeId) == null)
                issues.Add(new DialogueIssue(null, IssueSeverity.Error, $"Start points to missing node '{graph.startNodeId}'."));

            // Duplicate ids
            foreach (var group in graph.nodes.Where(n => n != null).GroupBy(n => n.id).Where(g => g.Count() > 1))
                issues.Add(new DialogueIssue(group.Key, IssueSeverity.Error, $"Id '{group.Key}' is used by {group.Count()} nodes."));

            var reachable = FindReachable(graph);

            foreach (var node in graph.nodes)
            {
                if (node == null) continue;
                if (string.IsNullOrEmpty(node.id))
                {
                    issues.Add(new DialogueIssue(null, IssueSeverity.Error, $"A {node.TypeName} node has no id."));
                    continue;
                }

                for (var i = 0; i < node.OutputCount; i++)
                {
                    var target = node.GetOutput(i);
                    if (!string.IsNullOrEmpty(target) && graph.FindNode(target) == null)
                        issues.Add(new DialogueIssue(node.id, IssueSeverity.Error, $"'{node.GetOutputLabel(i)}' points to missing node '{target}'."));
                }

                if (!reachable.Contains(node.id))
                    issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, "Not reachable from Start."));

                ValidateNode(node, declared, issues);
                ValidateTranslations(graph, node, issues);
            }

            return issues;
        }

        // One issue per node for missing and one for outdated translations.
        private static void ValidateTranslations(DialogueGraph graph, DialogueNode node, List<DialogueIssue> issues)
        {
            if (graph.languages.Count == 0) return;
            var texts = new List<(string source, List<LocalizedText> translations)>();
            switch (node)
            {
                case LineNode line:
                    texts.Add((line.text, line.translations));
                    break;
                case ChoiceNode choice:
                    texts.AddRange(choice.choices.Select(o => (o.text, o.translations)));
                    break;
                default:
                    return;
            }

            var missing = new List<string>();
            var outdated = new List<string>();
            foreach (var language in graph.languages.Where(l => !string.IsNullOrWhiteSpace(l) && !graph.IsSourceLanguage(l)))
            {
                foreach (var (source, translations) in texts)
                {
                    if (string.IsNullOrEmpty(source)) continue;
                    var translation = DialogueTranslations.Find(translations, language);
                    if (translation == null || string.IsNullOrEmpty(translation.text))
                    {
                        if (!missing.Contains(language)) missing.Add(language);
                    }
                    else if (DialogueTranslations.IsOutdated(translation, source) && !outdated.Contains(language))
                    {
                        outdated.Add(language);
                    }
                }
            }
            if (missing.Count > 0)
                issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, $"Missing translation: {string.Join(", ", missing)} (source text is shown)."));
            if (outdated.Count > 0)
                issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, $"Source text changed after translating: {string.Join(", ", outdated)}."));
        }

        private static void ValidateNode(DialogueNode node, HashSet<string> declared, List<DialogueIssue> issues)
        {
            switch (node)
            {
                case LineNode line:
                    if (string.IsNullOrWhiteSpace(line.text))
                        issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, "Line text is empty."));
                    break;

                case ChoiceNode choice:
                    if (choice.choices.Count == 0)
                        issues.Add(new DialogueIssue(node.id, IssueSeverity.Error, "Choice node has no options."));
                    for (var i = 0; i < choice.choices.Count; i++)
                    {
                        var option = choice.choices[i];
                        if (string.IsNullOrWhiteSpace(option.text))
                            issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, $"Option {i + 1} has no text."));
                        if (string.IsNullOrEmpty(option.next))
                            issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, $"Option {i + 1} is not connected (ends the dialogue)."));
                        CheckExpression(node.id, option.condition, $"Option {i + 1} condition", declared, issues);
                    }
                    break;

                case ActionNode action:
                    foreach (var item in action.actions)
                    {
                        if (item.type != "set")
                        {
                            issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, $"Action type '{item.type}' is not supported at runtime (kept for export)."));
                            continue;
                        }
                        if (string.IsNullOrEmpty(item.variable))
                            issues.Add(new DialogueIssue(node.id, IssueSeverity.Error, "An action has no variable."));
                        else if (!declared.Contains(item.variable))
                            issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, $"Variable '{item.variable}' is not declared (fine if it is set from code)."));
                        if (!validOps.Contains(item.op))
                            issues.Add(new DialogueIssue(node.id, IssueSeverity.Error, $"Unknown operator '{item.op}'."));
                        if (!string.IsNullOrWhiteSpace(item.value) && !DialogueExpression.TryParse(item.value, out _, out var error))
                            issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, $"Value of '{item.variable}' is not an expression, it will be used as text ({error})."));
                    }
                    break;

                case ConditionNode condition:
                    if (string.IsNullOrWhiteSpace(condition.condition))
                        issues.Add(new DialogueIssue(node.id, IssueSeverity.Error, "Condition is empty."));
                    else
                        CheckExpression(node.id, condition.condition, "Condition", declared, issues);
                    break;

                case UnknownNode unknown:
                    issues.Add(new DialogueIssue(node.id, IssueSeverity.Warning, $"Unknown node type '{unknown.typeName}'. Kept for export, skipped at runtime."));
                    break;
            }
        }

        private static void CheckExpression(string nodeId, string expression, string label, HashSet<string> declared, List<DialogueIssue> issues)
        {
            if (string.IsNullOrWhiteSpace(expression)) return;
            if (!DialogueExpression.TryParse(expression, out var expr, out var error))
            {
                issues.Add(new DialogueIssue(nodeId, IssueSeverity.Error, $"{label}: {error}"));
                return;
            }
            var names = new List<string>();
            expr.CollectVariables(names);
            foreach (var name in names.Distinct().Where(n => !declared.Contains(n)))
                issues.Add(new DialogueIssue(nodeId, IssueSeverity.Warning, $"{label} uses undeclared variable '{name}' (fine if it is set from code)."));
        }

        public static HashSet<string> FindReachable(DialogueGraph graph)
        {
            var visited = new HashSet<string>();
            var stack = new Stack<string>();
            if (!string.IsNullOrEmpty(graph.startNodeId)) stack.Push(graph.startNodeId);
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (!visited.Add(id)) continue;
                var node = graph.FindNode(id);
                if (node == null) continue;
                for (var i = 0; i < node.OutputCount; i++)
                {
                    var target = node.GetOutput(i);
                    if (!string.IsNullOrEmpty(target)) stack.Push(target);
                }
            }
            return visited;
        }
    }
}
