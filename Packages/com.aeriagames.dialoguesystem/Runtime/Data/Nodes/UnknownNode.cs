using System;
using UnityEngine;

namespace DialogueSystem
{
    // A node type this add-on does not know. Its JSON is kept as-is and written back on export.
    // At runtime it is skipped and the dialogue follows 'next' if it exists.
    [Serializable]
    public class UnknownNode : DialogueNode
    {
        public string typeName;
        public string next;

        public override string TypeName => typeName;
        public override int OutputCount => 1;
        public override string GetOutput(int index) => next;
        public override void SetOutput(int index, string targetId) => next = targetId;
    }
}
