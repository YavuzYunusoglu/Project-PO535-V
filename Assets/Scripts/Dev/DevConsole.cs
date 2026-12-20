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

        public IReadOnlyList<string> Log => log;
        private bool scrollToBottom;

        private static bool isOpen;
        private static int closedFrame = -1;

        // Game shortcuts (documents, book pages, settings) skip input while typing, and on the frame the console closed.
        public static bool BlocksInput => isOpen || closedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            isOpen = false;
            closedFrame = -1;
        }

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
                SetOpen(!open);
                focusInput = open;
                input = string.Empty;
            }
            else if (open && keyboard.escapeKey.wasPressedThisFrame)
            {
                SetOpen(false);
            }
        }

        private void SetOpen(bool value)
        {
            open = value;
            isOpen = value;
            if (!value) closedFrame = Time.frameCount;
            // Space / Enter / number keys would advance the dialogue or pick a choice while typing.
            DialogueSystem.DialogueView.InputLocked = value || GameOptions.SettingsMenu.IsOpen;
        }

        private void OnDestroy()
        {
            if (open) SetOpen(false);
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
                        e.Use(); // Closed in Update, so the same frame's Esc is blocked for the game too.
                        break;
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
            RunCommand(command);
        }

        // Same as typing the command and pressing Enter. Also used by editor scripts to test the console.
        public void RunCommand(string command)
        {
            command = command.Trim();
            if (command.Length == 0) return;

            history.Add(command);
            Playtest.PlaytestRecorder.DevCommand(command);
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
                    Print("<b>day <n></b>  -  start day n over from its home screen (also from its middle: its decisions, choices and tests are undone)");
                    Print("<b>ending good|bad|auto</b>  -  force the ending (auto = earned by the player)");
                    Print("<b>end</b>  -  show the ending screen now");
                    Print("<b>stats</b>  -  diseased people let in / total");
                    Print("<b>story</b>  -  every decision so far and its story variable");
                    Print("<b>decide <key> q|r|none</b>  -  set a character's decision (quarantine / release / undecided), e.g. decide walter r");
                    Print("<b>radio</b>  -  broadcasts of the radio day and which decision branch they play");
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
                    RefreshRadio(game); // The final day's broadcast depends on the ending.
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

                case "story":
                    var any = false;
                    foreach (var (character, decision, day) in game.story.Decisions)
                    {
                        any = true;
                        Print($"Day {day}: {character.FullName} -> {decision}  <color=#9aa0a6>({character.StoryKey})</color>" +
                              (character.isDiseased ? "  <color=#ff7b72>diseased</color>" : string.Empty));
                    }
                    if (!any) Print("No decisions yet.");
                    return;

                case "decide":
                    Decide(game, args);
                    return;

                case "radio":
                    if (game.radioManager == null)
                    {
                        Error("No radio in this scene.");
                        return;
                    }
                    foreach (var line in game.radioManager.DescribeCurrentDay()) Print(line);
                    return;

                default:
                    Error($"Unknown command '{args[0]}'. Type 'help'.");
                    return;
            }
        }

        // Sets a decision without playing the day, so the radio branches of later days can be tested.
        private void Decide(GameManager game, string[] args)
        {
            if (args.Length < 3)
            {
                Error("Usage: decide <key> q|r|none   (keys: type 'story' or see a character's Story Key)");
                return;
            }

            Character.CharacterData character = null;
            var dayNumber = 0;
            foreach (var day in game.dayManager.days)
            {
                if (day == null || day.characters == null) continue;
                character = day.characters.Find(c => c != null && c.StoryKey.ToLowerInvariant() == args[1]);
                if (character == null) continue;
                dayNumber = day.dayNumber;
                break;
            }
            if (character == null)
            {
                Error($"No character with the story key '{args[1]}'.");
                return;
            }

            switch (args[2])
            {
                case "q":
                case "quarantine":
                case "quarantined":
                    game.story.Record(character, dayNumber, Story.Decision.Quarantined);
                    break;
                case "r":
                case "release":
                case "released":
                    game.story.Record(character, dayNumber, Story.Decision.Released);
                    break;
                case "none":
                    game.story.Forget(character);
                    break;
                default:
                    Error("Usage: decide <key> q|r|none");
                    return;
            }

            Print($"{character.FullName} (day {dayNumber}) -> {args[2]}");
            RefreshRadio(game);
        }

        // An open radio switches to the broadcast that matches the new decisions right away.
        private static void RefreshRadio(GameManager game)
        {
            if (game.radioManager != null) game.radioManager.LoadCurrentDay();
        }
    }
}
