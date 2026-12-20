using System;
using GameOptions;
using UIFeedback;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RadioSystem
{
    // Rotary knob: drag around it (or scroll) to turn. Exactly one full turn (0..maxAngle) maps to Value 0..1.
    public class RadioKnob : MonoBehaviour, IInitializePotentialDragHandler, IPointerDownHandler, IPointerUpHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        //------------- Settings -------------\\
        [Tooltip("Total rotation range in degrees. 360 = exactly one full turn.")]
        [SerializeField] private float maxAngle = 360f;
        [Tooltip("Degrees turned per mouse wheel notch.")]
        [SerializeField] private float scrollStep = 1.8f;
        [Tooltip("Pointer closer than this (pixels) to the center is ignored, angle is unstable there.")]
        [SerializeField] private float deadZoneRadius = 8f;
        [Tooltip("Turning clockwise increases the value.")]
        [SerializeField] private bool clockwise = true;

        [Header("Feedback")]
        [SerializeField] private float tickDegrees = 9f;
        [SerializeField] private Vector2 pitchRange = new(0.9f, 1.2f);
        [SerializeField] private UISound tickSound = UISound.SliderTick;
        [SerializeField] private UISound limitSound = UISound.SliderLimit;

        // The short pause at zero separates turns. The real tuning angle never changes.
        private static readonly AnimationCurve FirstTurn = new(
            new Keyframe(0f, 0f), new Keyframe(0.6f, 0f),
            new Keyframe(1.05f, 16f), new Keyframe(1.65f, 0f),
            new Keyframe(3.1f, 0f)) { postWrapMode = WrapMode.Loop };
        private static string UsedKey => Application.isEditor ? "radio.knobUsed.editor" : "radio.knobUsed";

        //------------- State -------------\\
        public event Action<float> onValueChanged;

        private RectTransform rectTransform;
        private float baseRotation;
        private float angle;           // 0..maxAngle
        private float lastPointerAngle;
        private bool dragging;
        private bool pressed;
        private bool used;
        private float hintTime;
        private int lastTick;
        private bool atLimit = true;
        private bool interactable = true;

        public float Value => maxAngle > 0f ? angle / maxAngle : 0f;
        public float Angle => angle;
        public bool IsDragging => dragging;

        public bool Interactable
        {
            get => interactable;
            set
            {
                interactable = value;
                if (!value) ResetInteraction();
            }
        }


        //------------- Setup -------------\\
        private void Awake()
        {
            rectTransform = (RectTransform)transform;
            baseRotation = rectTransform.localEulerAngles.z;
            used = PlayerPrefs.GetInt(UsedKey, 0) != 0;
            ApplyRotation();
        }

        private void OnDisable() => ResetInteraction();

        private void ResetInteraction()
        {
            dragging = pressed = false;
            hintTime = 0f;
            ApplyRotation();
        }

        private void Update()
        {
            if (used || !interactable || pressed || dragging) return;
            if (GameSettings.ReduceMotion || SettingsMenu.BlocksInput || Dev.DevConsole.BlocksInput)
            {
                if (hintTime > 0f) ResetInteraction();
                return;
            }

            hintTime += UITween.DeltaTime;
            ApplyRotation(FirstTurn.Evaluate(hintTime) * (Value < 0.5f ? 1f : -1f));
        }


        //------------- Core -------------\\
        public void SetValueWithoutNotify(float value)
        {
            angle = Mathf.Clamp01(value) * maxAngle;
            lastTick = Tick(angle);
            atLimit = IsLimit(angle);
            ApplyRotation();
        }

        private void Turn(float degrees)
        {
            var newAngle = Mathf.Clamp(angle + degrees, 0f, maxAngle);
            if (Mathf.Approximately(newAngle, angle)) return;

            if (!used)
            {
                used = true;
                PlayerPrefs.SetInt(UsedKey, 1);
            }

            angle = newAngle;
            ApplyRotation();
            PlayFeedback();
            onValueChanged?.Invoke(Value);
        }

        private void ApplyRotation(float visualOffset = 0f)
        {
            if (rectTransform == null) return;
            var rotation = angle + visualOffset;
            rectTransform.localEulerAngles = new Vector3(0f, 0f, baseRotation + (clockwise ? -rotation : rotation));
        }

        private void PlayFeedback()
        {
            var tick = Tick(angle);
            var limit = IsLimit(angle);

            if (limit && !atLimit) UIAudio.Play(limitSound);
            else if (tick != lastTick) UIAudio.Play(tickSound, 1f, Mathf.Lerp(pitchRange.x, pitchRange.y, Value));

            lastTick = tick;
            atLimit = limit;
        }

        private int Tick(float a) => tickDegrees > 0f ? Mathf.FloorToInt(a / tickDegrees) : 0;

        private bool IsLimit(float a) => a <= 0.001f || a >= maxAngle - 0.001f;


        //------------- Input -------------\\
        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false; // Knob should react from the first pixel.
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!interactable || eventData.button != PointerEventData.InputButton.Left) return;
            pressed = true;
            hintTime = 0f;
            ApplyRotation();
            dragging = TryGetPointerAngle(eventData, out lastPointerAngle);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!interactable || eventData.button != PointerEventData.InputButton.Left) return;
            if (!TryGetPointerAngle(eventData, out var pointerAngle)) return; // In dead zone, keep last angle.

            if (!dragging)
            {
                // Pointer started in the dead zone or knob was re-enabled mid-drag.
                lastPointerAngle = pointerAngle;
                dragging = true;
                return;
            }

            // Screen angles grow counter-clockwise.
            var delta = Mathf.DeltaAngle(lastPointerAngle, pointerAngle);
            lastPointerAngle = pointerAngle;
            Turn(clockwise ? -delta : delta);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) pressed = dragging = false;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            OnPointerUp(eventData);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (!interactable || Mathf.Approximately(eventData.scrollDelta.y, 0f)) return;
            Turn(Mathf.Sign(eventData.scrollDelta.y) * scrollStep);
        }

        private bool TryGetPointerAngle(PointerEventData eventData, out float pointerAngle)
        {
            var center = RectTransformUtility.WorldToScreenPoint(eventData.pressEventCamera, rectTransform.position);
            var direction = eventData.position - center;
            pointerAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            return direction.magnitude >= deadZoneRadius;
        }
    }
}
