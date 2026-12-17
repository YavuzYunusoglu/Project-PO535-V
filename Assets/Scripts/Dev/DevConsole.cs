using System.Collections.Generic;
using Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dev
{
    // Developer cheat console for demos. Toggle with F1 or the key left of 1 (` / "), type "help".
    // Created automatically, no scene setup needed.
    public class DevConsole : MonoBehaviour
    {
        //------------- Settings -------------\\
        private const int MaxLogLines = 100;
        private const float ConsoleHeight = 320f;
        private const float InputHeight = 28f;
        private const string InputControlName = "DevConsoleInput";

        //------------- State -------------\\
        private readonly List<string> log = new();
        private readonly List<string> history = new();
        private int historyIndex;
        private string input = string.Empty;
        private bool open;
        private bool focusInput;
        private GUIStyle logStyle;
        private Vector2 scroll;
        private bool scrollToBottom;

        //------------- Setup -------------\\
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject("DevConsole");
            DontDestroyOnLoad(go);
            go.AddComponent<DevConsole>();
        }

        private void Awake()
        {
            Print("Dev console ready. Type 'help'.");
        }

        //------------- Core -------------\\
        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f1Key.wasPressedThisFrame || keyboard.backquoteKey.wasPressedThisFrame)
            {
                open = !open;
                focusInput = open;
                input = string.Empty;
            }
        }

        private void OnGUI()
        {
            if (!open) return;
            logStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true, wordWrap = true };

            var e = Event.current;
            if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == InputControlName)
            {
                switch (e.keyCode)
                {
                    case KeyCode.Return:
                    case KeyCode.KeypadEnter:
                        Submit();
                        e.Use();
                        break;
                    case KeyCode.UpArrow:
                        BrowseHistory(-1);
                        e.Use();
                        break;
                    case KeyCode.DownArrow:
                        BrowseHistory(1);
                        e.Use();
                        break;
                    case KeyCode.Escape:
                        open = false;
                        e.Use();
                        return;
                }
            }

            var width = Screen.width - 20f;
            var box = new Rect(10f, 10f, width, ConsoleHeight);
            GUI.Box(box, GUIContent.none);
            GUI.Box(box, GUIContent.none); // Twice for a darker background.

            // Input is pinned to the bottom, the log scrolls above it, so long output never pushes it away.
            var inputRect = new Rect(box.x + 10f, box.yMax - InputHeight - 8f, box.width - 20f, InputHeight);
            var logRect = new Rect(box.x + 10f, box.y + 6f, box.width - 20f, inputRect.y - box.y - 12f);

            GUILayout.BeginArea(logRect);
            if (scrollToBottom && e.type == EventType.Layout)
            {
                scroll.y = float.MaxValue;
                scrollToBottom = false;
            }
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var line in log) GUILayout.Label(line, logStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            GUI.SetNextControlName(InputControlName);
            input = GUI.TextField(inputRect, input);

            // The toggle key itself must not end up in the text.
            input = input.Replace("`", string.Empty).Replace("\"", string.Empty);

            if (focusInput)
            {
                GUI.FocusControl(InputControlName);
                focusInput = false;
            }
        }

        private void BrowseHistory(int direction)
        {
            if (history.Count == 0) return;
            historyIndex = Mathf.Clamp(historyIndex + direction, 0, history.Count);
            input = historyIndex < history.Count ? history[historyIndex] : string.Empty;
        }

        private void Submit()
        {
            var command = input.Trim();
            input = string.Empty;
            if (command.Length == 0) return;

            history.Add(command);
            historyIndex = history.Count;
            Print($"<color=#9aa0a6>> {command}</color>");
            Execute(command.ToLowerInvariant().Split(' ', System.StringSplitOptions.RemoveEmptyEntries));
        }

        private void Print(string line)
        {
            log.Add(line);
            while (log.Count > MaxLogLines) log.RemoveAt(0);
            scrollToBottom = true;
        }

        private void Error(string line) => Print($"<color=#ff7b72>{line}</color>");

        //------------- Commands -------------\\
        private void Execute(string[] args)
        {
            switch (args[0])
            {
                case "help":
                    Print("<b>day <n></b>  -  go to the home screen of day n (day 1 also resets choices)");
                    Print("<b>ending good|bad|auto</b>  -  force the ending (auto = earned by the player)");
                    Print("<b>end</b>  -  show the ending screen now");
                    Print("<b>stats</b>  -  diseased people let in / total");
                    Print("<b>clear</b>  -  clear the console");
                    return;
                case "clear":
                    log.Clear();
                    return;
            }

            var game = GameManager.Instance;
            if (game == null)
            {
                Error("Only works in the game scene.");
                return;
            }

            switch (args[0])
            {
                case "day":
                    if (args.Length < 2 || !int.TryParse(args[1], out var number))
                    {
                        Error("Usage: day <n>");
                        return;
                    }
                    if (game.DevJumpToDay(number)) Print($"Going to day {number}.");
                    else Error($"There is no day {number}.");
                    return;

                case "ending":
                    var mode = args.Length > 1 ? args[1] : string.Empty;
                    if (mode == "good") game.dayManager.endingOverride = true;
                    else if (mode == "bad") game.dayManager.endingOverride = false;
                    else if (mode == "auto") game.dayManager.endingOverride = null;
                    else
                    {
                        Error("Usage: ending good|bad|auto");
                        return;
                    }
                    Print($"Ending: {mode}. Now {(game.dayManager.IsGoodEnding() ? "good" : "bad")}.");
                    return;

                case "end":
                    game.DevShowEnding();
                    Print($"Showing the {(game.dayManager.IsGoodEnding() ? "good" : "bad")} ending.");
                    return;

                case "stats":
                    var letIn = game.dayManager.DiseasedLetInCount();
                    var total = game.dayManager.TotalDiseasedCount();
                    Print($"Diseased let in: {letIn} / {total} -> {(game.dayManager.IsGoodEnding() ? "good" : "bad")} ending" +
                          (game.dayManager.endingOverride.HasValue ? " (forced)" : string.Empty));
                    return;

                default:
                    Error($"Unknown command '{args[0]}'. Type 'help'.");
                    return;
            }
        }
    }
}
