using System;
using System.Collections;
using TMPro;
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

        [Header("Caption")]
        [Tooltip("Text shown on the dark screen (e.g. end of a shift). Empty uses the caller's font or TMP's default.")]
        [SerializeField]
        private TMP_FontAsset captionFont;
        [SerializeField]
        private float captionSize = 56f;
        [SerializeField]
        private Color captionColor = new Color(1f, 1f, 1f, 0.85f);
        [SerializeField]
        private float captionFadeDuration = 0.6f;

        private CanvasGroup group;
        private GameObject canvasObject;
        private TextMeshProUGUI caption;
        private Coroutine routine;
        private bool isLocked;

        public bool IsBusy => isLocked;

        //------------- Setup -------------\\
        private void Awake()
        {
            canvasObject = new GameObject("ScreenFader", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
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
            => Through(middle, sound, null, 0f);

        // Same, with a text that fades in and out on the dark screen after middle runs.
        public static void Through(Action middle, UISound sound, string captionText, float captionDuration, TMP_FontAsset font = null)
        {
            if (Instance == null)
            {
                middle?.Invoke();
                return;
            }
            if (Instance.IsBusy) return;
            UIAudio.Play(sound);
            Instance.Run(Instance.ThroughRoutine(middle, captionText, captionDuration, font));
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

        private IEnumerator ThroughRoutine(Action middle, string captionText, float captionDuration, TMP_FontAsset font)
        {
            yield return Fade(1f, fadeOutDuration);
            middle?.Invoke();
            if (!string.IsNullOrEmpty(captionText))
                yield return Caption(captionText, captionDuration, font);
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

        private IEnumerator Caption(string text, float duration, TMP_FontAsset font)
        {
            if (caption == null) CreateCaption();
            var useFont = captionFont != null ? captionFont : font;
            if (useFont != null) caption.font = useFont;
            caption.text = text;
            caption.gameObject.SetActive(true);

            for (var time = 0f; time < captionFadeDuration; time += UITween.DeltaTime)
            {
                caption.alpha = UITween.OutCubic(time / captionFadeDuration);
                yield return null;
            }
            caption.alpha = 1f;
            yield return new WaitForSecondsRealtime(duration);
            for (var time = 0f; time < captionFadeDuration; time += UITween.DeltaTime)
            {
                caption.alpha = 1f - UITween.InCubic(time / captionFadeDuration);
                yield return null;
            }
            caption.gameObject.SetActive(false);
        }

        private void CreateCaption()
        {
            var textObject = new GameObject("Caption", typeof(RectTransform));
            var rect = (RectTransform)textObject.transform;
            rect.SetParent(canvasObject.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1536f, 432f);
            caption = textObject.AddComponent<TextMeshProUGUI>();
            caption.fontSize = captionSize;
            caption.color = captionColor;
            caption.alignment = TextAlignmentOptions.Center;
            caption.raycastTarget = false;
            textObject.SetActive(false);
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
