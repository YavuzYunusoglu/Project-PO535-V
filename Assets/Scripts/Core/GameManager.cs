using System.Collections;
using Character;
using Day;
using Inspect;
using RadioSystem;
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
        public RadioManager radioManager;
        
        //------------- Code -------------\
        private bool endingStarted;
        private Coroutine shiftEnd;

        [Header("Shift End")]
        [Tooltip("Seconds after the last person leaves before the screen goes dark.")]
        [SerializeField] private float shiftEndDelay = 1.5f;
        [Tooltip("Shown on the dark screen before the home screen of the next day.")]
        [SerializeField] private string shiftEndText = "My shift is over for today.";
        [Tooltip("Seconds the text stays on the dark screen.")]
        [SerializeField] private float shiftEndTextDuration = 2.5f;

        // Decisions of this run. Read by the ending, the dev console and the conditional radio channels.
        public readonly StoryState story = new();
        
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
                story.Initialize(dayManager.days);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        
        public void StartGameRequested()
        {
            if (dayManager.currentDay != null && dayManager.currentDay.isFinalDay)
            {
                // Last day: leaving the house ends the story. The player confirms or stays home.
                if (endingStarted) return;
                uiManager.ShowFinalDoorConfirm(homeCanvas.transform, ShowEnding);
                return;
            }
            UIScreenFader.Through(() =>
            {
                // The radio lives on the home screen, its audio must not follow the player into the day.
                if (radioManager != null && radioManager.IsOpen) radioManager.CloseRadio();
                var firstDay = dayManager.currentDay == null || dayManager.currentDay == dayManager.days[0];
                dayManager.Init();
                // Later days fire the next day event (it also closes a tutorial that never finished).
                if (firstDay) StartGame();
                else NextDay();
                homeCanvas.SetActive(false);
            }, UISound.Transition);
        }

        //------------- Shift End -------------\
        // Last person of the day left: the screen goes dark, the doctor's note shows, then the home screen of the next day.
        public void EndShift()
        {
            if (shiftEnd != null) StopCoroutine(shiftEnd);
            shiftEnd = StartCoroutine(EndShiftRoutine());
        }

        private IEnumerator EndShiftRoutine()
        {
            yield return new WaitForSeconds(shiftEndDelay);
            // Another fade would swallow this one and the day would never end.
            while (UIScreenFader.Instance != null && UIScreenFader.Instance.IsBusy) yield return null;
            shiftEnd = null;
            UIScreenFader.Through(GoHome, UISound.Transition, shiftEndText, shiftEndTextDuration, uiManager.ScreenFont);
        }

        // Inside the fade: work screens away, the next day's home screen on.
        private void GoHome()
        {
            uiManager.CloseWorkScreens();
            if (!dayManager.AdvanceDay())
            {
                Debug.LogWarning($"[GameManager] No day after day {dayManager.currentDay.dayNumber}, showing the ending.", this);
                ShowEndingScreenNow();
                return;
            }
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
            if (radioManager != null) radioManager.CloseRadio();
            homeCanvas.SetActive(false);
            uiManager.ShowEndingScreen(dayManager.IsGoodEnding(), dayManager.DiseasedLetInCount(), dayManager.TotalDiseasedCount(),
                dayManager.endingOverride.HasValue);
        }

        //------------- Dev Console -------------\
        // Goes to the home screen of a day: radio first, the door starts the day. Decisions of that day and later are undone.
        public bool DevJumpToDay(int dayNumber)
        {
            var day = dayManager.days.Find(d => d != null && d.dayNumber == dayNumber);
            if (day == null) return false;

            UIScreenFader.Through(() =>
            {
                if (shiftEnd != null) StopCoroutine(shiftEnd);
                shiftEnd = null;
                if (radioManager != null && radioManager.IsOpen) radioManager.CloseRadio();
                characterManager.ClearForDayJump();
                uiManager.CloseWorkScreens();
                uiManager.ClearEndingScreens();
                uiManager.CloseDayOverPanel();
                endingStarted = false;

                story.RewindFrom(day.dayNumber); // Decisions of this day and later are made again.

                dayManager.currentDay = day;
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
            UIScreenFader.Out(() =>
            {
                // This object survives scene loads, a fresh one comes with the core scene next time.
                Destroy(transform.root.gameObject);
                SceneManager.LoadScene(0);
            }, UISound.Back);
        }

        public void QuitGame()
        {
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
