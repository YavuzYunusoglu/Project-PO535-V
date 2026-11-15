using Day;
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
        [SerializeField]
        private Image observableImage;
        
        //------------- Valuable Refs -------------\\
        [Header("Valuable UI Referances")]
        [SerializeField]
        private GameObject valuablePanel;
        [SerializeField]
        private TextMeshProUGUI valuableHeader;
        [SerializeField]
        private TextMeshProUGUI valuableDescription;
        
        
        //------------- Rule Refs -------------\\
        [Header("Rules UI Referances")] 
        [SerializeField]
        private GameObject ruleView; 
        [SerializeField]
        private GameObject ruleContentPrefab;
        
        //------------- Character Refs -------------\\
        [Header("CharacterInfo UI Referances")] 
        [SerializeField]
        private TextMeshProUGUI characterInfo;
        
        //------------- Day Over Refs -------------\\
        [Header("Day Over UI Referances")] 
        [SerializeField]
        private GameObject dayOverPanel;
        [SerializeField]
        private TextMeshProUGUI dayOverHeader;
        [SerializeField]
        private TextMeshProUGUI dayOverDescription;
        
        
        
        //------------- Events Setup -------------\\
        private void OnEnable()
        {
            CoreEventManager.Instance.onGameStarted += StartDay;
            CoreEventManager.Instance.onSkippedDay += StartDay;
        }



        private void OnDisable()
        {
            CoreEventManager.Instance.onGameStarted -= StartDay;
            CoreEventManager.Instance.onSkippedDay -= StartDay;
        }
        
        //------------- Core Code -------------\\

        public void StartDay()
        {
            ShowRules();
            CloseDayOverPanel();
        }
        

        public void ShowDayOverPanel(DayResults results)
        {
            dayOverPanel.SetActive(true);
            dayOverHeader.text = $"Day {GameManager.Instance.dayManager.currentDay.dayNumber} Over";
            dayOverDescription.text = $"You let {results.diseasedQuarantined} diseased people in\n" +
                                      $"You let {results.undiseasedQuarantined} people who weren't diseased inside" +
                                      $"\nYou didn't let the {results.diseasedReleased} diseased people in" +
                                      $"\nYou didn't let the {results.undiseasedReleased} people who weren't diseased in";
        }
        public void CloseDayOverPanel()
        {
            dayOverPanel.SetActive(false);
            dayOverHeader.text = string.Empty;
            dayOverDescription.text = string.Empty;
        }

        public void ShowCharacterInformations()
        {
            var cc = GameManager.Instance.characterManager.currentCharacter;
            characterInfo.text =
                $"Name: {cc.charName}" +
                $"\n\nSurname: {cc.surname}" +
                $"\n\nGender: {cc.gender}";
        }
        
        
        private void ShowRules()
        {    
            foreach (Transform child in ruleView.GetComponent<ScrollRect>().content)
                Destroy(child.gameObject);
            foreach (var rule in GameManager.Instance.dayManager.currentDay.rules) // Loop for get rule datas.
            {
                var content = GameObject.Instantiate(ruleContentPrefab, ruleView.GetComponent<ScrollRect>().content); // Create the rule content panel.
                content.transform.GetChild(0).GetComponent<TextMeshProUGUI>().text = rule.ruleName; // Set rule name.
                content.transform.GetChild(1).GetComponent<TextMeshProUGUI>().text = rule.description; // Set rule description.
            }
        }

        public void OnNextDayRequested()
        {
            GameManager.Instance.dayManager.NextDay();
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