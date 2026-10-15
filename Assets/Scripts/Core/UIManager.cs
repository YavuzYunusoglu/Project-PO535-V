using Inspect;
using UnityEngine;
using UnityEngine.UI;

namespace Core
{
    public class UIManager : MonoBehaviour
    {
        public Image observableImage;
        public void OnTestRequested(ObservableResult result)
        {
            print(("SELAM"));
            GameManager.Instance.uiManager.observableImage.sprite = result.result;
        }

        public void OnCloseTestRequested(TestType type)
        {
            if (type == TestType.EyeTest)
            {
                GameManager.Instance.characterManager.characters[0].EyeTestObject.SetActive(false);
            }
        }
    }
}