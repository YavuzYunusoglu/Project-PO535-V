using GameOptions;
using UnityEngine;
using UnityEngine.UI;

namespace UIFeedback
{
    public class UIBob : MonoBehaviour
    {
        //------------- Settings -------------\\
        [SerializeField]
        private Vector2 amplitude = new Vector2(0f, 6f);
        [SerializeField]
        private float speed = 5f;
        [SerializeField]
        [Range(0f, 1f)]
        private float minAlpha = 0.55f;

        private RectTransform rectTransform;
        private Graphic graphic;
        private Vector2 basePosition;
        private float time;

        //------------- Setup -------------\\
        private void Awake()
        {
            rectTransform = (RectTransform)transform;
            graphic = GetComponent<Graphic>();
        }

        private void OnEnable()
        {
            basePosition = rectTransform.anchoredPosition;
            time = 0f;
        }

        private void OnDisable()
        {
            rectTransform.anchoredPosition = basePosition;
            if (graphic != null) graphic.canvasRenderer.SetAlpha(1f);
        }

        private void Update()
        {
            if (GameSettings.ReduceMotion)
            {
                rectTransform.anchoredPosition = basePosition;
                if (graphic != null) graphic.canvasRenderer.SetAlpha(1f);
                return;
            }

            time += UITween.DeltaTime;
            var wave = Mathf.Sin(time * speed);
            rectTransform.anchoredPosition = basePosition + amplitude * wave;
            if (graphic != null)
                graphic.canvasRenderer.SetAlpha(Mathf.Lerp(minAlpha, 1f, wave * 0.5f + 0.5f));
        }
    }
}
