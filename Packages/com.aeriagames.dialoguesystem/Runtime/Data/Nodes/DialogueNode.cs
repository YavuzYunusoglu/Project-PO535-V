using System;
using UnityEngine;

namespace DialogueSystem
{
    // Base class of every node in a dialogue graph.
    // Fields marked "Unity only" are not part of the web editor's JSON format; they are kept on re-import.
    [Serializable]
    public abstract class DialogueNode
    {
        //------------- JSON Fields -------------\\
        [Tooltip("Unique node id. Matches the 'id' field in the JSON file.")]
        public string id;

        //------------- Unity Only -------------\\
        [Tooltip("Optional event fired when the dialogue enters this node. Bind it on the DialogueRunner or with [DialogueEvent(\"key\")] in code.")]
        [DialogueEventKey]
        public string onEnterEventKey;
        [Tooltip("The dialogue waits until the event's handlers finish before running this node.")]
        public bool waitForEnterEvent;

        [HideInInspector]
        public Vector2 editorPosition;

        // Unknown JSON fields of this node, written back on export.
        [HideInInspector]
        public string extraJson;

        //------------- Core -------------\\
        public abstract string TypeName { get; }

        // Outputs are the outgoing connections of a node (next, ifTrue, choice targets...).
        public virtual int OutputCount => 0;
        public virtual string GetOutputLabel(int index) => "Next";
        public virtual string GetOutput(int index) => null;
        public virtual void SetOutput(int index, string targetId) { }
    }
}
