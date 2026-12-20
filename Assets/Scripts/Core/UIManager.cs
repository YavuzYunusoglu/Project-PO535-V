using Book;
using Day;
using Inspect;
using Localization;
using Playtest;
using TMPro;
using UIFeedback;
using UnityEngine;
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
        [Tooltip("Optional. Moves the hand test image. Added to the observable image automatically if empty.")]
        [SerializeField]
        private HandTremorAnimator handTremorAnimator;
        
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
        [Tooltip("Wait after a test result closes before the case history shakes for the new finding.")]
        [SerializeField]
        private float findingNudgeDelay = 0.15f;
        private bool findingPending;
        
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
        

        // Font of the shift end caption.
        public TMP_FontAsset ScreenFont => dayOverHeader != null ? dayOverHeader.font : null;

        // The old day over panel is no longer shown (the shift ends with a dark screen), kept hidden in case it is left on.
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
            findingPending = false;
        }
        
        
        // Writes a test result into the case history and shakes its icon so the player notices.
        private void RecordFinding(TestData test, string result)
        {
            if (caseHistoryView != null) caseHistoryView.AddFinding(test, result);
            findingPending = true; // Shown once the result panel closes, see OnTestResultClosed.
        }

        // The player was looking at the result, so the case history reacts only after it closes.
        private void OnTestResultClosed()
        {
            if (!findingPending) return;
            var observableRoot = observablePanel != null ? observablePanel : observableImage.gameObject;
            if (valuablePanel.activeSelf || observableRoot.activeSelf) return; // Another result is still on screen.

            findingPending = false;
            if (caseHistory != null) caseHistory.Nudge(findingNudgeDelay);
            if (caseHistoryView != null) caseHistoryView.RevealIfOpen();
        }

        private void ShowRules()
        {    
            ruleBook.ShowRules(GameManager.Instance.dayManager.currentDay.rules);
        }

        // End of a shift: documents and test results are put away before the home screen opens.
        public void CloseWorkScreens()
        {
            findingPending = false;
            if (caseHistory != null) caseHistory.Close();
            if (ruleBook != null && ruleBook.Document != null) ruleBook.Document.Close();
            if (valuablePanel.activeSelf) UIPanelAnimator.HidePanel(valuablePanel);
            var observableRoot = observablePanel != null ? observablePanel : observableImage.gameObject;
            if (observableRoot.activeSelf)
            {
                if (handTremorAnimator != null) handTremorAnimator.Stop();
                UIPanelAnimator.HidePanel(observableRoot);
            }
        }
        
        public void OnObservableTestRequested(ObservableResult result)
        {
            observableImage.sprite = result.result;
            // The frame, mask and image animate as one group; the image itself stays active.
            observableImage.gameObject.SetActive(true);
            UIPanelAnimator.ShowPanel(observablePanel != null ? observablePanel : observableImage.gameObject);
            UpdateHandTremor(result.def);
            PlaytestRecorder.TestRun(result.def, "observable", string.IsNullOrEmpty(result.description) ? "Inspected" : result.description);
            RecordFinding(result.def, string.IsNullOrEmpty(result.description) ? "Inspected" : result.description);
        }
        
        private void UpdateHandTremor(TestData test)
        {
            if (test == null || !test.animatesHandTremor)
            {
                if (handTremorAnimator != null) handTremorAnimator.Stop();
                return;
            }

            if (handTremorAnimator == null)
            {
                handTremorAnimator = observableImage.GetComponent<HandTremorAnimator>();
                if (handTremorAnimator == null)
                    handTremorAnimator = observableImage.gameObject.AddComponent<HandTremorAnimator>();
            }

            var character = GameManager.Instance.characterManager.currentCharacter;
            handTremorAnimator.Play(character != null ? character.handTremor : HandTremor.None);
        }

        public void OnValuableTestRequested(ValuableResult result)
        {
            UIPanelAnimator.ShowPanel(valuablePanel);
            valuableHeader.text = Loc.T(result.def.DisplayName);
            valuableDescription.text = Loc.T(result.result);
            PlaytestRecorder.TestRun(result.def, "valuable", result.result);
            RecordFinding(result.def, result.result);
        }
        

        public void OnCloseValuableTestRequested()
        {
            UIPanelAnimator.HidePanel(valuablePanel, OnTestResultClosed);
        }
        
        
        public void OnCloseObservableTestRequested()
        {
            if (handTremorAnimator != null) handTremorAnimator.Stop();
            UIPanelAnimator.HidePanel(observablePanel != null ? observablePanel : observableImage.gameObject, OnTestResultClosed);
        }
    }
}