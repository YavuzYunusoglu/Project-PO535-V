using System;
using Character;
using UnityEngine;

namespace Core
{
    public class CoreEventManager : MonoBehaviour
    {
        public static CoreEventManager Instance;
        public event Action onGameStarted;
        public event Action onSkippedDay;
        public event Action<CharacterData> onCharacterArrived;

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

        public void CharacterArrived(CharacterData character)
        {
            onCharacterArrived?.Invoke(character);
        }
    }
}