using System.Collections;
using UIFeedback;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Book
{
    public class PopupDocument : MonoBehaviour
    {
        //------------- Refs -------------\\
        [SerializeField]
        private Button icon;
        [SerializeField]
        private DraggableDocument openView;

        [Header("Transition")]
        [SerializeField]
        private float openDuration = 0.4f;
        [SerializeField]
        private float closeDuration = 0.28f;
        [SerializeField]
        private float overshoot = 1.2f;
        [SerializeField]
        [Range(0f, 1f)]
        private float iconAlphaWhenOpen = 0.3f;

        [Header("Feedback")]
        [SerializeField]
        private UISound openSound = UISound.BookOpen;
        [SerializeField]
        private UISound closeSound = UISound.BookClose;
        [SerializeField]
        private UISound nudgeSound = UISound.Notification;
        [SerializeField]
        private float nudgeAngle = 9f;
        [SerializeField]
        private float nudgeDuration = 0.7f;

        private RectTransform openRect;
        private CanvasGroup openGroup;
        private CanvasGroup iconGroup;
        private Vector3 openPosition;
        private float closeAngle;
        private Coroutine transition;
        private Coroutine nudge;
        private UIButtonFeedback iconFeedback;
        private float progress;
        private bool isOpen;

        //------------- Setup -------------\\
        private void Awake()
        {
            openRect = (RectTransform)openView.transform;
            openGroup = GetOrAddGroup(openView.gameObject);
            iconGroup = GetOrAddGroup(icon.gameObject);
            openPosition = openRect.localPosition;
            iconFeedback = icon.GetComponent<UIButtonFeedback>();

            icon.onClick.AddListener(Toggle);
            openView.onClicked += Close;
            openView.onPressed += BringToFront;

            openView.enabled = false;
            SetProgress(0f);
        }

        private void OnDestroy()
        {
            icon.onClick.RemoveListener(Toggle);
            openView.onClicked -= Close;
            openView.onPressed -= BringToFront;
        }

        private void Update()
        {
            if (isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Close();
        }

        //------------- Core Code -------------\\
        public void Toggle()
        {
            if (isOpen)
                Close();
            else
                Open();
        }

        public void Open()
        {
            if (isOpen) return;
            isOpen = true;
            closeAngle = 0f;
            BringToFront();
            UIAudio.Play(openSound);
            StartTransition(1f);
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            if (progress >= 1f)
            {
                openPosition = openRect.localPosition;
                closeAngle = Mathf.DeltaAngle(0f, openRect.localEulerAngles.z);
            }
            UIAudio.Play(closeSound);
            StartTransition(0f);
        }

        public void Nudge(float delay = 0f)
        {
            if (!isActiveAndEnabled) return;
            if (nudge != null)
                StopCoroutine(nudge);
            nudge = StartCoroutine(NudgeRoutine(delay));
        }

        private IEnumerator NudgeRoutine(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);

            UIAudio.Play(nudgeSound);
            if (isOpen)
            {
                nudge = null;
                yield break;
            }

            if (iconFeedback != null) iconFeedback.Punch(4f);
            var iconRect = (RectTransform)icon.transform;
            for (var time = 0f; time < nudgeDuration; time += UITween.DeltaTime)
            {
                var t = time / nudgeDuration;
                var angle = Mathf.Sin(t * Mathf.PI * 5f) * nudgeAngle * (1f - t) * (1f - t);
                iconRect.localEulerAngles = new Vector3(0f, 0f, angle);
                yield return null;
            }
            iconRect.localEulerAngles = Vector3.zero;
            nudge = null;
        }

        private void BringToFront()
        {
            transform.SetAsLastSibling();
        }

        private void StartTransition(float target)
        {
            if (transition != null)
                StopCoroutine(transition);
            transition = StartCoroutine(Transition(target));
        }

        private IEnumerator Transition(float target)
        {
            openView.enabled = false;

            var duration = target > progress ? openDuration : closeDuration;
            while (!Mathf.Approximately(progress, target))
            {
                SetProgress(Mathf.MoveTowards(progress, target, Time.unscaledDeltaTime / duration));
                yield return null;
            }

            if (target >= 1f)
                openView.enabled = true;
            transition = null;
        }

        private void SetProgress(float value)
        {
            progress = value;
            var moveEase = UITween.OutCubic(progress);
            var scaleEase = UITween.OutBack(progress, overshoot);

            var iconRect = (RectTransform)icon.transform;
            var iconPosition = openRect.parent.InverseTransformPoint(iconRect.TransformPoint(iconRect.rect.center));
            var iconScale = iconRect.rect.height / openRect.rect.height;

            openRect.localPosition = Vector3.Lerp(iconPosition, openPosition, moveEase);
            openRect.localScale = Vector3.one * Mathf.LerpUnclamped(iconScale, 1f, scaleEase);
            openRect.localEulerAngles = new Vector3(0f, 0f, closeAngle * moveEase);

            var fade = Mathf.Clamp01(progress * 4f);
            openGroup.alpha = fade;
            openGroup.blocksRaycasts = progress > 0f;
            iconGroup.alpha = Mathf.Lerp(1f, iconAlphaWhenOpen, fade);
        }

        //------------- Helpers -------------\\
        private static CanvasGroup GetOrAddGroup(GameObject target)
        {
            var group = target.GetComponent<CanvasGroup>();
            return group != null ? group : target.AddComponent<CanvasGroup>();
        }
    }
}
