using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace DialogueSystem
{
    // Reveals a TMP text character by character. Rich text tags are handled by TMP.
    public class TypewriterEffect : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text target;

        public bool IsTyping { get; private set; }

        public event Action<char, int> OnCharacterRevealed;
        public event Action OnFinished;

        private Coroutine routine;

        public TMP_Text Target
        {
            get => target;
            set => target = value;
        }

        public void Play(string text, float charactersPerSecond, float punctuationPause)
        {
            StopTyping();
            target.text = text ?? string.Empty;
            target.maxVisibleCharacters = 0;
            target.ForceMeshUpdate();
            routine = StartCoroutine(Type(Mathf.Max(1f, charactersPerSecond), punctuationPause));
        }

        public void ShowInstant(string text)
        {
            StopTyping();
            target.text = text ?? string.Empty;
            target.maxVisibleCharacters = 99999;
        }

        // Shows the whole text at once.
        public void Complete()
        {
            if (!IsTyping) return;
            StopTyping();
            target.maxVisibleCharacters = 99999;
            OnFinished?.Invoke();
        }

        private void StopTyping()
        {
            if (routine != null)
                StopCoroutine(routine);
            routine = null;
            IsTyping = false;
        }

        private IEnumerator Type(float charactersPerSecond, float punctuationPause)
        {
            IsTyping = true;
            var info = target.textInfo;
            var total = info.characterCount;
            var visible = 0;
            var timer = 0f;

            while (visible < total)
            {
                timer += Time.unscaledDeltaTime * charactersPerSecond;
                var pause = false;
                while (timer >= 1f && visible < total)
                {
                    timer -= 1f;
                    var character = info.characterInfo[visible].character;
                    visible++;
                    target.maxVisibleCharacters = visible;
                    OnCharacterRevealed?.Invoke(character, visible);

                    if (punctuationPause > 0 && IsPunctuation(character) && visible < total)
                    {
                        pause = true;
                        break;
                    }
                }

                if (pause)
                {
                    timer = 0f;
                    yield return new WaitForSecondsRealtime(punctuationPause);
                }
                else
                {
                    yield return null;
                }
            }

            routine = null;
            IsTyping = false;
            target.maxVisibleCharacters = 99999;
            OnFinished?.Invoke();
        }

        private static bool IsPunctuation(char c) => c is '.' or ',' or '!' or '?' or ';' or ':';

        private void OnDisable() => StopTyping();
    }
}
