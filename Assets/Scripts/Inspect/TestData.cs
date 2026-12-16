using System;
using UnityEngine;
using UnityEngine.UI;

namespace Inspect
{
    [CreateAssetMenu(fileName = "TestData", menuName = "Scriptable Objects/TestData")]
    public class TestData : ScriptableObject
    {
        public string testName;
        [Tooltip("Hand test: the result image moves with the character's hand tremor.")]
        public bool animatesHandTremor;
    }

    [Serializable]
    public class ValuableResult
    {
        public TestData def;
        public string result;
    }

    [Serializable]
    public class ObservableResult
    {
        public TestData def;
        public Sprite result;
    }
}