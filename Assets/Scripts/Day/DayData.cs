using System;
using System.Collections.Generic;
using Character;
using Inspect;
using RadioSystem;
using UnityEngine;

namespace Day
{
    [CreateAssetMenu(fileName = "DayData", menuName = "Scriptable Objects/DayData")]
    public class DayData : ScriptableObject
    {
        public List<CharacterData> characters;
        public int dayNumber;
        public List<Rule> rules;
        [Tooltip("Tests that can't be run this day (e.g. a broken device). Their choices show but can't be picked.")]
        public List<TestData> disabledTests = new();
        [Tooltip("Radio channels of the day (e.g. government + pirate). Each must have a different frequency.")]
        public List<RadioData> radioChannels = new();
        [Tooltip("Channels added only when their condition is true, checked when the radio is opened. " +
                 "Frequencies must differ from the other channels of the day.")]
        public List<ConditionalRadio> conditionalChannels = new();

        [Header("Final Day")]
        [Tooltip("Last day of the story: no characters, only the ending broadcast on the radio. " +
                 "Clicking the door asks for confirmation (Yes shows the ending screen, No stays home).")]
        public bool isFinalDay;
        [Tooltip("Final day only. Played when the player let more than half of all diseased people in.")]
        public RadioData goodEndingRadio;
        [Tooltip("Final day only. Played when the player let half or less of all diseased people in.")]
        public RadioData badEndingRadio;
    }

    // A radio channel that depends on earlier decisions.
    [Serializable]
    public class ConditionalRadio
    {
        [Tooltip("Dialogue expression over the characters' story keys: \"none\", \"quarantined\" or \"released\". " +
                 "e.g. walter == \"released\" && sophia == \"quarantined\". Empty = always.")]
        public string condition;
        public RadioData radio;
    }
}
