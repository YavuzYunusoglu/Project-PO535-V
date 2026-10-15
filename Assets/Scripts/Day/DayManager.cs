using System.Collections.Generic;
using Core;
using Day;
using UnityEngine;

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
}
