using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DialogueSystem.Editor
{
    // Project Settings > Dialogue System page.
    public static class DialogueSettingsProvider
    {
        public const string SettingsPath = "Project/Dialogue System";
        // Created in the project (not in the package) so it can be edited.
        public const string DefaultAssetPath = "Assets/Resources/DialogueSettings.asset";

        private static UnityEditor.Editor cachedEditor;

        public static DialogueSettings GetOrCreateSettings(bool create)
        {
            var settings = Resources.Load<DialogueSettings>(DialogueSettings.ResourcePath);
            if (settings == null)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:DialogueSettings"))
                {
                    settings = AssetDatabase.LoadAssetAtPath<DialogueSettings>(AssetDatabase.GUIDToAssetPath(guid));
                    if (settings != null) break;
                }
            }

            if (settings == null && create)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DefaultAssetPath));
                settings = ScriptableObject.CreateInstance<DialogueSettings>();
                AssetDatabase.CreateAsset(settings, DefaultAssetPath);
                AssetDatabase.SaveAssets();
            }
            return settings;
        }

        [SettingsProvider]
        private static SettingsProvider CreateProvider()
        {
            return new SettingsProvider(SettingsPath, SettingsScope.Project)
            {
                label = "Dialogue System",
                keywords = new[] { "dialogue", "typewriter", "portrait", "blip", "history", "choice", "speaker", "language", "localization", "translation" },
                guiHandler = _ => DrawSettings()
            };
        }

        private static void DrawSettings()
        {
            var settings = GetOrCreateSettings(true);
            var path = AssetDatabase.GetAssetPath(settings);

            EditorGUILayout.Space(4);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Settings Asset", settings, typeof(DialogueSettings), false);
            if (!path.Replace('\\', '/').Contains("/Resources/"))
                EditorGUILayout.HelpBox("This asset is not in a Resources folder. Assign it on the DialogueRunner, or move it to a Resources folder so it is found automatically.", MessageType.Warning);
            EditorGUILayout.HelpBox("Every presentation feature is optional. Turn a feature off here, or leave its reference empty on the DialogueView.", MessageType.None);

            UnityEditor.Editor.CreateCachedEditor(settings, null, ref cachedEditor);
            EditorGUI.indentLevel++;
            cachedEditor.OnInspectorGUI();
            EditorGUI.indentLevel--;

            DrawLanguageTools(settings);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Tools", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Import JSON...")) DialogueEditorUtility.ImportJsonWithDialog();
                if (GUILayout.Button("Create Default Dialogue UI")) DefaultDialogueUIBuilder.CreateInScene();
                if (GUILayout.Button("New Speaker Profile")) CreateSpeakerProfile(settings);
            }
        }

        private static void DrawLanguageTools(DialogueSettings settings)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Current Language", EditorStyles.boldLabel);
            if (settings.FindLanguage(settings.defaultLanguage) == null)
                EditorGUILayout.HelpBox($"Default language '{settings.defaultLanguage}' is not in the language list.", MessageType.Warning);

            var codes = settings.languages.Where(l => l != null && !string.IsNullOrWhiteSpace(l.code)).Select(l => l.code.Trim()).ToList();
            var current = DialogueLocalization.CurrentLanguage;
            var index = codes.FindIndex(c => DialogueTranslations.SameLanguage(c, current));
            var labels = settings.languages.Where(l => l != null && !string.IsNullOrWhiteSpace(l.code)).Select(l => $"{l.code.Trim()} - {l.DisplayName}").ToList();
            if (index < 0)
            {
                codes.Add(current);
                labels.Add($"{current} (not in the list)");
                index = codes.Count - 1;
            }

            var picked = EditorGUILayout.Popup(new GUIContent("Language", "Language used now. In Play Mode the open dialogue switches at once. The game changes it with DialogueLocalization.SetLanguage(code)."), index, labels.ToArray());
            if (picked != index) DialogueLocalization.SetLanguage(codes[picked]);

            using (new EditorGUILayout.HorizontalScope())
            {
                var saved = PlayerPrefs.HasKey(DialogueLocalization.PlayerPrefsKey) ? PlayerPrefs.GetString(DialogueLocalization.PlayerPrefsKey) : "-";
                EditorGUILayout.LabelField("Saved Player Choice", saved);
                if (GUILayout.Button("Clear", GUILayout.Width(60))) DialogueLocalization.ResetLanguage();
            }
        }

        private static void CreateSpeakerProfile(DialogueSettings settings)
        {
            var path = EditorUtility.SaveFilePanelInProject("New Speaker Profile", "SpeakerProfile", "asset", "Speaker profile asset", "Assets");
            if (string.IsNullOrEmpty(path)) return;
            var profile = ScriptableObject.CreateInstance<SpeakerProfile>();
            profile.speakerKey = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(profile, path);
            Undo.RecordObject(settings, "Add Speaker Profile");
            settings.speakers.Add(profile);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Selection.activeObject = profile;
        }
    }
}
