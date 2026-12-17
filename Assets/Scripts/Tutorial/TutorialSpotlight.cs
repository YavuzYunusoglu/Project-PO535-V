using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Tutorial
{
    // Darkens the screen around one hole. Four panels frame the hole, so they also block clicks outside it.
    // The callout box sits next to the hole, the skip button stays clickable on every step.
    public class TutorialSpotlight : MonoBehaviour, IPointerClickHandler
    {
        //------------- Refs -------------\\
        [SerializeField]
        private CanvasGroup group;
        [SerializeField]
        private RectTransform dimTop;
        [SerializeField]
        private RectTransform dimBottom;
        [SerializeField]
        private RectTransform dimLeft;
        [SerializeField]
        private RectTransform dimRight;
        [Tooltip("Full screen, clear. Takes the click on Click steps so nothing under the hole reacts.")]
        [SerializeField]
        private Graphic clickCatcher;
        [SerializeField]
        private RectTransform callout;
        [SerializeField]
        private TMP_Text calloutText;
        [SerializeField]
        private TMP_Text hintText;
        [SerializeField]
        private Button skipButton;

        [Header("Feel")]
        [SerializeField]
        private float calloutGap = 18f;
        [Tooltip("Keeps the callout this far from the screen edges.")]
        [SerializeField]
        private float screenMargin = 24f;
        [Tooltip("Widest the callout gets. It narrows (more lines) to fit the dark space next to the hole.")]
        [SerializeField]
        private float calloutMaxWidth = 640f;
        [Tooltip("Narrower than this, a side is not used for the callout.")]
        [SerializeField]
        private float calloutMinWidth = 300f;
        [SerializeField]
        private float fadeDuration = 0.2f;
        [Tooltip("How fast the hole slides to a new target.")]
        [SerializeField]
        private float holeSpeed = 14f;

        public event Action onClicked;
        public event Action onSkip;

        private RectTransform rect;
        private Rect hole;
        private Rect holeTarget;
        private bool hasHole;
        private bool snapHole = true;
        private float targetAlpha;
        // The callout is laid out again only when the target or the text changes.
        private Rect placedFor;
        private string placedText;
        private bool placedHasHole;

        //------------- Setup -------------\\
        private void Awake()
        {
            rect = (RectTransform)transform;
            if (skipButton != null) skipButton.onClick.AddListener(() => onSkip?.Invoke());
            if (clickCatcher != null) clickCatcher.raycastTarget = false;
            if (group != null)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;
            }
        }

        private void Update()
        {
            if (group == null) return;
            group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeDuration));
            group.blocksRaycasts = targetAlpha > 0f;
        }

        //------------- Core Code -------------\\
        public void Show()
        {
            transform.SetAsLastSibling();
            targetAlpha = 1f;
        }

        public void Hide()
        {
            targetAlpha = 0f;
            snapHole = true;
        }

        public void SetText(string text, string hint, bool waitForClick)
        {
            if (calloutText != null) calloutText.text = text;
            if (hintText != null)
            {
                hintText.text = hint;
                hintText.gameObject.SetActive(!string.IsNullOrEmpty(hint));
            }
            if (callout != null) callout.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (clickCatcher != null) clickCatcher.raycastTarget = waitForClick;
        }

        // World corners of the target area, or none for a fully dark screen. Called every frame, targets can move.
        public void SetHole(Vector3 worldMin, Vector3 worldMax, float padding)
        {
            var min = (Vector2)rect.InverseTransformPoint(worldMin);
            var max = (Vector2)rect.InverseTransformPoint(worldMax);
            var target = Rect.MinMaxRect(Mathf.Min(min.x, max.x) - padding, Mathf.Min(min.y, max.y) - padding,
                Mathf.Max(min.x, max.x) + padding, Mathf.Max(min.y, max.y) + padding);
            ApplyHole(target, true);
        }

        public void ClearHole()
        {
            var center = rect.rect.center;
            ApplyHole(new Rect(center, Vector2.zero), false);
        }

        private void ApplyHole(Rect target, bool visible)
        {
            holeTarget = target;
            if (snapHole || hasHole != visible)
            {
                hole = target;
                snapHole = false;
            }
            else
            {
                var t = 1f - Mathf.Exp(-holeSpeed * Time.unscaledDeltaTime);
                hole = Rect.MinMaxRect(Mathf.Lerp(hole.xMin, target.xMin, t), Mathf.Lerp(hole.yMin, target.yMin, t),
                    Mathf.Lerp(hole.xMax, target.xMax, t), Mathf.Lerp(hole.yMax, target.yMax, t));
            }
            hasHole = visible;
            LayoutDim();
            PlaceCallout();
        }

        public void OnPointerClick(PointerEventData eventData) => onClicked?.Invoke();

        //------------- Layout -------------\\
        private void LayoutDim()
        {
            var area = rect.rect;
            var h = Rect.MinMaxRect(Mathf.Clamp(hole.xMin, area.xMin, area.xMax), Mathf.Clamp(hole.yMin, area.yMin, area.yMax),
                Mathf.Clamp(hole.xMax, area.xMin, area.xMax), Mathf.Clamp(hole.yMax, area.yMin, area.yMax));

            Place(dimTop, Rect.MinMaxRect(area.xMin, h.yMax, area.xMax, area.yMax));
            Place(dimBottom, Rect.MinMaxRect(area.xMin, area.yMin, area.xMax, h.yMin));
            Place(dimLeft, Rect.MinMaxRect(area.xMin, h.yMin, h.xMin, h.yMax));
            Place(dimRight, Rect.MinMaxRect(h.xMax, h.yMin, area.xMax, h.yMax));
        }

        // Panels are anchored and pivoted at the bottom left of this rect.
        private void Place(RectTransform panel, Rect area)
        {
            if (panel == null) return;
            panel.anchorMin = panel.anchorMax = Vector2.zero;
            panel.pivot = Vector2.zero;
            panel.anchoredPosition = area.min - rect.rect.min;
            panel.sizeDelta = new Vector2(Mathf.Max(0f, area.width), Mathf.Max(0f, area.height));
        }

        private enum Side { Below, Above, Right, Left }

        // The callout goes in the dark only: below the hole, above it, right or left, the first side it fully fits.
        // On a narrow side it gets narrower and taller. No hole: centered on the screen.
        private void PlaceCallout()
        {
            if (callout == null || !callout.gameObject.activeSelf) return;
            var text = calloutText != null ? calloutText.text : null;
            if (placedHasHole == hasHole && placedFor == holeTarget && placedText == text) return;
            placedFor = holeTarget;
            placedText = text;
            placedHasHole = hasHole;

            var area = SafeArea();
            if (!hasHole)
            {
                var size = Resize(Mathf.Min(calloutMaxWidth, area.width));
                Move(area.center - size * 0.5f);
                return;
            }

            foreach (Side side in Enum.GetValues(typeof(Side)))
            {
                var free = FreeSpace(side, area);
                var width = Mathf.Min(calloutMaxWidth, free.width);
                if (width < calloutMinWidth) continue;
                var size = Resize(width);
                if (size.y > free.height) continue;
                Move(Corner(side, free, size));
                return;
            }

            // Nowhere fits fully (a huge target): the biggest dark side, as close as it gets.
            var best = Side.Below;
            var bestArea = -1f;
            foreach (Side side in Enum.GetValues(typeof(Side)))
            {
                var free = FreeSpace(side, area);
                if (free.width * free.height > bestArea) { bestArea = free.width * free.height; best = side; }
            }
            var bestFree = FreeSpace(best, area);
            var fallback = Resize(Mathf.Clamp(bestFree.width, calloutMinWidth, calloutMaxWidth));
            Move(Corner(best, bestFree, fallback));
        }

        // Screen minus the margins and the skip button's strip at the top.
        private Rect SafeArea()
        {
            var area = rect.rect;
            var top = area.yMax - screenMargin;
            if (skipButton != null)
            {
                var skip = (RectTransform)skipButton.transform;
                top = Mathf.Min(top, rect.InverseTransformPoint(skip.TransformPoint(skip.rect.min)).y - calloutGap);
            }
            return Rect.MinMaxRect(area.xMin + screenMargin, area.yMin + screenMargin, area.xMax - screenMargin, top);
        }

        // Dark space on one side of the hole, the gap already taken off.
        private Rect FreeSpace(Side side, Rect area)
        {
            var h = holeTarget;
            var free = side switch
            {
                Side.Below => Rect.MinMaxRect(area.xMin, area.yMin, area.xMax, h.yMin - calloutGap),
                Side.Above => Rect.MinMaxRect(area.xMin, h.yMax + calloutGap, area.xMax, area.yMax),
                Side.Right => Rect.MinMaxRect(h.xMax + calloutGap, area.yMin, area.xMax, area.yMax),
                _ => Rect.MinMaxRect(area.xMin, area.yMin, h.xMin - calloutGap, area.yMax)
            };
            free.width = Mathf.Max(0f, free.width);
            free.height = Mathf.Max(0f, free.height);
            return free;
        }

        // Bottom left corner: against the hole, centered on it along the other axis, kept inside the free space.
        private Vector2 Corner(Side side, Rect free, Vector2 size)
        {
            var x = holeTarget.center.x - size.x * 0.5f;
            var y = holeTarget.center.y - size.y * 0.5f;
            switch (side)
            {
                case Side.Below: y = free.yMax - size.y; break;
                case Side.Above: y = free.yMin; break;
                case Side.Right: x = free.xMin; break;
                default: x = free.xMax - size.x; break;
            }
            x = Mathf.Clamp(x, free.xMin, Mathf.Max(free.xMin, free.xMax - size.x));
            y = Mathf.Clamp(y, free.yMin, Mathf.Max(free.yMin, free.yMax - size.y));
            return new Vector2(x, y);
        }

        // Sets the width and lets the layout work out the height for it.
        private Vector2 Resize(float width)
        {
            callout.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            LayoutRebuilder.ForceRebuildLayoutImmediate(callout);
            return callout.rect.size;
        }

        private void Move(Vector2 corner) => callout.localPosition = corner + Vector2.Scale(callout.pivot, callout.rect.size);
    }
}
