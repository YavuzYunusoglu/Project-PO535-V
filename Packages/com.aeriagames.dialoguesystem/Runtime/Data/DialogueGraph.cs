using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    // One dialogue ("dialogues[i]" in JSON). Stored as a sub asset of a DialogueDatabase.
    public class DialogueGraph : ScriptableObject
    {
        //------------- JSON Fields -------------\\
        public string id;
        public string title;
        public string startNodeId;

        [SerializeReference]
        public List<DialogueNode> nodes = new();

        //------------- Unity Only -------------\\
        public DialogueDatabase database;

        [Tooltip("Language code of the texts written in the nodes (the JSON file's language). Empty = default language in the settings.")]
        public string sourceLanguage;
        [Tooltip("Other languages this dialogue is translated to.")]
        public List<string> languages = new();

        [HideInInspector]
        public Vector2 startNodePosition = new(-300, 0);

        // Unknown JSON fields of this dialogue, written back on export.
        [HideInInspector]
        public string extraJson;

        //------------- Lookup -------------\\
        private Dictionary<string, DialogueNode> lookup;

        public DialogueNode FindNode(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return null;
            if (lookup == null || lookup.Count != nodes.Count)
                RebuildLookup();
            if (lookup.TryGetValue(nodeId, out var node) && node != null && node.id == nodeId)
                return node;

            // Ids changed since the last build (editor edits), rebuild once.
            RebuildLookup();
            return lookup.TryGetValue(nodeId, out node) ? node : null;
        }

        public void RebuildLookup()
        {
            lookup ??= new Dictionary<string, DialogueNode>();
            lookup.Clear();
            foreach (var node in nodes)
            {
                if (node != null && !string.IsNullOrEmpty(node.id))
                    lookup[node.id] = node;
            }
        }

        public string DisplayName => string.IsNullOrEmpty(title) ? id : title;

        //------------- Languages -------------\\
        public string SourceLanguage
            => !string.IsNullOrWhiteSpace(sourceLanguage) ? sourceLanguage.Trim() : DialogueSettings.Default.defaultLanguage;

        public bool IsSourceLanguage(string language)
            => string.IsNullOrEmpty(language) || DialogueTranslations.SameLanguage(language, SourceLanguage);

        public bool HasLanguage(string language)
            => IsSourceLanguage(language) || languages.Exists(l => DialogueTranslations.SameLanguage(l, language));

        private void OnValidate() => lookup = null;
    }
}
