using Character;
using Day;
using Inspect;
using UnityEngine;

namespace Core
{
    public class GameManager : MonoBehaviour
    {
        //------------- Refs -------------\\
        public static GameManager Instance { get; private set; }
        
        [Header("--------MANAGERS--------")]
        public CharacterManager characterManager;
        public TestManager testManager;
        public DayManager dayManager;
        public UIManager uiManager;

        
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

        private void Start()
        {
            dayManager.Init();
            StartGame();
        }
    }
}