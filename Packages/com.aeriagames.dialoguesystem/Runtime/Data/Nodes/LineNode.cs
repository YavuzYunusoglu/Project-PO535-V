using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    // A spoken line. Ends the dialogue if 'next' is empty.
    [Serializable]
    public class LineNode : DialogueNode
    {
        //------------- JSON Fields -------------\\
        [Tooltip("Speaker key. Matched with a SpeakerProfile in the Dialogue Settings.")]
        public string speaker;
        [TextArea(2, 6)]
        public string text;
        public string next;

        //------------- Unity Only -------------\\
        [Tooltip("Portrait emotion of the speaker (e.g. neutral, angry). Empty uses the default portrait.")]
        public string emotion;
        [Tooltip("Optional voice over clip played with this line.")]
        public AudioClip voiceClip;

        // Text in other languages. Edited in the graph editor's language menu.
        [HideInInspector]
        public List<LocalizedText> translations = new();

        public override string TypeName => "line";
        public override int OutputCount => 1;
        public override string GetOutput(int index) => next;
        public override void SetOutput(int index, string targetId) => next = targetId;

        public string GetText(string language) => DialogueTranslations.Resolve(translations, text, language);
    }
}
