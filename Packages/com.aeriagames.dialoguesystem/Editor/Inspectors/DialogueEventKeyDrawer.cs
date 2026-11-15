using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DialogueSystem.Editor
{
    // Text field with a dropdown of the event keys found in code, scenes and dialogues.
    [CustomPropertyDrawer(typeof(DialogueEventKeyAttribute))]
    public class DialogueEventKeyDrawer : PropertyDrawer
    {
        private const float ButtonWidth = 20f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            label = EditorGUI.BeginProperty(position, label, property);
            var fieldRect = new Rect(position.x, position.y, position.width - ButtonWidth - 2, position.height);
            var buttonRect = new Rect(position.xMax - ButtonWidth, position.y, ButtonWidth, position.height);

            EditorGUI.BeginChangeCheck();
            var value = EditorGUI.TextField(fieldRect, label, property.stringValue);
            if (EditorGUI.EndChangeCheck()) property.stringValue = value.Trim();

            if (GUI.Button(buttonRect, new GUIContent("▾", "Pick a known event key"), EditorStyles.miniButton))
                ShowMenu(property);
            EditorGUI.EndProperty();
        }

        private static void ShowMenu(SerializedProperty property)
        {
            var serializedObject = property.serializedObject;
            var path = property.propertyPath;
            var current = property.stringValue;
            var keys = DialogueEventKeys.Collect(serializedObject.targetObject);

            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("(none)"), string.IsNullOrEmpty(current), () => Set(serializedObject, path, string.Empty));
            if (keys.Count > 0) menu.AddSeparator(string.Empty);
            foreach (var pair in keys)
            {
                var key = pair.Key;
                // Slashes would make sub menus.
                var text = $"{key.Replace('/', '∕')}   ({pair.Value})";
                menu.AddItem(new GUIContent(text), key == current, () => Set(serializedObject, path, key));
            }
            if (keys.Count == 0)
                menu.AddDisabledItem(new GUIContent("No keys yet. Type a new one, then bind it on the DialogueRunner or with [DialogueEvent]."));
            menu.ShowAsContext();
        }

        private static void Set(SerializedObject serializedObject, string path, string value)
        {
            if (serializedObject.targetObject == null) return;
            serializedObject.Update();
            var property = serializedObject.FindProperty(path);
            if (property == null) return;
            property.stringValue = value;
            serializedObject.ApplyModifiedProperties();
        }
    }

    // Finds known event keys. Value = where the key was found.
    public static class DialogueEventKeys
    {
        public static SortedDictionary<string, string> Collect(Object context)
        {
            var keys = new SortedDictionary<string, string>();

            void Add(string key, string source)
            {
                if (string.IsNullOrWhiteSpace(key)) return;
                if (keys.TryGetValue(key, out var existing))
                {
                    if (!existing.Contains(source)) keys[key] = existing + ", " + source;
                }
                else
                {
                    keys[key] = source;
                }
            }

            // [DialogueEvent("key")] methods
            foreach (var method in TypeCache.GetMethodsWithAttribute<DialogueEventAttribute>())
            {
                foreach (var attribute in method.GetCustomAttributes(typeof(DialogueEventAttribute), false).Cast<DialogueEventAttribute>())
                    Add(attribute.Key, "code");
            }

            // Runner bindings in the open scenes
            foreach (var runner in Object.FindObjectsByType<DialogueRunner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var binding in runner.EventBindings)
                    Add(binding.key, "scene");
            }

            // Keys used by the dialogues of the same database
            var database = context switch
            {
                DialogueGraph graph => graph.database,
                DialogueDatabase db => db,
                _ => null
            };
            if (database != null)
            {
                foreach (var graph in database.dialogues.Where(g => g != null))
                {
                    foreach (var node in graph.nodes.Where(n => n != null))
                    {
                        Add(node.onEnterEventKey, "dialogue");
                        if (node is EndNode end) Add(end.result, "end result");
                        if (node is ChoiceNode choice)
                        {
                            foreach (var option in choice.choices)
                                Add(option.eventKey, "dialogue");
                        }
                    }
                }
            }
            return keys;
        }
    }
}
