using System;
using System.Collections.Generic;
using UnityEngine;

namespace RadioSystem
{
    public enum RadioChannelType
    {
        Government,
        Pirate
    }

    [CreateAssetMenu(fileName = "RadioData", menuName = "Scriptable Objects/RadioData")]
    public class RadioData : ScriptableObject
    {
        [Header("Channel")]
        public RadioChannelType channelType;

        [Header("Frequency")]
        [Tooltip("Correct frequency of the broadcast (MHz). Must be within RadioManager's min/max range.")]
        public float frequency = 98.6f;

        [Header("Transcript")]
        [Tooltip("Broadcast sentences, shown one by one. Progress only while the player is tuned in.")]
        [TextArea(2, 6)] public List<string> lines = new();

        [Tooltip("Extra lines played after the transcript, depending on earlier decisions. " +
                 "Every branch whose condition is true is added, one after another in list order. " +
                 "Order doesn't decide which one plays, so a broadcast can react to several decisions at once.")]
        public List<RadioLineBranch> conditionalLines = new();

        [Tooltip("Reading time per character (seconds).")]
        public float secondsPerCharacter = 0.06f;

        [Tooltip("Minimum time a line stays on screen (seconds).")]
        public float minLineDuration = 2f;

        [Tooltip("Start over from the first line after the last one.")]
        public bool loop = true;

        [Header("Audio")]
        [Tooltip("Looping mumble / 'bla bla' voice clip. Mixed with static depending on signal strength.")]
        public AudioClip mumble;
    }

    // Lines added to a broadcast when the player's earlier decisions match.
    [Serializable]
    public class RadioLineBranch
    {
        [Tooltip("Dialogue expression over the characters' story keys: \"none\", \"quarantined\" or \"released\". " +
                 "e.g. walter == \"released\" && sophia == \"quarantined\". Empty = always.")]
        public string condition;
        [TextArea(2, 6)] public List<string> lines = new();
    }
}
