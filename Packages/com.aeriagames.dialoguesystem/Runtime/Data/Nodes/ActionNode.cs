using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    [Serializable]
    public class DialogueAction
    {
        //------------- JSON Fields -------------\\
        [Tooltip("Action type. 'set' changes a variable.")]
        public string type = "set";
        public string variable;
        [Tooltip("=, +=, -=, *=, /=")]
        public string op = "=";
        [Tooltip("Value expression. Strings need quotes: \"Government\"")]
        public string value;

        [HideInInspector]
        public string extraJson;

        public override string ToString()
            => type == "set" ? $"{variable} {op} {value}" : type;
    }

    // Runs actions (variable changes) and continues immediately.
    [Serializable]
    public class ActionNode : DialogueNode
    {
        public List<DialogueAction> actions = new();
        public string next;

        public override string TypeName => "action";
        public override int OutputCount => 1;
        public override string GetOutput(int index) => next;
        public override void SetOutput(int index, string targetId) => next = targetId;
    }
}
