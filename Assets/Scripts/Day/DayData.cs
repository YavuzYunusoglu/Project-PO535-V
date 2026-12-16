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
    }
}
