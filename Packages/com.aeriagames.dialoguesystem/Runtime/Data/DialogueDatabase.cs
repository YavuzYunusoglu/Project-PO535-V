using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    // A character of the JSON file (root "characters"). Line nodes refer to it with its id.
    [Serializable]
    public class DialogueCharacter
    {
        public string id;
        public string name;
        [Tooltip("Name colour as written by the web editor, e.g. #f5a623.")]
        public string color;
        [HideInInspector]
        public string extraJson;

        public bool TryGetColor(out Color result)
        {
            result = Color.white;
            return !string.IsNullOrEmpty(color) && ColorUtility.TryParseHtmlString(color, out result);
        }
    }

    // Unity side of one JSON dialogue file: its variables and dialogues.
    // Create it with Tools > Dialogue System > Import JSON.
    [CreateAssetMenu(fileName = "DialogueDatabase", menuName = "Dialogue System/Dialogue Database")]
    public class DialogueDatabase : ScriptableObject
    {
        //------------- JSON Fields -------------\\
        [Tooltip("Format version of the JSON file. 2 = \"options\" + \"characters\" format, lower = old \"choices\" format.")]
        public int jsonVersion;
        public List<DialogueCharacter> characters = new();
        public List<DialogueVariable> variables = new();
        public List<DialogueGraph> dialogues = new();

        //------------- Source File -------------\\
        [Tooltip("JSON file this database was imported from. Used by Re-import and Export.")]
        public string sourceJsonPath;
        [Tooltip("Re-import automatically when the source JSON (inside Assets) changes.")]
        public bool autoSync = true;
        [Tooltip("Write Unity only data (positions, limits, events...) into a 'unity' field on export.")]
        public bool exportUnityData;

        // Unknown root JSON fields, written back on export.
        [HideInInspector]
        public string extraJson;

        //------------- Lookup -------------\\
        public DialogueGraph FindDialogue(string dialogueId)
            => dialogues.Find(d => d != null && d.id == dialogueId);

        public DialogueCharacter FindCharacter(string characterId)
            => string.IsNullOrEmpty(characterId) ? null : characters.Find(c => c != null && c.id == characterId);

        public DialogueVariable FindVariable(string variableName)
            => variables.Find(v => v.name == variableName);
    }
}
