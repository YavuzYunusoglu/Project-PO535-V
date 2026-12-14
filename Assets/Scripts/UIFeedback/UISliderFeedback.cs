using UnityEngine;
using UnityEngine.UI;

namespace UIFeedback
{
    [RequireComponent(typeof(Slider))]
    public class UISliderFeedback : MonoBehaviour
    {
        //------------- Settings -------------\\
        [SerializeField]
        [Min(1)]
        private int ticks = 40;
        [SerializeField]
        private Vector2 pitchRange = new Vector2(0.9f, 1.2f);
        [SerializeField]
        private UISound tickSound = UISound.SliderTick;
        [SerializeField]
        private UISound limitSound = UISound.SliderLimit;

        private Slider slider;
        private int lastStep;
        private bool atLimit;

        //------------- Setup -------------\\
        private void Awake()
        {
            slider = GetComponent<Slider>();
        }

        private void OnEnable()
        {
            lastStep = Step(slider.normalizedValue);
            atLimit = IsLimit(slider.normalizedValue);
            slider.onValueChanged.AddListener(OnValueChanged);
        }

        private void OnDisable()
        {
            slider.onValueChanged.RemoveListener(OnValueChanged);
        }

        //------------- Core Code -------------\\
        private void OnValueChanged(float value)
        {
            if (!slider.IsInteractable()) return;
            var normalized = slider.normalizedValue;
            var step = Step(normalized);
            var limit = IsLimit(normalized);

            if (limit && !atLimit)
                UIAudio.Play(limitSound);
            else if (step != lastStep)
                UIAudio.Play(tickSound, 1f, Mathf.Lerp(pitchRange.x, pitchRange.y, normalized));

            lastStep = step;
            atLimit = limit;
        }

        private int Step(float normalized)
        {
            return Mathf.RoundToInt(normalized * ticks);
        }

        private static bool IsLimit(float normalized)
        {
            return normalized <= 0.0001f || normalized >= 0.9999f;
        }
    }
}
