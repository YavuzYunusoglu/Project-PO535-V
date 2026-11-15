using System;
using UnityEngine;
using UnityEngine.Events;

namespace DialogueSystem
{
    // Maps a result key (end node 'result') or a node event key to a UnityEvent, like a Button's OnClick.
    [Serializable]
    public class DialogueEventBinding
    {
        [Tooltip("End node result, a node's 'On Enter Event Key' or an option's 'Event Key'.")]
        [DialogueEventKey]
        public string key;
        public UnityEvent onTriggered = new();
    }

    [Serializable]
    public class DialogueStringEvent : UnityEvent<string> { }
}
