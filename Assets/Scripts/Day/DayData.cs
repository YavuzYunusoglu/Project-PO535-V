using System.Collections.Generic;
using Character;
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
        public DayResults results;
        [Tooltip("Radio channels of the day (e.g. government + pirate). Each must have a different frequency.")]
        public List<RadioData> radioChannels = new();

        [Header("Final Day")]
        [Tooltip("Last day of the story: no characters, only the ending broadcast on the radio. " +
                 "Clicking the door asks for confirmation (no way back) and shows the ending screen.")]
        public bool isFinalDay;
        [Tooltip("Final day only. Played when the player let at least half of all diseased people in.")]
        public RadioData goodEndingRadio;
        [Tooltip("Final day only. Played when the player let less than half of all diseased people in.")]
        public RadioData badEndingRadio;
    }
}
