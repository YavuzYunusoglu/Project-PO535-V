using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace UIFeedback
{
    public class UIScreenFader : MonoBehaviour
    {
        //------------- Settings -------------\\
        public static UIScreenFader Instance { get; private set; }

        [SerializeField]
        private Color color = Color.black;
        [SerializeField]
        private float fadeOutDuration = 0.4f;
        [SerializeField]
        private float holdDuration = 0.12f;
        [SerializeField]
        private float fadeInDuration = 0.55f;
        [SerializeField]
        private bool fadeInOnStart = true;
        [SerializeField]
        private int sortingOrder = 1000;

        private CanvasGroup group;
        private Coroutine routine;
        private bool isLocked;

        public bool IsBusy => isLocked;

        //------------- Setup -------------\\
        private void Awake()
        {
            var canvasObject = new GameObject("ScreenFader", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            group = canvasObject.GetComponent<CanvasGroup>();

            var imageObject = new GameObject("Fade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var imageRect = (RectTransform)imageObject.transform;
            imageRect.SetParent(canvasObject.transform, false);
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;
            imageObject.GetComponent<Image>().color = color;

            SetAlpha(fadeInOnStart ? 1f : 0f);
        }

        private void OnEnable()
        {
            Instance = this;
        }

        private void OnDisable()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            if (fadeInOnStart)
                routine = StartCoroutine(FadeInRoutine());
        }

        //------------- Static Helpers -------------\\
        public static void Through(Action middle, UISound sound = UISound.None)
        {
            if (Instance == null)
            {
                middle?.Invoke();
                return;
            }
            if (Instance.IsBusy) return;
            UIAudio.Play(sound);
            Instance.Run(Instance.ThroughRoutine(middle));
        }

        public static void Out(Action done, UISound sound = UISound.None)
        {
            if (Instance == null)
            {
                done?.Invoke();
                return;
            }
            if (Instance.IsBusy) return;
            UIAudio.Play(sound);
            Instance.Run(Instance.OutRoutine(done));
        }

        //------------- Core Code -------------\\
        private void Run(IEnumerator next)
        {
            if (routine != null)
                StopCoroutine(routine);
            isLocked = true;
            routine = StartCoroutine(next);
        }

        private IEnumerator ThroughRoutine(Action middle)
        {
            yield return Fade(1f, fadeOutDuration);
            middle?.Invoke();
            yield return new WaitForSecondsRealtime(holdDuration);
            yield return Fade(0f, fadeInDuration);
            routine = null;
            isLocked = false;
        }

        private IEnumerator OutRoutine(Action done)
        {
            yield return Fade(1f, fadeOutDuration);
            routine = null;
            isLocked = false;
            done?.Invoke();
        }

        private IEnumerator FadeInRoutine()
        {
            yield return new WaitForSecondsRealtime(holdDuration);
            yield return Fade(0f, fadeInDuration);
            routine = null;
        }

        private IEnumerator Fade(float target, float duration)
        {
            var start = group.alpha;
            for (var time = 0f; time < duration; time += UITween.DeltaTime)
            {
                SetAlpha(Mathf.Lerp(start, target, UITween.InOutCubic(time / duration)));
                yield return null;
            }
            SetAlpha(target);
        }

        private void SetAlpha(float alpha)
        {
            group.alpha = alpha;
            group.blocksRaycasts = alpha > 0.001f;
        }
    }
}
