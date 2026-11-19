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
        public RadioData radioData;
    }
}
