using System.Collections.Generic;
using System.Linq;
using Core;
using UnityEngine;

namespace Day
{
    public class DayManager : MonoBehaviour
    {
        public List<DayData> days;
        public DayData currentDay;
        // Dev console only. Forces the ending, null = earned by the player.
        public bool? endingOverride;


        public void Init()
        {
            if (currentDay == null) currentDay = days[0]; // Dev console can pick another day before the door.
            FillTheQueue();
        }

        private void FillTheQueue()
        {
            foreach (var currentDayCharacter in currentDay.characters)
            {
                if (currentDayCharacter == null) continue;
                GameManager.Instance.characterManager.queueCharacters.Add(currentDayCharacter); // An initialization to prevent conflicts.
            }
        }


        public void DayOver() // Complete the day
        {
            GameManager.Instance.EndShift();
        }

        // Moves to the next day, false when there is none. Called inside the shift end fade.
        public bool AdvanceDay()
        {
            if (GameManager.Instance.story.IsFull && !currentDay.isFinalDay)
            {
                currentDay = days.Find(day => day != null && day.isFinalDay);
                return currentDay != null;
            }
            var index = days.IndexOf(currentDay);
            if (index < 0 || index + 1 >= days.Count) return false;
            currentDay = days[index + 1];
            return true;
        }

        //------------- Ending -------------\\
        // Diseased people of every day in the game.
        public int TotalDiseasedCount()
        {
            return days.Sum(day => day.characters.Count(c => c != null && c.isDiseased));
        }

        // Diseased people the player let in (quarantined).
        public int DiseasedLetInCount()
        {
            return GameManager.Instance.story.DiseasedLetInCount();
        }

        // Good end: more than half of all diseased people were let in (7 of 12).
        public bool IsGoodEnding()
        {
            if (endingOverride.HasValue) return endingOverride.Value;
            return DiseasedLetInCount() * 2 > TotalDiseasedCount();
        }
    }
}
