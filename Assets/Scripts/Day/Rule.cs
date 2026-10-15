using UnityEngine;

namespace Day
{
    [CreateAssetMenu(fileName = "Rule", menuName = "Scriptable Objects/Rule")]
    public class Rule : ScriptableObject
    {
        public string ruleName;
        public string description;
    }
}
