using Book;
using Day;
using Inspect;
using Localization;
using Playtest;
using TMPro;
using UIFeedback;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Image = UnityEngine.UI.Image;
using Button = UnityEngine.UI.Button;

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
        
        //------------- Ending Refs -------------\\
        [Header("Ending Screen")]
        [SerializeField]
        private Color endingBackground = new Color(0.04f, 0.04f, 0.05f, 1f);
        [SerializeField]
        private Color goodEndingColor = new Color(0.85f, 0.9f, 0.75f, 1f);
        [SerializeField]
        private Color badEndingColor = new Color(0.85f, 0.35f, 0.3f, 1f);
        private GameObject endingPanel;
        private GameObject finalDoorConfirm;
        private TextMeshProUGUI playtestStatus;
        
        
        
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
        

        // Font of the runtime screens (ending, shift end caption).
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

        //------------- Ending -------------\\
        // Built at runtime with the day over font, so the scene needs no extra panel.
        public void ShowEndingScreen(bool good, int diseasedLetIn, int totalDiseased, bool forced = false)
        {
            if (endingPanel != null) Destroy(endingPanel);
            if (finalDoorConfirm != null) Destroy(finalDoorConfirm);
            CloseDayOverPanel();

            var canvas = dayOverPanel.GetComponentInParent<Canvas>().rootCanvas;
            endingPanel = CreateRect("EndingScreen", canvas.transform);
            Stretch(endingPanel, Vector2.zero, Vector2.one);
            endingPanel.AddComponent<Image>().color = endingBackground;

            var accent = good ? goodEndingColor : badEndingColor;
            CreateText("Title", endingPanel.transform, Loc.T("THE END"), 96, Color.white, new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.8f));
            CreateText("Ending", endingPanel.transform, Loc.T(good ? "Good Ending" : "Bad Ending"), 48, accent, new Vector2(0.1f, 0.52f), new Vector2(0.9f, 0.62f));
            CreateText("Summary", endingPanel.transform,
                (forced ? "(Ending forced from dev console)\n" : Loc.Format("You let {0} of the {1} diseased people in.", diseasedLetIn, totalDiseased) + "\n") +
                Loc.T(good ? "The truth got out. The quarantine lie fell apart." : "The gates were sealed. The town went silent."),
                30, new Color(1f, 1f, 1f, 0.75f), new Vector2(0.1f, 0.36f), new Vector2(0.9f, 0.52f));

            CreateButton("MainMenuButton", endingPanel.transform, Loc.T("Main Menu"), new Vector2(0.5f, 0.22f), new Vector2(-170f, 0f),
                GameManager.Instance.ReturnToMainMenu);
            CreateButton("QuitButton", endingPanel.transform, Loc.T("Quit"), new Vector2(0.5f, 0.22f), new Vector2(170f, 0f),
                GameManager.Instance.QuitGame);

            // Playtest data of this run, written next to the game files.
            CreateButton("SaveDataButton", endingPanel.transform, Loc.T("Save Data"), new Vector2(0.5f, 0.11f), Vector2.zero,
                SavePlaytestData, 380f);
            playtestStatus = CreateText("SaveDataStatus", endingPanel.transform, string.Empty, 22, new Color(1f, 1f, 1f, 0.6f),
                new Vector2(0.05f, 0.005f), new Vector2(0.95f, 0.07f));
            playtestStatus.richText = false;

            endingPanel.transform.SetAsLastSibling();
        }

        // "Are you sure?" before the story ends. No closes it, so the player can stay home (e.g. listen to the radio again).
        public void ShowFinalDoorConfirm(Transform parent, System.Action onConfirm)
        {
            if (finalDoorConfirm != null) return;

            var canvas = parent.GetComponentInParent<Canvas>().rootCanvas;
            finalDoorConfirm = CreateRect("FinalDoorConfirm", canvas.transform);
            Stretch(finalDoorConfirm, Vector2.zero, Vector2.one);
            finalDoorConfirm.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f); // Blocks clicks behind it.

            var window = CreateRect("Window", finalDoorConfirm.transform);
            var rect = (RectTransform)window.transform;
            rect.sizeDelta = new Vector2(640f, 320f);
            window.AddComponent<Image>().color = endingBackground;

            CreateText("Question", window.transform, Loc.T("Are you sure?"), 52, Color.white, new Vector2(0.05f, 0.6f), new Vector2(0.95f, 0.9f));
            CreateText("Info", window.transform, Loc.T("There is no turning back."), 28, new Color(1f, 1f, 1f, 0.6f), new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.6f));
            CreateButton("YesButton", window.transform, Loc.T("Yes"), new Vector2(0.5f, 0.2f), new Vector2(-150f, 0f), () =>
            {
                onConfirm?.Invoke();
            });
            CreateButton("NoButton", window.transform, Loc.T("No"), new Vector2(0.5f, 0.2f), new Vector2(150f, 0f), CloseFinalDoorConfirm);

            finalDoorConfirm.transform.SetAsLastSibling();
            UIAudio.Play(UISound.PopupOpen);
            UIPanelAnimator.ShowPanel(finalDoorConfirm);
        }

        public void CloseFinalDoorConfirm()
        {
            if (finalDoorConfirm == null) return;
            var confirm = finalDoorConfirm;
            finalDoorConfirm = null; // The door can ask again.
            UIAudio.Play(UISound.Back);
            UIPanelAnimator.HidePanel(confirm, () => Destroy(confirm));
        }

        private void SavePlaytestData()
        {
            if (playtestStatus == null) return;
            playtestStatus.text = PlaytestRecorder.Save(out var folder)
                ? Loc.Format("Data saved to:\n{0}", folder)
                : Loc.T("The data could not be saved.");
        }

        public void ClearEndingScreens()
        {
            if (endingPanel != null) Destroy(endingPanel);
            if (finalDoorConfirm != null) Destroy(finalDoorConfirm);
        }

        private static GameObject CreateRect(string objectName, Transform parent)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(GameObject go, Vector2 min, Vector2 max)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private TextMeshProUGUI CreateText(string objectName, Transform parent, string text, float size, Color color, Vector2 min, Vector2 max)
        {
            var go = CreateRect(objectName, parent);
            Stretch(go, min, max);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (dayOverHeader != null) tmp.font = dayOverHeader.font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void CreateButton(string objectName, Transform parent, string label, Vector2 anchor, Vector2 offset, UnityEngine.Events.UnityAction onClick,
            float width = 280f)
        {
            var go = CreateRect(objectName, parent);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(width, 72f);
            rect.anchoredPosition = offset;

            go.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);
            var button = go.AddComponent<Button>();
            button.onClick.AddListener(onClick);
            go.AddComponent<UIButtonFeedback>();

            CreateText("Label", go.transform, label, 32, Color.white, Vector2.zero, Vector2.one);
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