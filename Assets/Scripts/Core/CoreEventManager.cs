using System;
using UnityEngine;

namespace Core
{
    public class CoreEventManager : MonoBehaviour
    {
        public static CoreEventManager Instance;
        public event Action onGameStarted;
        public event Action onSkippedDay;

        private void Awake()
        {
            if (Instance == null)
                Instance = this;
            else
                Destroy(this);
        }

        public void SkipDay()
        {
            onSkippedDay?.Invoke();
        }
        
        public void StartGame()
        {
            onGameStarted?.Invoke();
        }
    }
}