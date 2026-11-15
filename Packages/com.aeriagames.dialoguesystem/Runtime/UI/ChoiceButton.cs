using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DialogueSystem
{
    // One choice in the dialogue box.
    [RequireComponent(typeof(Button))]
    public class ChoiceButton : MonoBehaviour
    {
        [SerializeField]
        private Button button;
        [SerializeField]
        private TMP_Text label;
        [SerializeField]
        private Color exitTextColor = new(0.75f, 0.75f, 0.75f);

        private Color normalTextColor = Color.white;
        private bool colorCached;

        public void Setup(DialogueChoice choice, int number, bool showNumber, Action<DialogueChoice> onClick)
        {
            if (button == null) button = GetComponent<Button>();
            if (label == null) label = GetComponentInChildren<TMP_Text>();
            if (!colorCached)
            {
                normalTextColor = label.color;
                colorCached = true;
            }

            label.text = showNumber ? $"{number}. {choice.text}" : choice.text;
            label.color = choice.isExit ? exitTextColor : normalTextColor;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick(choice));
        }
    }
}
