using Character;
using Day;
using Inspect;
using RadioSystem;
using UIFeedback;
using UnityEngine;

namespace Core
{
    public class GameManager : MonoBehaviour
    {
        //------------- Refs -------------\\
        public static GameManager Instance { get; private set; }
        [SerializeField] private GameObject homeCanvas;
        
        [Header("--------MANAGERS--------")]
        public CharacterManager characterManager;
        public TestManager testManager;
        public DayManager dayManager;
        public UIManager uiManager;
        public RadioManager radioManager;
        
        //------------- Code -------------\\
        
        
        //------------- Events Setup -------------\\
        private void OnEnable()
        {
        }


        private void OnDisable()
        {
        }
        
        
        
        //------------- Core -------------\\
            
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
            UIScreenFader.Through(() =>
            {
                dayManager.Init();
                StartGame();
                homeCanvas.SetActive(false);
            }, UISound.Transition);
        }
    }
}