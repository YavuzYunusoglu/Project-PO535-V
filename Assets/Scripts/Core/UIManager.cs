using Book;
using Day;
using Inspect;
using TMPro;
using UIFeedback;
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
        private GameObject observablePanel;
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
        private RuleBook ruleBook;
        
        //------------- Character Refs -------------\\
        [Header("CharacterInfo UI Referances")] 
        [SerializeField]
        private CaseHistoryView caseHistoryView;
        [SerializeField]
        private PopupDocument caseHistory;
        [SerializeField]
        private float caseHistoryNudgeDelay = 0.5f;
        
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
            UIPanelAnimator.ShowPanel(dayOverPanel);
            dayOverHeader.text = $"Day {GameManager.Instance.dayManager.currentDay.dayNumber} Over";
            dayOverDescription.text = $"You let {results.diseasedQuarantined} diseased people in\n" +
                                      $"You let {results.undiseasedQuarantined} people who weren't diseased inside" +
                                      $"\nYou didn't let the {results.diseasedReleased} diseased people in" +
                                      $"\nYou didn't let the {results.undiseasedReleased} people who weren't diseased in";
        }
        public void CloseDayOverPanel()
        {
            UIPanelAnimator.HidePanel(dayOverPanel, () =>
            {
                dayOverHeader.text = string.Empty;
                dayOverDescription.text = string.Empty;
            });
        }

        public void ShowCharacterInformations()
        {
            var cc = GameManager.Instance.characterManager.currentCharacter;
            if (caseHistoryView != null) caseHistoryView.Show(cc);
            if (caseHistory != null) caseHistory.Nudge(caseHistoryNudgeDelay);
        }
        
        
        private void ShowRules()
        {    
            ruleBook.ShowRules(GameManager.Instance.dayManager.currentDay.rules);
        }

        public void OnNextDayRequested()
        {
            UIScreenFader.Through(GameManager.Instance.dayManager.NextDay);
        }
        
        public void OnObservableTestRequested(ObservableResult result)
        {
            observableImage.sprite = result.result;
            // The frame, mask and image animate as one group; the image itself stays active.
            observableImage.gameObject.SetActive(true);
            UIPanelAnimator.ShowPanel(observablePanel != null ? observablePanel : observableImage.gameObject);
            if (caseHistoryView != null) caseHistoryView.AddFinding(result.def.testName, "Inspected");
        }
        
        public void OnValuableTestRequested(ValuableResult result)
        {
            UIPanelAnimator.ShowPanel(valuablePanel);
            valuableHeader.text = result.def.testName;
            valuableDescription.text = result.result;
            if (caseHistoryView != null) caseHistoryView.AddFinding(result.def.testName, result.result);
        }
        

        public void OnCloseValuableTestRequested()
        {
            UIPanelAnimator.HidePanel(valuablePanel);
        }
        
        
        public void OnCloseObservableTestRequested()
        {
            UIPanelAnimator.HidePanel(observablePanel != null ? observablePanel : observableImage.gameObject);
        }
    }
}