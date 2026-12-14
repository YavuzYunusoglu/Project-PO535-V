using UIFeedback;
using System.Text;
using Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RadioSystem
{
    public class RadioManager : MonoBehaviour
    {
        //------------- Refs -------------\\
        [Header("UI")]
        [SerializeField] private GameObject radioLayout;
        [SerializeField] private Slider frequencySlider;
        [SerializeField] private TextMeshProUGUI frequencyText;
        [SerializeField] private TextMeshProUGUI transcriptText;

        [Header("Audio")]
        [SerializeField] private AudioSource staticSource;
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("Looping static clip. If empty, a noise clip is generated at runtime.")]
        [SerializeField] private AudioClip staticClip;
        [SerializeField, Range(0f, 1f)] private float staticMaxVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float staticMinVolume = 0.04f;
        [SerializeField, Range(0f, 1f)] private float voiceMaxVolume = 0.9f;

        [Header("Tuning")]
        [SerializeField] private float minFrequency = 88f;
        [SerializeField] private float maxFrequency = 108f;
        [Tooltip("Distance (MHz) at which the signal starts to be heard.")]
        [SerializeField] private float signalRange = 3f;
        [Tooltip("Distance (MHz) at which the radio locks onto the frequency. Transcript starts after the lock finishes.")]
        [SerializeField] private float lockTolerance = 0.15f;
        [Tooltip("How fast the signal follows the bar. Higher = snappier.")]
        [SerializeField] private float signalSmoothing = 6f;
        [Tooltip("How fast the slider snaps to the exact frequency once locked.")]
        [SerializeField] private float lockSnapSpeed = 5f;
        [Tooltip("How fast the static fades out once locked.")]
        [SerializeField] private float staticFadeSpeed = 1.5f;

        [Header("Garble")]
        [SerializeField] private string garbleChars = "#@%&$*!?/\\|~^=+";
        [SerializeField] private float garbleRefreshInterval = 0.07f;

        //------------- State -------------\\
        private RadioData data;
        private float currentFrequency;
        private float signal;          // Smoothed 0..1
        private int lineIndex;
        private float lineTimer;
        private bool finished;
        private bool locked;           // Correct frequency found, slider can't move anymore.
        private float lockBlend;       // 0..1, fades static out after lock

        private float garbleTimer;
        private readonly StringBuilder builder = new();
        private AudioLowPassFilter voiceLowPass;

        public bool IsOpen => radioLayout != null && radioLayout.activeSelf;
        public bool IsTuned => data != null && Mathf.Abs(currentFrequency - data.frequency) <= lockTolerance;
        // Snapped to the exact frequency and static is gone -> broadcast can play.
        private bool LockComplete => locked && Mathf.Approximately(currentFrequency, data.frequency) && lockBlend >= 1f;


        //------------- Events Setup -------------\\
        private void OnEnable()
        {
            if (frequencySlider != null) frequencySlider.onValueChanged.AddListener(OnFrequencyChanged);
            if (CoreEventManager.Instance == null) return;
            CoreEventManager.Instance.onGameStarted += LoadCurrentDay;
            CoreEventManager.Instance.onSkippedDay += LoadCurrentDay;
        }

        private void OnDisable()
        {
            if (frequencySlider != null) frequencySlider.onValueChanged.RemoveListener(OnFrequencyChanged);
            if (CoreEventManager.Instance == null) return;
            CoreEventManager.Instance.onGameStarted -= LoadCurrentDay;
            CoreEventManager.Instance.onSkippedDay -= LoadCurrentDay;
        }

        private void Awake()
        {
            if (staticClip == null) staticClip = CreateNoiseClip();
            if (frequencySlider != null)
            {
                frequencySlider.wholeNumbers = false;
                frequencySlider.minValue = minFrequency;
                frequencySlider.maxValue = maxFrequency;
            }
            if (voiceSource != null)
            {
                voiceLowPass = voiceSource.GetComponent<AudioLowPassFilter>();
                if (voiceLowPass == null) voiceLowPass = voiceSource.gameObject.AddComponent<AudioLowPassFilter>();
            }
            if (transcriptText != null) transcriptText.richText = false; // Garble chars must not be parsed as tags.
            if (radioLayout != null) radioLayout.SetActive(false);
        }


        //------------- Core -------------\\
        public void OpenRadio()
        {
            var dayRadio = GetDayRadio();
            if (dayRadio != data) Load(dayRadio);

            UIPanelAnimator.ShowPanel(radioLayout);
            StartAudio();
            Refresh(true);
        }

        public void CloseRadio()
        {
            UIPanelAnimator.HidePanel(radioLayout);
            StopAudio();
        }

        public void ToggleRadio()
        {
            if (IsOpen) CloseRadio();
            else OpenRadio();
        }

        private void LoadCurrentDay()
        {
            // Same broadcast (e.g. listened before the door was clicked) -> keep progress.
            var dayRadio = GetDayRadio();
            if (dayRadio == data) return;

            Load(dayRadio);
            if (IsOpen) StartAudio();
        }

        // Radio can be used before the day starts (currentDay is set on door click), so fall back to the first day.
        private RadioData GetDayRadio()
        {
            var dayManager = GameManager.Instance.dayManager;
            var day = dayManager.currentDay;
            if (day == null && dayManager.days.Count > 0) day = dayManager.days[0];
            return day != null ? day.radioData : null;
        }

        private void Load(RadioData radioData)
        {
            data = radioData;
            lineIndex = 0;
            lineTimer = 0f;
            finished = data == null || data.lines.Count == 0;
            signal = 0f;
            locked = false;
            lockBlend = 0f;
            if (frequencySlider != null) frequencySlider.interactable = true;

            // Start the bar somewhere away from the answer.
            if (frequencySlider != null)
            {
                var range = maxFrequency - minFrequency;
                var value = Random.Range(minFrequency, maxFrequency);
                if (data != null && Mathf.Abs(value - data.frequency) < range * 0.25f)
                    value = minFrequency + Mathf.Repeat(data.frequency - minFrequency + range * 0.5f, range);
                frequencySlider.SetValueWithoutNotify(value);
                OnFrequencyChanged(value);
            }
        }

        private void Update()
        {
            if (!IsOpen) return;

            var target = TargetSignal();
            signal = Mathf.Lerp(signal, target, 1f - Mathf.Exp(-signalSmoothing * Time.deltaTime));

            if (locked)
            {
                SnapToFrequency();
                lockBlend = Mathf.MoveTowards(lockBlend, 1f, staticFadeSpeed * Time.deltaTime);
            }

            AdvanceTranscript();
            UpdateAudio();
            Refresh(false);
        }

        private float TargetSignal()
        {
            if (data == null) return 0f;
            var distance = Mathf.Abs(currentFrequency - data.frequency);
            if (distance <= lockTolerance) return 1f;
            return 1f - Mathf.Clamp01((distance - lockTolerance) / (signalRange - lockTolerance));
        }

        private void AdvanceTranscript()
        {
            if (finished || !LockComplete) return;

            lineTimer += Time.deltaTime;
            if (lineTimer < LineDuration(data.lines[lineIndex])) return;

            lineTimer = 0f;
            lineIndex++;
            if (lineIndex < data.lines.Count) return;

            if (data.loop) lineIndex = 0;
            else
            {
                lineIndex = data.lines.Count - 1;
                finished = true;
                if (voiceSource != null) voiceSource.Stop();
            }
        }

        private float LineDuration(string line)
        {
            return Mathf.Max(data.minLineDuration, line.Length * data.secondsPerCharacter);
        }

        private void OnFrequencyChanged(float value)
        {
            SetFrequency(value);
            if (!locked && IsTuned) Lock();
        }

        private void SetFrequency(float value)
        {
            currentFrequency = value;
            if (frequencyText != null) frequencyText.text = $"{currentFrequency:0.0} MHz";
        }

        private void Lock()
        {
            locked = true;
            if (IsOpen) UIAudio.Play(UISound.Confirm);
            if (frequencySlider != null) frequencySlider.interactable = false; // Also cancels the current drag.
        }

        private void SnapToFrequency()
        {
            var value = Mathf.Lerp(currentFrequency, data.frequency, 1f - Mathf.Exp(-lockSnapSpeed * Time.deltaTime));
            if (Mathf.Abs(value - data.frequency) < 0.001f) value = data.frequency;
            if (frequencySlider != null) frequencySlider.SetValueWithoutNotify(value);
            SetFrequency(value);
        }


        //------------- Transcript -------------\\
        private void Refresh(bool force)
        {
            if (transcriptText == null) return;

            garbleTimer -= Time.deltaTime;
            if (!force && garbleTimer > 0f) return;
            garbleTimer = garbleRefreshInterval;

            if (data == null || data.lines.Count == 0)
            {
                transcriptText.text = string.Empty;
                return;
            }

            transcriptText.text = Garble(data.lines[lineIndex], signal, lineIndex);
        }

        // Each char gets a fixed reveal threshold, so letters appear one by one as the signal gets clearer.
        private string Garble(string line, float clarity, int seed)
        {
            if (clarity >= 0.999f) return line;

            builder.Clear();
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (char.IsWhiteSpace(c) || Threshold(i, seed) < clarity) builder.Append(c);
                else builder.Append(garbleChars[Random.Range(0, garbleChars.Length)]);
            }
            return builder.ToString();
        }

        private static float Threshold(int index, int seed)
        {
            unchecked
            {
                var h = (uint)(index * 73856093) ^ (uint)(seed * 19349663 + 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFF) / 65535f * 0.98f; // Keep below 1 so full signal always reveals everything.
            }
        }


        //------------- Audio -------------\\
        private void StartAudio()
        {
            if (staticSource != null)
            {
                staticSource.clip = staticClip;
                staticSource.loop = true;
                if (!staticSource.isPlaying) staticSource.Play();
            }

            if (voiceSource == null) return;
            voiceSource.Stop();
            voiceSource.clip = data != null ? data.mumble : null;
            voiceSource.loop = true;
            if (voiceSource.clip != null && !finished) voiceSource.Play();
            UpdateAudio();
        }

        private void StopAudio()
        {
            if (staticSource != null) staticSource.Stop();
            if (voiceSource != null) voiceSource.Stop();
        }

        private void UpdateAudio()
        {
            // Smoothstep for a soft "catch" when getting close.
            var s = signal * signal * (3f - 2f * signal);

            if (staticSource != null)
                staticSource.volume = Mathf.Lerp(Mathf.Lerp(staticMaxVolume, staticMinVolume, s), 0f, lockBlend);

            if (voiceSource != null)
            {
                voiceSource.volume = voiceMaxVolume * s;
                if (voiceLowPass != null) voiceLowPass.cutoffFrequency = Mathf.Lerp(600f, 22000f, s * s);
            }
        }

        private static AudioClip CreateNoiseClip()
        {
            const int sampleRate = 44100;
            var samples = new float[sampleRate * 2];
            var brown = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var white = Random.value * 2f - 1f;
                brown = Mathf.Clamp(brown + white * 0.02f, -1f, 1f) * 0.998f;
                samples[i] = white * 0.35f + brown * 0.65f; // Hiss + rumble
            }

            var clip = AudioClip.Create("RadioStatic", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
