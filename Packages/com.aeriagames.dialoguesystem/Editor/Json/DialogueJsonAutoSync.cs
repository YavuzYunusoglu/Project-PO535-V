using System;
using UnityEditor;
using UnityEngine;

namespace DialogueSystem.Editor
{
    // Re-imports a database when its source JSON inside Assets/ changes (Auto Sync option).
    internal class DialogueJsonAutoSync : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (DialogueJsonExporter.IsExporting) return;

            foreach (var path in importedAssets)
            {
                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;

                foreach (var guid in AssetDatabase.FindAssets("t:DialogueDatabase"))
                {
                    var database = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(AssetDatabase.GUIDToAssetPath(guid));
                    if (database == null || !database.autoSync) continue;
                    if (!string.Equals(database.sourceJsonPath, path, StringComparison.OrdinalIgnoreCase)) continue;

                    // Delay: creating sub assets inside the import callback is not allowed.
                    EditorApplication.delayCall += () =>
                    {
                        try
                        {
                            DialogueJsonImporter.Reimport(database);
                            DialogueGraphWindow.RefreshOpenWindows();
                        }
                        catch (Exception e)
                        {
                            Debug.LogError($"[Dialogue] Auto sync of {path} failed: {e.Message}", database);
                        }
                    };
                }
            }
        }
    }
}
