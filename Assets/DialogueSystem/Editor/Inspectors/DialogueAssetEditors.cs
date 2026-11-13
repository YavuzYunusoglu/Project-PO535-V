using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DialogueSystem.Editor
{
    [CustomEditor(typeof(DialogueGraph))]
    public class DialogueGraphEditor : UnityEditor.Editor
    {
        private bool showRaw;

        public override void OnInspectorGUI()
        {
            var graph = (DialogueGraph)target;
            EditorGUILayout.LabelField(graph.DisplayName, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Id", graph.id);
            EditorGUILayout.LabelField("Nodes", graph.nodes.Count.ToString());
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Database", graph.database, typeof(DialogueDatabase), false);

            EditorGUILayout.Space(6);
            if (GUILayout.Button("Open Graph Editor", GUILayout.Height(30)))
                DialogueGraphWindow.Open(graph);

            var issues = DialogueGraphValidator.Validate(graph);
            var errors = issues.Count(i => i.severity == IssueSeverity.Error);
            var warnings = issues.Count - errors;
            if (errors > 0) EditorGUILayout.HelpBox($"{errors} error(s). Open the graph editor to fix them.", MessageType.Error);
            else if (warnings > 0) EditorGUILayout.HelpBox($"{warnings} warning(s).", MessageType.Warning);

            EditorGUILayout.Space(6);
            showRaw = EditorGUILayout.Foldout(showRaw, "Raw Data", true);
            if (showRaw) DrawDefaultInspector();
        }
    }

    [CustomEditor(typeof(DialogueDatabase))]
    public class DialogueDatabaseEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var database = (DialogueDatabase)target;
            serializedObject.Update();

            EditorGUILayout.LabelField("Source JSON", string.IsNullOrEmpty(database.sourceJsonPath) ? "-" : database.sourceJsonPath, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("autoSync"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("exportUnityData"));

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(database.sourceJsonPath)))
                {
                    if (GUILayout.Button("Re-import"))
                    {
                        DialogueJsonImporter.Reimport(database);
                        DialogueGraphWindow.RefreshOpenWindows();
                    }
                }
                if (GUILayout.Button("Import From File..."))
                {
                    var path = EditorUtility.OpenFilePanel("Import Dialogue JSON", "", "json");
                    if (!string.IsNullOrEmpty(path))
                    {
                        DialogueJsonImporter.ImportInto(database, path);
                        DialogueGraphWindow.RefreshOpenWindows();
                    }
                }
                if (GUILayout.Button("Export JSON..."))
                    DialogueEditorUtility.ExportWithDialog(database);
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Dialogues", EditorStyles.boldLabel);
            foreach (var dialogue in database.dialogues.Where(d => d != null).ToList())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(dialogue.DisplayName, $"{dialogue.nodes.Count} nodes");
                    if (GUILayout.Button("Open", GUILayout.Width(60)))
                        DialogueGraphWindow.Open(dialogue);
                }
            }
            if (GUILayout.Button("New Dialogue"))
                DialogueGraphWindow.Open(DialogueEditorUtility.CreateDialogue(database, "New Dialogue"));

            EditorGUILayout.Space(8);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("jsonVersion"), new GUIContent("JSON Version"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("characters"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("variables"), true);
            serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomEditor(typeof(DialogueRunner))]
    public class DialogueRunnerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var runner = (DialogueRunner)target;
            if (serializedObject.FindProperty("view").objectReferenceValue == null)
                EditorGUILayout.HelpBox("No view assigned. Use Tools > Dialogue System > Create Default Dialogue UI, or assign a component that implements IDialogueView.", MessageType.Warning);

            DrawDefaultInspector();

            if (!Application.isPlaying) return;
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Runtime", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Running", runner.IsRunning ? runner.CurrentGraph.DisplayName : "No");
            if (runner.IsRunning)
            {
                EditorGUILayout.LabelField("Node", runner.Processor.CurrentNode?.id ?? "-");
                if (GUILayout.Button("Stop Dialogue")) runner.Stop();
            }
            Repaint();
        }
    }
}
