using System;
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
                GameManager.Instance.characterManager.queueCharacters.Add(currentDayCharacter); // An initialization to prevent conflicts.
            }
        }
        
        
        public void DayOver(DayResults results) // Complete the day
        {
            currentDay.results = results;
            GameManager.Instance.uiManager.ShowDayOverPanel(results); 
        }
        
        public void NextDay() // GO Next Day
        {
            // Check potiontal bugs
            if (GameManager.Instance.characterManager.currentCharacter != null)
            {
                print("There is a character didn't inspected yet!");
                return;
            }

            if (days.Count <= 0 && days.LastOrDefault() == currentDay)
            {
                print("This is the end! or there is a bug maybe?????");
                return;
            }
            
            // Then go
            
            var index = GetDayIndex(currentDay);

            try
            {
                currentDay = days[index + 1];
                if (currentDay.isFinalDay)
                {
                    // No characters on the last day, only the radio. Day events are not fired.
                    GameManager.Instance.StartFinalDay();
                    return;
                }
                FillTheQueue();
                GameManager.Instance.NextDay();
            }
            catch(Exception exception)
            {
                print(exception);
                print("There is no day more. is it??");
                return;
            }
            
            
        }

        public int GetDayIndex(DayData day)
        {
            return days.FindIndex(x=> x.dayNumber == currentDay.dayNumber);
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
            return GameManager.Instance.characterManager.quarantinedCharacters.Count(c => c != null && c.isDiseased);
        }

        // Good end: at least half of all diseased people were let in.
        public bool IsGoodEnding()
        {
            if (endingOverride.HasValue) return endingOverride.Value;
            return DiseasedLetInCount() * 2 >= TotalDiseasedCount();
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
