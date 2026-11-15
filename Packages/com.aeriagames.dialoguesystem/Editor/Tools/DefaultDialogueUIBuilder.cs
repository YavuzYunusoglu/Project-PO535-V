using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DialogueSystem.Editor
{
    // Builds a ready to use uGUI dialogue box (Canvas, DialogueView, choices, history) and a DialogueRunner.
    public static class DefaultDialogueUIBuilder
    {
        // Prefabs are created in the project so they can be edited (the package folder can be read only).
        private const string PrefabFolder = "Assets/DialogueUI";
        private static readonly Color BoxColor = new(0.07f, 0.07f, 0.09f, 1f);
        private static readonly Color ChoiceColor = new(0.14f, 0.19f, 0.28f, 1f);
        private static readonly Color AccentColor = new(0.95f, 0.78f, 0.35f);

        [MenuItem(DialogueEditorUtility.MenuRoot + "Create Default Dialogue UI", priority = 10)]
        public static GameObject CreateInScene()
        {
            Directory.CreateDirectory(PrefabFolder);
            var canvas = FindOrCreateCanvas();
            EnsureEventSystem();

            var choicePrefab = CreateChoicePrefab();

            // Root (always active, holds the components)
            var ui = CreateRect("DialogueUI", canvas.transform);
            Stretch(ui);
            var view = ui.gameObject.AddComponent<DialogueView>();
            var typewriter = ui.gameObject.AddComponent<TypewriterEffect>();
            var audio = ui.gameObject.AddComponent<DialogueAudio>();
            var history = ui.gameObject.AddComponent<DialogueHistoryView>();

            // Blocker
            var blocker = CreateRect("Blocker", ui);
            Stretch(blocker);
            var blockerImage = blocker.gameObject.AddComponent<Image>();
            blockerImage.color = new Color(0, 0, 0, 0.35f);
            var blockerButton = blocker.gameObject.AddComponent<Button>();
            blockerButton.transition = Selectable.Transition.None;
            UnityEventTools.AddPersistentListener(blockerButton.onClick, view.OnAdvancePressed);
            blocker.gameObject.SetActive(false);

            // Panel (shown while a dialogue is open)
            var panel = CreateRect("Panel", ui);
            Stretch(panel);

            // Dialogue box
            var box = CreateRect("DialogueBox", panel);
            box.anchorMin = new Vector2(0, 0);
            box.anchorMax = new Vector2(1, 0);
            box.pivot = new Vector2(0.5f, 0);
            box.offsetMin = new Vector2(60, 40);
            box.offsetMax = new Vector2(-60, 320);
            box.gameObject.AddComponent<Image>().color = BoxColor;
            var advanceButton = box.gameObject.AddComponent<Button>();
            advanceButton.transition = Selectable.Transition.None;
            var layout = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(28, 28, 44, 28);
            layout.spacing = 28;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            var portrait = CreateRect("Portrait", box);
            var portraitImage = portrait.gameObject.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;
            var portraitLayout = portrait.gameObject.AddComponent<LayoutElement>();
            portraitLayout.preferredWidth = 208;
            portraitLayout.minWidth = 208;

            var textColumn = CreateRect("TextColumn", box);
            textColumn.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var body = CreateText("BodyText", textColumn, string.Empty, 34, TextAlignmentOptions.TopLeft);
            Stretch(body.rectTransform);
            typewriter.Target = body;

            // Name plate on the top edge of the box
            var namePlate = CreateRect("NamePlate", box);
            namePlate.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            namePlate.anchorMin = namePlate.anchorMax = new Vector2(0, 1);
            namePlate.pivot = new Vector2(0, 0.5f);
            namePlate.anchoredPosition = new Vector2(28, 0);
            namePlate.sizeDelta = new Vector2(320, 56);
            namePlate.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.16f, 0.2f, 1f);
            var nameText = CreateText("NameText", namePlate, "Speaker", 30, TextAlignmentOptions.MidlineLeft);
            Stretch(nameText.rectTransform, 18, 0, 18, 0);
            nameText.fontStyle = FontStyles.Bold;

            var continueIndicator = CreateText("ContinueIndicator", box, "▼", 28, TextAlignmentOptions.Center);
            continueIndicator.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            continueIndicator.color = AccentColor;
            var indicatorRect = continueIndicator.rectTransform;
            indicatorRect.anchorMin = indicatorRect.anchorMax = new Vector2(1, 0);
            indicatorRect.pivot = new Vector2(1, 0);
            indicatorRect.anchoredPosition = new Vector2(-20, 14);
            indicatorRect.sizeDelta = new Vector2(40, 40);

            var answersLeft = CreateText("AnswersLeft", box, "Questions left: 3", 24, TextAlignmentOptions.MidlineRight);
            answersLeft.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            answersLeft.color = AccentColor;
            var answersRect = answersLeft.rectTransform;
            answersRect.anchorMin = answersRect.anchorMax = new Vector2(1, 1);
            answersRect.pivot = new Vector2(1, 1);
            answersRect.anchoredPosition = new Vector2(-24, -8);
            answersRect.sizeDelta = new Vector2(360, 34);
            answersLeft.gameObject.SetActive(false);

            // Choices, growing upwards above the box
            var choices = CreateRect("Choices", panel);
            choices.anchorMin = choices.anchorMax = new Vector2(1, 0);
            choices.pivot = new Vector2(1, 0);
            choices.anchoredPosition = new Vector2(-60, 340);
            choices.sizeDelta = new Vector2(700, 0);
            var choiceLayout = choices.gameObject.AddComponent<VerticalLayoutGroup>();
            choiceLayout.spacing = 10;
            choiceLayout.childAlignment = TextAnchor.LowerRight;
            choiceLayout.childControlWidth = true;
            choiceLayout.childControlHeight = true;
            choiceLayout.childForceExpandWidth = true;
            choiceLayout.childForceExpandHeight = false;
            choices.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // History log
            var historyButton = CreateButton("HistoryButton", panel, "Log", 24);
            var historyButtonRect = (RectTransform)historyButton.transform;
            historyButtonRect.anchorMin = historyButtonRect.anchorMax = new Vector2(0, 0);
            historyButtonRect.pivot = new Vector2(0, 0);
            historyButtonRect.anchoredPosition = new Vector2(420, 326); // Next to the name plate, away from the choices.
            historyButtonRect.sizeDelta = new Vector2(90, 40);
            var historyPanel = BuildHistoryPanel(panel, out var scrollRect, out var content, out var entryTemplate, out var closeButton);

            // Wire references
            var so = new SerializedObject(view);
            so.FindProperty("root").objectReferenceValue = panel.gameObject;
            so.FindProperty("blocker").objectReferenceValue = blocker.gameObject;
            so.FindProperty("speakerNamePanel").objectReferenceValue = namePlate.gameObject;
            so.FindProperty("speakerNameText").objectReferenceValue = nameText;
            so.FindProperty("bodyText").objectReferenceValue = body;
            so.FindProperty("continueIndicator").objectReferenceValue = continueIndicator.gameObject;
            so.FindProperty("advanceButton").objectReferenceValue = advanceButton;
            so.FindProperty("portraitRoot").objectReferenceValue = portrait.gameObject;
            so.FindProperty("portraitImage").objectReferenceValue = portraitImage;
            so.FindProperty("choiceContainer").objectReferenceValue = choices;
            so.FindProperty("choicePrefab").objectReferenceValue = choicePrefab;
            so.FindProperty("answersLeftText").objectReferenceValue = answersLeft;
            so.FindProperty("typewriter").objectReferenceValue = typewriter;
            so.FindProperty("dialogueAudio").objectReferenceValue = audio;
            so.FindProperty("history").objectReferenceValue = history;
            so.ApplyModifiedPropertiesWithoutUndo();

            var historySo = new SerializedObject(history);
            historySo.FindProperty("panel").objectReferenceValue = historyPanel;
            historySo.FindProperty("scrollRect").objectReferenceValue = scrollRect;
            historySo.FindProperty("content").objectReferenceValue = content;
            historySo.FindProperty("entryPrefab").objectReferenceValue = entryTemplate;
            historySo.FindProperty("toggleButton").objectReferenceValue = historyButton;
            historySo.FindProperty("closeButton").objectReferenceValue = closeButton;
            historySo.ApplyModifiedPropertiesWithoutUndo();

            panel.gameObject.SetActive(false);

            // Save as prefab and connect the scene instance
            var prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{PrefabFolder}/DialogueUI.prefab");
            PrefabUtility.SaveAsPrefabAssetAndConnect(ui.gameObject, prefabPath, InteractionMode.AutomatedAction);
            Undo.RegisterCreatedObjectUndo(ui.gameObject, "Create Dialogue UI");

            var runner = EnsureRunner(view);
            Selection.activeGameObject = ui.gameObject;
            Debug.Log($"[Dialogue] Created dialogue UI ({prefabPath}) and connected it to {runner.name}.", ui);
            return ui.gameObject;
        }

        //------------- Parts -------------\\
        private static GameObject BuildHistoryPanel(RectTransform parent, out ScrollRect scrollRect, out RectTransform content, out TMP_Text entryTemplate, out Button closeButton)
        {
            var panel = CreateRect("HistoryPanel", parent);
            Stretch(panel, 160, 80, 160, 80);
            panel.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.07f, 1f);

            var title = CreateText("Title", panel, "History", 34, TextAlignmentOptions.MidlineLeft);
            title.fontStyle = FontStyles.Bold;
            var titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0, 1);
            titleRect.anchorMax = new Vector2(1, 1);
            titleRect.pivot = new Vector2(0.5f, 1);
            titleRect.offsetMin = new Vector2(30, -70);
            titleRect.offsetMax = new Vector2(-30, -10);

            closeButton = CreateButton("CloseButton", panel, "Close", 24);
            var closeRect = (RectTransform)closeButton.transform;
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(1, 1);
            closeRect.pivot = new Vector2(1, 1);
            closeRect.anchoredPosition = new Vector2(-20, -16);
            closeRect.sizeDelta = new Vector2(110, 44);

            var scroll = CreateRect("Scroll", panel);
            Stretch(scroll, 30, 80, 30, 30);
            scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 30;

            var viewport = CreateRect("Viewport", scroll);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            scrollRect.viewport = viewport;

            content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var contentLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.spacing = 12;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.content = content;

            entryTemplate = CreateText("EntryTemplate", content, "Speaker: line", 26, TextAlignmentOptions.TopLeft);
            entryTemplate.gameObject.SetActive(false);

            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        private static ChoiceButton CreateChoicePrefab()
        {
            var path = $"{PrefabFolder}/ChoiceButton.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ChoiceButton>(path);
            if (existing != null) return existing;

            var go = new GameObject("ChoiceButton", typeof(RectTransform));
            go.AddComponent<Image>().color = ChoiceColor;
            var button = go.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            button.colors = colors;
            var layout = go.AddComponent<LayoutElement>();
            layout.minHeight = 62;
            layout.preferredHeight = 62;

            var label = CreateText("Label", go.transform, "Choice", 28, TextAlignmentOptions.MidlineLeft);
            Stretch(label.rectTransform, 22, 4, 22, 4);
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = 28;

            var choice = go.AddComponent<ChoiceButton>();
            var so = new SerializedObject(choice);
            so.FindProperty("button").objectReferenceValue = button;
            so.FindProperty("label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<ChoiceButton>();
        }

        private static DialogueRunner EnsureRunner(DialogueView view)
        {
            var runner = Object.FindAnyObjectByType<DialogueRunner>();
            if (runner == null)
            {
                var go = new GameObject("DialogueRunner");
                Undo.RegisterCreatedObjectUndo(go, "Create Dialogue Runner");
                runner = go.AddComponent<DialogueRunner>();
            }
            var so = new SerializedObject(runner);
            so.FindProperty("view").objectReferenceValue = view;
            if (so.FindProperty("settings").objectReferenceValue == null)
                so.FindProperty("settings").objectReferenceValue = DialogueSettingsProvider.GetOrCreateSettings(true);
            so.ApplyModifiedProperties();
            return runner;
        }

        private static Canvas FindOrCreateCanvas()
        {
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    return canvas;
            }
            var go = new GameObject("DialogueCanvas", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create Dialogue Canvas");
            var created = go.AddComponent<Canvas>();
            created.renderMode = RenderMode.ScreenSpaceOverlay;
            created.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return created;
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if DIALOGUE_INPUT_SYSTEM_EDITOR
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
            Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
        }

        //------------- Helpers -------------\\
        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, TextAlignmentOptions alignment)
        {
            var rect = CreateRect(name, parent);
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            tmp.color = Color.white;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, string text, float size)
        {
            var rect = CreateRect(name, parent);
            rect.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.26f, 0.95f);
            var button = rect.gameObject.AddComponent<Button>();
            var label = CreateText("Label", rect, text, size, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            return button;
        }
    }
}
