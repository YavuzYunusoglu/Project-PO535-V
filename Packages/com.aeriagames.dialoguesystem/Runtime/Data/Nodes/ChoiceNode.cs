using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    [Serializable]
    public class ChoiceOption
    {
        //------------- JSON Fields -------------\\
        public string text;
        [Tooltip("Optional condition expression. The option is hidden when it is false.")]
        public string condition;
        [Tooltip("How many times this option can be picked. 0 = unlimited.")]
        [Min(0)]
        public int maxPicks;
        public string next;

        //------------- Unity Only -------------\\
        [Tooltip("Exit options do not use the node's answer limit and stay visible when the limit is reached.")]
        public bool isExit;

        [Tooltip("Event fired when the player picks this option. Bind it on the DialogueRunner or with [DialogueEvent(\"key\")] in code.")]
        [DialogueEventKey]
        public string eventKey;
        [Tooltip("The dialogue waits until the event's handlers finish (coroutines, or DialogueRunner.HoldDialogue / ResumeDialogue).")]
        public bool waitForEvent;

        // Text in other languages. Edited in the graph editor's language menu.
        [HideInInspector]
        public List<LocalizedText> translations = new();

        [HideInInspector]
        public string extraJson;

        public string GetText(string language) => DialogueTranslations.Resolve(translations, text, language);
    }

    // Player choice. Looping back to this node is the common "question hub" pattern.
    [Serializable]
    public class ChoiceNode : DialogueNode
    {
        //------------- JSON Fields -------------\\
        public List<ChoiceOption> choices = new();

        //------------- Unity Only -------------\\
        [Tooltip("Total answers the player can pick on this node (exit options excluded). 0 = unlimited.")]
        [Min(0)]
        public int maxTotalPicks;
        [Tooltip("Node to go to when the answer limit is reached or no option is available. Empty ends the dialogue.")]
        public string limitReachedNext;

        public override string TypeName => "choice";

        // Last output is the "limit reached" port.
        public override int OutputCount => choices.Count + 1;
        public int LimitOutputIndex => choices.Count;

        public override string GetOutputLabel(int index)
            => index == LimitOutputIndex ? "Limit / Empty" : choices[index].text;

        public override string GetOutput(int index)
            => index == LimitOutputIndex ? limitReachedNext : choices[index].next;

        public override void SetOutput(int index, string targetId)
        {
            if (index == LimitOutputIndex)
                limitReachedNext = targetId;
            else
                choices[index].next = targetId;
        }
    }
}
