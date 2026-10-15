using System;
using UnityEngine;
using UnityEngine.Events;

namespace Core
{
    public class EventManager : MonoBehaviour
    {
        public static EventManager Instance;
        private event Action onGameStarted;

        private void Awake()
        {
            if (Instance == null)
                Instance = this;
            else
                Destroy(this);
        }

        public void StartGame()
        {
            onGameStarted?.Invoke();
        }
    }
}