using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DialogueSystem.Editor
{
    // Shared helpers of the JSON importer and exporter.
    internal static class DialogueJsonUtility
    {
        // Key of the optional Unity only data block written on nodes and dialogues.
        public const string UnityKey = "unity";

        // Version 2 of the web editor format: root "format"/"characters", choice nodes use "options".
        public const string FormatName = "umlstudio-dialogue";
        public const int OptionsVersion = 2;

        public static string Str(JObject obj, string key)
        {
            var token = obj[key];
            if (token == null || token.Type == JTokenType.Null) return null;
            return token.Type == JTokenType.String ? (string)token : token.ToString(Formatting.None);
        }

        public static int Int(JObject obj, string key)
        {
            var token = obj[key];
            if (token == null) return 0;
            return token.Type switch
            {
                JTokenType.Integer => (int)token,
                JTokenType.Float => (int)(double)token,
                JTokenType.String => int.TryParse((string)token, out var n) ? n : 0,
                _ => 0
            };
        }

        // Every property that is not in 'known', as compact JSON. Null when nothing is left.
        //------------- Translations -------------\\
        // { "en": { "text": "...", "source": "..." } }
        public static JObject WriteTranslations(List<LocalizedText> translations)
        {
            var obj = new JObject();
            foreach (var t in translations)
            {
                if (t == null || string.IsNullOrEmpty(t.language) || string.IsNullOrEmpty(t.text)) continue;
                obj[t.language] = new JObject { ["text"] = t.text, ["source"] = t.sourceText ?? string.Empty };
            }
            return obj;
        }

        public static List<LocalizedText> ReadTranslations(JToken token)
        {
            var list = new List<LocalizedText>();
            if (token is not JObject obj) return list;
            foreach (var pair in obj.Properties())
            {
                if (pair.Value is JObject item)
                    list.Add(new LocalizedText { language = pair.Name, text = Str(item, "text"), sourceText = Str(item, "source") });
                else if (pair.Value.Type == JTokenType.String)
                    list.Add(new LocalizedText { language = pair.Name, text = (string)pair.Value });
            }
            return list;
        }

        public static string Extra(JObject obj, ICollection<string> known)
        {
            var extra = new JObject();
            foreach (var property in obj.Properties())
            {
                if (!known.Contains(property.Name))
                    extra.Add(property.Name, property.Value.DeepClone());
            }
            return extra.Count > 0 ? extra.ToString(Formatting.None) : null;
        }

        // Appends stored extra fields to an object without overwriting known fields.
        public static void MergeExtra(JObject target, string extraJson)
        {
            if (string.IsNullOrEmpty(extraJson)) return;
            JObject extra;
            try
            {
                extra = JObject.Parse(extraJson);
            }
            catch (JsonException)
            {
                return;
            }
            foreach (var property in extra.Properties())
            {
                if (target[property.Name] == null)
                    target.Add(property.Name, property.Value);
            }
        }

        // Moves the listed keys to the front in the given order. Other keys keep their order after them.
        public static void Reorder(JObject obj, params string[] order)
        {
            var properties = new List<JProperty>(obj.Properties());
            var sorted = new List<JProperty>();
            foreach (var key in order)
            {
                var property = properties.Find(p => p.Name == key);
                if (property != null) sorted.Add(property);
            }
            foreach (var property in properties)
            {
                if (!sorted.Contains(property)) sorted.Add(property);
            }
            obj.RemoveAll();
            foreach (var property in sorted)
                obj.Add(property);
        }

        // Same layout as the web editor export: 2 spaces, LF line endings.
        public static string Write(JToken token)
        {
            using var writer = new StringWriter { NewLine = "\n" };
            using (var json = new JsonTextWriter(writer) { Formatting = Formatting.Indented, Indentation = 2 })
                token.WriteTo(json);
            return writer.ToString();
        }

        // Accepts a JSON text and reports parse problems in a readable way.
        public static JObject ParseRoot(string json)
        {
            var settings = new JsonLoadSettings { CommentHandling = CommentHandling.Ignore, DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Replace };
            return JObject.Parse(json, settings);
        }

        public static string AssetNameFromJsonPath(string path)
        {
            var name = Path.GetFileName(path);
            foreach (var suffix in new[] { ".unity.dialogue.json", ".dialogue.json", ".json" })
            {
                if (name.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase))
                    return name.Substring(0, name.Length - suffix.Length);
            }
            return Path.GetFileNameWithoutExtension(name);
        }
    }
}
