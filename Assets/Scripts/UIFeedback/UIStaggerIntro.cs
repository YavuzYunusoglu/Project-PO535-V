using System;
using System.Collections;
using GameOptions;
using UnityEngine;

namespace UIFeedback
{
    // Brings elements in one after another (fade + slide). Used for menu entrances.
    public class UIStaggerIntro : MonoBehaviour
    {
        [Serializable]
        private class Item
        {
            public RectTransform target;
            [Tooltip("Start offset, the element slides from here to its place.")]
            public Vector2 fromOffset = new Vector2(-60f, 0f);
            [Tooltip("Extra wait before this element, on top of the stagger.")]
            public float extraDelay;
        }

        //------------- Settings -------------\\
        [SerializeField]
        private Item[] items = Array.Empty<Item>();
        [Tooltip("Wait before the first element, e.g. for the screen fade.")]
        [SerializeField]
        private float startDelay = 0.3f;
        [SerializeField]
        private float stagger = 0.12f;
        [SerializeField]
        private float duration = 0.5f;
        [SerializeField]
        private bool playOnEnable = true;
        [SerializeField]
        private UISound itemSound = UISound.None;

        private Vector2[] basePositions;
        private CanvasGroup[] groups;
        private Coroutine routine;

        //------------- Setup -------------\\
        private void Awake()
        {
            basePositions = new Vector2[items.Length];
            groups = new CanvasGroup[items.Length];
            for (var i = 0; i < items.Length; i++)
            {
                var target = items[i].target;
                if (target == null) continue;
                basePositions[i] = target.anchoredPosition;
                groups[i] = target.GetComponent<CanvasGroup>();
                if (groups[i] == null) groups[i] = target.gameObject.AddComponent<CanvasGroup>();
            }
        }

        private void OnEnable()
        {
            if (playOnEnable) Play();
        }

        private void OnDisable()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            Apply(float.MaxValue);
        }

        //------------- Core Code -------------\\
        public void Play()
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(PlayRoutine());
        }

        private IEnumerator PlayRoutine()
        {
            Apply(0f);
            var total = startDelay + Delay(items.Length - 1) + duration;
            var lastStarted = -1;
            for (var time = 0f; time < total; time += UITween.DeltaTime)
            {
                Apply(time);
                for (var i = lastStarted + 1; i < items.Length && time >= startDelay + Delay(i); i++)
                {
                    UIAudio.Play(itemSound);
                    lastStarted = i;
                }
                yield return null;
            }
            Apply(float.MaxValue);
            routine = null;
        }

        private void Apply(float time)
        {
            var reduceMotion = GameSettings.ReduceMotion;
            for (var i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item.target == null) continue;
                var progress = Mathf.Clamp01((time - startDelay - Delay(i)) / duration);
                var ease = UITween.OutCubic(progress);
                groups[i].alpha = ease;
                groups[i].blocksRaycasts = progress >= 1f; // No clicks on half visible buttons.
                item.target.anchoredPosition = basePositions[i] + (reduceMotion ? Vector2.zero : item.fromOffset * (1f - ease));
            }
        }

        // Stagger plus every extra delay up to this item.
        private float Delay(int index)
        {
            var delay = index * stagger;
            for (var i = 0; i <= index && i < items.Length; i++) delay += items[i].extraDelay;
            return delay;
        }
    }
}
