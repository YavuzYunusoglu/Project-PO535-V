using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Book;
using Character;
using Core;
using DialogueSystem;
using GameOptions;
using Inspect;
using Localization;
using RadioSystem;
using Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Playtest
{
    // Records what the player does in a run (days, people, tests, choices, documents, radio, idle time) for playtests.
    // Lives on its own object that survives scene loads, created automatically, works the same in builds.
    // The ending screen's Save Data button writes the run as JSON (+ a CSV of the people) into "PlaytestData"
    // next to the game files (project folder in the editor). Unfinished runs are written too, so drop-offs are not lost:
    // after every finished day (_dayN_done) and when the player quits or goes back to the main menu (_quit_dayN).
    // The run is stored in the day start save as well, so a continued game goes on with the same data.
    public class PlaytestRecorder : MonoBehaviour
    {
        //------------- Settings -------------\\
        public const string FolderName = "PlaytestData";
        // A gap without mouse/keyboard input at least this long counts as idle ("stuck" / reading / thinking).
        private const float IdleThreshold = 5f;
        private const int MaxTimelineEvents = 20000;

        //------------- State -------------\\
        private static PlaytestRecorder instance;
        private static int runCounter;

        private PlaytestReport report;
        private double runStart;
        private bool saved;
        private bool ended;

        private DayRecord day;
        private CharacterRecord person;
        private CharacterData personData;
        private readonly HashSet<string> personTests = new();
        private float lastTestT = -1f;
        private string pendingDecisionEvent;

        private RuleBook ruleBook;
        private bool ruleBookOpen;
        private bool caseHistoryOpen;

        private DayRecord radioDay;
        private bool radioOpen;
        private RadioData lockedRadio;
        private readonly Dictionary<RadioData, RadioChannelRecord> radioChannels = new();

        private float lastInputT;
        private double unfocusedSince = -1;

        private DialogueRunner runner;
        private float choicesShownT = -1f;
        private ChoiceNode choiceNode;
        private DialogueGraph choiceGraph;
        private DialogueChoiceSet choiceSet;

        private TutorialStepRecord tutorialStep;

        public static bool IsRecording => instance != null && instance.report != null && !instance.ended;
        public static bool IsSaved => instance != null && instance.saved;

        private float Now => (float)(Time.realtimeSinceStartupAsDouble - runStart);
        private int DayNumber => day != null ? day.dayNumber : 0;

        //------------- Bootstrap -------------\\
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            runCounter = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null) return;
            var go = new GameObject(nameof(PlaytestRecorder));
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PlaytestRecorder>();
        }

        private void OnEnable() => Loc.onLanguageChanged += OnLanguageChanged;

        private void OnDisable()
        {
            Loc.onLanguageChanged -= OnLanguageChanged;
            Subscribe(null);
        }

        private void OnApplicationQuit() => EndRun("application_quit");

        private void OnApplicationFocus(bool focus)
        {
            if (report == null || ended) return;
            if (!focus)
            {
                unfocusedSince = Time.realtimeSinceStartupAsDouble;
                Log("focus_lost", null);
                return;
            }
            if (unfocusedSince >= 0)
            {
                report.summary.timeUnfocusedSec += (float)(Time.realtimeSinceStartupAsDouble - unfocusedSince);
                Log("focus_regained", null);
            }
            unfocusedSince = -1;
            lastInputT = Now; // Time in another window is not idle time.
        }

        //------------- Run -------------\\
        // A new game (core scene loaded). The first day's home screen is on.
        public static void BeginRun(int firstDayNumber, bool firstDayIsFinal)
        {
            if (instance == null) Create();
            instance.StartRun(firstDayNumber, firstDayIsFinal);
        }

        private void StartRun(int firstDayNumber, bool firstDayIsFinal)
        {
            if (report != null && !ended) EndRun("restarted");

            report = new PlaytestReport();
            runStart = Time.realtimeSinceStartupAsDouble;
            ResetRuntime();

            var s = report.session;
            s.runId = Guid.NewGuid().ToString("N").Substring(0, 8);
            s.fileStamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            s.runIndexInAppSession = ++runCounter;
            s.startedLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            s.gameVersion = Application.version;
            s.unityVersion = Application.unityVersion;
            s.platform = Application.platform.ToString();
            s.isEditor = Application.isEditor;
            s.buildGuid = Application.buildGUID;
            s.operatingSystem = SystemInfo.operatingSystem;
            s.screenResolution = $"{Screen.width}x{Screen.height}";
            s.secondsInMenuBeforeRun = R((float)runStart);
            s.languageAtStart = Loc.Language;
            s.settingsAtStart = Snapshot();
            report.summary.idleThresholdSec = IdleThreshold;

            day = GetDay(firstDayNumber);
            day.isFinalDay = firstDayIsFinal;
            day.homeScreenStartT = 0f;
            Log("run_started", $"version {s.gameVersion}, language {s.languageAtStart}");
        }

        // Continued game: the run as it was at the start of the saved day. What happened later that day is not in it
        // (it was written to the _quit file), the day is played again from its home screen.
        public static bool ResumeRun(string reportJson, float runTime, int dayNumber, bool isFinalDay)
        {
            if (string.IsNullOrEmpty(reportJson)) return false;
            if (instance == null) Create();
            PlaytestReport restored;
            try
            {
                restored = JsonUtility.FromJson<PlaytestReport>(reportJson);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Playtest] Saved run could not be read, a new one starts: {e.Message}");
                return false;
            }
            if (restored == null || restored.session == null || string.IsNullOrEmpty(restored.session.runId)) return false;

            var i = instance;
            if (i.report != null && !i.ended) i.FinishRun("restarted");
            i.report = restored;
            i.runStart = Time.realtimeSinceStartupAsDouble - runTime; // Time goes on from the save, the time away is not counted.
            i.ResetRuntime();

            var s = restored.session;
            if (string.IsNullOrEmpty(s.fileStamp)) s.fileStamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            s.resumeCount++;
            s.resumes.Add($"day {dayNumber} at {runTime:0.0}s ({DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)})");
            restored.summary.completed = false;
            restored.summary.endedBy = null;

            i.RewindDays(dayNumber);
            i.day = i.GetDay(dayNumber);
            i.day.isFinalDay = isFinalDay;
            i.day.homeScreenStartT = R(i.Now);
            i.Log("run_resumed", $"day {dayNumber}");
            return true;
        }

        // The run at this moment, for the day start save.
        public static string SnapshotJson(out float runTime)
        {
            runTime = 0f;
            if (!IsRecording) return null;
            runTime = instance.Now;
            instance.BuildSummary();
            return JsonUtility.ToJson(instance.report);
        }

        private void ResetRuntime()
        {
            saved = false;
            ended = false;
            day = null;
            person = null;
            personData = null;
            personTests.Clear();
            ruleBook = null;
            ruleBookOpen = caseHistoryOpen = radioOpen = false;
            radioDay = null;
            lockedRadio = null;
            radioChannels.Clear();
            lastInputT = Now;
            unfocusedSince = -1;
            choicesShownT = -1f;
            tutorialStep = null;
            pendingDecisionEvent = null;
            lastTestT = -1f;
        }

        // Main menu, quit or app closed. An unfinished (or not yet saved) run is written on its own.
        public static void EndRun(string reason)
        {
            if (instance != null) instance.FinishRun(reason);
        }

        private void FinishRun(string reason)
        {
            if (report == null || ended) return;
            if (string.IsNullOrEmpty(report.summary.endedBy) || !report.summary.completed) report.summary.endedBy = reason;
            Log("run_ended", reason);
            BuildSummary();
            ended = true;
            if (!saved && report.characters.Count > 0)
                TryWrite(report.summary.completed ? "_complete_autosave" : $"_quit_day{DayNumber}", true, out _);
        }

        //------------- Days -------------\\
        // The shift of this day is over: the run so far is written as an unfinished file.
        public static void DayCompleted(int dayNumber)
        {
            if (!IsRecording) return;
            var i = instance;
            i.Log("day_completed", dayNumber.ToString(CultureInfo.InvariantCulture));
            i.BuildSummary();
            i.TryWrite($"_day{dayNumber}_done", false, out _);
        }

        // Dev console went to this day: the day and the days after it are recorded again from the start.
        public static void RewindToDay(int dayNumber)
        {
            if (!IsRecording) return;
            var i = instance;
            i.RewindDays(dayNumber);
            i.ResetRuntime();
            i.Log("rewound_to_day", dayNumber.ToString(CultureInfo.InvariantCulture));
        }

        private void RewindDays(int dayNumber)
        {
            report.characters.RemoveAll(c => c.day >= dayNumber);
            report.days.RemoveAll(d => d.dayNumber >= dayNumber);
            if (dayNumber <= 1 && report.tutorial.endedT < 0f) report.tutorial = new TutorialRecord();
        }

        public static void HomeScreenShown(int dayNumber, bool isFinalDay)
        {
            if (!IsRecording) return;
            var i = instance;
            i.day = i.GetDay(dayNumber);
            i.day.isFinalDay = isFinalDay;
            i.day.homeScreenStartT = R(i.Now);
            i.Log("home_screen", isFinalDay ? "final day" : null);
        }

        public static void ShiftStarted(int dayNumber)
        {
            if (!IsRecording) return;
            var i = instance;
            i.day = i.GetDay(dayNumber);
            i.day.doorClickedT = R(i.Now);
            if (i.day.homeScreenStartT >= 0f) i.day.homeScreenSec = R(i.Now - i.day.homeScreenStartT);
            if (i.radioOpen) i.SetRadioOpen(false);
            i.Log("shift_started", null);
        }

        public static void ShiftEnded()
        {
            if (!IsRecording || instance.day == null) return;
            var i = instance;
            i.day.shiftEndT = R(i.Now);
            if (i.day.doorClickedT >= 0f) i.day.shiftSec = R(i.Now - i.day.doorClickedT);
            i.Log("shift_ended", null);
        }

        public static void FinalDoorPrompt()
        {
            if (!IsRecording || instance.day == null) return;
            instance.day.finalDoorPrompts++;
            instance.Log("final_door_prompt", null);
        }

        public static void EndingReached(bool good, int diseasedLetIn, int totalDiseased, bool forced)
        {
            if (!IsRecording) return;
            var i = instance;
            var summary = i.report.summary;
            summary.completed = true;
            summary.endedBy = "ending";
            summary.ending = good ? "good" : "bad";
            summary.endingForced = forced;
            summary.diseasedLetIn = diseasedLetIn;
            summary.totalDiseased = totalDiseased;
            if (i.radioOpen) i.SetRadioOpen(false);
            i.Log("ending", $"{summary.ending}, let in {diseasedLetIn}/{totalDiseased}{(forced ? ", forced" : string.Empty)}");
        }

        private DayRecord GetDay(int dayNumber)
        {
            var record = report.days.Find(d => d.dayNumber == dayNumber);
            if (record != null) return record;
            record = new DayRecord { dayNumber = dayNumber };
            report.days.Add(record);
            report.days.Sort((a, b) => a.dayNumber.CompareTo(b.dayNumber));
            return record;
        }

        //------------- People -------------\\
        public static void CharacterArrived(CharacterData character)
        {
            if (!IsRecording || character == null) return;
            var i = instance;
            if (i.day == null) i.day = i.GetDay(0);
            i.personData = character;
            i.personTests.Clear();
            i.lastTestT = -1f;
            i.pendingDecisionEvent = null;
            i.person = new CharacterRecord
            {
                name = character.FullName,
                storyKey = character.StoryKey,
                day = i.day.dayNumber,
                orderInDay = i.report.characters.Count(c => c.day == i.day.dayNumber) + 1,
                isDiseased = character.isDiseased,
                arrivedT = R(i.Now),
                decision = "none"
            };
            i.report.characters.Add(i.person);
            if (!i.day.characters.Contains(i.person.name)) i.day.characters.Add(i.person.name);
            i.Log("character_arrived", character.isDiseased ? "diseased" : "healthy");
        }

        public static void DecisionMade(CharacterData character, Decision decision)
        {
            if (!IsRecording || character == null) return;
            var i = instance;
            var record = i.personData == character ? i.person : i.report.characters.LastOrDefault(c => c.storyKey == character.StoryKey);
            if (record == null) return;

            record.decidedT = R(i.Now);
            record.timeWithCharacterSec = R(i.Now - record.arrivedT);
            record.decision = StoryState.ValueOf(decision);
            record.correct = decision != Decision.Arrested && character.isDiseased == (decision == Decision.Quarantined);
            record.decisionEventKey = i.pendingDecisionEvent;
            if (i.lastTestT >= 0f && record == i.person) record.decisionAfterLastTestSec = R(i.Now - i.lastTestT);

            var recordDay = i.GetDay(record.day);
            recordDay.decisions++;
            if (record.correct) recordDay.correctDecisions++;
            i.Log("decision", $"{record.decision} ({(record.correct ? "correct" : "wrong")}) after {record.timeWithCharacterSec:0.0}s");

            if (record == i.person)
            {
                i.person = null;
                i.personData = null;
            }
        }

        public static void TestRun(TestData test, string kind, string result)
        {
            if (!IsRecording || test == null) return;
            var i = instance;
            var testName = string.IsNullOrEmpty(test.testName) ? test.name : test.testName;
            var person = i.person;
            if (person != null)
            {
                var run = new TestRunRecord
                {
                    test = testName,
                    displayName = test.DisplayName,
                    kind = kind,
                    t = R(i.Now),
                    afterArrivalSec = R(i.Now - person.arrivedT),
                    repeated = !i.personTests.Add(testName),
                    result = result
                };
                person.tests.Add(run);
                person.testsRun++;
                person.uniqueTests = i.personTests.Count;
                if (person.firstTestAfterArrivalSec < 0f) person.firstTestAfterArrivalSec = run.afterArrivalSec;
                person.testOrder = string.Join(" > ", person.tests.Select(t => t.test));
            }
            i.lastTestT = i.Now;
            if (i.day != null) i.day.testsRun++;

            i.Log("test", $"{testName}: {result}");
        }

        //------------- Documents -------------\\
        public static void DocumentToggled(PopupDocument document, bool open)
        {
            if (!IsRecording || document == null) return;
            var i = instance;
            if (i.ruleBook == null) i.ruleBook = FindAnyObjectByType<RuleBook>(FindObjectsInactive.Include);
            var isRuleBook = i.ruleBook != null && i.ruleBook.Document == document;

            if (isRuleBook) i.ruleBookOpen = open;
            else i.caseHistoryOpen = open;

            if (open)
            {
                if (isRuleBook)
                {
                    if (i.day != null) i.day.ruleBookOpens++;
                    if (i.person != null) i.person.ruleBookOpens++;
                }
                else
                {
                    if (i.day != null) i.day.caseHistoryOpens++;
                    if (i.person != null)
                    {
                        i.person.caseHistoryOpens++;
                        if (i.person.testsRun > 0) i.person.caseHistoryOpenedAfterATest = true;
                    }
                }
            }
            i.Log(isRuleBook ? "rule_book" : "case_history", open ? "open" : "close");
        }

        public static void RuleBookPageTurned(int spread)
        {
            if (!IsRecording) return;
            var i = instance;
            if (i.day != null) i.day.ruleBookPageTurns++;
            if (i.person != null) i.person.ruleBookPageTurns++;
            i.Log("rule_book_page", spread.ToString(CultureInfo.InvariantCulture));
        }

        //------------- Radio -------------\\
        // Channels of the radio day. Called again when earlier decisions change them (kept progress for the same ones).
        public static void RadioLoaded(int dayNumber, IList<(RadioData data, float frequency, int lineCount)> loaded)
        {
            if (!IsRecording) return;
            var i = instance;
            i.radioDay = i.GetDay(dayNumber);
            i.radioChannels.Clear();
            i.lockedRadio = null;
            foreach (var (data, frequency, lineCount) in loaded)
            {
                if (data == null) continue;
                var record = i.radioDay.radio.channels.Find(c => c.name == data.name);
                if (record == null)
                {
                    record = new RadioChannelRecord { name = data.name, type = data.channelType.ToString() };
                    i.radioDay.radio.channels.Add(record);
                }
                record.frequency = R(frequency);
                record.linesTotal = lineCount;
                i.radioChannels[data] = record;
            }
            i.Log("radio_loaded", string.Join(", ", i.radioChannels.Values.Select(c => $"{c.type} {c.name} @ {c.frequency:0.0}")));
        }

        public static void RadioOpened()
        {
            if (IsRecording) instance.SetRadioOpen(true);
        }

        public static void RadioClosed()
        {
            if (IsRecording) instance.SetRadioOpen(false);
        }

        private void SetRadioOpen(bool open)
        {
            if (radioOpen == open || radioDay == null) return;
            radioOpen = open;
            if (open)
            {
                var radio = radioDay.radio;
                radio.opened = true;
                radio.timesOpened++;
                if (radio.firstOpenedAfterHomeSec < 0f && radioDay.homeScreenStartT >= 0f)
                    radio.firstOpenedAfterHomeSec = R(Now - radioDay.homeScreenStartT);
            }
            Log("radio", open ? "open" : "close");
        }

        public static void RadioFrequency(float frequency)
        {
            if (!IsRecording || !instance.radioOpen) return;
            foreach (var channel in instance.radioChannels.Values)
            {
                var distance = Mathf.Abs(frequency - channel.frequency);
                if (channel.closestApproachMHz < 0f || distance < channel.closestApproachMHz) channel.closestApproachMHz = R(distance);
            }
        }

        public static void RadioKnobInput()
        {
            if (IsRecording && instance.radioDay != null) instance.radioDay.radio.knobInputs++;
        }

        public static void RadioLocked(RadioData data)
        {
            if (!IsRecording || instance.radioDay == null) return;
            var i = instance;
            i.lockedRadio = data;
            i.radioDay.radio.locks++;
            if (data != null && i.radioChannels.TryGetValue(data, out var channel)) channel.lockCount++;
            i.Log("radio_lock", data != null ? data.name : null);
        }

        public static void RadioUnlocked()
        {
            if (!IsRecording || instance.radioDay == null) return;
            var i = instance;
            i.radioDay.radio.lockBreaks++;
            i.Log("radio_unlock", i.lockedRadio != null ? i.lockedRadio.name : null);
            i.lockedRadio = null;
        }

        public static void RadioChannelFound(RadioData data, bool othersUndiscovered)
        {
            if (!IsRecording || instance.radioDay == null || data == null) return;
            var i = instance;
            var radio = i.radioDay.radio;
            if (i.radioChannels.TryGetValue(data, out var channel) && !channel.found)
            {
                channel.found = true;
                channel.foundT = R(i.Now);
                channel.radioOpenSecBeforeFound = R(radio.totalOpenSec);
                if (i.radioDay.homeScreenStartT >= 0f) channel.homeSecBeforeFound = R(i.Now - i.radioDay.homeScreenStartT);
                channel.foundOrder = radio.channels.Count(c => c.found);
            }
            if (othersUndiscovered && !radio.hintShown)
            {
                radio.hintShown = true;
                radio.hintShownT = R(i.Now);
            }
            radio.foundAllChannels = radio.channels.Count > 0 && radio.channels.All(c => c.found);
            i.Log("radio_found", $"{data.channelType} {data.name} after {radio.totalOpenSec:0.0}s of radio");
        }

        // A locked broadcast moved to a new line. looped: started again from the top, finished: a non looping one ended.
        public static void RadioLine(RadioData data, int lineIndex, bool looped, bool finished)
        {
            if (!IsRecording || data == null || !instance.radioChannels.TryGetValue(data, out var channel)) return;
            channel.highestLineReached = Mathf.Max(channel.highestLineReached, lineIndex);
            if (looped)
            {
                channel.loopsHeard++;
                channel.heardWholeBroadcast = true;
            }
            if (finished) channel.heardWholeBroadcast = true;
        }

        //------------- Tutorial -------------\\
        public static void TutorialStarted(int totalSteps)
        {
            if (!IsRecording) return;
            var t = instance.report.tutorial;
            t.shown = true;
            t.totalSteps = totalSteps;
            t.startedT = R(instance.Now);
            instance.Log("tutorial_started", null);
        }

        public static void TutorialStepEntered(int index, string text)
        {
            if (!IsRecording) return;
            var i = instance;
            i.CloseTutorialStep();
            i.report.tutorial.lastStepReached = Mathf.Max(i.report.tutorial.lastStepReached, index);
            i.tutorialStep = new TutorialStepRecord { index = index, text = text, enteredT = R(i.Now) };
            i.report.tutorial.steps.Add(i.tutorialStep);
        }

        public static void TutorialStepsDone()
        {
            if (!IsRecording) return;
            instance.CloseTutorialStep();
            instance.report.tutorial.completed = true;
            instance.Log("tutorial_steps_done", null);
        }

        public static void TutorialFinished()
        {
            if (!IsRecording) return;
            var i = instance;
            var t = i.report.tutorial;
            if (!t.shown || t.endedT >= 0f) return;
            i.CloseTutorialStep();
            t.skipped = !t.completed;
            t.endedT = R(i.Now);
            t.durationSec = R(t.endedT - t.startedT);
            i.Log("tutorial_finished", t.skipped ? $"skipped at step {t.lastStepReached + 1}/{t.totalSteps}" : "completed");
        }

        private void CloseTutorialStep()
        {
            if (tutorialStep == null) return;
            tutorialStep.durationSec = R(Now - tutorialStep.enteredT);
            tutorialStep = null;
        }

        //------------- Misc -------------\\
        public static void DevCommand(string command)
        {
            if (!IsRecording) return;
            instance.report.summary.devConsoleUsed = true;
            instance.report.devConsoleCommands.Add($"{instance.Now:0.0}s: {command}");
            instance.Log("dev_command", command);
        }

        private void OnLanguageChanged()
        {
            if (report == null || ended) return;
            report.summary.languageChanges++;
            Log("language", Loc.Language);
        }

        //------------- Dialogue -------------\\
        private void Subscribe(DialogueRunner target)
        {
            if (runner != null)
            {
                runner.OnDialogueStarted -= OnDialogueStarted;
                runner.OnLine -= OnLine;
                runner.OnChoices -= OnChoices;
                runner.OnChoiceSelected -= OnChoiceSelected;
                runner.OnEventTriggered -= OnDialogueEvent;
            }
            runner = target;
            if (runner == null) return;
            runner.OnDialogueStarted += OnDialogueStarted;
            runner.OnLine += OnLine;
            runner.OnChoices += OnChoices;
            runner.OnChoiceSelected += OnChoiceSelected;
            runner.OnEventTriggered += OnDialogueEvent;
        }

        private void OnDialogueStarted(DialogueGraph graph)
        {
            if (!IsRecording) return;
            if (person != null) person.dialoguesStarted++;
            Log("dialogue", $"{DialogueKind(graph)}: {(graph != null ? graph.name : "?")}");
        }

        private void OnLine(DialogueLine line)
        {
            if (!IsRecording || line == null || line.isRefresh) return;
            if (person != null) person.dialogueLinesSeen++;
        }

        private void OnChoices(DialogueChoiceSet set)
        {
            if (!IsRecording) return;
            choicesShownT = Now;
            choiceSet = set;
            choiceGraph = runner != null ? runner.CurrentGraph : null;
            choiceNode = runner != null ? runner.Processor.CurrentNode as ChoiceNode : null;
        }

        private void OnChoiceSelected(DialogueChoice choice)
        {
            if (!IsRecording || choice == null) return;
            var option = choiceNode != null && choice.optionIndex >= 0 && choice.optionIndex < choiceNode.choices.Count
                ? choiceNode.choices[choice.optionIndex] : null;
            var record = new ChoiceRecord
            {
                t = R(Now),
                afterArrivalSec = person != null ? R(Now - person.arrivedT) : -1f,
                dialogue = choiceGraph != null ? choiceGraph.name : null,
                dialogueKind = DialogueKind(choiceGraph),
                nodeId = choiceNode != null ? choiceNode.id : choiceSet?.nodeId,
                optionIndex = choice.optionIndex,
                text = option != null ? option.text : choice.text,
                eventKey = option?.eventKey,
                isExit = choice.isExit,
                optionsShown = choiceSet != null ? choiceSet.choices.Count : 0,
                answersLeft = choiceSet != null ? choiceSet.answersLeft : -1,
                responseSec = choicesShownT >= 0f ? R(Now - choicesShownT) : -1f
            };
            choicesShownT = -1f;

            if (person != null)
            {
                person.choices.Add(record);
                person.choicesMade = person.choices.Count;
                person.averageChoiceResponseSec = R(person.choices.Average(c => Mathf.Max(0f, c.responseSec)));
                person.longestChoiceResponseSec = Mathf.Max(person.longestChoiceResponseSec, record.responseSec);
            }
            Log("choice", $"\"{record.text}\" ({record.responseSec:0.0}s)");
        }

        private void OnDialogueEvent(string key)
        {
            if (!IsRecording || string.IsNullOrEmpty(key)) return;
            if (key == "quarantine_character" || key == "release_character" || key == "arrest_character") pendingDecisionEvent = key;
            Log("dialogue_event", key);
        }

        private string DialogueKind(DialogueGraph graph)
        {
            var c = personData;
            if (graph == null || c == null) return "other";
            if (graph == c.arrivalDialogue) return "arrival";
            if (graph == c.interrogationDialogue) return "interrogation";
            if (graph == c.quarantineDialogue) return "quarantine";
            if (graph == c.releaseDialogue) return "release";
            return "other";
        }

        //------------- Update -------------\\
        private void Update()
        {
            if (report == null || ended) return;
            if (runner != DialogueRunner.Main) Subscribe(DialogueRunner.Main);

            var dt = Time.unscaledDeltaTime;
            if (unfocusedSince >= 0) return;

            if (ruleBookOpen)
            {
                report.summary.ruleBookOpenSec += dt;
                if (day != null) day.ruleBookOpenSec += dt;
                if (person != null) person.ruleBookOpenSec += dt;
            }
            if (caseHistoryOpen)
            {
                report.summary.caseHistoryOpenSec += dt;
                if (day != null) day.caseHistoryOpenSec += dt;
                if (person != null) person.caseHistoryOpenSec += dt;
            }
            if (SettingsMenu.IsOpen)
            {
                report.summary.timeInSettingsSec += dt;
                if (day != null) day.timeInSettingsSec += dt;
                if (person != null) person.timeInSettingsSec += dt;
            }
            if (radioOpen && radioDay != null && !SettingsMenu.MenuActive)
            {
                radioDay.radio.totalOpenSec += dt;
                if (lockedRadio != null && radioChannels.TryGetValue(lockedRadio, out var channel)) channel.listenSec += dt;
            }

            if (HasInput()) OnInput();
        }

        private void OnInput()
        {
            var gap = Now - lastInputT;
            lastInputT = Now;
            if (person != null) person.longestNoInputSec = Mathf.Max(person.longestNoInputSec, R(gap));
            if (gap < IdleThreshold) return;
            report.summary.noInputTotalSec += gap;
            if (day != null) day.noInputSec += gap;
            if (person != null) person.noInputSec += gap;
        }

        private static bool HasInput()
        {
            var mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0.5f || mouse.scroll.ReadValue().sqrMagnitude > 0f ||
                                  mouse.leftButton.isPressed || mouse.rightButton.isPressed)) return true;
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.anyKey.isPressed;
        }

        //------------- Summary -------------\\
        private void BuildSummary()
        {
            var s = report.summary;
            report.session.endedLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            report.session.languageAtEnd = Loc.Language;
            report.session.settingsAtEnd = Snapshot();
            s.totalDurationSec = R(Now);
            if (string.IsNullOrEmpty(s.ending)) s.ending = "none";

            var people = report.characters;
            var decided = people.Where(c => c.decision != "none").ToList();
            s.charactersSeen = people.Count;
            s.decisionsMade = decided.Count;
            s.correctDecisions = decided.Count(c => c.correct);
            s.accuracyPercent = decided.Count > 0 ? R(100f * s.correctDecisions / decided.Count) : 0f;
            s.arrested = decided.Count(c => c.decision == StoryState.ArrestedValue);
            s.diseasedQuarantined = decided.Count(c => c.isDiseased && c.decision == StoryState.QuarantinedValue);
            s.healthyReleased = decided.Count(c => !c.isDiseased && c.decision == StoryState.ReleasedValue);
            s.healthyQuarantined = decided.Count(c => !c.isDiseased && c.decision == StoryState.QuarantinedValue);
            s.diseasedReleased = decided.Count(c => c.isDiseased && c.decision == StoryState.ReleasedValue);
            if (!s.completed)
            {
                s.diseasedLetIn = s.diseasedQuarantined;
                s.totalDiseased = GameManager.Instance != null ? GameManager.Instance.dayManager.TotalDiseasedCount() : 0;
            }

            s.totalTestsRun = people.Sum(c => c.testsRun);
            s.averageTestsPerCharacter = people.Count > 0 ? R((float)s.totalTestsRun / people.Count) : 0f;
            if (decided.Count > 0)
            {
                s.averageTimePerCharacterSec = R(decided.Average(c => c.timeWithCharacterSec));
                var slowest = decided.OrderByDescending(c => c.timeWithCharacterSec).First();
                var fastest = decided.OrderBy(c => c.timeWithCharacterSec).First();
                s.slowestCharacter = slowest.name;
                s.slowestCharacterSec = slowest.timeWithCharacterSec;
                s.fastestCharacter = fastest.name;
                s.fastestCharacterSec = fastest.timeWithCharacterSec;
            }

            s.ruleBookOpens = report.days.Sum(d => d.ruleBookOpens);
            s.ruleBookPageTurns = report.days.Sum(d => d.ruleBookPageTurns);
            s.caseHistoryOpens = report.days.Sum(d => d.caseHistoryOpens);
            s.ruleBookOpenSec = R(s.ruleBookOpenSec);
            s.caseHistoryOpenSec = R(s.caseHistoryOpenSec);
            s.timeInSettingsSec = R(s.timeInSettingsSec);
            s.timeUnfocusedSec = R(s.timeUnfocusedSec);
            s.noInputTotalSec = R(s.noInputTotalSec);

            report.testUsage.Clear();
            foreach (var testName in people.SelectMany(c => c.tests).Select(t => t.test).Distinct().ToList())
            {
                var users = people.Where(c => c.tests.Any(t => t.test == testName)).ToList();
                report.testUsage.Add(new TestUsage
                {
                    test = testName,
                    timesRun = people.Sum(c => c.tests.Count(t => t.test == testName)),
                    charactersUsedOn = users.Count,
                    usedOnDiseased = users.Count(c => c.isDiseased),
                    usedOnHealthy = users.Count(c => !c.isDiseased)
                });
            }

            foreach (var c in people)
            {
                c.ruleBookOpenSec = R(c.ruleBookOpenSec);
                c.caseHistoryOpenSec = R(c.caseHistoryOpenSec);
                c.timeInSettingsSec = R(c.timeInSettingsSec);
                c.noInputSec = R(c.noInputSec);
            }

            var radio = report.radio;
            var allChannels = new List<RadioChannelRecord>();
            radio.daysRadioOpened = 0;
            radio.totalRadioOpenSec = 0f;
            radio.firstDayPirateFound = -1;
            foreach (var d in report.days)
            {
                d.ruleBookOpenSec = R(d.ruleBookOpenSec);
                d.caseHistoryOpenSec = R(d.caseHistoryOpenSec);
                d.timeInSettingsSec = R(d.timeInSettingsSec);
                d.noInputSec = R(d.noInputSec);
                d.radio.totalOpenSec = R(d.radio.totalOpenSec);
                foreach (var channel in d.radio.channels) channel.listenSec = R(channel.listenSec);

                if (d.radio.opened) radio.daysRadioOpened++;
                radio.totalRadioOpenSec += d.radio.totalOpenSec;
                allChannels.AddRange(d.radio.channels);
                if (radio.firstDayPirateFound < 0 && d.radio.channels.Any(c => c.found && c.type == nameof(RadioChannelType.Pirate)))
                    radio.firstDayPirateFound = d.dayNumber;
            }
            radio.totalRadioOpenSec = R(radio.totalRadioOpenSec);
            var government = allChannels.Where(c => c.type == nameof(RadioChannelType.Government)).ToList();
            var pirate = allChannels.Where(c => c.type == nameof(RadioChannelType.Pirate)).ToList();
            radio.governmentChannelsAvailable = government.Count;
            radio.governmentChannelsFound = government.Count(c => c.found);
            radio.pirateChannelsAvailable = pirate.Count;
            radio.pirateChannelsFound = pirate.Count(c => c.found);
            radio.foundAnyPirateChannel = radio.pirateChannelsFound > 0;
            radio.averageSecondsToFindGovernment = AverageFindTime(government);
            radio.averageSecondsToFindPirate = AverageFindTime(pirate);
        }

        private static float AverageFindTime(List<RadioChannelRecord> channels)
        {
            var found = channels.Where(c => c.found).ToList();
            return found.Count > 0 ? R(found.Average(c => c.radioOpenSecBeforeFound)) : -1f;
        }

        private static SettingsSnapshot Snapshot() => new()
        {
            showTutorial = GameSettings.ShowTutorial,
            autoSkipDialogues = GameSettings.AutoSkipDialogues,
            reduceMotion = GameSettings.ReduceMotion,
            uiVolume = R(GameSettings.UIVolume),
            effectVolume = R(GameSettings.EffectVolume),
            musicVolume = R(GameSettings.MusicVolume),
            fpsLimit = GameSettings.FpsLimit,
            vSync = GameSettings.VSync
        };

        private void Log(string type, string detail)
        {
            if (report == null || report.timeline.Count >= MaxTimelineEvents) return;
            report.timeline.Add(new TimelineEvent
            {
                t = R(Now),
                day = DayNumber,
                character = person?.name,
                type = type,
                detail = detail
            });
        }

        private static float R(float value) => (float)Math.Round(value, 2);

        //------------- Saving -------------\\
        // Ending screen button. Writes the JSON and the CSV next to the game files.
        public static bool Save(out string folder)
        {
            folder = null;
            if (instance == null || instance.report == null) return false;
            if (!instance.ended) instance.BuildSummary();
            if (!instance.TryWrite("_complete", true, out folder)) return false;
            instance.saved = true;
            return true;
        }

        // Every file of a run starts with the same name: Playtest_<run start>_<run id>.
        private bool TryWrite(string suffix, bool withCsv, out string folder)
        {
            var baseName = $"Playtest_{report.session.fileStamp}_{report.session.runId}{suffix}";
            var json = JsonUtility.ToJson(report, true);
            var csv = withCsv ? BuildCharacterCsv() : null;

            foreach (var candidate in new[] { GameFolder(), Path.Combine(Application.persistentDataPath, FolderName) })
            {
                try
                {
                    Directory.CreateDirectory(candidate);
                    var jsonPath = Path.Combine(candidate, baseName + ".json");
                    File.WriteAllText(jsonPath, json, new UTF8Encoding(false));
                    if (csv != null)
                        File.WriteAllText(Path.Combine(candidate, baseName + "_characters.csv"), csv, new UTF8Encoding(true)); // BOM: Excel reads Turkish letters
                    folder = candidate;
                    Debug.Log($"[Playtest] Saved {jsonPath}");
                    return true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Playtest] Could not write to {candidate}: {e.Message}");
                }
            }
            folder = null;
            return false;
        }

        // Folder of the game files: next to the exe in a build, the project folder in the editor.
        public static string GameFolder()
        {
            var root = Directory.GetParent(Application.dataPath);
            if (Application.platform == RuntimePlatform.OSXPlayer && root?.Parent != null) root = root.Parent; // Game.app/Contents -> next to the .app
            return Path.Combine(root != null ? root.FullName : Application.persistentDataPath, FolderName);
        }

        private string BuildCharacterCsv()
        {
            var csv = new StringBuilder();
            csv.AppendLine("runId,day,order,name,isDiseased,decision,correct,timeWithCharacterSec,testsRun,uniqueTests,testOrder," +
                           "firstTestAfterArrivalSec,decisionAfterLastTestSec,choicesMade,averageChoiceResponseSec,longestChoiceResponseSec," +
                           "dialogueLinesSeen,ruleBookOpens,ruleBookOpenSec,ruleBookPageTurns,caseHistoryOpens,caseHistoryOpenSec," +
                           "caseHistoryOpenedAfterATest,noInputSec,longestNoInputSec,decisionEventKey");
            foreach (var c in report.characters)
            {
                var row = new object[]
                {
                    report.session.runId, c.day, c.orderInDay, c.name, c.isDiseased, c.decision, c.correct, c.timeWithCharacterSec,
                    c.testsRun, c.uniqueTests, c.testOrder, c.firstTestAfterArrivalSec, c.decisionAfterLastTestSec, c.choicesMade,
                    c.averageChoiceResponseSec, c.longestChoiceResponseSec, c.dialogueLinesSeen, c.ruleBookOpens, c.ruleBookOpenSec,
                    c.ruleBookPageTurns, c.caseHistoryOpens, c.caseHistoryOpenSec, c.caseHistoryOpenedAfterATest, c.noInputSec,
                    c.longestNoInputSec, c.decisionEventKey
                };
                csv.AppendLine(string.Join(",", row.Select(CsvField)));
            }
            return csv.ToString();
        }

        private static string CsvField(object value)
        {
            var text = value switch
            {
                null => string.Empty,
                float f => f.ToString("0.##", CultureInfo.InvariantCulture),
                bool b => b ? "true" : "false",
                _ => Convert.ToString(value, CultureInfo.InvariantCulture)
            };
            return text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
        }
    }
}
