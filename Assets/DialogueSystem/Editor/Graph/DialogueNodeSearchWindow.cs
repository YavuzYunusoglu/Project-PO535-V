using System;
using System.Collections.Generic;
using UnityEditor.Experimental.GraphView;
using UnityEngine;

namespace DialogueSystem.Editor
{
    // "Create Node" popup (space / right click / dropping an edge on empty space).
    public class DialogueNodeSearchWindow : ScriptableObject, ISearchWindowProvider
    {
        private DialogueGraphView graphView;
        private DialoguePort pendingPort;
        private Texture2D indent;

        private static readonly (string label, Type type)[] entries =
        {
            ("Line", typeof(LineNode)),
            ("Choice", typeof(ChoiceNode)),
            ("Action (set variable)", typeof(ActionNode)),
            ("Condition", typeof(ConditionNode)),
            ("End", typeof(EndNode))
        };

        public void Init(DialogueGraphView _graphView)
        {
            graphView = _graphView;
            indent = new Texture2D(1, 1);
            indent.SetPixel(0, 0, Color.clear);
            indent.Apply();
        }

        // The next created node is connected to this port.
        public void SetPendingPort(DialoguePort port) => pendingPort = port;

        public List<SearchTreeEntry> CreateSearchTree(SearchWindowContext context)
        {
            var tree = new List<SearchTreeEntry> { new SearchTreeGroupEntry(new GUIContent("Create Node")) };
            foreach (var (label, type) in entries)
                tree.Add(new SearchTreeEntry(new GUIContent(label, indent)) { level = 1, userData = type });
            return tree;
        }

        public bool OnSelectEntry(SearchTreeEntry entry, SearchWindowContext context)
        {
            var position = graphView.ScreenToGraphPosition(context.screenMousePosition);
            graphView.CreateNode((Type)entry.userData, position, pendingPort);
            pendingPort = null;
            return true;
        }

        private void OnDestroy()
        {
            if (indent != null) DestroyImmediate(indent);
        }
    }
}
