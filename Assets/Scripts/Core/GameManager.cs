using Character;
using Day;
using Inspect;
using RadioSystem;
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
                // Last day: leaving the house ends the story. The player can only confirm.
                if (endingStarted) return;
                uiManager.ShowFinalDoorConfirm(homeCanvas.transform, ShowEnding);
                return;
            }
            UIScreenFader.Through(() =>
            {
                dayManager.Init();
                StartGame();
                homeCanvas.SetActive(false);
            }, UISound.Transition);
        }


        //------------- Final Day -------------\
        // Called inside the screen fade by DayManager. Back home: the radio plays the ending broadcast, the door ends the game.
        public void StartFinalDay()
        {
            uiManager.CloseDayOverPanel();
            homeCanvas.SetActive(true);
            if (doorButton != null) doorButton.interactable = true;
        }

        private void ShowEnding()
        {
            if (endingStarted) return;
            endingStarted = true;

            var good = dayManager.IsGoodEnding();
            var letIn = dayManager.DiseasedLetInCount();
            var total = dayManager.TotalDiseasedCount();
            UIScreenFader.Through(() =>
            {
                radioManager.CloseRadio();
                homeCanvas.SetActive(false);
                uiManager.ShowEndingScreen(good, letIn, total, dayManager.endingOverride.HasValue);
            }, UISound.Transition);
        }

        //------------- Dev Console -------------\
        // Goes to the home screen of a day: radio first, the door starts the day. Day 1 also resets the choices.
        public bool DevJumpToDay(int dayNumber)
        {
            var day = dayManager.days.Find(d => d != null && d.dayNumber == dayNumber);
            if (day == null) return false;

            UIScreenFader.Through(() =>
            {
                if (radioManager != null && radioManager.IsOpen) radioManager.CloseRadio();
                characterManager.ClearForDayJump();
                uiManager.ClearEndingScreens();
                uiManager.CloseDayOverPanel();
                endingStarted = false;

                if (day == dayManager.days[0]) characterManager.quarantinedCharacters.Clear();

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
