using System;
using System.Collections.Generic;

namespace Playtest
{
    // Data of one run, written as JSON by PlaytestRecorder. Times are seconds since the run started (t),
    // or durations in seconds (...Sec). Texts are in English so runs in both languages can be compared.
    [Serializable]
    public class PlaytestReport
    {
        public string formatVersion = "1";
        public SessionInfo session = new();
        public RunSummary summary = new();
        public TutorialRecord tutorial = new();
        public RadioSummary radio = new();
        public List<DayRecord> days = new();
        public List<CharacterRecord> characters = new();
        public List<TestUsage> testUsage = new();
        public List<string> devConsoleCommands = new();
        public List<TimelineEvent> timeline = new();
    }

    [Serializable]
    public class SessionInfo
    {
        public string runId;
        public string fileStamp;         // Run start, shared by every file of this run
        public int runIndexInAppSession; // 1 = first run since the game was opened
        public int resumeCount;          // Times the run was continued from a day start save
        public List<string> resumes = new(); // e.g. "day 2 at 812.4s (2026-12-19 15:02:11)"
        public string startedLocal;
        public string endedLocal;
        public string gameVersion;
        public string unityVersion;
        public string platform;
        public bool isEditor;
        public string buildGuid;
        public string operatingSystem;
        public string screenResolution;
        public float secondsInMenuBeforeRun; // App open -> game started
        public string languageAtStart;
        public string languageAtEnd;
        public SettingsSnapshot settingsAtStart = new();
        public SettingsSnapshot settingsAtEnd = new();
    }

    [Serializable]
    public class SettingsSnapshot
    {
        public bool showTutorial;
        public bool autoSkipDialogues;
        public bool reduceMotion;
        public float uiVolume;
        public float effectVolume;
        public float musicVolume;
        public int fpsLimit;
        public bool vSync;
    }

    [Serializable]
    public class RunSummary
    {
        public bool completed;          // Reached the ending screen
        public string endedBy;          // ending / main_menu / quit / application_quit
        public bool devConsoleUsed;     // Data may be unreliable when true
        public float totalDurationSec;
        public float timeInSettingsSec;
        public float timeUnfocusedSec;  // Game window in the background (alt-tab)
        public float noInputTotalSec;   // Sum of gaps without mouse/keyboard input longer than the idle threshold
        public float idleThresholdSec;

        public string ending;           // good / bad / none
        public bool endingForced;
        public int diseasedLetIn;
        public int totalDiseased;

        public int charactersSeen;
        public int decisionsMade;
        public int correctDecisions;
        public float accuracyPercent;
        public int arrested;
        public int diseasedQuarantined; // Correct
        public int healthyReleased;     // Correct
        public int healthyQuarantined;  // Wrong (false positive)
        public int diseasedReleased;    // Wrong (false negative)

        public int totalTestsRun;
        public float averageTestsPerCharacter;
        public float averageTimePerCharacterSec;
        public string slowestCharacter;
        public float slowestCharacterSec;
        public string fastestCharacter;
        public float fastestCharacterSec;

        public int ruleBookOpens;
        public float ruleBookOpenSec;
        public int ruleBookPageTurns;
        public int caseHistoryOpens;
        public float caseHistoryOpenSec;
        public int languageChanges;
    }

    [Serializable]
    public class TutorialRecord
    {
        public bool shown;
        public bool completed;
        public bool skipped;
        public int lastStepReached = -1;  // 0 based
        public int totalSteps;
        public float startedT = -1f;
        public float endedT = -1f;
        public float durationSec;
        public List<TutorialStepRecord> steps = new();
    }

    [Serializable]
    public class TutorialStepRecord
    {
        public int index;
        public string text;
        public float enteredT;
        public float durationSec = -1f; // -1 = never finished
    }

    [Serializable]
    public class RadioSummary
    {
        public int daysRadioOpened;
        public float totalRadioOpenSec;
        public int governmentChannelsAvailable;
        public int governmentChannelsFound;
        public int pirateChannelsAvailable;
        public int pirateChannelsFound;
        public bool foundAnyPirateChannel;  // Knows the second (pirate) radio exists
        public int firstDayPirateFound = -1;
        public float averageSecondsToFindGovernment = -1f; // Radio open time before the lock
        public float averageSecondsToFindPirate = -1f;
    }

    [Serializable]
    public class DayRecord
    {
        public int dayNumber;
        public bool isFinalDay;
        public float homeScreenStartT = -1f;
        public float doorClickedT = -1f;
        public float homeScreenSec;          // Home screen before the door
        public float shiftEndT = -1f;
        public float shiftSec;               // Door -> last person left
        public List<string> characters = new();
        public int decisions;
        public int correctDecisions;
        public int testsRun;
        public int ruleBookOpens;
        public float ruleBookOpenSec;
        public int ruleBookPageTurns;
        public int caseHistoryOpens;
        public float caseHistoryOpenSec;
        public float timeInSettingsSec;
        public float noInputSec;
        public int finalDoorPrompts;         // Final day: "Are you sure?" shown
        public RadioDayRecord radio = new();
    }

    [Serializable]
    public class RadioDayRecord
    {
        public bool opened;
        public int timesOpened;
        public float totalOpenSec;
        public float firstOpenedAfterHomeSec = -1f; // Home screen start -> first open
        public int knobInputs;
        public int locks;
        public int lockBreaks;
        public bool hintShown;               // "There is more to find" hint
        public float hintShownT = -1f;
        public bool foundAllChannels;
        public List<RadioChannelRecord> channels = new();
    }

    [Serializable]
    public class RadioChannelRecord
    {
        public string name;
        public string type;                  // Government / Pirate
        public float frequency;
        public bool found;
        public float foundT = -1f;
        public float radioOpenSecBeforeFound = -1f; // Time the radio was open on this day before the lock
        public float homeSecBeforeFound = -1f;      // Home screen start -> found
        public int foundOrder;                      // 1 = first channel found on this day
        public float closestApproachMHz = -1f;      // Closest the needle ever got (to see near misses)
        public int lockCount;
        public float listenSec;                     // Locked and the radio open
        public int linesTotal;
        public int highestLineReached = -1;         // 0 based
        public bool heardWholeBroadcast;
        public int loopsHeard;
    }

    [Serializable]
    public class CharacterRecord
    {
        public string name;
        public string storyKey;
        public int day;
        public int orderInDay;              // 1 based
        public bool isDiseased;
        public float arrivedT = -1f;
        public float decidedT = -1f;
        public float timeWithCharacterSec;  // Arrival -> decision
        public string decision;             // quarantined / released / arrested / none
        public bool correct;
        public string decisionEventKey;     // Dialogue choice event that asked for the decision, if any

        public int testsRun;
        public int uniqueTests;
        public string testOrder;            // e.g. BloodTest > EyeTest
        public float firstTestAfterArrivalSec = -1f;
        public float decisionAfterLastTestSec = -1f;
        public List<TestRunRecord> tests = new();

        public int dialoguesStarted;
        public int dialogueLinesSeen;
        public int choicesMade;
        public float averageChoiceResponseSec;
        public float longestChoiceResponseSec;
        public List<ChoiceRecord> choices = new();

        public int ruleBookOpens;
        public float ruleBookOpenSec;
        public int ruleBookPageTurns;
        public int caseHistoryOpens;
        public float caseHistoryOpenSec;
        public bool caseHistoryOpenedAfterATest;
        public float timeInSettingsSec;
        public float noInputSec;            // Gaps without input longer than the idle threshold
        public float longestNoInputSec;     // Longest single gap
    }

    [Serializable]
    public class TestRunRecord
    {
        public string test;
        public string displayName;
        public string kind;                 // observable / valuable
        public float t;
        public float afterArrivalSec;
        public bool repeated;
        public string result;
    }

    [Serializable]
    public class ChoiceRecord
    {
        public float t;
        public float afterArrivalSec;
        public string dialogue;             // Graph asset name
        public string dialogueKind;         // arrival / interrogation / quarantine / release / other
        public string nodeId;
        public int optionIndex;
        public string text;                 // English source text
        public string eventKey;
        public bool isExit;
        public int optionsShown;
        public int answersLeft;             // -1 = no limit
        public float responseSec;           // Choices shown -> picked
    }

    [Serializable]
    public class TestUsage
    {
        public string test;
        public int timesRun;
        public int charactersUsedOn;
        public int usedOnDiseased;
        public int usedOnHealthy;
    }

    [Serializable]
    public class TimelineEvent
    {
        public float t;
        public int day;
        public string character;
        public string type;
        public string detail;
    }
}
