using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    [Serializable]
    public class SpeakerPortrait
    {
        public string emotion;
        public Sprite sprite;
    }

    // Presentation data of a speaker. Matched with the 'speaker' field of line nodes.
    [CreateAssetMenu(fileName = "SpeakerProfile", menuName = "Dialogue System/Speaker Profile")]
    public class SpeakerProfile : ScriptableObject
    {
        [Tooltip("Must match the 'speaker' text in the JSON (e.g. Muhafız).")]
        public string speakerKey;
        [Tooltip("Name shown in the dialogue box. Empty uses the speaker key.")]
        public string displayName;
        public Color nameColor = Color.white;

        [Header("Portraits")]
        public Sprite defaultPortrait;
        public List<SpeakerPortrait> portraits = new();

        [Header("Voice Blip")]
        [Tooltip("Overrides the default blip sound of the Dialogue Settings.")]
        public AudioClip blipClip;
        [Range(0.5f, 2f)]
        public float blipPitch = 1f;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? speakerKey : displayName;

        // Portrait of the emotion, falls back to the default portrait.
        public Sprite GetPortrait(string emotion)
        {
            if (!string.IsNullOrEmpty(emotion))
            {
                var match = portraits.Find(p => string.Equals(p.emotion, emotion, StringComparison.OrdinalIgnoreCase));
                if (match != null && match.sprite != null)
                    return match.sprite;
            }
            return defaultPortrait;
        }
    }
}
