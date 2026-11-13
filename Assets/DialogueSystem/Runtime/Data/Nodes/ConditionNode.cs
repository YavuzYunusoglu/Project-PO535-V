using System;
using UnityEngine;

namespace DialogueSystem
{
    // Branches on an expression.
    [Serializable]
    public class ConditionNode : DialogueNode
    {
        [Tooltip("Expression, e.g. status == \"Government\" && trust > 2")]
        public string condition;
        public string ifTrue;
        public string ifFalse;

        public override string TypeName => "condition";
        public override int OutputCount => 2;
        public override string GetOutputLabel(int index) => index == 0 ? "True" : "False";
        public override string GetOutput(int index) => index == 0 ? ifTrue : ifFalse;

        public override void SetOutput(int index, string targetId)
        {
            if (index == 0)
                ifTrue = targetId;
            else
                ifFalse = targetId;
        }
    }
}
