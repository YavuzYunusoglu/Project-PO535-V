using System;
using UIFeedback;
using GameOptions;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Book
{
    public class DraggableDocument : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        //------------- Settings -------------\\
        [Header("Movement")]
        [SerializeField]
        private float followSmoothTime = 0.06f;
        [SerializeField]
        private float edgePadding = 10f;

        [Header("Feel")]
        [SerializeField]
        private float hoverScale = 1.02f;
        [SerializeField]
        private float holdScale = 1.04f;
        [SerializeField]
        private float scaleSpeed = 14f;
        [SerializeField]
        private float maxTilt = 6f;
        [SerializeField]
        private float tiltPerSpeed = 0.004f;
        [SerializeField]
        private float tiltSpeed = 10f;

        [Header("Sound")]
        [SerializeField]
        private UISound pickupSound = UISound.Pickup;
        [SerializeField]
        private UISound dropSound = UISound.Drop;
        [SerializeField]
        private UISound moveSound = UISound.Rustle;
        [SerializeField]
        private float moveSoundDistance = 90f;

        public event Action onClicked;
        public event Action onPressed;

        private RectTransform rectTransform;
        private RectTransform area;
        private Vector2 targetPosition;
        private Vector2 velocity;
        private Vector2 grabOffset;
        private bool isHovered;
        private bool isHeld;
        private float dragDistance;
        private float tiltAngle;
        private float wobbleAngle;
        private float wobbleDuration;
        private float wobbleTime = -1f;

        //------------- Setup -------------\\
        private void Awake()
        {
            rectTransform = (RectTransform)transform;
            area = (RectTransform)transform.parent;
        }

        private void OnEnable()
        {
            isHovered = false;
            isHeld = false;
            velocity = Vector2.zero;
            tiltAngle = Mathf.DeltaAngle(0f, rectTransform.localEulerAngles.z);
            wobbleTime = -1f;
            targetPosition = rectTransform.anchoredPosition;
        }

        private void Update()
        {
            var deltaTime = Time.unscaledDeltaTime;

            rectTransform.anchoredPosition = Vector2.SmoothDamp(rectTransform.anchoredPosition, targetPosition, ref velocity, followSmoothTime, Mathf.Infinity, deltaTime);

            var reduceMotion = GameSettings.ReduceMotion;
            var scale = reduceMotion ? 1f : isHeld ? holdScale : isHovered ? hoverScale : 1f;
            rectTransform.localScale = Vector3.Lerp(rectTransform.localScale, Vector3.one * scale, Damp(scaleSpeed, deltaTime));

            var tilt = reduceMotion ? 0f : Mathf.Clamp(-velocity.x * tiltPerSpeed, -maxTilt, maxTilt);
            tiltAngle = Mathf.LerpAngle(tiltAngle, tilt, Damp(tiltSpeed, deltaTime));
            rectTransform.localEulerAngles = new Vector3(0f, 0f, tiltAngle + WobbleOffset(deltaTime));
        }

        // Shakes the open document to draw attention, on top of the drag tilt.
        public void Wobble(float angle, float duration)
        {
            if (GameSettings.ReduceMotion || duration <= 0f) return;
            wobbleAngle = angle;
            wobbleDuration = duration;
            wobbleTime = 0f;
        }

        private float WobbleOffset(float deltaTime)
        {
            if (wobbleTime < 0f) return 0f;
            wobbleTime += deltaTime;
            var t = wobbleTime / wobbleDuration;
            if (t >= 1f)
            {
                wobbleTime = -1f;
                return 0f;
            }
            return Mathf.Sin(t * Mathf.PI * 5f) * wobbleAngle * (1f - t) * (1f - t);
        }

        //------------- Pointer Events -------------\\
        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            if (!eventData.dragging) UIAudio.Play(UISound.Hover, 0.75f);
        }

        public void OnPointerExit(PointerEventData eventData) => isHovered = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            isHeld = true;
            onPressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            isHeld = false;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            grabOffset = targetPosition - PointerPosition(eventData);
            dragDistance = 0f;
            UIAudio.Play(pickupSound);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            var next = ClampToArea(PointerPosition(eventData) + grabOffset);
            dragDistance += Vector2.Distance(targetPosition, next);
            targetPosition = next;
            if (dragDistance >= moveSoundDistance)
            {
                dragDistance = 0f;
                UIAudio.Play(moveSound);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            isHeld = false;
            if (eventData.button == PointerEventData.InputButton.Left)
                UIAudio.Play(dropSound);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || eventData.dragging) return;
            onClicked?.Invoke();
        }

        //------------- Helpers -------------\\
        private Vector2 PointerPosition(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, eventData.position, eventData.pressEventCamera, out var local);
            return local - AnchorReference();
        }

        private Vector2 ClampToArea(Vector2 position)
        {
            var areaRect = area.rect;
            var halfSize = rectTransform.rect.size * holdScale * 0.5f;
            var reference = AnchorReference();
            var min = areaRect.min + halfSize + Vector2.one * edgePadding - reference;
            var max = areaRect.max - halfSize - Vector2.one * edgePadding - reference;
            return new Vector2(Mathf.Clamp(position.x, min.x, max.x), Mathf.Clamp(position.y, min.y, max.y));
        }

        private Vector2 AnchorReference()
        {
            var areaRect = area.rect;
            return areaRect.min + Vector2.Scale(areaRect.size, rectTransform.anchorMin);
        }

        private static float Damp(float speed, float deltaTime) => 1f - Mathf.Exp(-speed * deltaTime);
    }
}
