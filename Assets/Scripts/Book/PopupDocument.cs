using System;
using System.Collections;
using GameOptions;
using TMPro;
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
        [Tooltip("Shake angle of the document itself when it is nudged while open.")]
        [SerializeField]
        private float openNudgeAngle = 3f;

        [Header("Shortcut")]
        [Tooltip("Key that toggles this document. None disables the shortcut and its label.")]
        [SerializeField]
        private Key shortcutKey = Key.None;
        [Tooltip("Optional. If empty, a label is created under the icon at runtime.")]
        [SerializeField]
        private TMP_Text shortcutLabel;
        [SerializeField]
        private Color shortcutLabelColor = new Color32(0xBD, 0xB0, 0x9F, 0xFF);
        [SerializeField]
        private float shortcutLabelSize = 34f;
        [SerializeField]
        private float shortcutLabelOffset = 8f;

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

        // Fires once the open transition has finished.
        public event Action onOpened;
        public bool IsOpen => isOpen;
        // The opened document on screen.
        public RectTransform OpenView => (RectTransform)openView.transform;

        private static int openCount;
        private static int closedFrame = -1;

        // Lets other Esc users (settings menu) wait until documents are closed.
        public static bool AnyOpen => openCount > 0;
        public static bool ClosedThisFrame => closedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            openCount = 0;
            closedFrame = -1;
        }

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
            SetupShortcutLabel();
            SetProgress(0f);
        }

        private void OnDestroy()
        {
            icon.onClick.RemoveListener(Toggle);
            openView.onClicked -= Close;
            openView.onPressed -= BringToFront;
            if (isOpen) openCount--;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || SettingsMenu.BlocksInput || Dev.DevConsole.BlocksInput || !Tutorial.TutorialGate.Allows(this)) return;

            if (isOpen && keyboard.escapeKey.wasPressedThisFrame)
                Close();
            else if (shortcutKey != Key.None && keyboard[shortcutKey].wasPressedThisFrame && icon.IsInteractable() && icon.isActiveAndEnabled)
                Toggle();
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
            openCount++;
            closeAngle = 0f;
            BringToFront();
            UIAudio.Play(openSound);
            Playtest.PlaytestRecorder.DocumentToggled(this, true);
            StartTransition(1f);
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            openCount--;
            closedFrame = Time.frameCount;
            if (progress >= 1f)
            {
                openPosition = openRect.localPosition;
                closeAngle = Mathf.DeltaAngle(0f, openRect.localEulerAngles.z);
            }
            UIAudio.Play(closeSound);
            StartTransition(0f);
            Playtest.PlaytestRecorder.DocumentToggled(this, false);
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
            if (isOpen || GameSettings.ReduceMotion) // Reduce motion: sound only, no shake.
            {
                if (isOpen && openView.enabled) openView.Wobble(openNudgeAngle, nudgeDuration);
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
            openRect.SetAsLastSibling();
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

            transition = null;
            if (target >= 1f)
            {
                openView.enabled = true;
                onOpened?.Invoke();
            }
        }

        private void SetProgress(float value)
        {
            progress = value;
            var moveEase = UITween.OutCubic(progress);
            var scaleEase = GameSettings.ReduceMotion ? moveEase : UITween.OutBack(progress, overshoot);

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
        // Shows the shortcut key under the icon, using the same font as the document's own text.
        private void SetupShortcutLabel()
        {
            if (shortcutKey == Key.None)
            {
                if (shortcutLabel != null) shortcutLabel.gameObject.SetActive(false);
                return;
            }

            if (shortcutLabel == null)
            {
                var labelObject = new GameObject("ShortcutLabel", typeof(RectTransform));
                var rect = (RectTransform)labelObject.transform;
                rect.SetParent(icon.transform, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -shortcutLabelOffset);
                rect.sizeDelta = new Vector2(160f, shortcutLabelSize * 1.4f);

                shortcutLabel = labelObject.AddComponent<TextMeshProUGUI>();
                var styleSource = openView.GetComponentInChildren<TMP_Text>(true);
                if (styleSource != null) shortcutLabel.font = styleSource.font;
                shortcutLabel.color = shortcutLabelColor;
                shortcutLabel.fontSize = shortcutLabelSize;
                shortcutLabel.fontStyle = FontStyles.Bold;
                shortcutLabel.alignment = TextAlignmentOptions.Center;
                shortcutLabel.raycastTarget = false;
            }

            // Display name follows the player's keyboard layout, the enum name is the fallback.
            var keyName = Keyboard.current != null ? Keyboard.current[shortcutKey].displayName : null;
            if (string.IsNullOrEmpty(keyName)) keyName = shortcutKey.ToString();
            shortcutLabel.text = $"[{keyName.ToUpperInvariant()}]";
            shortcutLabel.gameObject.SetActive(true);
        }

        private static CanvasGroup GetOrAddGroup(GameObject target)
        {
            var group = target.GetComponent<CanvasGroup>();
            return group != null ? group : target.AddComponent<CanvasGroup>();
        }
    }
}
