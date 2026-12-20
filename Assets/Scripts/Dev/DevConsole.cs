using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Character;
using Core;
using DialogueSystem;
using DialogueSystem.Expressions;
using Localization;
using Save;
using Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dev
{
    // Developer cheat console for demos and tests. Toggle with F1 or the key left of 1 (` / "), type "help".
    // Created automatically, no scene setup needed. Full guide: Docs/Gelistirici_Konsolu_Rehberi.md
    public class DevConsole : MonoBehaviour
    {
        //------------- Settings -------------\\
        private const int MaxLogLines = 400;
        private const float ConsoleHeight = 360f;
        private const float InputHeight = 28f;
        private const string InputControlName = "DevConsoleInput";

        //------------- Types -------------\\
        private class Command
        {
            public string name;
            public string[] aliases;
            public string usage;
            public string summary;
            public string[] details;
            public bool needsGame;
            public System.Action<Args> run;
        }

        // Lower case words for matching, raw words and the raw rest of the line for names and expressions.
        private class Args
        {
            public string[] words;
            public string[] raw;
            public string line;
            public int Count => words.Length;
            public string this[int i] => i < words.Length ? words[i] : string.Empty;
            public string RawFrom(int index) => index < raw.Length ? string.Join(" ", raw.Skip(index)) : string.Empty;
        }

        //------------- State -------------\\
        private readonly List<string> log = new();
        private readonly List<string> history = new();
        private readonly List<Command> commands = new();
        private int historyIndex;
        private string input = string.Empty;
        private bool open;
        private bool focusInput;
        private bool moveCaretToEnd;
        private bool showHud;
        private GUIStyle logStyle;
        private GUIStyle hudStyle;
        private Vector2 scroll;

        public IReadOnlyList<string> Log => log;
        private bool scrollToBottom;

        private static bool isOpen;
        private static int closedFrame = -1;

        // Game shortcuts (documents, book pages, settings) skip input while typing, and on the frame the console closed.
        public static bool BlocksInput => isOpen || closedFrame == Time.frameCount;

        private static GameManager Game => GameManager.Instance;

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
            RegisterCommands();
            Print("Dev console ready. Type 'help'. Tab completes commands and character keys.");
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
            DialogueView.InputLocked = value || GameOptions.SettingsMenu.IsOpen || GameOptions.SettingsMenu.MenuActive;
        }

        private void OnDestroy()
        {
            if (open) SetOpen(false);
        }

        private void OnGUI()
        {
            if (showHud) DrawHud();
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
                    case KeyCode.Tab:
                        Complete();
                        e.Use();
                        break;
                    case KeyCode.PageUp:
                        scroll.y -= ConsoleHeight * 0.6f;
                        e.Use();
                        break;
                    case KeyCode.PageDown:
                        scroll.y += ConsoleHeight * 0.6f;
                        e.Use();
                        break;
                    case KeyCode.Escape:
                        e.Use(); // Closed in Update, so the same frame's Esc is blocked for the game too.
                        break;
                }
                // Tab also arrives as a character event and would move the focus away.
                if (e.character == '\t') e.Use();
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
            input = input.Replace("`", string.Empty).Replace("\"", string.Empty).Replace("\t", string.Empty);

            if (focusInput)
            {
                GUI.FocusControl(InputControlName);
                focusInput = false;
            }
            if (moveCaretToEnd && GUI.GetNameOfFocusedControl() == InputControlName)
            {
                // History and completion replace the text, the caret goes after it.
                if (GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) is TextEditor editor)
                {
                    editor.text = input;
                    editor.MoveTextEnd();
                }
                moveCaretToEnd = false;
            }
        }

        // Small always-on panel (command 'hud'): where the run is without opening the console.
        private void DrawHud()
        {
            hudStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 14, richText = true, alignment = TextAnchor.UpperLeft, wordWrap = false };
            var game = Game;
            string text;
            if (game == null) text = "<b>HUD</b>\nNot in the game scene.";
            else
            {
                var day = CurrentDay(game);
                var current = game.characterManager.currentCharacter;
                text = $"<b>Day {(day != null ? day.dayNumber.ToString() : "-")}</b>{(day != null && day.isFinalDay ? " (final)" : string.Empty)}  {Place(game)}\n" +
                       $"Person: {(current != null ? $"{current.FullName}{(current.isDiseased ? " <color=#ff7b72>diseased</color>" : string.Empty)}" : "-")}" +
                       $"  queue {game.characterManager.queueCharacters.Count}\n" +
                       $"Beds: {game.story.QuarantinedCount}/{StoryState.Capacity}   Diseased in: {game.dayManager.DiseasedLetInCount()}/{game.dayManager.TotalDiseasedCount()}\n" +
                       $"Ending: {EndingText(game)}   Speed: x{Time.timeScale:0.##}   Lang: {Loc.Language}";
            }
            var size = hudStyle.CalcSize(new GUIContent(text));
            var rect = new Rect(Screen.width - size.x - 14f, open ? ConsoleHeight + 18f : 10f, size.x + 4f, size.y);
            GUI.Box(rect, text, hudStyle);
        }

        private void BrowseHistory(int direction)
        {
            if (history.Count == 0) return;
            historyIndex = Mathf.Clamp(historyIndex + direction, 0, history.Count);
            input = historyIndex < history.Count ? history[historyIndex] : string.Empty;
            moveCaretToEnd = true;
        }

        // Tab: the first word completes to a command, the second to a character key (or a sub command).
        private void Complete()
        {
            var endsWithSpace = input.EndsWith(" ");
            var words = input.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).ToList();
            if (words.Count == 0) return;
            var word = endsWithSpace ? string.Empty : words[^1].ToLowerInvariant();
            if (!endsWithSpace) words.RemoveAt(words.Count - 1);

            List<string> candidates;
            if (words.Count == 0) candidates = commands.Select(c => c.name).ToList();
            else
            {
                var command = Find(words[0].ToLowerInvariant());
                candidates = command == null ? new List<string>() : CompletionsFor(command, words.Count);
            }

            var matches = candidates.Where(c => c.StartsWith(word)).Distinct().OrderBy(c => c).ToList();
            if (matches.Count == 0) return;
            var completed = matches.Count == 1 ? matches[0] + " " : CommonPrefix(matches);
            if (matches.Count > 1) Print($"<color=#9aa0a6>{string.Join("  ", matches)}</color>");
            words.Add(completed);
            input = string.Join(" ", words);
            moveCaretToEnd = true;
        }

        private List<string> CompletionsFor(Command command, int position)
        {
            var keys = AllCharacters().Select(c => c.data.StoryKey.ToLowerInvariant()).ToList();
            switch (command.name)
            {
                case "help": return position == 1 ? commands.Select(c => c.name).ToList() : new List<string>();
                case "char":
                case "var": return position == 1 ? keys : new List<string>();
                case "decide":
                    if (position == 1) return keys.Concat(new[] { "day", "all", "queue" }).ToList();
                    return new List<string> { "q", "r", "a", "none", "correct", "wrong", "random" };
                case "finish": return new List<string> { "q", "r", "correct", "wrong", "random" };
                case "ending": return new List<string> { "good", "bad", "auto" };
                case "radio": return new List<string> { "info", "open", "close", "reload", "tune" };
                case "dialogue": return new List<string> { "info", "stop", "restart" };
                case "test": return new List<string> { "list", "all", "blood", "eye", "hand", "pulse", "skin", "urine" };
                case "lang": return new List<string> { "en", "tr" };
                case "save": return new List<string> { "info", "delete" };
                case "tutorial": return new List<string> { "on", "off" };
                case "chars": return new List<string> { "1", "2", "3", "4", "5", "diseased" };
                default: return new List<string>();
            }
        }

        private static string CommonPrefix(List<string> words)
        {
            var prefix = words[0];
            foreach (var w in words)
                while (!w.StartsWith(prefix)) prefix = prefix[..^1];
            return prefix;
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
            Print($"<color=#9aa0a6>> {Escape(command)}</color>");

            var raw = command.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            var args = new Args { raw = raw, words = raw.Select(w => w.ToLowerInvariant()).ToArray(), line = command };
            var target = Find(args[0]);
            if (target == null)
            {
                Error($"Unknown command '{Escape(raw[0])}'. Type 'help'.");
                return;
            }
            if (target.needsGame && Game == null)
            {
                Error("Only works in the game scene (CoreScene).");
                return;
            }
            target.run(args);
        }

        private Command Find(string name) => commands.Find(c => c.name == name || (c.aliases != null && c.aliases.Contains(name)));

        private void Print(string line)
        {
            log.Add(line);
            while (log.Count > MaxLogLines) log.RemoveAt(0);
            scrollToBottom = true;
        }

        private void Error(string line) => Print($"<color=#ff7b72>{line}</color>");
        private void Ok(string line) => Print($"<color=#7ee787>{line}</color>");
        private void Dim(string line) => Print($"<color=#9aa0a6>{line}</color>");
        private void Header(string line) => Print($"<b><color=#e3b341>{line}</color></b>");

        // Rich text must not swallow text typed by the player or written in assets.
        private static string Escape(string text) => string.IsNullOrEmpty(text) ? text : text.Replace("<", "<​");

        //------------- Commands -------------\\
        private void Add(string name, string usage, string summary, System.Action<Args> run, bool needsGame = true, string[] aliases = null, params string[] details)
        {
            commands.Add(new Command { name = name, usage = usage, summary = summary, run = run, needsGame = needsGame, aliases = aliases, details = details });
        }

        private void RegisterCommands()
        {
            // General
            Add("help", "help [command]", "list commands, or the details of one", Help, false, new[] { "?" });
            Add("clear", "clear", "clear the console", _ => log.Clear(), false, new[] { "cls" });
            Add("hud", "hud", "toggle a small status panel in the top right corner", _ =>
            {
                showHud = !showHud;
                Print($"HUD {(showHud ? "on" : "off")}.");
            }, false);
            Add("speed", "speed <x>", "game speed (0.1 - 10), 1 = normal. Shortens walks, waits and the radio", Speed, false, null,
                "Changes Time.timeScale. Fades and menus use unscaled time, so they do not speed up.",
                "Remember 'speed 1' before a real playtest; the HUD shows the current speed.");

            // State
            Add("status", "status", "day, screen, current person, queue, beds, ending", Status, aliases: new[] { "st" });
            Add("stats", "stats", "diseased people let in / total and the ending", Stats);
            Add("story", "story", "every decision so far and its story variable", Story);
            Add("chars", "chars [day|diseased]", "characters with their key, day, illness and decision", Chars, true, new[] { "list" },
                "chars        every day", "chars 2      only day 2", "chars diseased   only the 12 diseased people");
            Add("char", "char [key]", "full record of a person: case history, symptoms, every test result", Char, true, new[] { "who" },
                "Without a key: the person at the door.", "Shows what the tests would reveal, so it spoils the case. For checking data, not for playing.");

            // Flow
            Add("day", "day <n>", "start day n over from its home screen (decisions, choices and tests of that day and later are undone)", Day);
            Add("next", "next", "go to the home screen of the next day (same as day <current+1>)", Next);
            Add("quarantine", "quarantine", "let the person at the door in now, the reaction dialogue is skipped", a => DecideCurrent(Decision.Quarantined), aliases: new[] { "q" });
            Add("release", "release", "send the person at the door away now, the reaction dialogue is skipped", a => DecideCurrent(Decision.Released), aliases: new[] { "r" });
            Add("arrest", "arrest", "arrest the person at the door (only Benjamin has this route)", a => DecideCurrent(Decision.Arrested));
            Add("finish", "finish [q|r|correct|wrong|random]", "decide everyone left in today's shift and end it (default: correct)", Finish, true, new[] { "fin" },
                "correct = diseased in, healthy out. wrong = the opposite. random = coin flip.",
                "Stops when the 14 beds are full, like the game. Reaction dialogues are skipped.");
            Add("decide", "decide <key|day n|all|queue> <q|r|a|none|correct|wrong|random>", "set decisions without playing (radio and ending tests)", Decide, true, new[] { "d" },
                "decide walter r          one person", "decide day 2 correct     every person of day 2",
                "decide all wrong         every person of every day", "decide queue none        everyone still waiting today",
                "a (arrest) only works for Benjamin. q is refused when the 14 beds are full.",
                "Does not move the day. Later days' radio and dialogue read these values right away.");

            // Ending
            Add("ending", "ending good|bad|auto", "force the ending (auto = earned by the player)", Ending);
            Add("end", "end", "show the ending screen now", _ =>
            {
                Game.DevShowEnding();
                Print($"Showing the {(Game.dayManager.IsGoodEnding() ? "good" : "bad")} ending.");
            });

            // Case
            Add("test", "test <name|all|list>", "show a test result of the person at the door (no test budget used)", Test, true, new[] { "t" },
                "test blood   opens the blood test result and writes it into the case history.",
                "test all     prints every result into the console without opening panels.",
                "Works even on a test the day has turned off (prints a warning).");
            Add("dialogue", "dialogue [info|stop|restart]", "the running dialogue: where it is, stop it, start the interrogation again", Dialogue, true, new[] { "dlg" },
                "stop ends it like an end node without a result. A decision waiting for the dialogue still happens.",
                "restart plays the interrogation of the person at the door again.");

            // Story variables
            Add("var", "var <name> [value]", "read or write a dialogue variable (true / false / number / text)", Var, true, new[] { "set" },
                "var owen_told_tank          read", "var owen_told_tank true     write",
                "Writing a character key (walter, sophia...) bypasses the decisions; use 'decide' for those.");
            Add("vars", "vars [filter]", "list dialogue variables, optionally only names containing filter", Vars);
            Add("eval", "eval <expression>", "evaluate a dialogue / radio condition with the current variables", Eval, true, new[] { "if" },
                "eval walter == 'released' && sophia == 'quarantined'",
                "Use single quotes for text: the console key removes double quotes.");

            // Radio
            Add("radio", "radio [info|open|close|reload|tune <n>]", "broadcasts of the day, which branches play, and tuning", Radio, true, null,
                "info       channels of the day with number, frequency and matched branches",
                "tune 2     turn the dial onto channel 2 (home screen only). It locks like a player tuning in.",
                "reload     channels start over: not found yet, new pirate frequency");

            // Settings and save
            Add("lang", "lang en|tr", "switch the language (dialogues, radio and UI refresh)", Lang, false, new[] { "language" });
            Add("tutorial", "tutorial on|off", "show the Walter tutorial on the next new game (setting)", Tutorial, false);
            Add("save", "save [info|delete]", "the auto save: what is in it, or delete it", Save, false);
        }

        private void Help(Args a)
        {
            if (a.Count > 1)
            {
                var command = Find(a[1]);
                if (command == null)
                {
                    Error($"No command '{Escape(a.raw[1])}'.");
                    return;
                }
                Header(Escape(command.usage));
                Print(command.summary);
                if (command.aliases != null && command.aliases.Length > 0) Dim($"Short: {string.Join(", ", command.aliases)}");
                if (command.details != null) foreach (var line in command.details) Dim("  " + Escape(line));
                return;
            }
            foreach (var command in commands)
                Print($"<b>{Escape(command.usage)}</b>  -  {command.summary}" +
                      (command.aliases != null && command.aliases.Length > 0 ? $"  <color=#9aa0a6>({string.Join(", ", command.aliases)})</color>" : string.Empty));
            Dim("help <command> for details and examples. Up/Down: history, Tab: complete, PageUp/PageDown: scroll.");
        }

        private void Speed(Args a)
        {
            if (a.Count < 2 || !float.TryParse(a[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var speed))
            {
                Print($"Speed: x{Time.timeScale:0.##}. Usage: speed <x>");
                return;
            }
            // The settings menu pauses at 0 and restores the speed it found, so 0 is left to it.
            Time.timeScale = Mathf.Clamp(speed, 0.1f, 10f);
            Print($"Speed: x{Time.timeScale:0.##}");
        }

        //------------- State -------------\\
        private void Status(Args a)
        {
            var game = Game;
            var day = CurrentDay(game);
            var people = game.characterManager;
            Header($"Day {(day != null ? day.dayNumber.ToString() : "-")}{(day != null && day.isFinalDay ? " (final day)" : string.Empty)}, {Place(game)}");
            if (people.currentCharacter != null)
                Print($"At the door: {Describe(people.currentCharacter)}");
            if (people.queueCharacters.Count > 0)
                Print($"Queue: {string.Join(", ", people.queueCharacters.Where(c => c != null && c != people.currentCharacter).Select(c => c.StoryKey))}");
            if (day != null && day.disabledTests != null && day.disabledTests.Count > 0)
                Print($"Tests off today: {string.Join(", ", day.disabledTests.Where(t => t != null).Select(t => t.testName))}");
            Print($"Beds: {game.story.QuarantinedCount}/{StoryState.Capacity}{(game.story.IsFull ? " <color=#ff7b72>FULL</color>" : string.Empty)}");
            Stats(a);
            var runner = DialogueRunner.Main;
            Print($"Dialogue: {(runner != null && runner.IsRunning ? $"{runner.CurrentGraph?.name} ({runner.Processor.State})" : "none")}");
            Dim($"Language {Loc.Language}, speed x{Time.timeScale:0.##}, save {(GameSave.HasSave ? "yes" : "no")}");
        }

        // Before the first door click the day is not set yet; the game then starts with the first day.
        private static global::Day.DayData CurrentDay(GameManager game)
            => game.dayManager.currentDay != null ? game.dayManager.currentDay : game.dayManager.days.Count > 0 ? game.dayManager.days[0] : null;

        private static string Place(GameManager game)
        {
            var people = game.characterManager;
            if (people.currentCharacter != null) return "shift";
            if (people.queueCharacters.Count > 0) return "shift (next person coming)";
            return "home screen / between days";
        }

        private static string EndingText(GameManager game)
            => (game.dayManager.IsGoodEnding() ? "<color=#7ee787>good</color>" : "<color=#ff7b72>bad</color>") +
               (game.dayManager.endingOverride.HasValue ? " (forced)" : string.Empty);

        private void Stats(Args a)
        {
            var letIn = Game.dayManager.DiseasedLetInCount();
            var total = Game.dayManager.TotalDiseasedCount();
            var needed = total / 2 + 1;
            Print($"Diseased let in: {letIn} / {total} (good ending needs {needed}) -> {EndingText(Game)}");
        }

        private void Story(Args a)
        {
            var any = false;
            foreach (var (character, decision, day) in Game.story.Decisions)
            {
                any = true;
                Print($"Day {day}: {character.FullName} -> {decision}  <color=#9aa0a6>({character.StoryKey})</color>" +
                      (character.isDiseased ? "  <color=#ff7b72>diseased</color>" : string.Empty) +
                      (IsCorrect(character, decision) ? string.Empty : "  <color=#e3b341>wrong call</color>"));
            }
            if (!any) Print("No decisions yet.");
        }

        private void Chars(Args a)
        {
            var onlyDiseased = a[1] == "diseased";
            var dayFilter = int.TryParse(a[1], out var number) ? number : -1;
            var count = 0;
            foreach (var (data, day) in AllCharacters())
            {
                if (onlyDiseased && !data.isDiseased) continue;
                if (dayFilter >= 0 && day != dayFilter) continue;
                count++;
                Print($"Day {day}  <b>{data.StoryKey}</b>  {data.FullName}" +
                      (data.isDiseased ? "  <color=#ff7b72>diseased</color>" : "  healthy") + $"  -> {DecisionText(data)}");
            }
            if (count == 0) Error("No characters match.");
            else Dim($"{count} people.");
        }

        private void Char(Args a)
        {
            CharacterData data;
            if (a.Count < 2)
            {
                data = Game.characterManager.currentCharacter;
                if (data == null)
                {
                    Error("Nobody at the door. Usage: char <key>");
                    return;
                }
            }
            else
            {
                data = FindCharacter(a[1], out _);
                if (data == null)
                {
                    Error($"No character with the key '{Escape(a.raw[1])}'. Type 'chars'.");
                    return;
                }
            }

            FindCharacter(data.StoryKey, out var day);
            Header($"{data.FullName}  ({data.StoryKey}, day {day})");
            Print($"{(data.isDiseased ? "<color=#ff7b72>DISEASED</color>" : "<color=#7ee787>healthy</color>")}, decision: {DecisionText(data)}");
            Print($"Age {data.age}, {data.gender}, {data.height} cm, {data.weight} kg, {Escape(data.occupation)}");
            Print($"Chronic illness: {Escape(data.chronicIllness)}");
            Print($"Allergies: {Escape(data.allergies)}   Sleep: {Escape(data.sleepPattern)}");
            Print($"Regular medication: {Escape(data.regularMedication)}");
            Print($"Recent medication: {Escape(data.recentMedication)}  <color=#9aa0a6>(hidden until blood test)</color>");
            Print($"Heart: {Escape(data.heartCondition)}");
            Print($"Substance use: {Escape(string.IsNullOrEmpty(data.substanceUse) ? "-" : data.substanceUse)}  <color=#9aa0a6>(hidden until urine test)</color>");
            Print($"Hand tremor: {data.handTremor}");
            if (!string.IsNullOrEmpty(data.symptoms)) Dim($"Symptoms (designer note): {Escape(data.symptoms)}");
            if (!string.IsNullOrEmpty(data.speechStyle)) Dim($"Speech (designer note): {Escape(data.speechStyle)}");
            PrintResults(data);
        }

        private void PrintResults(CharacterData data)
        {
            foreach (var result in data.valuableResults)
                if (result?.def != null) Print($"  {result.def.testName}: {Escape(result.result)}");
            foreach (var result in data.observableResults)
                if (result?.def != null)
                    Print($"  {result.def.testName}: {Escape(string.IsNullOrEmpty(result.description) ? "(image only)" : result.description)}" +
                          (result.result != null ? $"  <color=#9aa0a6>[{result.result.name}]</color>" : "  <color=#ff7b72>[no image]</color>"));
        }

        //------------- Flow -------------\\
        private void Day(Args a)
        {
            if (a.Count < 2 || !int.TryParse(a[1], out var number))
            {
                Error("Usage: day <n>");
                return;
            }
            if (Game.DevJumpToDay(number)) Print($"Going to day {number}.");
            else Error($"There is no day {number}.");
        }

        private void Next(Args a)
        {
            var day = CurrentDay(Game);
            var number = day != null ? day.dayNumber + 1 : 1;
            if (Game.DevJumpToDay(number)) Print($"Going to day {number}.");
            else Error($"There is no day {number}.");
        }

        private void DecideCurrent(Decision decision)
        {
            var people = Game.characterManager;
            var character = people.currentCharacter;
            if (character == null)
            {
                Error("Nobody at the door.");
                return;
            }
            if (decision == Decision.Arrested && character.StoryKey != "benjamin")
            {
                Error("Only Benjamin has an arrest route.");
                return;
            }
            StartCoroutine(DecideAfterDialogue(character, decision));
        }

        // A running dialogue is stopped first; a decision it was waiting for wins, then this one is not needed.
        private IEnumerator DecideAfterDialogue(CharacterData character, Decision decision)
        {
            var runner = DialogueRunner.Main;
            if (runner != null && runner.IsRunning)
            {
                runner.Stop();
                yield return null;
                yield return null; // The bridge applies a waiting decision one frame after the dialogue ended.
            }
            var people = Game.characterManager;
            if (people.currentCharacter != character)
            {
                Dim($"{character.FullName} already left.");
                yield break;
            }
            switch (decision)
            {
                case Decision.Quarantined: people.QuarantineCharacter(); break;
                case Decision.Released: people.ReleaseCharacter(); break;
                default: people.ArrestCharacter(); break;
            }
            Ok($"{character.FullName} -> {decision}. Beds {Game.story.QuarantinedCount}/{StoryState.Capacity}.");
            RefreshRadio();
        }

        private void Finish(Args a)
        {
            var strategy = a.Count > 1 ? a[1] : "correct";
            if (!IsStrategy(strategy) || strategy == "none" || strategy == "a")
            {
                Error("Usage: finish [q|r|correct|wrong|random]");
                return;
            }
            var people = Game.characterManager;
            var current = people.currentCharacter;
            if (current == null && people.queueCharacters.Count == 0)
            {
                Error("No shift running. Open the door first (or use 'decide day <n> ...' from home).");
                return;
            }
            if (current == null)
            {
                Error("The next person is on the way, try again in a moment.");
                return;
            }

            // Everyone still waiting gets a decision now, the person at the door leaves last and ends the day.
            var day = Game.dayManager.currentDay != null ? Game.dayManager.currentDay.dayNumber : 0;
            var waiting = people.queueCharacters.Where(c => c != null && c != current).ToList();
            var decided = 0;
            foreach (var character in waiting)
            {
                if (Game.story.IsFull) break;
                var decision = Pick(character, strategy);
                if (decision == Decision.Quarantined && Game.story.QuarantinedCount + 1 >= StoryState.Capacity)
                {
                    // The last bed goes through the game's own flow, which closes the gate.
                    Print("<color=#e3b341>One bed left: the rest keep coming, decide them one by one.</color>");
                    break;
                }
                Game.story.Record(character, day, decision);
                Playtest.PlaytestRecorder.DecisionMade(character, decision);
                people.queueCharacters.Remove(character);
                decided++;
            }
            Print($"Decided {decided} waiting people ({strategy}).");
            StartCoroutine(DecideAfterDialogue(current, Pick(current, strategy)));
        }

        private void Decide(Args a)
        {
            if (a.Count < 3)
            {
                Error("Usage: decide <key|day n|all|queue> <q|r|a|none|correct|wrong|random>   (keys: 'chars')");
                return;
            }

            List<(CharacterData data, int day)> targets;
            string choice;
            if (a[1] == "day")
            {
                if (a.Count < 4 || !int.TryParse(a[2], out var number))
                {
                    Error("Usage: decide day <n> <choice>");
                    return;
                }
                targets = AllCharacters().Where(c => c.day == number).ToList();
                choice = a[3];
            }
            else if (a[1] == "all")
            {
                targets = AllCharacters();
                choice = a[2];
            }
            else if (a[1] == "queue")
            {
                var current = Game.characterManager.currentCharacter;
                var today = Game.dayManager.currentDay != null ? Game.dayManager.currentDay.dayNumber : 0;
                targets = Game.characterManager.queueCharacters.Where(c => c != null && c != current).Select(c => (c, today)).ToList();
                choice = a[2];
            }
            else
            {
                var character = FindCharacter(a[1], out var day);
                if (character == null)
                {
                    Error($"No character with the key '{Escape(a.raw[1])}'. Type 'chars'.");
                    return;
                }
                targets = new List<(CharacterData, int)> { (character, day) };
                choice = a[2];
            }

            if (!IsStrategy(choice))
            {
                Error("Choice: q | r | a | none | correct | wrong | random");
                return;
            }
            if (targets.Count == 0)
            {
                Error("Nobody to decide.");
                return;
            }

            var skipped = new List<string>();
            foreach (var (character, day) in targets)
            {
                if (choice == "none")
                {
                    Game.story.Forget(character);
                    Print($"{character.FullName} (day {day}) -> undecided");
                    continue;
                }
                var decision = Pick(character, choice);
                if (decision == Decision.Arrested && character.StoryKey != "benjamin")
                {
                    if (targets.Count == 1) Error("Only Benjamin has an arrest route.");
                    else skipped.Add(character.StoryKey);
                    continue;
                }
                var wasIn = Game.story.TryGetDecision(character, out var previous) && previous == Decision.Quarantined;
                if (decision == Decision.Quarantined && Game.story.IsFull && !wasIn)
                {
                    skipped.Add(character.StoryKey);
                    continue;
                }
                Game.story.Record(character, day, decision);
                Print($"{character.FullName} (day {day}) -> {decision}{(character.isDiseased ? "  <color=#ff7b72>diseased</color>" : string.Empty)}");
            }
            if (skipped.Count > 0) Error($"Skipped (beds full or no arrest route): {string.Join(", ", skipped)}");
            Dim($"Beds {Game.story.QuarantinedCount}/{StoryState.Capacity}, diseased in {Game.dayManager.DiseasedLetInCount()}/{Game.dayManager.TotalDiseasedCount()}, ending {EndingText(Game)}.");
            RefreshRadio();
        }

        private static bool IsStrategy(string choice)
            => choice is "q" or "quarantine" or "quarantined" or "r" or "release" or "released" or "a" or "arrest"
                or "none" or "correct" or "wrong" or "random";

        private static Decision Pick(CharacterData character, string strategy) => strategy switch
        {
            "q" or "quarantine" or "quarantined" => Decision.Quarantined,
            "a" or "arrest" => Decision.Arrested,
            "correct" => character.isDiseased ? Decision.Quarantined : Decision.Released,
            "wrong" => character.isDiseased ? Decision.Released : Decision.Quarantined,
            "random" => Random.value < 0.5f ? Decision.Quarantined : Decision.Released,
            _ => Decision.Released
        };

        // Medically right: diseased in, healthy out (an arrest keeps a healthy person out too).
        private static bool IsCorrect(CharacterData character, Decision decision)
            => character.isDiseased ? decision == Decision.Quarantined : decision != Decision.Quarantined;

        //------------- Ending -------------\\
        private void Ending(Args a)
        {
            var mode = a[1];
            if (mode == "good") Game.dayManager.endingOverride = true;
            else if (mode == "bad") Game.dayManager.endingOverride = false;
            else if (mode == "auto") Game.dayManager.endingOverride = null;
            else
            {
                Error("Usage: ending good|bad|auto");
                return;
            }
            Print($"Ending: {mode}. Now {EndingText(Game)}.");
            RefreshRadio(); // The final day's broadcast depends on the ending.
        }

        //------------- Case -------------\\
        private void Test(Args a)
        {
            var character = Game.characterManager.currentCharacter;
            if (character == null)
            {
                Error("Nobody at the door.");
                return;
            }
            var name = a[1];
            if (name == "" || name == "list")
            {
                var names = character.valuableResults.Where(r => r?.def != null).Select(r => r.def.testName)
                    .Concat(character.observableResults.Where(r => r?.def != null).Select(r => r.def.testName));
                Print($"Tests of {character.FullName}: {string.Join(", ", names)}");
                return;
            }
            if (name == "all")
            {
                Header($"{character.FullName}: every result");
                PrintResults(character);
                return;
            }

            var day = Game.dayManager.currentDay;
            foreach (var result in character.valuableResults)
            {
                if (result?.def == null || !result.def.testName.ToLowerInvariant().StartsWith(name)) continue;
                WarnIfOff(day, result.def);
                Game.uiManager.OnValuableTestRequested(result);
                Ok($"{result.def.testName}: {Escape(result.result)}");
                return;
            }
            foreach (var result in character.observableResults)
            {
                if (result?.def == null || !result.def.testName.ToLowerInvariant().StartsWith(name)) continue;
                WarnIfOff(day, result.def);
                Game.uiManager.OnObservableTestRequested(result);
                Ok($"{result.def.testName}: {Escape(string.IsNullOrEmpty(result.description) ? "Inspected" : result.description)}");
                return;
            }
            Error($"{character.FullName} has no test '{Escape(a.raw[1])}'. Type 'test list'.");
        }

        private void WarnIfOff(global::Day.DayData day, Inspect.TestData test)
        {
            if (day != null && day.disabledTests != null && day.disabledTests.Contains(test))
                Print($"<color=#e3b341>{test.testName} is turned off today, the player can't run it.</color>");
        }

        private void Dialogue(Args a)
        {
            var runner = DialogueRunner.Main;
            if (runner == null)
            {
                Error("No dialogue runner in this scene.");
                return;
            }
            switch (a[1])
            {
                case "":
                case "info":
                    if (!runner.IsRunning)
                    {
                        Print("No dialogue running.");
                        return;
                    }
                    var node = runner.Processor.CurrentNode;
                    Print($"{runner.CurrentGraph?.name}: {runner.Processor.State}, node {node?.id} ({node?.GetType().Name})");
                    if (runner.CurrentChoices != null)
                        foreach (var choice in runner.CurrentChoices.choices)
                            Dim($"  [{choice.optionIndex}] {Escape(choice.text)}");
                    return;
                case "stop":
                    if (!runner.IsRunning)
                    {
                        Print("No dialogue running.");
                        return;
                    }
                    runner.Stop();
                    Ok("Dialogue stopped.");
                    return;
                case "restart":
                    if (Game.characterManager.currentCharacter == null)
                    {
                        Error("Nobody at the door.");
                        return;
                    }
                    StartCoroutine(RestartInterrogation());
                    return;
                default:
                    Error("Usage: dialogue [info|stop|restart]");
                    return;
            }
        }

        private IEnumerator RestartInterrogation()
        {
            var runner = DialogueRunner.Main;
            if (runner.IsRunning)
            {
                runner.Stop();
                yield return null;
                yield return null;
            }
            if (Game.characterManager.currentCharacter == null) yield break;
            Game.testManager.OnInterrogateRequested();
            Ok("Interrogation started again.");
        }

        //------------- Variables -------------\\
        private void Var(Args a)
        {
            if (a.Count < 2)
            {
                Error("Usage: var <name> [value]");
                return;
            }
            var store = DialogueVariableStore.Session;
            var name = store.Values.Keys.FirstOrDefault(k => string.Equals(k, a.raw[1], System.StringComparison.OrdinalIgnoreCase)) ?? a.raw[1];
            if (a.Count < 3)
            {
                Print(store.TryGetVariable(name, out var value) ? $"{name} = {Escape(value.ToLiteral())}" : $"{name} is not set.");
                return;
            }

            var text = a.RawFrom(2).Trim();
            DialogueValue parsed;
            if (text.Equals("true", System.StringComparison.OrdinalIgnoreCase)) parsed = true;
            else if (text.Equals("false", System.StringComparison.OrdinalIgnoreCase)) parsed = false;
            else if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) parsed = number;
            else parsed = text.Trim('\'');
            store.Set(name, parsed);
            Ok($"{name} = {Escape(parsed.ToLiteral())}");
            if (FindCharacter(name.ToLowerInvariant(), out _) != null)
                Print("<color=#e3b341>That is a decision variable; the ending and 'story' still use the old decision. Use 'decide'.</color>");
            RefreshRadio();
        }

        private void Vars(Args a)
        {
            var filter = a[1];
            var values = DialogueVariableStore.Session.Values
                .Where(p => filter == "" || p.Key.ToLowerInvariant().Contains(filter))
                .OrderBy(p => p.Key).ToList();
            foreach (var pair in values) Print($"{pair.Key} = {Escape(pair.Value.ToLiteral())}");
            Dim($"{values.Count} variables.");
        }

        private void Eval(Args a)
        {
            var expression = a.RawFrom(1);
            if (expression.Length == 0)
            {
                Error("Usage: eval <expression>");
                return;
            }
            if (!DialogueExpression.TryParse(expression, out _, out var problem))
            {
                Error($"Can't read it: {Escape(problem)}");
                return;
            }
            var value = DialogueExpression.Evaluate(expression, DialogueVariableStore.Session);
            Print($"{Escape(expression)}  ->  <b>{Escape(value.ToLiteral())}</b> ({(value.IsTruthy ? "<color=#7ee787>true</color>" : "<color=#ff7b72>false</color>")})");
        }

        //------------- Radio -------------\\
        private void Radio(Args a)
        {
            var radio = Game.radioManager;
            if (radio == null)
            {
                Error("No radio in this scene.");
                return;
            }
            switch (a[1])
            {
                case "":
                case "info":
                    foreach (var line in radio.DescribeCurrentDay()) Print(line);
                    Dim("Tune with 'radio tune <n>' on the home screen.");
                    return;
                case "open":
                    radio.OpenRadio();
                    if (radio.IsOpen) Ok("Radio open.");
                    else Error("The radio is on the home screen.");
                    return;
                case "close":
                    radio.CloseRadio();
                    Print("Radio closed.");
                    return;
                case "reload":
                    radio.ReloadDay();
                    Ok("Channels loaded again.");
                    foreach (var line in radio.DescribeCurrentDay()) Print(line);
                    return;
                case "tune":
                    if (!int.TryParse(a[2], out var index) || index < 1)
                    {
                        Error("Usage: radio tune <n>   (numbers from 'radio info')");
                        return;
                    }
                    if (radio.DevTune(index - 1)) Ok($"Tuned to channel {index}, it locks in a moment.");
                    else if (index > radio.ChannelCount) Error($"The day has {radio.ChannelCount} channels.");
                    else Error("The radio is on the home screen.");
                    return;
                default:
                    Error("Usage: radio [info|open|close|reload|tune <n>]");
                    return;
            }
        }

        // An open radio switches to the broadcast that matches the new decisions right away.
        private static void RefreshRadio()
        {
            if (Game != null && Game.radioManager != null) Game.radioManager.LoadCurrentDay();
        }

        //------------- Settings and Save -------------\\
        private void Lang(Args a)
        {
            if (a[1] != "en" && a[1] != "tr")
            {
                Print($"Language: {Loc.Language}. Usage: lang en|tr");
                return;
            }
            Loc.SetLanguage(a[1] == "tr" ? Loc.Turkish : Loc.English);
            Ok($"Language: {Loc.Language}");
        }

        private void Tutorial(Args a)
        {
            if (a[1] != "on" && a[1] != "off")
            {
                Print($"Tutorial: {(GameOptions.GameSettings.ShowTutorial ? "on" : "off")}. Usage: tutorial on|off");
                return;
            }
            GameOptions.GameSettings.SetShowTutorial(a[1] == "on");
            Ok($"Tutorial {a[1]}. It is read when Walter's day starts.");
        }

        private void Save(Args a)
        {
            switch (a[1])
            {
                case "":
                case "info":
                    var save = GameSave.Load();
                    if (save == null)
                    {
                        Print("No save.");
                        return;
                    }
                    Print($"Save: day {save.dayNumber}, written {save.savedLocal}, {save.decisions.Count} decisions.");
                    foreach (var decision in save.decisions)
                        Dim($"  day {decision.day}: {decision.storyKey} -> {(decision.arrested ? "arrested" : decision.quarantined ? "quarantined" : "released")}");
                    Dim("Written on every day's home screen. Continue starts that day over.");
                    return;
                case "delete":
                    GameSave.Delete();
                    Ok("Save deleted. The main menu shows NEW GAME only (until the next home screen writes it again).");
                    return;
                default:
                    Error("Usage: save [info|delete]");
                    return;
            }
        }

        //------------- Helpers -------------\\
        private static List<(CharacterData data, int day)> AllCharacters()
        {
            var list = new List<(CharacterData, int)>();
            var game = Game;
            if (game == null) return list;
            foreach (var day in game.dayManager.days)
            {
                if (day == null || day.characters == null) continue;
                foreach (var character in day.characters)
                    if (character != null) list.Add((character, day.dayNumber));
            }
            return list;
        }

        private static CharacterData FindCharacter(string key, out int day)
        {
            foreach (var (data, number) in AllCharacters())
            {
                if (data.StoryKey.ToLowerInvariant() != key) continue;
                day = number;
                return data;
            }
            day = 0;
            return null;
        }

        private static string DecisionText(CharacterData character)
        {
            if (!Game.story.TryGetDecision(character, out var decision)) return "<color=#9aa0a6>undecided</color>";
            return IsCorrect(character, decision) ? decision.ToString() : $"{decision} <color=#e3b341>(wrong call)</color>";
        }

        private static string Describe(CharacterData character)
            => $"{character.FullName} ({character.StoryKey}){(character.isDiseased ? " <color=#ff7b72>diseased</color>" : " healthy")}";
    }
}
