using System;
using UnityEngine;

namespace Inspect
{
    public enum HandTremor
    {
        None,   // Only the natural sway every hand has.
        Mild,   // Faster, light shake.
        Severe  // Strong, wide shake (Alzheimer / Parkinson like).
    }

    [Serializable]
    public class TremorProfile
    {
        [Tooltip("Shakes per second.")]
        public float frequency = 6f;
        [Tooltip("Max position offset in UI units.")]
        public float positionAmplitude = 4f;
        [Tooltip("Max rotation in degrees.")]
        public float rotationAmplitude = 1f;
        [Tooltip("0 = perfectly regular, 1 = very irregular shake.")]
        [Range(0f, 1f)]
        public float irregularity = 0.4f;
    }

    // Moves the hand test image: a slow natural sway for everyone, plus a tremor layer when the character has one.
    public class HandTremorAnimator : MonoBehaviour
    {
        //------------- Refs -------------\\
        [Tooltip("What moves. Empty uses this object's RectTransform.")]
        [SerializeField]
        private RectTransform target;

        //------------- Profiles -------------\\
        [Header("Natural sway (always on)")]
        [SerializeField]
        private TremorProfile naturalSway = new() { frequency = 0.35f, positionAmplitude = 6f, rotationAmplitude = 1.2f, irregularity = 0.6f };

        [Header("Tremor layers")]
        [SerializeField]
        private TremorProfile mildTremor = new() { frequency = 9f, positionAmplitude = 2.5f, rotationAmplitude = 0.6f, irregularity = 0.35f };
        [SerializeField]
        private TremorProfile severeTremor = new() { frequency = 5f, positionAmplitude = 9f, rotationAmplitude = 3f, irregularity = 0.5f };

        [Tooltip("Seconds to blend in / out when starting or stopping.")]
        [SerializeField]
        private float fadeDuration = 0.25f;

        private Vector2 basePosition;
        private float baseRotation;
        private bool hasBasePose;

        private TremorProfile activeTremor;
        private float weight;      // 0..1 fade of the whole motion.
        private bool playing;
        private float swayPhase;
        private float tremorPhase;
        private float seed;

        public bool IsPlaying => playing;

        private void Awake()
        {
            if (target == null) target = transform as RectTransform;
        }

        //------------- Core Code -------------\\

        public void Play(HandTremor tremor)
        {
            if (target == null) return;
            if (!hasBasePose) CaptureBasePose();

            activeTremor = tremor switch
            {
                HandTremor.Mild => mildTremor,
                HandTremor.Severe => severeTremor,
                _ => null
            };
            seed = UnityEngine.Random.Range(0f, 100f); // Every examination looks a bit different.
            playing = true;
            enabled = true;
        }

        public void Stop()
        {
            playing = false; // Update fades out and restores the base pose.
        }

        private void CaptureBasePose()
        {
            basePosition = target.anchoredPosition;
            baseRotation = target.localEulerAngles.z;
            hasBasePose = true;
        }

        private void Update()
        {
            if (!hasBasePose) return;

            // Unscaled so the motion keeps going while dialogue or menus pause time.
            var dt = Time.unscaledDeltaTime;
            var fadeStep = fadeDuration > 0f ? dt / fadeDuration : 1f;
            weight = Mathf.MoveTowards(weight, playing ? 1f : 0f, fadeStep);

            if (weight <= 0f && !playing)
            {
                target.anchoredPosition = basePosition;
                target.localEulerAngles = new Vector3(0f, 0f, baseRotation);
                hasBasePose = false; // Recapture next time in case the layout moved.
                enabled = false;
                return;
            }

            var offset = Sample(naturalSway, ref swayPhase, dt, seed, out var rotation);
            if (activeTremor != null)
            {
                offset += Sample(activeTremor, ref tremorPhase, dt, seed + 37f, out var tremorRotation);
                rotation += tremorRotation;
            }

            target.anchoredPosition = basePosition + offset * weight;
            target.localEulerAngles = new Vector3(0f, 0f, baseRotation + rotation * weight);
        }

        // Sine wave with noise on speed and strength, so it reads as a living hand instead of a metronome.
        private static Vector2 Sample(TremorProfile p, ref float phase, float dt, float seed, out float rotation)
        {
            var t = Time.unscaledTime;
            var speedNoise = Mathf.PerlinNoise(seed, t * 0.7f) * 2f - 1f;
            phase += dt * p.frequency * Mathf.PI * 2f * (1f + speedNoise * p.irregularity);

            var strength = Mathf.Lerp(1f, Mathf.PerlinNoise(seed + 11f, t * 0.5f) * 1.6f, p.irregularity);

            var x = Mathf.Sin(phase);
            var y = Mathf.Sin(phase * 0.83f + 1.7f) * 0.6f; // Different ratio so it draws a loose loop, not a line.
            rotation = Mathf.Sin(phase + 0.9f) * p.rotationAmplitude * strength;
            return new Vector2(x, y) * (p.positionAmplitude * strength);
        }
    }
}
