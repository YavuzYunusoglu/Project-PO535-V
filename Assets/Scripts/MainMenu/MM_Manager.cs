using System.Collections.Generic;
using Localization;
using Save;
using TMPro;
using UIFeedback;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MM_Manager : MonoBehaviour
{
    [Header("Continue")]
    [Tooltip("With a save, Play becomes New Game and a Continue button (a copy of Play) appears this far above it.")]
    [SerializeField] private float continueSpacing = 85f;
    [SerializeField] private string continueText = "CONTINUE";
    [SerializeField] private string newGameText = "NEW GAME";

    private Button playButton;
    // Play and the buttons under it move one row down so Continue takes Play's place (the title stays clear).
    private readonly List<RectTransform> shifted = new();
    private readonly List<Vector2> shiftedWritten = new();
    private RectTransform continueRect;
    private CanvasGroup continueGroup;
    private CanvasGroup playGroup;
    private bool starting;

    private void Start()
    {
        playButton = FindPlayButton();
        if (playButton != null && GameSave.Load() != null) SetupContinue();
    }

    // The menu intro animates the original buttons only; Continue follows Play's fade and slide.
    private void LateUpdate()
    {
        if (continueRect == null) return;
        // The intro rewrites positions while it plays: shift each new value once.
        for (var i = 0; i < shifted.Count; i++)
        {
            if (shifted[i] == null || shifted[i].anchoredPosition == shiftedWritten[i]) continue;
            shifted[i].anchoredPosition += new Vector2(0f, -continueSpacing);
            shiftedWritten[i] = shifted[i].anchoredPosition;
        }
        continueRect.anchoredPosition = ((RectTransform)playButton.transform).anchoredPosition + new Vector2(0f, continueSpacing);
        if (playGroup == null || continueGroup == null) return;
        continueGroup.alpha = playGroup.alpha;
        continueGroup.blocksRaycasts = playGroup.blocksRaycasts;
    }

    // Without a save: starts the game. With one the button reads New Game and also starts over.
    public void PlayButtonRequested() => NewGameRequested();

    public void ContinueButtonRequested()
    {
        if (starting) return;
        starting = true;
        GameSave.RequestContinue();
        UIScreenFader.Out(() => SceneManager.LoadScene(1), UISound.Start);
    }

    // The first day start of the new game replaces the save.
    public void NewGameRequested()
    {
        if (starting) return;
        starting = true;
        UIScreenFader.Out(() => SceneManager.LoadScene(1), UISound.Start);
    }

    public void ExitButtonRequested()
    {
        UIScreenFader.Out(() =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        });
    }

    //------------- Continue -------------\\
    private void SetupContinue()
    {
        SetLabel(playButton.gameObject, newGameText);

        var playY = ((RectTransform)playButton.transform).anchoredPosition.y;
        foreach (Transform sibling in playButton.transform.parent)
        {
            if (sibling.GetComponent<Button>() == null || ((RectTransform)sibling).anchoredPosition.y > playY + 0.01f) continue;
            shifted.Add((RectTransform)sibling);
            shiftedWritten.Add(new Vector2(float.NaN, float.NaN)); // Not shifted yet.
        }

        // Copied while the original is inactive, so the copy's hover/intro scripts read its new position in Awake.
        var wasActive = playButton.gameObject.activeSelf;
        playButton.gameObject.SetActive(false);
        var copy = Instantiate(playButton.gameObject, playButton.transform.parent);
        playButton.gameObject.SetActive(wasActive);

        copy.name = "ContinueButton";
        copy.transform.SetSiblingIndex(playButton.transform.GetSiblingIndex()); // Above Play in keyboard order too.
        continueRect = (RectTransform)copy.transform;
        continueGroup = copy.GetComponent<CanvasGroup>();
        playGroup = playButton.GetComponent<CanvasGroup>();

        var button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent(); // Drops the copied Play call.
        button.onClick.AddListener(ContinueButtonRequested);
        SetLabel(copy, continueText);
        LateUpdate();
        copy.SetActive(true);
    }

    // English text, kept in the current language by a LocalizedLabel.
    private static void SetLabel(GameObject buttonObject, string text)
    {
        var tmp = buttonObject.GetComponentInChildren<TMP_Text>(true);
        if (tmp == null) return;
        var label = tmp.GetComponent<LocalizedLabel>();
        if (label == null) label = tmp.gameObject.AddComponent<LocalizedLabel>();
        tmp.text = text;
        label.Source = text;
    }

    private Button FindPlayButton()
    {
        foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == this && button.onClick.GetPersistentMethodName(i) == nameof(PlayButtonRequested))
                    return button;
        }
        Debug.LogWarning("[MainMenu] No Play button found, no Continue button.", this);
        return null;
    }
}
