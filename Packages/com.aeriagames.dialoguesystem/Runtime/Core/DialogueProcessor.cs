using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DialogueSystem.Expressions;
using UnityEngine;

namespace DialogueSystem
{
    public enum DialogueState
    {
        Idle,
        Processing,
        ShowingLine,
        WaitingForChoice,
        WaitingForEvent
    }

    // Data sent to the view for a line.
    public class DialogueLine
    {
        public string nodeId;
        public string speakerKey;
        public string speakerName;
        public string text;
        public string emotion;
        public string language;
        // True when the same line is shown again (e.g. language change). Views skip history / voice.
        public bool isRefresh;
        public Color nameColor = Color.white;
        public SpeakerProfile speaker;
        public Sprite portrait;
        public AudioClip voiceClip;
    }

    public class DialogueChoice
    {
        public int optionIndex; // Index in ChoiceNode.choices
        public string text;
        public bool isExit;
    }

    public class DialogueChoiceSet
    {
        public string nodeId;
        public List<DialogueChoice> choices = new();
        public int answersLeft = -1; // -1 = no limit
        public string language;
        public bool HasLimit => answersLeft >= 0;
    }

    // Plain C# dialogue engine. DialogueRunner wraps it for scenes; tests use it directly.
    public class DialogueProcessor
    {
        private const int MaxStepsWithoutWait = 1000;
        private static readonly Regex interpolationRegex = new(@"\{([A-Za-z_$][A-Za-z0-9_.$]*)\}");

        //------------- State -------------\\
        public DialogueVariableStore Variables { get; }
        public DialogueSettings Settings { get; set; }
        public DialogueGraph Graph { get; private set; }
        public DialogueState State { get; private set; } = DialogueState.Idle;
        public DialogueNode CurrentNode { get; private set; }
        public DialogueLine CurrentLine { get; private set; }
        public DialogueChoiceSet CurrentChoices { get; private set; }
        public string LastResult { get; private set; }
        public bool IsRunning => State != DialogueState.Idle;
        // Event the dialogue is waiting for (State == WaitingForEvent).
        public DialogueEventContext PendingEvent { get; private set; }

        // Language of the texts. Empty follows DialogueLocalization.CurrentLanguage.
        public string Language { get; set; }
        public string ActiveLanguage => !string.IsNullOrEmpty(Language) ? Language : DialogueLocalization.CurrentLanguage;

        private Action pendingResume;

        private readonly Dictionary<string, int> runPicks = new();
        private int runId;

        //------------- Events -------------\\
        public event Action<DialogueGraph> Started;
        public event Action<DialogueLine> LineShown;
        public event Action<DialogueChoiceSet> ChoicesShown;
        public event Action<DialogueChoice> ChoiceSelected;
        public event Action<DialogueEventContext> EventTriggered;
        public event Action<DialogueEventContext> WaitingStarted;
        public event Action WaitingEnded;
        public event Action<DialogueGraph, string> Ended;

        public DialogueProcessor(DialogueVariableStore variables = null, DialogueSettings settings = null)
        {
            Variables = variables ?? new DialogueVariableStore();
            Settings = settings;
        }

        private DialogueSettings ActiveSettings => Settings != null ? Settings : DialogueSettings.Default;

        //------------- Control -------------\\
        public bool Start(DialogueGraph graph)
        {
            if (graph == null)
            {
                Debug.LogWarning("[Dialogue] Start called with no dialogue.");
                return false;
            }

            if (IsRunning)
                Stop();

            Graph = graph;
            LastResult = null;
            runPicks.Clear();
            Variables.EnsureDefaults(graph.database);
            graph.RebuildLookup();

            var myRun = ++runId;
            State = DialogueState.Processing;
            Started?.Invoke(graph);
            if (myRun != runId) return true;

            Continue(graph.startNodeId);
            return true;
        }

        // Continues after a line.
        public void Advance()
        {
            if (State != DialogueState.ShowingLine || CurrentNode is not LineNode line) return;
            Continue(line.next);
        }

        // Picks an option by its index in ChoiceNode.choices.
        public bool Choose(int optionIndex)
        {
            if (State != DialogueState.WaitingForChoice || CurrentNode is not ChoiceNode node) return false;
            var choice = CurrentChoices.choices.Find(c => c.optionIndex == optionIndex);
            if (choice == null) return false;

            var option = node.choices[optionIndex];
            AddPick(OptionKey(node, optionIndex));
            if (!option.isExit)
                AddPick(TotalKey(node));

            var myRun = runId;
            ChoiceSelected?.Invoke(choice);
            if (myRun != runId) return true;

            var next = option.next;
            if (!string.IsNullOrEmpty(option.eventKey) &&
                RaiseEvent(option.eventKey, option.waitForEvent, node.id, optionIndex, () => Continue(next)) != EventOutcome.Continue)
                return true;

            Continue(next);
            return true;
        }

        // Picks the n-th visible option (0 based).
        public bool ChooseVisible(int visibleIndex)
        {
            if (CurrentChoices == null || visibleIndex < 0 || visibleIndex >= CurrentChoices.choices.Count) return false;
            return Choose(CurrentChoices.choices[visibleIndex].optionIndex);
        }

        public void Stop()
        {
            if (!IsRunning) return;
            runId++;
            Finish(null);
        }

        //------------- Execution -------------\\
        private void Continue(string nodeId, bool skipEnterEvent = false)
        {
            CurrentLine = null;
            CurrentChoices = null;

            for (var steps = 0; ; steps++)
            {
                if (steps > MaxStepsWithoutWait)
                {
                    Debug.LogError($"[Dialogue] '{Graph.DisplayName}' looped {MaxStepsWithoutWait} nodes without showing anything. Stopped.", Graph);
                    Finish(null);
                    return;
                }

                if (string.IsNullOrEmpty(nodeId))
                {
                    Finish(null);
                    return;
                }

                var node = Graph.FindNode(nodeId);
                if (node == null)
                {
                    Debug.LogWarning($"[Dialogue] Node '{nodeId}' not found in '{Graph.DisplayName}'. Dialogue ended.", Graph);
                    Finish(null);
                    return;
                }

                CurrentNode = node;
                State = DialogueState.Processing;

                if (!skipEnterEvent && !string.IsNullOrEmpty(node.onEnterEventKey))
                {
                    var enteredId = node.id;
                    var outcome = RaiseEvent(node.onEnterEventKey, node.waitForEnterEvent, node.id, -1, () => Continue(enteredId, true));
                    if (outcome != EventOutcome.Continue) return; // Stopped, restarted or waiting.
                }
                skipEnterEvent = false;

                switch (node)
                {
                    case LineNode line:
                        ShowLine(line);
                        return;
                    case ChoiceNode choice:
                        if (TryShowChoices(choice)) return;
                        nodeId = choice.limitReachedNext;
                        break;
                    case ActionNode action:
                        RunActions(action);
                        nodeId = action.next;
                        break;
                    case ConditionNode condition:
                        nodeId = DialogueExpression.EvaluateBool(condition.condition, Variables, Graph) ? condition.ifTrue : condition.ifFalse;
                        break;
                    case EndNode end:
                        Finish(end.result);
                        return;
                    case UnknownNode unknown:
                        nodeId = unknown.next;
                        break;
                    default:
                        nodeId = null;
                        break;
                }
            }
        }

        private void ShowLine(LineNode node, bool isRefresh = false)
        {
            var settings = ActiveSettings;
            var language = ActiveLanguage;
            var text = node.GetText(language);
            // Speaker can be a character id of the JSON file or a plain name.
            var character = Graph != null && Graph.database != null ? Graph.database.FindCharacter(node.speaker) : null;
            var speaker = settings.FindSpeaker(node.speaker);
            if (speaker == null && character != null) speaker = settings.FindSpeaker(character.name);

            var speakerName = node.speaker;
            var nameColor = Color.white;
            if (character != null)
            {
                if (!string.IsNullOrEmpty(character.name)) speakerName = character.name;
                if (character.TryGetColor(out var characterColor)) nameColor = characterColor;
            }
            if (speaker != null)
            {
                // A profile found by character id only overrides the name when it has its own display name.
                if (character == null || !string.IsNullOrEmpty(speaker.displayName)) speakerName = speaker.DisplayName;
                nameColor = speaker.nameColor;
            }

            CurrentLine = new DialogueLine
            {
                nodeId = node.id,
                speakerKey = node.speaker,
                speakerName = speakerName,
                nameColor = nameColor,
                text = settings.interpolateVariables ? Interpolate(text) : text,
                emotion = node.emotion,
                language = language,
                isRefresh = isRefresh,
                speaker = speaker,
                portrait = speaker != null ? speaker.GetPortrait(node.emotion) : null,
                voiceClip = node.voiceClip
            };
            State = DialogueState.ShowingLine;
            LineShown?.Invoke(CurrentLine);
        }

        private bool TryShowChoices(ChoiceNode node)
        {
            var used = GetPicks(TotalKey(node));
            var limitReached = node.maxTotalPicks > 0 && used >= node.maxTotalPicks;

            var language = ActiveLanguage;
            var set = new DialogueChoiceSet
            {
                nodeId = node.id,
                language = language,
                answersLeft = node.maxTotalPicks > 0 ? Mathf.Max(0, node.maxTotalPicks - used) : -1
            };

            for (var i = 0; i < node.choices.Count; i++)
            {
                var option = node.choices[i];
                if (limitReached && !option.isExit) continue;
                if (option.maxPicks > 0 && GetPicks(OptionKey(node, i)) >= option.maxPicks) continue;
                if (!string.IsNullOrWhiteSpace(option.condition) && !DialogueExpression.EvaluateBool(option.condition, Variables, Graph)) continue;
                set.choices.Add(new DialogueChoice
                {
                    optionIndex = i,
                    text = ActiveSettings.interpolateVariables ? Interpolate(option.GetText(language)) : option.GetText(language),
                    isExit = option.isExit
                });
            }

            if (set.choices.Count == 0) return false;

            CurrentChoices = set;
            State = DialogueState.WaitingForChoice;
            ChoicesShown?.Invoke(set);
            return true;
        }

        private void RunActions(ActionNode node)
        {
            if (!ActiveSettings.enableVariables) return;
            foreach (var action in node.actions)
            {
                if (action.type != "set")
                {
                    Debug.LogWarning($"[Dialogue] Unknown action type '{action.type}' in node '{node.id}'. Skipped.", Graph);
                    continue;
                }
                if (string.IsNullOrEmpty(action.variable)) continue;

                var value = EvaluateActionValue(action.value);
                var current = Variables.Get(action.variable);
                var result = action.op switch
                {
                    "+=" => BinaryExpr.Apply("+", current, value),
                    "-=" => BinaryExpr.Apply("-", current, value),
                    "*=" => BinaryExpr.Apply("*", current, value),
                    "/=" => BinaryExpr.Apply("/", current, value),
                    _ => value
                };
                Variables.Set(action.variable, result);
            }
        }

        // A bare word that is not a variable is taken as text (status = Government).
        private DialogueValue EvaluateActionValue(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
                return DialogueValue.FromString(string.Empty);
            if (!DialogueExpression.TryParse(source, out var expr, out _))
                return DialogueValue.FromString(source);
            if (expr is VariableExpr variable && !Variables.Has(variable.name))
                return DialogueValue.FromString(source.Trim());
            return expr.Evaluate(Variables);
        }

        //------------- Events -------------\\
        private enum EventOutcome
        {
            Continue,
            Waiting,
            Stopped
        }

        private EventOutcome RaiseEvent(string key, bool wait, string nodeId, int optionIndex, Action resume)
        {
            var myRun = runId;
            var context = new DialogueEventContext(key, Graph, nodeId, optionIndex, wait, this) { runId = myRun };
            EventTriggered?.Invoke(context);
            if (myRun != runId) return EventOutcome.Stopped; // A listener stopped or restarted the dialogue.

            context.dispatched = true;
            if (!wait || context.PendingHolds == 0) return EventOutcome.Continue;

            PendingEvent = context;
            pendingResume = resume;
            context.released = OnEventReleased;
            State = DialogueState.WaitingForEvent;
            WaitingStarted?.Invoke(context);
            return EventOutcome.Waiting;
        }

        private void OnEventReleased(DialogueEventContext context)
        {
            if (context != PendingEvent || context.runId != runId) return;
            ResumeAfterEvent();
        }

        // Continues a dialogue that waits for an event, even if handlers still hold it.
        public void ResumeAfterEvent()
        {
            if (State != DialogueState.WaitingForEvent) return;
            var resume = pendingResume;
            PendingEvent = null;
            pendingResume = null;
            State = DialogueState.Processing;

            var myRun = runId;
            WaitingEnded?.Invoke();
            if (myRun != runId) return;
            resume?.Invoke();
        }

        // Shows the current line or choices again, e.g. after the language changed.
        public void Refresh()
        {
            switch (State)
            {
                case DialogueState.ShowingLine when CurrentNode is LineNode line:
                    ShowLine(line, true);
                    break;
                case DialogueState.WaitingForChoice when CurrentNode is ChoiceNode choice:
                    TryShowChoices(choice);
                    break;
            }
        }

        private void Finish(string result)
        {
            var graph = Graph;
            var wasWaiting = State == DialogueState.WaitingForEvent;
            PendingEvent = null;
            pendingResume = null;
            LastResult = result;
            State = DialogueState.Idle;
            CurrentNode = null;
            CurrentLine = null;
            CurrentChoices = null;
            if (wasWaiting) WaitingEnded?.Invoke();
            Ended?.Invoke(graph, result);
        }

        //------------- Helpers -------------\\
        public string Interpolate(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            return interpolationRegex.Replace(text, m => Variables.TryGetVariable(m.Groups[1].Value, out var value) ? value.ToString() : m.Value);
        }

        // How many times an option was picked (same scope as its maxPicks limit).
        public int GetPickCount(ChoiceNode node, int optionIndex)
            => node != null && Graph != null ? GetPicks(OptionKey(node, optionIndex)) : 0;

        private string OptionKey(ChoiceNode node, int index) => $"{Graph.id}:{node.id}:{index}";
        private string TotalKey(ChoiceNode node) => $"{Graph.id}:{node.id}:total";

        private bool SessionPicks => ActiveSettings.pickCountScope == PickCountScope.PerSession;

        private int GetPicks(string key)
            => SessionPicks ? Variables.GetPickCount(key) : runPicks.TryGetValue(key, out var count) ? count : 0;

        private void AddPick(string key)
        {
            if (SessionPicks)
                Variables.SetPickCount(key, Variables.GetPickCount(key) + 1);
            else
                runPicks[key] = GetPicks(key) + 1;
        }
    }
}
