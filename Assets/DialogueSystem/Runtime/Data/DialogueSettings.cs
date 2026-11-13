using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    public enum PickCountScope
    {
        [Tooltip("Picks (maxPicks / answer limits) reset every time a dialogue starts.")]
        PerDialogueRun,
        [Tooltip("Picks are remembered for the whole play session.")]
        PerSession
    }

    // Global options of the dialogue system. Edit it in Project Settings > Dialogue System.
    [CreateAssetMenu(fileName = "DialogueSettings", menuName = "Dialogue System/Dialogue Settings")]
    public class DialogueSettings : ScriptableObject
    {
        public const string ResourcePath = "DialogueSettings";

        [Header("Typewriter")]
        public bool useTypewriter = true;
        [Min(1)] public float charactersPerSecond = 45f;
        [Tooltip("Extra wait after . , ! ? ; :")]
        [Min(0)] public float punctuationPause = 0.12f;
        [Tooltip("Clicking while typing shows the whole line.")]
        public bool clickCompletesLine = true;

        [Header("Speaker")]
        public bool showSpeakerName = true;
        public bool showPortraits = true;

        [Header("Audio")]
        public bool useBlips = true;
        public AudioClip defaultBlip;
        [Min(1)] public int blipEveryNCharacters = 2;
        public Vector2 blipPitchVariation = new(-0.05f, 0.05f);
        [Range(0, 1)] public float blipVolume = 0.5f;
        public bool useVoiceClips = true;
        [Range(0, 1)] public float voiceVolume = 1f;

        [Header("History Log")]
        public bool enableHistory = true;
        [Min(1)] public int maxHistoryEntries = 100;
        public bool clearHistoryOnDialogueStart;

        [Header("Choices")]
        [Tooltip("Shows the remaining answers of a choice node that has an answer limit.")]
        public bool showAnswersLeft = true;
        public string answersLeftFormat = "Questions left: {0}";
        [Tooltip("Keys 1-9 pick the visible choices.")]
        public bool numberKeysSelectChoices = true;
        public PickCountScope pickCountScope = PickCountScope.PerDialogueRun;

        [Header("Variables")]
        [Tooltip("When off, action nodes are skipped and conditions only see default values.")]
        public bool enableVariables = true;
        [Tooltip("Replaces {variableName} in line texts with the variable value.")]
        public bool interpolateVariables = true;

        [Header("Input")]
        [Tooltip("A full screen blocker stops clicks on the game UI while a dialogue is open.")]
        public bool blockInputBehindDialogue = true;

        [Header("Speakers")]
        public List<SpeakerProfile> speakers = new();

        //------------- Lookup -------------\\
        public SpeakerProfile FindSpeaker(string speakerKey)
        {
            if (string.IsNullOrEmpty(speakerKey)) return null;
            return speakers.Find(s => s != null && string.Equals(s.speakerKey, speakerKey, StringComparison.OrdinalIgnoreCase));
        }

        //------------- Default Instance -------------\\
        private static DialogueSettings defaultSettings;

        // Settings asset from a Resources folder, or a runtime instance with default values.
        public static DialogueSettings Default
        {
            get
            {
                if (defaultSettings != null) return defaultSettings;
                defaultSettings = Resources.Load<DialogueSettings>(ResourcePath);
                if (defaultSettings == null)
                {
                    defaultSettings = CreateInstance<DialogueSettings>();
                    defaultSettings.hideFlags = HideFlags.DontSave;
                }
                return defaultSettings;
            }
        }
    }
}
