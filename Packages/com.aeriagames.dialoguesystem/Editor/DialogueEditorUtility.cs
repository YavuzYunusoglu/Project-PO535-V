using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DialogueSystem.Editor
{
    // Menu items and helpers shared by the editor tools.
    public static class DialogueEditorUtility
    {
        public const string MenuRoot = "Tools/Dialogue System/";
        private const string LastFolderKey = "DialogueSystem.LastJsonFolder";

        //------------- Ids -------------\\
        private static readonly System.Random random = new();
        private const string IdCharacters = "0123456789abcdefghijklmnopqrstuvwxyz";

        // Same style as the web editor: n_ + 10 base36 characters.
        public static string NewNodeId(DialogueGraph graph)
        {
            while (true)
            {
                var sb = new StringBuilder("n_");
                for (var i = 0; i < 10; i++)
                    sb.Append(IdCharacters[random.Next(IdCharacters.Length)]);
                var id = sb.ToString();
                if (graph == null || graph.FindNode(id) == null) return id;
            }
        }

        //------------- Import / Export Flows -------------\\
        public static DialogueDatabase ImportJsonWithDialog()
        {
            var folder = EditorPrefs.GetString(LastFolderKey, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            var jsonPath = EditorUtility.OpenFilePanel("Import Dialogue JSON", folder, "json");
            if (string.IsNullOrEmpty(jsonPath)) return null;
            EditorPrefs.SetString(LastFolderKey, Path.GetDirectoryName(jsonPath));
            return ImportJsonFile(jsonPath);
        }

        // Imports into a new database, or into the existing one linked to this file.
        public static DialogueDatabase ImportJsonFile(string jsonPath)
        {
            var existing = FindDatabaseForSource(DialogueJsonImporter.ToStoredPath(jsonPath));
            try
            {
                if (existing != null)
                {
                    DialogueJsonImporter.ImportInto(existing, jsonPath);
                    return existing;
                }

                var defaultName = DialogueJsonUtility.AssetNameFromJsonPath(jsonPath);
                var stored = DialogueJsonImporter.ToStoredPath(jsonPath);
                var defaultFolder = stored.StartsWith("Assets/") ? Path.GetDirectoryName(stored) : "Assets";
                var assetPath = EditorUtility.SaveFilePanelInProject("Save Dialogue Database", defaultName, "asset", "Where should the dialogue database be created?", defaultFolder);
                if (string.IsNullOrEmpty(assetPath)) return null;

                var database = DialogueJsonImporter.ImportToNewAsset(jsonPath, assetPath);
                EditorGUIUtility.PingObject(database);
                Selection.activeObject = database;
                return database;
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("Dialogue Import Failed", e.Message, "OK");
                Debug.LogException(e);
                return null;
            }
        }

        public static bool ExportWithDialog(DialogueDatabase database)
        {
            if (database == null) return false;
            var current = DialogueJsonImporter.ResolveSourcePath(database);
            var folder = !string.IsNullOrEmpty(current) ? Path.GetDirectoryName(current) : EditorPrefs.GetString(LastFolderKey, "");
            var fileName = !string.IsNullOrEmpty(current) ? Path.GetFileName(current) : database.name + ".unity.dialogue.json";
            var path = EditorUtility.SaveFilePanel("Export Dialogue JSON", folder, fileName, "json");
            if (string.IsNullOrEmpty(path)) return false;

            DialogueJsonExporter.ExportToFile(database, path, database.exportUnityData);
            Undo.RecordObject(database, "Set Dialogue Source");
            database.sourceJsonPath = DialogueJsonImporter.ToStoredPath(path);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            return true;
        }

        public static DialogueDatabase FindDatabaseForSource(string storedPath)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:DialogueDatabase"))
            {
                var database = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(AssetDatabase.GUIDToAssetPath(guid));
                if (database != null && string.Equals(database.sourceJsonPath, storedPath, StringComparison.OrdinalIgnoreCase))
                    return database;
            }
            return null;
        }

        //------------- Graph Assets -------------\\
        public static DialogueGraph CreateDialogue(DialogueDatabase database, string title)
        {
            var graph = ScriptableObject.CreateInstance<DialogueGraph>();
            graph.id = MakeUniqueDialogueId(database, title);
            graph.title = title;
            graph.database = database;
            graph.sourceLanguage = (DialogueSettingsProvider.GetOrCreateSettings(false) ?? DialogueSettings.Default).defaultLanguage;
            graph.name = DialogueJsonImporter.GraphAssetName(graph);

            Undo.RecordObject(database, "Create Dialogue");
            database.dialogues.Add(graph);
            AssetDatabase.AddObjectToAsset(graph, database);
            Undo.RegisterCreatedObjectUndo(graph, "Create Dialogue");
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            return graph;
        }

        public static void DeleteDialogue(DialogueGraph graph)
        {
            var database = graph.database;
            if (database != null)
            {
                Undo.RecordObject(database, "Delete Dialogue");
                database.dialogues.Remove(graph);
                EditorUtility.SetDirty(database);
            }
            Undo.DestroyObjectImmediate(graph);
            AssetDatabase.SaveAssets();
        }

        private static string MakeUniqueDialogueId(DialogueDatabase database, string title)
        {
            var baseId = new StringBuilder();
            foreach (var c in (title ?? "dialogue").ToLowerInvariant())
                baseId.Append(char.IsLetterOrDigit(c) && c < 128 ? c : '_');
            var id = baseId.Length > 0 ? baseId.ToString() : "dialogue";
            var candidate = id;
            for (var i = 2; database.FindDialogue(candidate) != null; i++)
                candidate = id + "_" + i;
            return candidate;
        }

        //------------- Menu -------------\\
        [MenuItem(MenuRoot + "Import JSON...", priority = 0)]
        private static void ImportMenu() => ImportJsonWithDialog();

        [MenuItem(MenuRoot + "Open Graph Editor", priority = 20)]
        private static void OpenGraphMenu() => DialogueGraphWindow.Open(Selection.activeObject as DialogueGraph);

        [MenuItem(MenuRoot + "Settings", priority = 40)]
        private static void OpenSettingsMenu() => SettingsService.OpenProjectSettings(DialogueSettingsProvider.SettingsPath);

        [MenuItem("Assets/Dialogue System/Import JSON As Dialogue Database", priority = 1000)]
        private static void ImportSelectedJson()
        {
            var path = AssetDatabase.GetAssetPath(Selection.activeObject);
            ImportJsonFile(Path.GetFullPath(path));
        }

        [MenuItem("Assets/Dialogue System/Import JSON As Dialogue Database", true)]
        private static bool ImportSelectedJsonValidate()
            => Selection.activeObject is TextAsset && AssetDatabase.GetAssetPath(Selection.activeObject).EndsWith(".json", StringComparison.OrdinalIgnoreCase);
    }
}
