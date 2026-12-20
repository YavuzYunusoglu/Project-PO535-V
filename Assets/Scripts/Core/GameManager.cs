using System.Collections;
using System.Collections.Generic;
using Character;
using Day;
using DialogueSystem;
using Inspect;
using Localization;
using Playtest;
using RadioSystem;
using Save;
using Story;
using UIFeedback;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Core
{
    public class GameManager : MonoBehaviour
    {
        //------------- Refs -------------\
        public static GameManager Instance { get; private set; }
        [SerializeField] private GameObject homeCanvas;
        [Tooltip("Starts the day. On the final day it ends the game.")]
        [SerializeField] private Button doorButton;
        
        [Header("--------MANAGERS--------")]
        public CharacterManager characterManager;
        public TestManager testManager;
        public DayManager dayManager;
        public UIManager uiManager;
        public GameMenus menus;
        public RadioManager radioManager;
        
        //------------- Code -------------\
        private bool endingStarted;
        private Coroutine shiftEnd;

        [Header("Shift End")]
        [Tooltip("Seconds after the last person leaves before the screen goes dark.")]
        [SerializeField] private float shiftEndDelay = 3f;
        [Tooltip("Shown on the dark screen before the home screen of the next day.")]
        [SerializeField] private string shiftEndText = "My shift is over for today.";
        [Tooltip("Seconds the text stays on the dark screen.")]
        [SerializeField] private float shiftEndTextDuration = 2.5f;

        // Decisions of this run. Read by the ending, the dev console and the conditional radio channels.
        public readonly StoryState story = new();
        // Dialogue variables at the home screen of each day of this run, for the dev console's day jumps.
        private readonly Dictionary<int, string> dayStartVariables = new();

        //------------- Events Setup -------------\
        private void OnEnable()
        {
        }


        private void OnDisable()
        {
        }
        
        
        
        //------------- Core -------------\
            
        private void StartGame()
        {
            CoreEventManager.Instance.StartGame();
        }

        public void NextDay()
        {
            CoreEventManager.Instance.SkipDay();
        }
        
        void Awake()
        {
            // Game Manager instance defination, singleton method
            if(Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(transform.root.gameObject);
                // The session variables outlive the scene: a new game must not keep the last run's choices and test budgets.
                DialogueVariableStore.Session.Clear();
                story.Initialize(dayManager.days);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        // Start, not Awake: the other managers are set up, so a saved day can be opened.
        private void Start()
        {
            if (Instance != this) return;
            var save = GameSave.TakeContinue();
            if (save != null && LoadSave(save)) return;

            var firstDay = dayManager.currentDay != null ? dayManager.currentDay : dayManager.days.Count > 0 ? dayManager.days[0] : null;
            if (firstDay == null) return;
            PlaytestRecorder.BeginRun(firstDay.dayNumber, firstDay.isFinalDay);
            SaveDayStart(firstDay);
        }

        //------------- Save -------------\
        // Home screen of a day: the state before anything of this day happened. Written to the auto save and kept for
        // the dev console, so going back to a day undoes its dialogue choices and test budgets too.
        private void SaveDayStart(DayData day)
        {
            if (day == null) return;
            var variables = DialogueVariableStore.Session.SaveToJson();
            dayStartVariables[day.dayNumber] = variables;

            var data = new SaveData
            {
                dayNumber = day.dayNumber,
                savedLocal = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                dialogueVariables = variables
            };
            foreach (var (character, decision, decisionDay) in story.Decisions)
                data.decisions.Add(new SavedDecision { storyKey = character.StoryKey, day = decisionDay, quarantined = decision == Decision.Quarantined, arrested = decision == Decision.Arrested });
            data.playtestReport = PlaytestRecorder.SnapshotJson(out data.playtestRunTime);
            GameSave.Write(data);
        }

        // Continue: the saved day starts again from its home screen.
        private bool LoadSave(SaveData save)
        {
            var day = dayManager.days.Find(d => d != null && d.dayNumber == save.dayNumber);
            if (day == null)
            {
                Debug.LogWarning($"[GameManager] Saved day {save.dayNumber} does not exist, starting a new game.", this);
                return false;
            }

            DialogueVariableStore.Session.LoadFromJson(save.dialogueVariables);
            foreach (var saved in save.decisions)
            {
                var character = FindCharacter(saved.storyKey);
                if (character != null) story.Record(character, saved.day, saved.arrested ? Decision.Arrested : saved.quarantined ? Decision.Quarantined : Decision.Released);
            }
            // Existing saves can predate the bed limit. Preserve prior decisions and skip new admissions.
            if (story.IsFull && !day.isFinalDay)
                day = dayManager.days.Find(d => d != null && d.isFinalDay) ?? day;
            dayManager.currentDay = day;
            dayStartVariables[day.dayNumber] = DialogueVariableStore.Session.SaveToJson();

            if (!PlaytestRecorder.ResumeRun(save.playtestReport, save.playtestRunTime, day.dayNumber, day.isFinalDay))
                PlaytestRecorder.BeginRun(day.dayNumber, day.isFinalDay);

            if (day.isFinalDay) StartFinalDay();
            else
            {
                homeCanvas.SetActive(true);
                if (doorButton != null) doorButton.interactable = true;
            }
            return true;
        }

        private CharacterData FindCharacter(string storyKey)
        {
            foreach (var day in dayManager.days)
            {
                if (day == null || day.characters == null) continue;
                var character = day.characters.Find(c => c != null && c.StoryKey == storyKey);
                if (character != null) return character;
            }
            return null;
        }

        
        public void StartGameRequested()
        {
            if (dayManager.currentDay != null && dayManager.currentDay.isFinalDay)
            {
                // Last day: leaving the house ends the story. The player confirms or stays home.
                if (endingStarted) return;
                PlaytestRecorder.FinalDoorPrompt();
                menus.ShowFinalDoorConfirm(ShowEnding);
                return;
            }
            var bedsLeft = StoryState.Capacity - story.QuarantinedCount;
            var message = Loc.Format("Quarantine center\nAvailable beds: {0}", bedsLeft);
            UIScreenFader.Through(() =>
            {
                // The radio lives on the home screen, its audio must not follow the player into the day.
                if (radioManager != null) radioManager.CloseRadioImmediately();
                var firstDay = dayManager.currentDay == null || dayManager.currentDay == dayManager.days[0];
                dayManager.Init();
                PlaytestRecorder.ShiftStarted(dayManager.currentDay.dayNumber);
                // Later days fire the next day event (it also closes a tutorial that never finished).
                if (firstDay) StartGame();
                else NextDay();
                homeCanvas.SetActive(false);
            }, UISound.Transition, message, shiftEndTextDuration, uiManager.ScreenFont);
        }

        //------------- Shift End -------------\
        // Last person of the day left: the screen goes dark, the doctor's note shows, then the home screen of the next day.
        public void EndShift()
        {
            PlaytestRecorder.ShiftEnded();
            if (shiftEnd != null) StopCoroutine(shiftEnd);
            shiftEnd = StartCoroutine(EndShiftRoutine());
        }

        private IEnumerator EndShiftRoutine()
        {
            yield return new WaitForSeconds(shiftEndDelay);
            // Another fade would swallow this one and the day would never end.
            while (UIScreenFader.Instance != null && UIScreenFader.Instance.IsBusy) yield return null;
            shiftEnd = null;
            var message = story.IsFull
                ? Loc.Format("All {0} beds are occupied. The gate is closing.", StoryState.Capacity)
                : Loc.T(shiftEndText);
            UIScreenFader.Through(GoHome, UISound.Transition, message, shiftEndTextDuration, uiManager.ScreenFont);
        }

        // Inside the fade: work screens away, the next day's home screen on.
        private void GoHome()
        {
            uiManager.CloseWorkScreens();
            PlaytestRecorder.DayCompleted(dayManager.currentDay.dayNumber);
            if (!dayManager.AdvanceDay())
            {
                Debug.LogWarning($"[GameManager] No day after day {dayManager.currentDay.dayNumber}, showing the ending.", this);
                ShowEndingScreenNow();
                return;
            }
            PlaytestRecorder.HomeScreenShown(dayManager.currentDay.dayNumber, dayManager.currentDay.isFinalDay);
            SaveDayStart(dayManager.currentDay);
            if (dayManager.currentDay.isFinalDay)
            {
                StartFinalDay();
                return;
            }
            homeCanvas.SetActive(true);
            if (doorButton != null) doorButton.interactable = true;
        }


        //------------- Final Day -------------\
        // Called inside the shift end fade. Back home: the radio plays the ending broadcast, the door ends the game.
        public void StartFinalDay()
        {
            uiManager.CloseDayOverPanel();
            homeCanvas.SetActive(true);
            if (doorButton != null) doorButton.interactable = true;
        }

        private void ShowEnding()
        {
            if (endingStarted) return;
            if (UIScreenFader.Instance != null && UIScreenFader.Instance.IsBusy) return; // The fade would be skipped, the door stays usable.
            UIScreenFader.Through(ShowEndingScreenNow, UISound.Transition);
        }

        // Inside a fade.
        private void ShowEndingScreenNow()
        {
            endingStarted = true;
            GameSave.Delete(); // The story is over, there is nothing to continue.
            if (radioManager != null) radioManager.CloseRadioImmediately();
            homeCanvas.SetActive(false);
            PlaytestRecorder.EndingReached(dayManager.IsGoodEnding(), dayManager.DiseasedLetInCount(), dayManager.TotalDiseasedCount(),
                dayManager.endingOverride.HasValue);
            menus.ShowEndingScreen(dayManager.IsGoodEnding(), dayManager.DiseasedLetInCount(), dayManager.TotalDiseasedCount(),
                dayManager.endingOverride.HasValue);
        }

        //------------- Dev Console -------------\
        // Goes to the home screen of a day: radio first, the door starts the day. The day starts over, also from its middle:
        // decisions, dialogue choices and test budgets of that day and later are undone, the radio is tuned again.
        public bool DevJumpToDay(int dayNumber)
        {
            var day = dayManager.days.Find(d => d != null && d.dayNumber == dayNumber);
            if (day == null) return false;

            UIScreenFader.Through(() =>
            {
                if (shiftEnd != null) StopCoroutine(shiftEnd);
                shiftEnd = null;
                if (radioManager != null) radioManager.CloseRadioImmediately();
                // A running dialogue would go on over the new day (its decision is dropped, nobody is there anymore).
                characterManager.ClearForDayJump();
                if (DialogueRunner.Main != null) DialogueRunner.Main.Stop();
                uiManager.CloseWorkScreens();
                menus.Clear();
                uiManager.CloseDayOverPanel();
                endingStarted = false;

                // Dialogue state as it was when this day began (only known for days reached in this run).
                if (dayStartVariables.TryGetValue(day.dayNumber, out var variables))
                    DialogueVariableStore.Session.LoadFromJson(variables);
                // Later days are played again, their old start states may hold other decisions.
                var later = new List<int>();
                foreach (var number in dayStartVariables.Keys)
                    if (number > day.dayNumber) later.Add(number);
                foreach (var number in later) dayStartVariables.Remove(number);
                story.RewindFrom(day.dayNumber); // Decisions of this day and later are made again.

                dayManager.currentDay = day;
                if (radioManager != null) radioManager.ReloadDay();
                PlaytestRecorder.RewindToDay(day.dayNumber);
                PlaytestRecorder.HomeScreenShown(day.dayNumber, day.isFinalDay);
                SaveDayStart(day);
                if (day.isFinalDay)
                {
                    StartFinalDay();
                    return;
                }

                homeCanvas.SetActive(true);
                if (doorButton != null) doorButton.interactable = true;
            }, UISound.Transition);
            return true;
        }

        // Dev console: skips the door confirmation and shows the ending right away.
        public void DevShowEnding()
        {
            ShowEnding();
        }

        public void ReturnToMainMenu()
        {
            PlaytestRecorder.EndRun("main_menu");
            UIScreenFader.Out(() =>
            {
                // This object survives scene loads, a fresh one comes with the core scene next time.
                Destroy(transform.root.gameObject);
                SceneManager.LoadScene(0);
            }, UISound.Back);
        }

        public void QuitGame()
        {
            PlaytestRecorder.EndRun("quit");
            UIScreenFader.Out(() =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });
        }
    }
}
