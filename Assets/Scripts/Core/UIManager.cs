using Inspect;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Image = UnityEngine.UI.Image;

namespace Core
{
    public class UIManager : MonoBehaviour
    {
        
        //------------- Observable Refs -------------\\
        [Header("Observable UI Referances")]
        public Image observableImage;
        
        //------------- Valuable Refs -------------\\
        [Header("Valuable UI Referances")]
        public GameObject valuablePanel;
        public TextMeshProUGUI valuableHeader;
        public TextMeshProUGUI valuableDescription;
        
        
        //------------- Rule Refs -------------\\
        [Header("Rules UI Referances")] 
        public GameObject ruleView; 
        public GameObject ruleContentPrefab;
        
        //------------- Character Refs -------------\\
        [Header("CharacterInfo UI Referances")] 
        public TextMeshProUGUI characterInfo;
        
        //------------- Day Over Refs -------------\\
        [Header("Day Over UI Referances")] 
        public GameObject dayOverPanel;
        public TextMeshProUGUI dayOverHeader;
        public TextMeshProUGUI dayOverDescription;
        
        
        
        //------------- Events Setup -------------\\
        private void OnEnable()
        {
            EventManager.Instance.onGameStarted += ShowRules;
        }



        private void OnDisable()
        {
            EventManager.Instance.onGameStarted -= ShowRules;
        }
        
        //------------- Core Code -------------\\

        public void ShowDayOverPanel()
        {
            dayOverPanel.SetActive(true);
            dayOverHeader.text = $"Day {GameManager.Instance.dayManager.currentDay.dayNumber} Over";
            var cr = GameManager.Instance.characterManager;
            dayOverDescription.text = $"You let {cr.diseasedQuarantined} diseased people in\n" +
                                      $"You let {cr.undiseasedQuarantined} people who weren't diseased inside" +
                                      $"\nYou didn't let the {cr.diseasedReleased} diseased people in" +
                                      $"\nYou didn't let the {cr.undiseasedReleased} people who weren't diseased in";
        }

        public void ShowCharacterInformations()
        {
            var cc = GameManager.Instance.characterManager.currentCharacter;
            characterInfo.text =
                $"Name: {cc.charName}" +
                $"\nSurname: {cc.surname}" +
                $"\nGender: {cc.gender}";
        }
        
        
        private void ShowRules()
        {
            foreach (var rule in GameManager.Instance.dayManager.currentDay.rules) // Loop for get rule datas.
            {
                var content = GameObject.Instantiate(ruleContentPrefab, ruleView.GetComponent<ScrollRect>().content); // Create the rule content panel.
                content.transform.GetChild(0).GetComponent<TextMeshProUGUI>().text = rule.ruleName; // Set rule name.
                content.transform.GetChild(1).GetComponent<TextMeshProUGUI>().text = rule.description; // Set rule description.
            }
        }
        
        
        public void OnObservableTestRequested(ObservableResult result)
        {
            observableImage.gameObject.SetActive(true);
            observableImage.sprite = result.result;
        }
        
        public void OnValuableTestRequested(ValuableResult result)
        {
            valuablePanel.SetActive(true);
            valuableHeader.text = result.def.testName;
            valuableDescription.text = result.result;
        }
        

        public void OnCloseValuableTestRequested()
        {
            valuablePanel.gameObject.SetActive(false);
        }
        
        
        public void OnCloseObservableTestRequested()
        {
            observableImage.gameObject.SetActive(false);
        }
    }
}