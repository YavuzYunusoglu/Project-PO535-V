using System;
using UnityEngine;

namespace DialogueSystem
{
    // Ends the dialogue with an optional result key (e.g. passed_gate).
    [Serializable]
    public class EndNode : DialogueNode
    {
        [Tooltip("Result key. Bind it on the DialogueRunner to trigger game actions.")]
        public string result;

        public override string TypeName => "end";
    }
}
