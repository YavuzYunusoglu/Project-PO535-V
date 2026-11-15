using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using static DialogueSystem.Editor.DialogueJsonUtility;

namespace DialogueSystem.Editor
{
    // Reads the web editor's dialogue JSON into DialogueDatabase / DialogueGraph assets.
    // Re-import merges by node id, so Unity only data (positions, limits, portraits...) is kept.
    public static class DialogueJsonImporter
    {
        //------------- Parsed Data -------------\\
        public class ParsedDialogue
        {
            public string id;
            public string title;
            public string start;
            public string extraJson;
            public Vector2? startPosition;
            // Unity only, null when the file has no "unity" block.
            public string sourceLanguage;
            public List<string> languages;
            public List<DialogueNode> nodes = new();
            public HashSet<string> nodesWithUnityData = new();
            // True when "emotion" is a field of the JSON format, so the file decides it on re-import.
            public bool emotionInJson;
        }

        public class ParsedFile
        {
            public int version;
            public List<DialogueCharacter> characters = new();
            public List<DialogueVariable> variables = new();
            public List<ParsedDialogue> dialogues = new();
            public string extraJson;
        }

        //------------- Parse -------------\\
        public static ParsedFile Parse(string json)
        {
            var root = ParseRoot(json);
            var file = new ParsedFile
            {
                version = DetectVersion(root),
                extraJson = Extra(root, new[] { "characters", "variables", "dialogues" })
            };

            if (root["characters"] is JArray characters)
            {
                foreach (var token in characters.OfType<JObject>())
                {
                    file.characters.Add(new DialogueCharacter
                    {
                        id = Str(token, "id"),
                        name = Str(token, "name"),
                        color = Str(token, "color"),
                        extraJson = Extra(token, new[] { "id", "name", "color" })
                    });
                }
            }

            if (root["variables"] is JArray variables)
            {
                foreach (var token in variables.OfType<JObject>())
                    file.variables.Add(ParseVariable(token));
            }

            if (root["dialogues"] is JArray dialogues)
            {
                foreach (var token in dialogues.OfType<JObject>())
                {
                    var dialogue = ParseDialogue(token, file.version);
                    dialogue.emotionInJson = file.version >= OptionsVersion;
                    file.dialogues.Add(dialogue);
                }
            }
            else
            {
                throw new FormatException("JSON has no 'dialogues' array. Is this a dialogue export?");
            }

            return file;
        }

        // Old files have no version. Files with "options" on choice nodes count as version 2 even without one.
        private static int DetectVersion(JObject root)
        {
            var version = Int(root, "version");
            if (version >= OptionsVersion) return version;
            if (Str(root, "format") == FormatName && version == 0) return OptionsVersion;
            if (root["characters"] is JArray) return OptionsVersion;
            if (root["dialogues"] is JArray dialogues)
            {
                foreach (var dialogue in dialogues.OfType<JObject>())
                {
                    if (dialogue["nodes"] is JArray nodes && nodes.OfType<JObject>().Any(n => n["options"] is JArray))
                        return OptionsVersion;
                }
            }
            return version;
        }

        private static DialogueVariable ParseVariable(JObject obj)
        {
            var variable = new DialogueVariable
            {
                name = Str(obj, "name"),
                extraJson = Extra(obj, new[] { "name", "value" })
            };
            var value = obj["value"];
            switch (value?.Type)
            {
                case JTokenType.Boolean:
                    variable.type = DialogueValueType.Bool;
                    variable.value = (bool)value ? "true" : "false";
                    break;
                case JTokenType.Integer:
                case JTokenType.Float:
                    variable.type = DialogueValueType.Number;
                    variable.value = value.ToString(Newtonsoft.Json.Formatting.None);
                    break;
                case JTokenType.String:
                    variable.type = DialogueValueType.String;
                    variable.value = (string)value;
                    break;
                default:
                    variable.type = DialogueValueType.Null;
                    variable.value = string.Empty;
                    break;
            }
            return variable;
        }

        private static ParsedDialogue ParseDialogue(JObject obj, int version)
        {
            var dialogue = new ParsedDialogue
            {
                id = Str(obj, "id"),
                title = Str(obj, "title"),
                start = Str(obj, "start"),
                extraJson = Extra(obj, new[] { "id", "title", "start", "nodes", UnityKey })
            };

            if (obj[UnityKey] is JObject unity)
            {
                if (unity["startX"] != null)
                    dialogue.startPosition = new Vector2((float)unity["startX"], (float)unity["startY"]);
                if (unity["language"] != null || unity["languages"] != null)
                {
                    dialogue.sourceLanguage = Str(unity, "language");
                    dialogue.languages = unity["languages"] is JArray languages
                        ? languages.Select(l => (string)l).Where(l => !string.IsNullOrWhiteSpace(l)).ToList()
                        : new List<string>();
                }
            }

            if (obj["nodes"] is JArray nodes)
            {
                foreach (var token in nodes.OfType<JObject>())
                {
                    var node = ParseNode(token, out var hasUnityData, version);
                    dialogue.nodes.Add(node);
                    if (hasUnityData) dialogue.nodesWithUnityData.Add(node.id);
                }
            }
            return dialogue;
        }

        public static DialogueNode ParseNode(JObject obj, out bool hasUnityData, int version = 0)
        {
            var optionsFormat = version >= OptionsVersion;
            var type = Str(obj, "type");
            var known = new List<string> { "id", "type", UnityKey };
            DialogueNode node;

            switch (type)
            {
                case "line":
                    node = new LineNode
                    {
                        speaker = Str(obj, "speaker"),
                        text = Str(obj, "text"),
                        next = Str(obj, "next")
                    };
                    known.AddRange(new[] { "speaker", "text", "next" });
                    // Emotion is a field of the new format. In old files it stays an unknown field.
                    if (optionsFormat)
                    {
                        ((LineNode)node).emotion = Str(obj, "emotion");
                        known.Add("emotion");
                    }
                    break;

                case "choice":
                    var choice = new ChoiceNode();
                    // Version 2 files name the list "options", older ones "choices".
                    if ((obj["options"] ?? obj["choices"]) is JArray choices)
                    {
                        foreach (var option in choices.OfType<JObject>())
                        {
                            choice.choices.Add(new ChoiceOption
                            {
                                text = Str(option, "text"),
                                condition = Str(option, "condition"),
                                maxPicks = Int(option, "maxPicks"),
                                next = Str(option, "next"),
                                extraJson = Extra(option, new[] { "text", "condition", "maxPicks", "next" })
                            });
                        }
                    }
                    node = choice;
                    known.AddRange(new[] { "options", "choices" });
                    break;

                case "action":
                    var action = new ActionNode { next = Str(obj, "next") };
                    if (obj["actions"] is JArray actions)
                    {
                        foreach (var item in actions.OfType<JObject>())
                        {
                            action.actions.Add(new DialogueAction
                            {
                                type = Str(item, "type"),
                                variable = Str(item, "variable"),
                                op = Str(item, "op") ?? "=",
                                value = Str(item, "value"),
                                extraJson = Extra(item, new[] { "type", "variable", "op", "value" })
                            });
                        }
                    }
                    node = action;
                    known.AddRange(new[] { "actions", "next" });
                    break;

                case "condition":
                    node = new ConditionNode
                    {
                        condition = Str(obj, "condition"),
                        ifTrue = Str(obj, "ifTrue"),
                        ifFalse = Str(obj, "ifFalse")
                    };
                    known.AddRange(new[] { "condition", "ifTrue", "ifFalse" });
                    break;

                case "end":
                    node = new EndNode { result = Str(obj, "result") };
                    known.Add("result");
                    break;

                default:
                    node = new UnknownNode { typeName = type, next = Str(obj, "next") };
                    known.Add("next");
                    break;
            }

            node.id = Str(obj, "id");
            node.extraJson = Extra(obj, known);

            hasUnityData = obj[UnityKey] is JObject;
            if (hasUnityData)
                ApplyUnityData(node, (JObject)obj[UnityKey]);
            return node;
        }

        // Reads the optional "unity" block written by the exporter.
        private static void ApplyUnityData(DialogueNode node, JObject unity)
        {
            if (unity["x"] != null)
                node.editorPosition = new Vector2((float)unity["x"], (float)unity["y"]);
            node.onEnterEventKey = Str(unity, "event");
            node.waitForEnterEvent = unity["waitEvent"]?.Type == JTokenType.Boolean && (bool)unity["waitEvent"];

            switch (node)
            {
                case LineNode line:
                    if (unity["emotion"] != null) line.emotion = Str(unity, "emotion");
                    var clipGuid = Str(unity, "voiceClip");
                    if (!string.IsNullOrEmpty(clipGuid))
                        line.voiceClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(clipGuid));
                    line.translations = ReadTranslations(unity["translations"]);
                    break;
                case ChoiceNode choice:
                    choice.maxTotalPicks = Int(unity, "maxTotalPicks");
                    choice.limitReachedNext = Str(unity, "limitNext");
                    if (unity["exitChoices"] is JArray exits)
                    {
                        foreach (var index in exits.Select(t => (int)t))
                        {
                            if (index >= 0 && index < choice.choices.Count)
                                choice.choices[index].isExit = true;
                        }
                    }
                    if (unity["optionData"] is JArray optionData)
                    {
                        foreach (var item in optionData.OfType<JObject>())
                        {
                            var index = Int(item, "index");
                            if (index < 0 || index >= choice.choices.Count) continue;
                            var option = choice.choices[index];
                            option.eventKey = Str(item, "event");
                            option.waitForEvent = item["wait"]?.Type == JTokenType.Boolean && (bool)item["wait"];
                            option.translations = ReadTranslations(item["translations"]);
                        }
                    }
                    break;
            }
        }

        //------------- Assets -------------\\
        // Creates a new database asset from a JSON file.
        public static DialogueDatabase ImportToNewAsset(string jsonPath, string assetPath)
        {
            var parsed = Parse(File.ReadAllText(jsonPath));
            var database = ScriptableObject.CreateInstance<DialogueDatabase>();
            database.sourceJsonPath = ToStoredPath(jsonPath);
            AssetDatabase.CreateAsset(database, assetPath);
            Apply(database, parsed);
            Debug.Log($"[Dialogue] Imported {parsed.dialogues.Count} dialogue(s) from {Path.GetFileName(jsonPath)} into {assetPath}", database);
            return database;
        }

        // Re-reads the source file of the database and merges it.
        public static bool Reimport(DialogueDatabase database)
        {
            var path = ResolveSourcePath(database);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Debug.LogWarning($"[Dialogue] Source JSON of '{database.name}' not found: {database.sourceJsonPath}", database);
                return false;
            }
            ImportInto(database, path);
            return true;
        }

        public static void ImportInto(DialogueDatabase database, string jsonPath)
        {
            var parsed = Parse(File.ReadAllText(jsonPath));
            database.sourceJsonPath = ToStoredPath(jsonPath);
            Apply(database, parsed);
            Debug.Log($"[Dialogue] Re-imported {Path.GetFileName(jsonPath)} into {database.name}", database);
        }

        // Merges parsed data into the database and its graph sub assets.
        public static void Apply(DialogueDatabase database, ParsedFile parsed)
        {
            Undo.RegisterCompleteObjectUndo(database, "Import Dialogue JSON");
            database.jsonVersion = parsed.version;
            database.characters = parsed.characters;
            database.variables = parsed.variables;
            database.extraJson = parsed.extraJson;

            var databasePath = AssetDatabase.GetAssetPath(database);
            foreach (var dialogue in parsed.dialogues)
            {
                var graph = database.FindDialogue(dialogue.id);
                if (graph == null)
                {
                    graph = ScriptableObject.CreateInstance<DialogueGraph>();
                    graph.id = dialogue.id;
                    database.dialogues.Add(graph);
                    if (!string.IsNullOrEmpty(databasePath))
                        AssetDatabase.AddObjectToAsset(graph, database);
                }
                else
                {
                    Undo.RegisterCompleteObjectUndo(graph, "Import Dialogue JSON");
                }
                MergeGraph(graph, dialogue);
                graph.database = database;
                graph.name = GraphAssetName(graph);
                EditorUtility.SetDirty(graph);
            }

            database.dialogues.RemoveAll(d => d == null);
            foreach (var graph in database.dialogues)
            {
                if (parsed.dialogues.All(d => d.id != graph.id))
                    Debug.LogWarning($"[Dialogue] '{graph.DisplayName}' is not in the JSON file anymore. It was kept; delete it from the graph editor if you don't need it.", graph);
            }

            EditorUtility.SetDirty(database);
            if (!string.IsNullOrEmpty(databasePath))
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(databasePath);
            }
        }

        public static void MergeGraph(DialogueGraph graph, ParsedDialogue dialogue)
        {
            var oldNodes = new Dictionary<string, DialogueNode>();
            foreach (var node in graph.nodes)
            {
                if (node != null && !string.IsNullOrEmpty(node.id))
                    oldNodes[node.id] = node;
            }

            var unplaced = new List<DialogueNode>();
            foreach (var node in dialogue.nodes)
            {
                if (dialogue.nodesWithUnityData.Contains(node.id)) continue;
                if (oldNodes.TryGetValue(node.id ?? string.Empty, out var old) && old.GetType() == node.GetType())
                    CopyUnityData(old, node, !dialogue.emotionInJson);
                else
                    unplaced.Add(node);
            }

            var firstImport = oldNodes.Count == 0;
            graph.id = dialogue.id;
            graph.title = dialogue.title;
            graph.startNodeId = dialogue.start;
            graph.extraJson = dialogue.extraJson;
            graph.nodes = dialogue.nodes;
            if (dialogue.startPosition.HasValue)
                graph.startNodePosition = dialogue.startPosition.Value;
            if (dialogue.languages != null)
            {
                graph.sourceLanguage = dialogue.sourceLanguage;
                graph.languages = dialogue.languages;
            }
            else if (firstImport && string.IsNullOrEmpty(graph.sourceLanguage))
            {
                graph.sourceLanguage = DialogueSettings.Default.defaultLanguage;
            }
            graph.RebuildLookup();

            if (firstImport && dialogue.nodesWithUnityData.Count == 0)
                DialogueAutoLayout.LayoutAll(graph);
            else if (unplaced.Count > 0)
                DialogueAutoLayout.PlaceNew(graph, unplaced);
        }

        // Keeps Unity only fields of a node that also exists in the new JSON.
        private static void CopyUnityData(DialogueNode from, DialogueNode to, bool keepEmotion)
        {
            to.editorPosition = from.editorPosition;
            to.onEnterEventKey = from.onEnterEventKey;
            to.waitForEnterEvent = from.waitForEnterEvent;

            switch (from)
            {
                case LineNode oldLine when to is LineNode line:
                    if (keepEmotion) line.emotion = oldLine.emotion;
                    line.voiceClip = oldLine.voiceClip;
                    line.translations = DialogueTranslations.Copy(oldLine.translations);
                    break;
                case ChoiceNode oldChoice when to is ChoiceNode choice:
                    choice.maxTotalPicks = oldChoice.maxTotalPicks;
                    choice.limitReachedNext = oldChoice.limitReachedNext;
                    for (var i = 0; i < choice.choices.Count; i++)
                    {
                        var option = choice.choices[i];
                        var match = FindOldOption(oldChoice, option, i, choice.choices.Count);
                        if (match == null) continue;
                        option.isExit = match.isExit;
                        option.eventKey = match.eventKey;
                        option.waitForEvent = match.waitForEvent;
                        // A changed source text keeps the translation; it is marked as outdated.
                        option.translations = DialogueTranslations.Copy(match.translations);
                    }
                    break;
            }
        }

        // Option id (new format), then same index and text, then same text, then same index if the count did not change.
        private static ChoiceOption FindOldOption(ChoiceNode oldChoice, ChoiceOption option, int index, int newCount)
        {
            var id = OptionIdOf(option);
            if (!string.IsNullOrEmpty(id))
            {
                var byId = oldChoice.choices.Find(o => OptionIdOf(o) == id);
                if (byId != null) return byId;
            }
            if (index < oldChoice.choices.Count && oldChoice.choices[index].text == option.text)
                return oldChoice.choices[index];
            var byText = oldChoice.choices.Find(o => o.text == option.text);
            if (byText != null) return byText;
            return oldChoice.choices.Count == newCount ? oldChoice.choices[index] : null;
        }

        private static string OptionIdOf(ChoiceOption option)
        {
            if (string.IsNullOrEmpty(option.extraJson)) return null;
            try { return Str(JObject.Parse(option.extraJson), "id"); }
            catch { return null; }
        }

        //------------- Paths -------------\\
        // Paths inside the project are stored relative (Assets/...), others absolute.
        public static string ToStoredPath(string path)
        {
            var full = Path.GetFullPath(path).Replace('\\', '/');
            var project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/') + "/";
            return full.StartsWith(project, StringComparison.OrdinalIgnoreCase) ? full.Substring(project.Length) : full;
        }

        public static string ResolveSourcePath(DialogueDatabase database)
        {
            if (database == null || string.IsNullOrEmpty(database.sourceJsonPath)) return null;
            return Path.IsPathRooted(database.sourceJsonPath)
                ? database.sourceJsonPath
                : Path.GetFullPath(Path.Combine(Application.dataPath, "..", database.sourceJsonPath));
        }

        public static string GraphAssetName(DialogueGraph graph)
        {
            var name = string.IsNullOrEmpty(graph.title) ? graph.id : graph.title;
            return string.IsNullOrEmpty(name) ? "Dialogue" : name;
        }
    }
}
