using System;
using UnityEngine;
using UnityEngine.UI;

namespace Inspect
{
    [CreateAssetMenu(fileName = "TestData", menuName = "Scriptable Objects/TestData")]
    public class TestData : ScriptableObject
    {
        public string testName;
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