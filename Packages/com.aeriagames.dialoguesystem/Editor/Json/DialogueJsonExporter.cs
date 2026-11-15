using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using static DialogueSystem.Editor.DialogueJsonUtility;

namespace DialogueSystem.Editor
{
    // Writes a DialogueDatabase back to the web editor's JSON format.
    public static class DialogueJsonExporter
    {
        // True while the exporter writes a file, so auto sync does not re-import it.
        internal static bool IsExporting { get; private set; }

        public static string ToJson(DialogueDatabase database, bool includeUnityData)
            => Write(ToJObject(database, includeUnityData));

        public static void ExportToFile(DialogueDatabase database, string path, bool includeUnityData)
        {
            IsExporting = true;
            try
            {
                File.WriteAllText(path, ToJson(database, includeUnityData), new UTF8Encoding(false));
                var stored = DialogueJsonImporter.ToStoredPath(path);
                if (stored.StartsWith("Assets/"))
                    AssetDatabase.ImportAsset(stored);
            }
            finally
            {
                IsExporting = false;
            }
            Debug.Log($"[Dialogue] Exported {database.name} to {path}", database);
        }

        //------------- Builders -------------\\
        public static JObject ToJObject(DialogueDatabase database, bool includeUnityData)
        {
            var version = database.jsonVersion;
            var optionsFormat = version >= OptionsVersion;
            var root = new JObject();
            if (optionsFormat)
            {
                root["format"] = FormatName;
                root["version"] = version;
            }
            if (optionsFormat || database.characters.Count > 0)
                root["characters"] = new JArray(database.characters.Where(c => c != null).Select(WriteCharacter));
            // The new format always has the list, the old one only when it is not empty.
            if (optionsFormat || database.variables.Count > 0)
                root["variables"] = new JArray(database.variables.Select(WriteVariable));
            root["dialogues"] = new JArray(database.dialogues.Where(d => d != null).Select(d => WriteDialogue(d, includeUnityData, version)));
            MergeExtra(root, database.extraJson);
            Reorder(root, "format", "version", "project", "characters", "variables", "dialogues");
            return root;
        }

        private static JObject WriteCharacter(DialogueCharacter character)
        {
            var obj = new JObject { ["id"] = character.id ?? string.Empty, ["name"] = character.name ?? string.Empty };
            AddIfNotEmpty(obj, "color", character.color);
            MergeExtra(obj, character.extraJson);
            return obj;
        }

        private static JObject WriteVariable(DialogueVariable variable)
        {
            var obj = new JObject { ["name"] = variable.name };
            var value = variable.DefaultValue;
            obj["value"] = value.type switch
            {
                DialogueValueType.Bool => new JValue(value.boolValue),
                DialogueValueType.Number => NumberToken(value.numberValue),
                DialogueValueType.String => new JValue(value.stringValue),
                _ => JValue.CreateNull()
            };
            MergeExtra(obj, variable.extraJson);
            return obj;
        }

        private static JValue NumberToken(double number)
            => number == System.Math.Floor(number) && System.Math.Abs(number) < long.MaxValue ? new JValue((long)number) : new JValue(number);

        public static JObject WriteDialogue(DialogueGraph graph, bool includeUnityData, int version = 0)
        {
            var obj = new JObject
            {
                ["id"] = graph.id,
                ["title"] = graph.title,
                ["start"] = graph.startNodeId,
                ["nodes"] = new JArray(graph.nodes.Where(n => n != null).Select(n => WriteNode(n, includeUnityData, version)))
            };
            MergeExtra(obj, graph.extraJson);
            Reorder(obj, "id", "title", "character", "start", "nodes");
            if (includeUnityData)
            {
                var unity = new JObject { ["startX"] = Round(graph.startNodePosition.x), ["startY"] = Round(graph.startNodePosition.y) };
                AddIfNotEmpty(unity, "language", graph.sourceLanguage);
                var languages = graph.languages.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
                if (languages.Length > 0) unity["languages"] = new JArray(languages);
                obj[UnityKey] = unity;
            }
            return obj;
        }

        public static JObject WriteNode(DialogueNode node, bool includeUnityData, int version = 0)
        {
            var optionsFormat = version >= OptionsVersion;
            var obj = new JObject { ["id"] = node.id, ["type"] = node.TypeName };

            switch (node)
            {
                case LineNode line:
                    AddIfNotEmpty(obj, "speaker", line.speaker);
                    obj["text"] = line.text ?? string.Empty;
                    // In the new format emotion is a field of the file, in the old one it is Unity only data.
                    if (optionsFormat) AddIfNotEmpty(obj, "emotion", line.emotion);
                    AddIfNotEmpty(obj, "next", line.next);
                    break;

                case ChoiceNode choice:
                    var usedIds = new HashSet<string>();
                    obj[optionsFormat ? "options" : "choices"] = new JArray(choice.choices.Select((option, index) =>
                    {
                        var item = new JObject { ["text"] = option.text ?? string.Empty };
                        AddIfNotEmpty(item, "condition", option.condition);
                        if (option.maxPicks > 0) item["maxPicks"] = option.maxPicks;
                        AddIfNotEmpty(item, "next", option.next);
                        MergeExtra(item, option.extraJson);
                        if (optionsFormat)
                        {
                            item["id"] = OptionId(node.id, Str(item, "id"), index, usedIds);
                            Reorder(item, "id", "text", "condition", "maxPicks", "next");
                        }
                        return item;
                    }));
                    break;

                case ActionNode action:
                    obj["actions"] = new JArray(action.actions.Select(a =>
                    {
                        var item = new JObject
                        {
                            ["type"] = string.IsNullOrEmpty(a.type) ? "set" : a.type,
                            ["variable"] = a.variable ?? string.Empty,
                            ["op"] = string.IsNullOrEmpty(a.op) ? "=" : a.op,
                            ["value"] = a.value ?? string.Empty
                        };
                        MergeExtra(item, a.extraJson);
                        return item;
                    }));
                    AddIfNotEmpty(obj, "next", action.next);
                    break;

                case ConditionNode condition:
                    obj["condition"] = condition.condition ?? string.Empty;
                    AddIfNotEmpty(obj, "ifTrue", condition.ifTrue);
                    AddIfNotEmpty(obj, "ifFalse", condition.ifFalse);
                    break;

                case EndNode end:
                    AddIfNotEmpty(obj, "result", end.result);
                    break;

                case UnknownNode unknown:
                    AddIfNotEmpty(obj, "next", unknown.next);
                    break;
            }

            MergeExtra(obj, node.extraJson);
            if (includeUnityData)
                obj[UnityKey] = WriteUnityData(node, !optionsFormat);
            return obj;
        }

        // Option ids look like "<nodeId>.o_xxx". Options made in Unity (or copied from another node) get a valid one.
        private static string OptionId(string nodeId, string current, int index, HashSet<string> used)
        {
            var prefix = nodeId + ".";
            var id = current;
            if (!string.IsNullOrEmpty(id) && !id.StartsWith(prefix))
            {
                var dot = id.LastIndexOf('.');
                id = prefix + (dot >= 0 ? id.Substring(dot + 1) : id);
            }
            if (string.IsNullOrEmpty(id) || used.Contains(id))
            {
                var number = index;
                do id = $"{prefix}o_unity{number++}";
                while (used.Contains(id));
            }
            used.Add(id);
            return id;
        }

        private static JObject WriteUnityData(DialogueNode node, bool includeEmotion)
        {
            var unity = new JObject { ["x"] = Round(node.editorPosition.x), ["y"] = Round(node.editorPosition.y) };
            AddIfNotEmpty(unity, "event", node.onEnterEventKey);
            if (node.waitForEnterEvent) unity["waitEvent"] = true;

            switch (node)
            {
                case LineNode line:
                    if (includeEmotion) AddIfNotEmpty(unity, "emotion", line.emotion);
                    if (line.voiceClip != null)
                        unity["voiceClip"] = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(line.voiceClip));
                    var lineTranslations = WriteTranslations(line.translations);
                    if (lineTranslations.Count > 0) unity["translations"] = lineTranslations;
                    break;
                case ChoiceNode choice:
                    if (choice.maxTotalPicks > 0) unity["maxTotalPicks"] = choice.maxTotalPicks;
                    AddIfNotEmpty(unity, "limitNext", choice.limitReachedNext);
                    var exits = Enumerable.Range(0, choice.choices.Count).Where(i => choice.choices[i].isExit).ToArray();
                    if (exits.Length > 0) unity["exitChoices"] = new JArray(exits);
                    var optionData = new JArray();
                    for (var i = 0; i < choice.choices.Count; i++)
                    {
                        var option = choice.choices[i];
                        var item = new JObject { ["index"] = i };
                        AddIfNotEmpty(item, "event", option.eventKey);
                        if (option.waitForEvent) item["wait"] = true;
                        var optionTranslations = WriteTranslations(option.translations);
                        if (optionTranslations.Count > 0) item["translations"] = optionTranslations;
                        if (item.Count > 1) optionData.Add(item);
                    }
                    if (optionData.Count > 0) unity["optionData"] = optionData;
                    break;
            }
            return unity;
        }

        private static void AddIfNotEmpty(JObject obj, string key, string value)
        {
            if (!string.IsNullOrEmpty(value)) obj[key] = value;
        }

        private static int Round(float value) => Mathf.RoundToInt(value);
    }
}
