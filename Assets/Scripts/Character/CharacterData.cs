using System.Collections.Generic;
using Inspect;
using UnityEngine;

namespace Character
{
    [CreateAssetMenu(fileName = "CharacterData", menuName = "Scriptable Objects/CharacterData")]
    public class CharacterData : ScriptableObject
    {

        public string charName;
        public string surname;
        public string gender;
        public GameObject prefab;
        public bool isDiseased;



        public List<ObservableResult> observableResults = new();
        public List<ValuableResult> valuableResults = new();

        public ValuableResult GetValuableResult(TestData _testName)  // Finds valuable results.
            => valuableResults.Find(r => r.def == _testName);
        
            //=> valuableResults.Find(r => r.def == def);
        public ObservableResult GetObservableResult(TestData testData) // Finds observable results.
            => observableResults.Find(r => r.def == testData);
    }
}
