using System;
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

        //------------- State -------------\\
        public event Action<float> onValueChanged;

        private RectTransform rectTransform;
        private float baseRotation;
        private float angle;           // 0..maxAngle
        private float lastPointerAngle;
        private bool dragging;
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
                if (!value) dragging = false; // Cancels the current drag.
            }
        }


        //------------- Setup -------------\\
        private void Awake()
        {
            rectTransform = (RectTransform)transform;
            baseRotation = rectTransform.localEulerAngles.z;
            ApplyRotation();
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

            angle = newAngle;
            ApplyRotation();
            PlayFeedback();
            onValueChanged?.Invoke(Value);
        }

        private void ApplyRotation()
        {
            if (rectTransform == null) return;
            rectTransform.localEulerAngles = new Vector3(0f, 0f, baseRotation + (clockwise ? -angle : angle));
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
            dragging = false;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            dragging = false;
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
