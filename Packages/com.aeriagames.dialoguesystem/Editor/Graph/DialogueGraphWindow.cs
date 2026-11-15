using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace DialogueSystem.Editor
{
    // Visual node editor for DialogueGraph assets. Double click a dialogue asset to open it.
    public class DialogueGraphWindow : EditorWindow
    {
        private enum Tab
        {
            Node,
            Dialogue,
            Variables,
            Issues
        }

        //------------- State -------------\\
        [SerializeField]
        private DialogueGraph graph;
        [SerializeField]
        private Tab tab;
        [SerializeField]
        private bool showMiniMap = true;
        [SerializeField]
        private string editLanguage;

        private DialogueGraphView graphView;
        private IMGUIContainer inspector;
        private ToolbarMenu dialogueMenu;
        private ToolbarMenu languageMenu;
        private Label emptyLabel;
        private DialogueNode selectedNode;
        private SerializedObject serializedGraph;
        private SerializedObject serializedDatabase;
        private Vector2 scroll;
        private string renameIdBuffer;

        //------------- Open -------------\\
        public static DialogueGraphWindow Open(DialogueGraph target)
        {
            var window = GetWindow<DialogueGraphWindow>();
            window.minSize = new Vector2(700, 400);
            if (target != null) window.Load(target);
            window.Show();
            window.Focus();
            return window;
        }

        [OnOpenAsset(0)]
        private static bool OnOpenAsset(int instanceId, int line)
        {
#pragma warning disable CS0618
            var asset = EditorUtility.InstanceIDToObject(instanceId);
#pragma warning restore CS0618
            switch (asset)
            {
                case DialogueGraph dialogue:
                    Open(dialogue);
                    return true;
                case DialogueDatabase database when database.dialogues.Count > 0:
                    Open(database.dialogues[0]);
                    return true;
                default:
                    return false;
            }
        }

        // Called after re-imports so open windows show the new data.
        public static void RefreshOpenWindows()
        {
            foreach (var window in Resources.FindObjectsOfTypeAll<DialogueGraphWindow>())
                window.Load(window.graph);
        }

        //------------- Lifecycle -------------\\
        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.update += UpdateLiveNode;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.update -= UpdateLiveNode;
            graphView?.Dispose();
        }

        private void CreateGUI()
        {
            var root = rootVisualElement;
            root.Add(BuildToolbar());

            var split = new TwoPaneSplitView(1, 340, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            root.Add(split);

            var left = new VisualElement { style = { flexGrow = 1 } };
            graphView = new DialogueGraphView(this);
            graphView.NodeSelected += node =>
            {
                selectedNode = node;
                renameIdBuffer = node?.id;
                if (node != null) tab = Tab.Node;
                inspector?.MarkDirtyRepaint();
            };
            graphView.GraphChanged += () => inspector?.MarkDirtyRepaint();
            graphView.MiniMapVisible = showMiniMap;
            left.Add(graphView);

            emptyLabel = new Label("Open a dialogue asset or use 'Import JSON' to start.")
            {
                style =
                {
                    position = Position.Absolute, left = 0, right = 0, top = 0, bottom = 0,
                    unityTextAlign = TextAnchor.MiddleCenter, fontSize = 14, color = Color.gray
                },
                pickingMode = PickingMode.Ignore
            };
            left.Add(emptyLabel);
            split.Add(left);

            inspector = new IMGUIContainer(DrawInspector) { style = { flexGrow = 1 } };
            var right = new ScrollView();
            right.style.flexGrow = 1;
            right.Add(inspector);
            split.Add(right);

            Load(graph);
        }

        private void Load(DialogueGraph target)
        {
            graph = target;
            selectedNode = null;
            serializedGraph = graph != null ? new SerializedObject(graph) : null;
            serializedDatabase = graph != null && graph.database != null ? new SerializedObject(graph.database) : null;
            titleContent = new GUIContent(graph != null ? graph.DisplayName : "Dialogue Graph");
            if (graph == null || !graph.HasLanguage(editLanguage)) editLanguage = null;
            if (graphView == null) return;
            graphView.Load(graph, editLanguage);
            emptyLabel.style.display = graph == null ? DisplayStyle.Flex : DisplayStyle.None;
            if (dialogueMenu != null) dialogueMenu.text = graph != null ? $"Dialogue: {graph.DisplayName}" : "Dialogue";
            UpdateLanguageMenuText();
            inspector?.MarkDirtyRepaint();
        }

        private void OnUndoRedo()
        {
            if (graph == null) return;
            serializedGraph?.Update();
            graphView?.Rebuild();
            inspector?.MarkDirtyRepaint();
        }

        private void UpdateLiveNode()
        {
            if (graphView == null) return;
            string liveId = null;
            if (EditorApplication.isPlaying && DialogueRunner.Main != null && DialogueRunner.Main.IsRunning && DialogueRunner.Main.CurrentGraph == graph)
                liveId = DialogueRunner.Main.Processor.CurrentNode?.id;
            graphView.SetLiveNode(liveId);
            if (EditorApplication.isPlaying && tab == Tab.Variables) inspector?.MarkDirtyRepaint();
        }

        //------------- Toolbar -------------\\
        private Toolbar BuildToolbar()
        {
            var toolbar = new Toolbar();

            dialogueMenu = new ToolbarMenu { text = "Dialogue" };
            dialogueMenu.RegisterCallback<MouseDownEvent>(_ => FillDialogueMenu(), TrickleDown.TrickleDown);
            FillDialogueMenu();
            toolbar.Add(dialogueMenu);

            languageMenu = new ToolbarMenu { text = "Language", tooltip = "Language edited in the nodes. Add translations of this dialogue here." };
            languageMenu.RegisterCallback<MouseDownEvent>(_ => FillLanguageMenu(), TrickleDown.TrickleDown);
            toolbar.Add(languageMenu);

            toolbar.Add(new ToolbarButton(ImportJson) { text = "Import JSON", tooltip = "Import a dialogue JSON file (creates or updates a database)." });
            toolbar.Add(new ToolbarButton(Reimport) { text = "Re-import", tooltip = "Read the source JSON again. Unity only data is kept." });
            toolbar.Add(new ToolbarButton(Export) { text = "Export JSON", tooltip = "Write the database back to the web editor format." });

            toolbar.Add(new ToolbarSpacer { flex = true });

            toolbar.Add(new ToolbarButton(AutoLayout) { text = "Auto Layout" });
            toolbar.Add(new ToolbarButton(() => graphView?.FrameAll()) { text = "Frame All" });
            var miniMapToggle = new ToolbarToggle { text = "Minimap", value = showMiniMap };
            miniMapToggle.RegisterValueChangedCallback(e =>
            {
                showMiniMap = e.newValue;
                if (graphView != null) graphView.MiniMapVisible = e.newValue;
            });
            toolbar.Add(miniMapToggle);
            toolbar.Add(new ToolbarButton(() => AssetDatabase.SaveAssets()) { text = "Save" });
            return toolbar;
        }

        private void FillDialogueMenu()
        {
            if (dialogueMenu == null) return;
            var menu = dialogueMenu.menu;
            menu.ClearItems();
            var database = graph != null ? graph.database : null;
            if (database != null)
            {
                foreach (var dialogue in database.dialogues.Where(d => d != null))
                {
                    var target = dialogue;
                    menu.AppendAction(dialogue.DisplayName, _ => Load(target),
                        target == graph ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
                }
                menu.AppendSeparator();
                menu.AppendAction("New Dialogue", _ => Load(DialogueEditorUtility.CreateDialogue(database, "New Dialogue")));
            }
            else
            {
                menu.AppendAction("No database loaded", _ => { }, DropdownMenuAction.Status.Disabled);
            }
        }

        //------------- Languages -------------\\
        private void UpdateLanguageMenuText()
        {
            if (languageMenu == null) return;
            if (graph == null)
            {
                languageMenu.text = "Language";
                return;
            }
            languageMenu.text = string.IsNullOrEmpty(editLanguage)
                ? $"Language: {graph.SourceLanguage} (source)"
                : $"Language: {editLanguage} (translation)";
        }

        private void FillLanguageMenu()
        {
            var menu = languageMenu.menu;
            menu.ClearItems();
            if (graph == null)
            {
                menu.AppendAction("No dialogue loaded", _ => { }, DropdownMenuAction.Status.Disabled);
                return;
            }

            menu.AppendAction($"{graph.SourceLanguage} (source)", _ => SetEditLanguage(null),
                string.IsNullOrEmpty(editLanguage) ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            foreach (var language in graph.languages.Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                var code = language;
                menu.AppendAction(LanguageLabel(code), _ => SetEditLanguage(code),
                    DialogueTranslations.SameLanguage(code, editLanguage) ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }

            menu.AppendSeparator();
            var settings = DialogueSettingsProvider.GetOrCreateSettings(false) ?? DialogueSettings.Default;
            foreach (var language in settings.languages.Where(l => l != null && !string.IsNullOrWhiteSpace(l.code) && !graph.HasLanguage(l.code)))
            {
                var code = language.code.Trim();
                menu.AppendAction($"Add Language/{code} - {language.DisplayName}", _ => AddLanguage(code));
            }
            menu.AppendAction("Add Language/Edit Language List...", _ => SettingsService.OpenProjectSettings(DialogueSettingsProvider.SettingsPath));
            foreach (var language in graph.languages.Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                var code = language;
                menu.AppendAction($"Remove Language/{code}", _ => RemoveLanguage(code));
            }
        }

        private static string LanguageLabel(string code)
        {
            var language = (DialogueSettingsProvider.GetOrCreateSettings(false) ?? DialogueSettings.Default).FindLanguage(code);
            return language != null && !string.IsNullOrEmpty(language.displayName) ? $"{code} - {language.displayName}" : code;
        }

        private void SetEditLanguage(string language)
        {
            editLanguage = string.IsNullOrEmpty(language) || graph == null || graph.IsSourceLanguage(language) ? null : language;
            graphView?.SetEditLanguage(editLanguage);
            UpdateLanguageMenuText();
            inspector?.MarkDirtyRepaint();
        }

        private void AddLanguage(string code)
        {
            if (graph == null || string.IsNullOrWhiteSpace(code) || graph.HasLanguage(code)) return;
            Undo.RecordObject(graph, "Add Dialogue Language");
            graph.languages.Add(code.Trim());
            EditorUtility.SetDirty(graph);
            SetEditLanguage(code.Trim());
        }

        private void RemoveLanguage(string code)
        {
            var answer = EditorUtility.DisplayDialogComplex("Remove Language",
                $"Remove '{code}' from '{graph.DisplayName}'?\n\nKeep texts: the translations stay on the nodes and come back if you add the language again.",
                "Remove, keep texts", "Cancel", "Remove and delete texts");
            if (answer == 1) return;

            Undo.RecordObject(graph, "Remove Dialogue Language");
            graph.languages.RemoveAll(l => DialogueTranslations.SameLanguage(l, code));
            if (answer == 2)
            {
                foreach (var node in graph.nodes)
                {
                    switch (node)
                    {
                        case LineNode line:
                            line.translations.RemoveAll(t => DialogueTranslations.SameLanguage(t.language, code));
                            break;
                        case ChoiceNode choice:
                            foreach (var option in choice.choices)
                                option.translations.RemoveAll(t => DialogueTranslations.SameLanguage(t.language, code));
                            break;
                    }
                }
            }
            EditorUtility.SetDirty(graph);
            SetEditLanguage(DialogueTranslations.SameLanguage(editLanguage, code) ? null : editLanguage);
        }

        private void ImportJson()
        {
            var database = DialogueEditorUtility.ImportJsonWithDialog();
            if (database == null) return;
            var same = graph != null ? database.FindDialogue(graph.id) : null;
            Load(same != null ? same : database.dialogues.FirstOrDefault());
        }

        private void Reimport()
        {
            var database = graph != null ? graph.database : null;
            if (database == null) return;
            if (string.IsNullOrEmpty(database.sourceJsonPath))
            {
                EditorUtility.DisplayDialog("Re-import", "This database has no source JSON. Use Import JSON first.", "OK");
                return;
            }
            if (DialogueJsonImporter.Reimport(database))
                Load(database.FindDialogue(graph.id) ?? database.dialogues.FirstOrDefault());
        }

        private void Export()
        {
            var database = graph != null ? graph.database : null;
            if (database == null)
            {
                EditorUtility.DisplayDialog("Export", "This dialogue is not inside a Dialogue Database.", "OK");
                return;
            }
            AssetDatabase.SaveAssets();
            DialogueEditorUtility.ExportWithDialog(database);
        }

        private void AutoLayout()
        {
            if (graph == null) return;
            Undo.RecordObject(graph, "Auto Layout");
            DialogueAutoLayout.LayoutAll(graph);
            EditorUtility.SetDirty(graph);
            graphView.Rebuild();
            graphView.FrameAll();
        }

        //------------- Inspector Panel -------------\\
        private void DrawInspector()
        {
            if (graph == null)
            {
                EditorGUILayout.HelpBox("No dialogue loaded.", MessageType.Info);
                return;
            }

            serializedGraph ??= new SerializedObject(graph);
            serializedGraph.Update();

            var issueCount = graphView?.Issues.Count ?? 0;
            tab = (Tab)GUILayout.Toolbar((int)tab, new[] { "Node", "Dialogue", "Variables", issueCount > 0 ? $"Issues ({issueCount})" : "Issues" });
            EditorGUILayout.Space(4);

            switch (tab)
            {
                case Tab.Node: DrawNodeTab(); break;
                case Tab.Dialogue: DrawDialogueTab(); break;
                case Tab.Variables: DrawVariablesTab(); break;
                case Tab.Issues: DrawIssuesTab(); break;
            }
        }

        private void DrawNodeTab()
        {
            if (selectedNode == null)
            {
                EditorGUILayout.HelpBox(
                    "Select a node to edit it.\n\n" +
                    "• Right click / Space: create a node\n" +
                    "• Drag from a port to empty space: create a connected node\n" +
                    "• Ctrl+C / Ctrl+V / Ctrl+D: copy, paste, duplicate\n" +
                    "• F: frame selection, A: frame all", MessageType.Info);
                return;
            }

            var index = graph.nodes.IndexOf(selectedNode);
            if (index < 0)
            {
                selectedNode = null;
                return;
            }

            EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(selectedNode.GetType().Name), EditorStyles.boldLabel);
            DrawIdField();
            EditorGUILayout.Space(4);

            var property = serializedGraph.FindProperty("nodes").GetArrayElementAtIndex(index);
            EditorGUI.BeginChangeCheck();

            var iterator = property.Copy();
            var end = property.GetEndProperty();
            var enterChildren = true;
            while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, end))
            {
                enterChildren = false;
                if (iterator.name == "id") continue;
                if (iterator.name == "emotion" && selectedNode is LineNode line)
                {
                    DrawEmotionField(iterator, line);
                    continue;
                }
                EditorGUILayout.PropertyField(iterator, true);
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedGraph.ApplyModifiedProperties();
                graph.RebuildLookup();
                var current = graph.nodes[index];
                if (current != selectedNode)
                {
                    selectedNode = current;
                    graphView.Rebuild();
                }
                else
                {
                    graphView.RefreshNode(selectedNode);
                }
            }

            if (selectedNode is LineNode lineNode)
                DrawPortraitPreview(lineNode);
            DrawTranslations(selectedNode);

            EditorGUILayout.Space(8);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (graph.startNodeId != selectedNode.id && GUILayout.Button("Set As Start"))
                    graphView.SetStart(selectedNode);
                if (EditorApplication.isPlaying && GUILayout.Button("Play From Here"))
                    PlayFrom(selectedNode.id);
            }

            var nodeIssues = graphView.Issues.Where(i => i.nodeId == selectedNode.id).ToList();
            foreach (var issue in nodeIssues)
                EditorGUILayout.HelpBox(issue.message, issue.severity == IssueSeverity.Error ? MessageType.Error : MessageType.Warning);
        }

        // Renaming an id also updates every link to it.
        private void DrawIdField()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                renameIdBuffer = EditorGUILayout.TextField("Id", renameIdBuffer ?? selectedNode.id);
                var changed = renameIdBuffer != selectedNode.id;
                using (new EditorGUI.DisabledScope(!changed || string.IsNullOrWhiteSpace(renameIdBuffer)))
                {
                    if (GUILayout.Button("Rename", GUILayout.Width(64)))
                    {
                        if (graph.FindNode(renameIdBuffer) != null)
                        {
                            EditorUtility.DisplayDialog("Rename Id", $"Id '{renameIdBuffer}' already exists.", "OK");
                        }
                        else
                        {
                            Undo.RecordObject(graph, "Rename Node Id");
                            var oldId = selectedNode.id;
                            foreach (var node in graph.nodes.Where(n => n != null))
                            {
                                for (var i = 0; i < node.OutputCount; i++)
                                {
                                    if (node.GetOutput(i) == oldId) node.SetOutput(i, renameIdBuffer);
                                }
                            }
                            if (graph.startNodeId == oldId) graph.startNodeId = renameIdBuffer;
                            selectedNode.id = renameIdBuffer;
                            graph.RebuildLookup();
                            EditorUtility.SetDirty(graph);
                            graphView.Rebuild();
                        }
                    }
                }
            }
        }

        private void DrawEmotionField(SerializedProperty property, LineNode line)
        {
            var speaker = DialogueSettingsProvider.GetOrCreateSettings(false)?.FindSpeaker(line.speaker);
            if (speaker == null || speaker.portraits.Count == 0)
            {
                EditorGUILayout.PropertyField(property);
                return;
            }
            var options = new[] { "(default)" }.Concat(speaker.portraits.Select(p => p.emotion)).ToArray();
            var current = string.IsNullOrEmpty(property.stringValue) ? 0 : System.Array.IndexOf(options, property.stringValue);
            if (current < 0)
            {
                options = options.Append(property.stringValue).ToArray();
                current = options.Length - 1;
            }
            var picked = EditorGUILayout.Popup(new GUIContent("Emotion", property.tooltip), current, options);
            property.stringValue = picked == 0 ? string.Empty : options[picked];
        }

        // Translations of the selected node for every language of the dialogue.
        private void DrawTranslations(DialogueNode node)
        {
            if (node is not LineNode && node is not ChoiceNode) return;
            var languages = graph.languages.Where(l => !string.IsNullOrWhiteSpace(l) && !graph.IsSourceLanguage(l)).ToList();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Translations", EditorStyles.boldLabel);
            if (languages.Count == 0)
            {
                EditorGUILayout.HelpBox("This dialogue has no other languages. Add one from the Language menu in the toolbar.", MessageType.None);
                return;
            }

            foreach (var language in languages)
            {
                EditorGUILayout.LabelField(LanguageLabel(language), EditorStyles.miniBoldLabel);
                switch (node)
                {
                    case LineNode line:
                        DrawTranslationField(null, line.text, line.translations, language, true);
                        break;
                    case ChoiceNode choice:
                        for (var i = 0; i < choice.choices.Count; i++)
                            DrawTranslationField($"Option {i + 1}", choice.choices[i].text, choice.choices[i].translations, language, false);
                        break;
                }
            }
        }

        private void DrawTranslationField(string label, string source, System.Collections.Generic.List<LocalizedText> translations, string language, bool multiline)
        {
            var translation = DialogueTranslations.Find(translations, language);
            var current = translation?.text ?? string.Empty;
            var outdated = DialogueTranslations.IsOutdated(translation, source);

            if (!string.IsNullOrEmpty(label)) EditorGUILayout.LabelField(label, EditorStyles.miniLabel);
            EditorGUILayout.LabelField(new GUIContent(string.IsNullOrEmpty(source) ? "(empty source)" : source, "Source text"), EditorStyles.wordWrappedMiniLabel);

            EditorGUI.BeginChangeCheck();
            var value = multiline
                ? EditorGUILayout.TextArea(current, EditorStyles.textArea, GUILayout.MinHeight(38))
                : EditorGUILayout.TextField(current);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(graph, "Edit Translation");
                DialogueTranslations.Set(translations, language, value, source);
                EditorUtility.SetDirty(graph);
                graphView.RefreshNode(selectedNode);
            }

            if (outdated)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox("The source text changed after this translation.", MessageType.Warning);
                    if (GUILayout.Button("Mark Up To Date", GUILayout.Width(120), GUILayout.Height(38)))
                    {
                        Undo.RecordObject(graph, "Mark Translation Up To Date");
                        translation.sourceText = source;
                        EditorUtility.SetDirty(graph);
                        graphView.RefreshNode(selectedNode);
                    }
                }
            }
            EditorGUILayout.Space(2);
        }

        private static void DrawPortraitPreview(LineNode line)
        {
            var speaker = DialogueSettingsProvider.GetOrCreateSettings(false)?.FindSpeaker(line.speaker);
            if (speaker == null)
            {
                if (!string.IsNullOrEmpty(line.speaker))
                    EditorGUILayout.HelpBox($"No Speaker Profile for '{line.speaker}'. Add one in Project Settings > Dialogue System to show a portrait.", MessageType.None);
                return;
            }
            var sprite = speaker.GetPortrait(line.emotion);
            if (sprite == null) return;
            var rect = GUILayoutUtility.GetRect(96, 96, GUILayout.ExpandWidth(false));
            var texture = AssetPreview.GetAssetPreview(sprite);
            if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
        }

        private void DrawDialogueTab()
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedGraph.FindProperty("id"));
            EditorGUILayout.PropertyField(serializedGraph.FindProperty("title"));
            if (EditorGUI.EndChangeCheck())
            {
                serializedGraph.ApplyModifiedProperties();
                graph.name = DialogueJsonImporter.GraphAssetName(graph);
                titleContent = new GUIContent(graph.DisplayName);
                if (dialogueMenu != null) dialogueMenu.text = $"Dialogue: {graph.DisplayName}";
                EditorUtility.SetDirty(graph);
            }
            EditorGUILayout.LabelField("Start Node", string.IsNullOrEmpty(graph.startNodeId) ? "-" : graph.startNodeId);
            EditorGUILayout.LabelField("Nodes", graph.nodes.Count.ToString());
            DrawLanguageSection();

            EditorGUILayout.Space(8);
            var database = graph.database;
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Database", database, typeof(DialogueDatabase), false);

            if (database != null)
            {
                serializedDatabase ??= new SerializedObject(database);
                serializedDatabase.Update();
                EditorGUILayout.LabelField("Source JSON", string.IsNullOrEmpty(database.sourceJsonPath) ? "-" : database.sourceJsonPath, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.PropertyField(serializedDatabase.FindProperty("autoSync"));
                EditorGUILayout.PropertyField(serializedDatabase.FindProperty("exportUnityData"));
                serializedDatabase.ApplyModifiedProperties();

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Re-import")) Reimport();
                    if (GUILayout.Button("Export JSON")) Export();
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("New Dialogue")) Load(DialogueEditorUtility.CreateDialogue(database, "New Dialogue"));
                    if (GUILayout.Button("Delete Dialogue") &&
                        EditorUtility.DisplayDialog("Delete Dialogue", $"Delete '{graph.DisplayName}'? Characters using it will lose the reference.", "Delete", "Cancel"))
                    {
                        var next = database.dialogues.FirstOrDefault(d => d != graph);
                        DialogueEditorUtility.DeleteDialogue(graph);
                        Load(next);
                        return;
                    }
                }
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Test", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if (GUILayout.Button(EditorApplication.isPlaying ? "Play This Dialogue" : "Play This Dialogue (enter Play Mode)"))
                    PlayFrom(null);
            }
        }

        private void DrawLanguageSection()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Languages", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            var source = EditorGUILayout.DelayedTextField(new GUIContent("Source Language", "Language of the texts in the nodes (the JSON file). Empty = default language of the settings."), graph.sourceLanguage ?? string.Empty);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(graph, "Change Source Language");
                graph.sourceLanguage = source.Trim();
                graph.languages.RemoveAll(l => graph.IsSourceLanguage(l));
                EditorUtility.SetDirty(graph);
                SetEditLanguage(editLanguage);
            }

            foreach (var language in graph.languages.Where(l => !string.IsNullOrWhiteSpace(l)).ToList())
            {
                var (total, translated, outdated) = CountTranslations(language);
                using (new EditorGUILayout.HorizontalScope())
                {
                    var status = $"{translated}/{total} translated" + (outdated > 0 ? $", {outdated} outdated" : string.Empty);
                    EditorGUILayout.LabelField(LanguageLabel(language), status);
                    if (GUILayout.Button("Edit", GUILayout.Width(44))) SetEditLanguage(language);
                    if (GUILayout.Button("Remove", GUILayout.Width(60))) RemoveLanguage(language);
                }
            }
            if (graph.languages.Count == 0)
                EditorGUILayout.LabelField("No translations. Use the Language menu in the toolbar to add one.", EditorStyles.wordWrappedMiniLabel);
        }

        private (int total, int translated, int outdated) CountTranslations(string language)
        {
            int total = 0, translated = 0, outdated = 0;

            void Count(string source, System.Collections.Generic.List<LocalizedText> translations)
            {
                if (string.IsNullOrEmpty(source)) return;
                total++;
                var translation = DialogueTranslations.Find(translations, language);
                if (translation == null || string.IsNullOrEmpty(translation.text)) return;
                translated++;
                if (DialogueTranslations.IsOutdated(translation, source)) outdated++;
            }

            foreach (var node in graph.nodes)
            {
                if (node is LineNode line) Count(line.text, line.translations);
                if (node is ChoiceNode choice)
                {
                    foreach (var option in choice.choices) Count(option.text, option.translations);
                }
            }
            return (total, translated, outdated);
        }

        private void PlayFrom(string nodeId)
        {
            var runner = DialogueRunner.Main != null ? DialogueRunner.Main : FindAnyObjectByType<DialogueRunner>();
            if (runner == null)
            {
                Debug.LogWarning("[Dialogue] No DialogueRunner in the scene.");
                return;
            }
            if (string.IsNullOrEmpty(nodeId))
            {
                runner.StartDialogue(graph);
                return;
            }
            // Temporary copy that starts at the chosen node.
            var copy = Instantiate(graph);
            copy.startNodeId = nodeId;
            copy.hideFlags = HideFlags.DontSave;
            runner.StartDialogue(copy, _ => DestroyImmediate(copy));
        }

        private void DrawVariablesTab()
        {
            var database = graph.database;
            if (database == null)
            {
                EditorGUILayout.HelpBox("Variables live in the Dialogue Database. This dialogue has no database.", MessageType.Info);
                return;
            }
            serializedDatabase ??= new SerializedObject(database);
            serializedDatabase.Update();
            EditorGUILayout.HelpBox("Variables of the JSON file. Values are defaults; strings are written without quotes.", MessageType.None);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedDatabase.FindProperty("variables"), true);
            if (EditorGUI.EndChangeCheck())
            {
                serializedDatabase.ApplyModifiedProperties();
                graphView.Validate();
            }

            if (!EditorApplication.isPlaying) return;
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Live Values (Play Mode)", EditorStyles.boldLabel);
            var store = DialogueVariableStore.Session;
            if (store.Values.Count == 0)
                EditorGUILayout.LabelField("No values yet.", EditorStyles.miniLabel);
            foreach (var pair in store.Values.ToList())
                EditorGUILayout.LabelField(pair.Key, pair.Value.ToLiteral());
            if (GUILayout.Button("Reset To Defaults"))
                store.ResetToDefaults(database);
        }

        private void DrawIssuesTab()
        {
            var issues = graphView?.Issues;
            if (issues == null || issues.Count == 0)
            {
                EditorGUILayout.HelpBox("No issues found.", MessageType.Info);
                return;
            }
            foreach (var issue in issues)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(issue.message, issue.severity == IssueSeverity.Error ? MessageType.Error : MessageType.Warning);
                    if (issue.nodeId != null && GUILayout.Button("Show", GUILayout.Width(48), GUILayout.Height(38)))
                        graphView.SelectAndFrame(issue.nodeId);
                }
            }
        }
    }
}
