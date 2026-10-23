using System.Collections.Generic;
using Core;
using UnityEngine;

namespace Day
{
    public class DayManager : MonoBehaviour
    {
        public List<DayData> days;
        public DayData currentDay;


        public void Init()
        {
            currentDay = days[0]; 
            foreach (var currentDayCharacter in currentDay.characters)
            {
                GameManager.Instance.characterManager.queueCharacters.Add(currentDayCharacter);
            }
        }

        public void NextDay()
        {
            if (currentDay.characters.Count != 0)
            {
                print("There is a character didn't inspected yet!");
                return;
            }
        
        }
    }

    public class DayResults
    {
        public int diseasedQuarantined { get ; private set; }
        public int undiseasedQuarantined { get ; private set; }
        public int diseasedReleased { get ; private set; }
        public int undiseasedReleased { get ; private set; }

        public DayResults(int _diseasedQuarantined, int _undiseasedQuarantined, int _diseasedReleased, int _undiseasedReleased)
        {
                diseasedQuarantined = _diseasedQuarantined;
                undiseasedQuarantined = _undiseasedQuarantined;
                diseasedReleased = _diseasedReleased;
                undiseasedReleased = _undiseasedReleased;
        }
    }
}
