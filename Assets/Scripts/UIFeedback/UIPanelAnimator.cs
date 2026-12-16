using System;
using System.Collections;
using System.Collections.Generic;
using DialogueSystem;
using GameOptions;
using UnityEngine;

namespace UIFeedback
{
    public class UIPanelAnimator : MonoBehaviour, IPanelTransition
    {
        private struct Child
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Vector2 basePosition;
        }

        //------------- Settings -------------\\
        [Header("Motion")]
        [SerializeField]
        private float showDelay;
        [SerializeField]
        private float showDuration = 0.35f;
        [SerializeField]
        private float hideDuration = 0.2f;
        [SerializeField]
        private float fromScale = 0.92f;
        [SerializeField]
        private Vector2 fromOffset = new Vector2(0f, -30f);
        [SerializeField]
        private float overshoot = 1.4f;

        [Header("Children")]
        [SerializeField]
        private bool staggerChildren;
        [SerializeField]
        private float childStartDelay = 0.08f;
        [SerializeField]
        private float childDelay = 0.08f;
        [SerializeField]
        private float childDuration = 0.35f;
        [SerializeField]
        private Vector2 childOffset = new Vector2(0f, -24f);

        [Header("Sound")]
        [SerializeField]
        private UISound showSound = UISound.None;
        [SerializeField]
        private UISound hideSound = UISound.None;

        private readonly List<Child> children = new List<Child>();
        private RectTransform rectTransform;
        private CanvasGroup canvasGroup;
        private Vector2 basePosition;
        private Vector3 baseScale;
        private Coroutine routine;
        private Action onHidden;
        private float visibility;
        private bool isHiding;
        private bool initialized;

        public bool IsHiding => isHiding;

        //------------- Setup -------------\\
        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            Initialize();
            visibility = 0f;
            StartShow();
        }

        private void OnDisable()
        {
            // Dialogue panels can be dismissed directly with SetActive(false).
            if (!isHiding && visibility > 0f && gameObject.scene.isLoaded && !gameObject.activeSelf)
                UIAudio.Play(hideSound);
            if (routine != null)
                StopCoroutine(routine);
            routine = null;
            isHiding = false;
            visibility = 0f;
            Apply(1f, 1f);
            ApplyChildren(float.MaxValue);
        }

        private void Initialize()
        {
            if (initialized) return;
            initialized = true;

            rectTransform = (RectTransform)transform;
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            basePosition = rectTransform.anchoredPosition;
            baseScale = rectTransform.localScale;

            if (!staggerChildren) return;
            foreach (RectTransform child in transform)
            {
                var group = child.GetComponent<CanvasGroup>();
                if (group == null) group = child.gameObject.AddComponent<CanvasGroup>();
                children.Add(new Child { rect = child, group = group, basePosition = child.anchoredPosition });
            }
        }

        //------------- Static Helpers -------------\\
        public static void ShowPanel(GameObject panel)
        {
            var animator = panel.GetComponent<UIPanelAnimator>();
            if (animator != null && panel.activeSelf)
                animator.Show();
            else
                panel.SetActive(true);
        }

        public static void HidePanel(GameObject panel, Action hidden = null)
        {
            var animator = panel.GetComponent<UIPanelAnimator>();
            if (animator != null)
            {
                animator.Hide(hidden);
                return;
            }
            panel.SetActive(false);
            hidden?.Invoke();
        }

        //------------- Core Code -------------\\
        public void Show()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
                return;
            }
            if (!isHiding) visibility = Mathf.Min(visibility, 0.6f);
            onHidden = null;
            StartShow();
        }

        public void Hide(Action hidden = null)
        {
            if (!isActiveAndEnabled)
            {
                gameObject.SetActive(false);
                hidden?.Invoke();
                return;
            }

            onHidden += hidden;
            if (isHiding) return;
            isHiding = true;
            UIAudio.Play(hideSound);
            Restart(HideRoutine());
        }

        private void StartShow()
        {
            isHiding = false;
            Restart(ShowRoutine());
        }

        private void Restart(IEnumerator next)
        {
            if (routine != null)
                StopCoroutine(routine);
            routine = StartCoroutine(next);
        }

        private IEnumerator ShowRoutine()
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;

            var start = visibility;
            if (start <= 0f && showDelay > 0f)
            {
                Apply(0f, 0f);
                yield return new WaitForSecondsRealtime(showDelay);
            }

            UIAudio.Play(showSound);
            var stagger = staggerChildren && start <= 0f;
            var total = showDuration;
            if (stagger)
                total = Mathf.Max(total, childStartDelay + (children.Count - 1) * childDelay + childDuration);

            for (var time = 0f; time < total; time += UITween.DeltaTime)
            {
                var progress = Mathf.Clamp01(time / showDuration);
                visibility = Mathf.Lerp(start, 1f, progress);
                Apply(Mathf.Lerp(start, 1f, UITween.OutCubic(progress)), Mathf.LerpUnclamped(start, 1f, UITween.OutBack(progress, overshoot)));
                ApplyChildren(stagger ? time : float.MaxValue);
                yield return null;
            }

            visibility = 1f;
            Apply(1f, 1f);
            ApplyChildren(float.MaxValue);
            routine = null;
        }

        private IEnumerator HideRoutine()
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
            ApplyChildren(float.MaxValue);

            var start = visibility;
            var duration = hideDuration * Mathf.Max(0.2f, start);
            for (var time = 0f; time < duration; time += UITween.DeltaTime)
            {
                var progress = time / duration;
                visibility = start * (1f - progress);
                Apply(start * (1f - UITween.InCubic(progress)), start * (1f - UITween.OutCubic(progress)));
                yield return null;
            }

            visibility = 0f;
            Apply(0f, 0f);
            routine = null;
            isHiding = false;

            var hidden = onHidden;
            onHidden = null;
            gameObject.SetActive(false);
            hidden?.Invoke();
        }

        private void Apply(float alpha, float motion)
        {
            if (GameSettings.ReduceMotion) motion = 1f; // Fade only.
            canvasGroup.alpha = alpha;
            rectTransform.localScale = baseScale * Mathf.LerpUnclamped(fromScale, 1f, motion);
            rectTransform.anchoredPosition = basePosition + fromOffset * (1f - motion);
        }

        private void ApplyChildren(float time)
        {
            for (var i = 0; i < children.Count; i++)
            {
                var child = children[i];
                if (child.rect == null) continue;
                var progress = Mathf.Clamp01((time - childStartDelay - i * childDelay) / childDuration);
                child.group.alpha = UITween.OutCubic(progress);
                child.rect.anchoredPosition = GameSettings.ReduceMotion ? child.basePosition : child.basePosition + childOffset * (1f - UITween.OutBack(progress));
            }
        }
    }
}
