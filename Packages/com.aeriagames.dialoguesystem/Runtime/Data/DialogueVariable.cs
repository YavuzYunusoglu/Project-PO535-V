using System;
using UnityEngine;

namespace DialogueSystem
{
    // A variable declared in the dialogue file ("variables" array in JSON).
    [Serializable]
    public class DialogueVariable
    {
        public string name;
        public DialogueValueType type = DialogueValueType.String;
        [Tooltip("Default value. Strings are written without quotes.")]
        public string value;

        // Unknown JSON fields of this variable, written back on export.
        [HideInInspector]
        public string extraJson;

        public DialogueValue DefaultValue => DialogueValue.Parse(type, value);

        public DialogueVariable() { }

        public DialogueVariable(string _name, DialogueValueType _type, string _value)
        {
            name = _name;
            type = _type;
            value = _value;
        }
    }
}
