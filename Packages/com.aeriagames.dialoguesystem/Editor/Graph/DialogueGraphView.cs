using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

namespace DialogueSystem.Editor
{
    // Node canvas of the dialogue graph window. All edits go straight to the DialogueGraph asset with undo.
    public class DialogueGraphView : GraphView
    {
        private const string ClipboardPrefix = "DialogueSystemNodes:";

        //------------- State -------------\\
        public DialogueGraph Graph { get; private set; }
        // Language edited in the node text fields. Empty = the dialogue's source language.
        public string EditLanguage { get; private set; }
        public bool IsTranslating => Graph != null && !string.IsNullOrEmpty(EditLanguage) && !Graph.IsSourceLanguage(EditLanguage);
        public List<DialogueIssue> Issues { get; private set; } = new();

        public event Action<DialogueNode> NodeSelected; // null = nothing / several / start selected
        public event Action GraphChanged;

        private readonly EditorWindow window;
        private readonly DialogueNodeSearchWindow search;
        private readonly Dictionary<string, DialogueNodeView> views = new();
        private readonly MiniMap miniMap;
        private StartNodeView startView;
        private bool rebuilding;
        private bool validationScheduled;
        private string liveNodeId;

        [Serializable]
        private class Clipboard
        {
            [SerializeReference]
            public List<DialogueNode> nodes = new();
        }

        //------------- Setup -------------\\
        public DialogueGraphView(EditorWindow _window)
        {
            window = _window;
            style.flexGrow = 1;

            SetupZoom(0.1f, 2f);
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());

            var grid = new GridBackground();
            Insert(0, grid);
            grid.StretchToParentSize();

            miniMap = new MiniMap { anchored = true };
            miniMap.SetPosition(new Rect(8, 8, 200, 140));
            Add(miniMap);

            search = ScriptableObject.CreateInstance<DialogueNodeSearchWindow>();
            search.hideFlags = HideFlags.HideAndDontSave;
            search.Init(this);
            nodeCreationRequest = context =>
            {
                search.SetPendingPort(null);
                SearchWindow.Open(new SearchWindowContext(context.screenMousePosition), search);
            };

            graphViewChanged = OnGraphViewChanged;
            serializeGraphElements = SerializeElements;
            canPasteSerializedData = data => data != null && data.StartsWith(ClipboardPrefix);
            unserializeAndPaste = Paste;
        }

        public void Dispose()
        {
            if (search != null) UnityEngine.Object.DestroyImmediate(search);
        }

        public bool MiniMapVisible
        {
            get => miniMap.visible;
            set => miniMap.visible = value;
        }

        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
            => ports.Where(p => p.direction != startPort.direction && p.node != startPort.node).ToList();

        //------------- Build -------------\\
        public void SetEditLanguage(string language)
        {
            EditLanguage = language;
            Rebuild();
        }

        public void Load(DialogueGraph graph, string language = null)
        {
            Graph = graph;
            EditLanguage = graph != null && graph.HasLanguage(language) ? language : null;
            Rebuild();
            if (graph != null)
                schedule.Execute(() => FrameAll()).StartingIn(50);
        }

        public void Rebuild()
        {
            var selectedIds = selection.OfType<DialogueNodeView>().Select(v => v.Data.id).ToList();

            rebuilding = true;
            DeleteElements(graphElements.Where(e => e != miniMap).ToList());
            views.Clear();
            startView = null;

            if (Graph != null)
            {
                Graph.RebuildLookup();
                startView = new StartNodeView(this, Graph);
                AddElement(startView);

                foreach (var node in Graph.nodes)
                {
                    if (node == null || string.IsNullOrEmpty(node.id) || views.ContainsKey(node.id)) continue;
                    var view = DialogueNodeView.Create(node, this);
                    views[node.id] = view;
                    AddElement(view);
                }

                Connect(startView.Output, Graph.startNodeId);
                foreach (var view in views.Values)
                {
                    for (var i = 0; i < view.Outputs.Count; i++)
                        Connect(view.Outputs[i], view.Data.GetOutput(view.Outputs[i].OutputIndex));
                }
            }
            rebuilding = false;

            foreach (var id in selectedIds)
            {
                if (views.TryGetValue(id, out var view)) AddToSelection(view);
            }
            Validate();
        }

        private void Connect(Port output, string targetId)
        {
            if (string.IsNullOrEmpty(targetId) || !views.TryGetValue(targetId, out var target)) return;
            AddElement(output.ConnectTo(target.InputPort));
        }

        public DialogueNodeView FindView(string nodeId)
            => nodeId != null && views.TryGetValue(nodeId, out var view) ? view : null;

        //------------- Changes From The Canvas -------------\\
        private GraphViewChange OnGraphViewChanged(GraphViewChange change)
        {
            if (rebuilding || Graph == null) return change;
            RecordUndo("Edit Dialogue Graph");

            if (change.elementsToRemove != null)
            {
                foreach (var element in change.elementsToRemove)
                {
                    switch (element)
                    {
                        case Edge edge:
                            SetOutput(edge.output, null);
                            break;
                        case DialogueNodeView nodeView:
                            RemoveNodeData(nodeView.Data);
                            views.Remove(nodeView.Data.id);
                            break;
                    }
                }
            }

            if (change.edgesToCreate != null)
            {
                foreach (var edge in change.edgesToCreate)
                {
                    if (edge.input.node is DialogueNodeView target)
                        SetOutput(edge.output, target.Data.id);
                }
            }

            if (change.movedElements != null)
            {
                foreach (var element in change.movedElements)
                {
                    if (element is DialogueNodeView nodeView)
                        nodeView.Data.editorPosition = nodeView.GetPosition().position;
                    else if (element is StartNodeView)
                        Graph.startNodePosition = element.GetPosition().position;
                }
            }

            MarkChanged();
            return change;
        }

        private void SetOutput(Port output, string targetId)
        {
            if (output is not DialoguePort port) return;
            if (port.node is StartNodeView)
                Graph.startNodeId = targetId;
            else if (port.node is DialogueNodeView view)
                view.Data.SetOutput(port.OutputIndex, targetId);
        }

        // Removes a node and every link pointing to it.
        private void RemoveNodeData(DialogueNode node)
        {
            Graph.nodes.Remove(node);
            if (Graph.startNodeId == node.id) Graph.startNodeId = null;
            foreach (var other in Graph.nodes)
            {
                if (other == null) continue;
                for (var i = 0; i < other.OutputCount; i++)
                {
                    if (other.GetOutput(i) == node.id) other.SetOutput(i, null);
                }
            }
        }

        //------------- Editing API -------------\\
        public void RecordUndo(string undoName)
        {
            if (Graph != null) Undo.RecordObject(Graph, undoName);
        }

        public void NotifyNodeChanged(DialogueNodeView view) => MarkChanged();

        public void MarkChanged()
        {
            if (Graph == null) return;
            EditorUtility.SetDirty(Graph);
            ScheduleValidation();
            GraphChanged?.Invoke();
        }

        public DialogueNode CreateNode(Type type, Vector2 position, DialoguePort connectFrom = null)
        {
            if (Graph == null) return null;
            RecordUndo("Create Dialogue Node");

            var node = (DialogueNode)Activator.CreateInstance(type);
            node.id = DialogueEditorUtility.NewNodeId(Graph);
            node.editorPosition = position;
            switch (node)
            {
                case LineNode line:
                    line.speaker = Graph.nodes.OfType<LineNode>().Select(l => l.speaker).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? string.Empty;
                    line.text = string.Empty;
                    break;
                case ChoiceNode choice:
                    choice.choices.Add(new ChoiceOption { text = "Option 1" });
                    choice.choices.Add(new ChoiceOption { text = "Option 2" });
                    break;
                case ActionNode action:
                    var variable = Graph.database != null && Graph.database.variables.Count > 0 ? Graph.database.variables[0].name : string.Empty;
                    action.actions.Add(new DialogueAction { type = "set", variable = variable, op = "=", value = "\"\"" });
                    break;
            }

            Graph.nodes.Add(node);
            if (connectFrom != null)
                SetOutput(connectFrom, node.id);
            else if (string.IsNullOrEmpty(Graph.startNodeId))
                Graph.startNodeId = node.id;

            MarkChanged();
            Rebuild();
            ClearSelection();
            if (views.TryGetValue(node.id, out var view)) AddToSelection(view);
            return node;
        }

        public void AddChoiceOption(ChoiceNode choice)
        {
            RecordUndo("Add Choice Option");
            choice.choices.Add(new ChoiceOption { text = $"Option {choice.choices.Count + 1}" });
            MarkChanged();
            Rebuild();
        }

        public void RemoveChoiceOption(ChoiceNode choice, int index)
        {
            if (index < 0 || index >= choice.choices.Count) return;
            RecordUndo("Remove Choice Option");
            choice.choices.RemoveAt(index);
            MarkChanged();
            Rebuild();
        }

        public void SetStart(DialogueNode node)
        {
            RecordUndo("Set Start Node");
            Graph.startNodeId = node.id;
            MarkChanged();
            Rebuild();
        }

        // Refreshes one node after an inspector edit; rebuilds everything when its ports changed.
        public void RefreshNode(DialogueNode node)
        {
            var view = FindView(node?.id);
            if (view == null || view.Data != node || !view.RefreshFields())
                Rebuild();
            else
                ScheduleValidation();
        }

        //------------- Search -------------\\
        public Vector2 ScreenToGraphPosition(Vector2 screenPosition)
        {
            var root = window.rootVisualElement;
            var windowPosition = root.ChangeCoordinatesTo(root.parent, screenPosition - window.position.position);
            return contentViewContainer.WorldToLocal(windowPosition);
        }

        public void OpenSearch(Vector2 worldPosition, DialoguePort fromPort)
        {
            search.SetPendingPort(fromPort);
            SearchWindow.Open(new SearchWindowContext(worldPosition + window.position.position), search);
        }

        //------------- Context Menu -------------\\
        public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
        {
            if (evt.target is DialogueNodeView nodeView)
            {
                evt.menu.AppendAction("Set As Start", _ => SetStart(nodeView.Data),
                    Graph != null && Graph.startNodeId != nodeView.Data.id ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
                evt.menu.AppendAction("Copy Id", _ => EditorGUIUtility.systemCopyBuffer = nodeView.Data.id);
                evt.menu.AppendSeparator();
            }
            base.BuildContextualMenu(evt);
        }

        //------------- Selection -------------\\
        public override void AddToSelection(ISelectable selectable)
        {
            base.AddToSelection(selectable);
            NotifySelection();
        }

        public override void RemoveFromSelection(ISelectable selectable)
        {
            base.RemoveFromSelection(selectable);
            NotifySelection();
        }

        public override void ClearSelection()
        {
            base.ClearSelection();
            NotifySelection();
        }

        private void NotifySelection()
        {
            if (rebuilding) return;
            var selected = selection.OfType<DialogueNodeView>().ToList();
            NodeSelected?.Invoke(selected.Count == 1 ? selected[0].Data : null);
        }

        public void SelectAndFrame(string nodeId)
        {
            var view = FindView(nodeId);
            if (view == null) return;
            ClearSelection();
            AddToSelection(view);
            FrameSelection();
        }

        //------------- Copy / Paste -------------\\
        private string SerializeElements(IEnumerable<GraphElement> elements)
        {
            var clipboard = new Clipboard();
            foreach (var view in elements.OfType<DialogueNodeView>())
                clipboard.nodes.Add(view.Data);
            return ClipboardPrefix + EditorJsonUtility.ToJson(clipboard);
        }

        private void Paste(string operationName, string data)
        {
            if (Graph == null) return;
            var clipboard = new Clipboard();
            EditorJsonUtility.FromJsonOverwrite(data.Substring(ClipboardPrefix.Length), clipboard);
            if (clipboard.nodes.Count == 0) return;

            RecordUndo(operationName);
            var idMap = new Dictionary<string, string>();
            foreach (var node in clipboard.nodes.Where(n => n != null))
                idMap[node.id] = DialogueEditorUtility.NewNodeId(Graph);

            var pasted = new List<string>();
            foreach (var node in clipboard.nodes.Where(n => n != null))
            {
                node.id = idMap[node.id];
                node.editorPosition += new Vector2(40, 40);
                for (var i = 0; i < node.OutputCount; i++)
                {
                    var target = node.GetOutput(i);
                    if (string.IsNullOrEmpty(target)) continue;
                    // Links inside the pasted group are remapped, links to existing nodes are kept.
                    if (idMap.TryGetValue(target, out var mapped)) node.SetOutput(i, mapped);
                    else if (Graph.FindNode(target) == null) node.SetOutput(i, null);
                }
                Graph.nodes.Add(node);
                pasted.Add(node.id);
            }

            MarkChanged();
            Rebuild();
            ClearSelection();
            foreach (var id in pasted)
            {
                if (views.TryGetValue(id, out var view)) AddToSelection(view);
            }
        }

        //------------- Validation / Live -------------\\
        private void ScheduleValidation()
        {
            if (validationScheduled) return;
            validationScheduled = true;
            schedule.Execute(() =>
            {
                validationScheduled = false;
                Validate();
                GraphChanged?.Invoke();
            }).StartingIn(200);
        }

        public void Validate()
        {
            Issues = DialogueGraphValidator.Validate(Graph);
            foreach (var view in views.Values)
                view.SetIssues(Issues.Where(i => i.nodeId == view.Data.id).ToList());
            if (liveNodeId != null) FindView(liveNodeId)?.SetLive(true);
        }

        // Highlights the node the running dialogue is on (play mode).
        public void SetLiveNode(string nodeId)
        {
            if (nodeId == liveNodeId) return;
            var old = FindView(liveNodeId);
            liveNodeId = nodeId;
            old?.SetIssues(Issues.Where(i => i.nodeId == old.Data.id).ToList());
            FindView(nodeId)?.SetLive(true);
        }
    }
}
