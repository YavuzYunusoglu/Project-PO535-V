using System;
using System.Collections.Generic;
using GameOptions;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UIFeedback
{
    public class UIAudio : MonoBehaviour
    {
        [Serializable]
        private class Entry
        {
            public UISound sound;
            public AudioClip[] clips;
            [Range(0f, 1f)]
            public float volume = 0.7f;
            [Range(0f, 0.3f)]
            public float pitchVariation = 0.04f;
            [Min(0f)]
            public float cooldown = 0.04f;
            [Tooltip("0 plays the whole clip. Longer clips fade out at this length.")]
            [Min(0f)]
            public float maxDuration;
        }

        private struct Voice
        {
            public AudioSource source;
            public float volume;
            public float fadeStart;
            public float stopTime;
        }

        //------------- Refs -------------\\
        public static UIAudio Instance { get; private set; }

        [SerializeField]
        [Range(0f, 1f)]
        private float masterVolume = 1f;
        [SerializeField]
        [Min(1)]
        private int voices = 8;
        [SerializeField]
        [Min(0.01f)]
        private float fadeOutDuration = 0.06f;
        [SerializeField]
        private List<Entry> entries = new List<Entry>();

        private readonly Dictionary<UISound, Entry> lookup = new Dictionary<UISound, Entry>();
        private readonly Dictionary<UISound, float> lastPlayTimes = new Dictionary<UISound, float>();
        private readonly Dictionary<UISound, int> lastClipIndexes = new Dictionary<UISound, int>();
        private Voice[] voicePool;
        private int nextVoice;

        //------------- Setup -------------\\
        private void Awake()
        {
            CreateVoices();
            BuildLookup();
        }

        private void CreateVoices()
        {
            voicePool = new Voice[voices];
            for (var i = 0; i < voices; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                voicePool[i] = new Voice { source = source, stopTime = float.MaxValue, fadeStart = float.MaxValue };
            }
        }

        private void OnEnable()
        {
            Instance = this;
        }

        private void OnDisable()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnValidate()
        {
            BuildLookup();
        }

        private void Update()
        {
            if (voicePool == null) return;
            var now = Time.unscaledTime;
            for (var i = 0; i < voicePool.Length; i++)
            {
                ref var voice = ref voicePool[i];
                if (!voice.source.isPlaying || now < voice.fadeStart) continue;
                if (now >= voice.stopTime)
                {
                    voice.source.Stop();
                    voice.fadeStart = voice.stopTime = float.MaxValue;
                    continue;
                }
                voice.source.volume = voice.volume * (1f - (now - voice.fadeStart) / (voice.stopTime - voice.fadeStart));
            }
        }

        //------------- Core Code -------------\\
        public static void Play(UISound sound, float volumeScale = 1f, float pitch = 1f)
        {
            if (sound == UISound.None || Instance == null) return;
            Instance.PlaySound(sound, volumeScale, pitch);
        }

        private void PlaySound(UISound sound, float volumeScale, float pitch)
        {
            if (!lookup.TryGetValue(sound, out var entry) || entry.clips == null || entry.clips.Length == 0) return;
            // A script reload in play mode clears the pool (the AudioSources stay and are left unused).
            if (voicePool == null) CreateVoices();

            var now = Time.unscaledTime;
            if (lastPlayTimes.TryGetValue(sound, out var lastTime) && now - lastTime < entry.cooldown) return;
            lastPlayTimes[sound] = now;

            var clip = PickClip(sound, entry.clips);
            if (clip == null) return;

            ref var voice = ref voicePool[nextVoice];
            nextVoice = (nextVoice + 1) % voicePool.Length;

            var finalPitch = pitch * (1f + Random.Range(-entry.pitchVariation, entry.pitchVariation));
            voice.volume = entry.volume * volumeScale * masterVolume * GameSettings.UIVolume;
            voice.source.Stop();
            voice.source.clip = clip;
            voice.source.pitch = finalPitch;
            voice.source.volume = voice.volume;
            voice.source.Play();

            var length = clip.length / Mathf.Max(0.01f, Mathf.Abs(finalPitch));
            if (entry.maxDuration > 0f && length > entry.maxDuration)
            {
                voice.stopTime = now + entry.maxDuration;
                voice.fadeStart = voice.stopTime - Mathf.Min(fadeOutDuration, entry.maxDuration);
            }
            else
            {
                voice.fadeStart = voice.stopTime = float.MaxValue;
            }
        }

        private AudioClip PickClip(UISound sound, AudioClip[] clips)
        {
            if (clips.Length == 1) return clips[0];

            lastClipIndexes.TryGetValue(sound, out var lastIndex);
            var index = Random.Range(0, clips.Length - 1);
            if (index >= lastIndex) index++;
            lastClipIndexes[sound] = index;
            return clips[index];
        }

        private void BuildLookup()
        {
            lookup.Clear();
            foreach (var entry in entries)
            {
                if (entry != null && entry.sound != UISound.None)
                    lookup[entry.sound] = entry;
            }
        }
    }
}
