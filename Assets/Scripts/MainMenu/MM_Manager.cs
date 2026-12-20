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
    [Tooltip("With a save, Play becomes New Game and a Continue button (a copy of Play) appears this far above it. The buttons are spaced by this instead of their scene spacing.")]
    [SerializeField] private float continueSpacing = 70f;
    [Tooltip("Button label size once Continue makes the list one row longer.")]
    [SerializeField] private float compactFontSize = 48f;
    [Tooltip("Button height once Continue makes the list one row longer.")]
    [SerializeField] private float compactHeight = 64f;
    [SerializeField] private string continueText = "CONTINUE";
    [SerializeField] private string newGameText = "NEW GAME";

    private Button playButton;
    // With Continue the list is respaced around the centre the scene gives the original buttons
    // (the wall's blue band), so the longer list stays centred there too.
    private readonly List<RectTransform> shifted = new();
    private readonly List<float> shiftOffsets = new();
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
            shifted[i].anchoredPosition += new Vector2(0f, shiftOffsets[i]);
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

        // Menu buttons top to bottom; Continue takes a row right above Play.
        var buttons = new List<RectTransform>();
        foreach (Transform sibling in playButton.transform.parent)
            if (sibling.GetComponent<Button>() != null) buttons.Add((RectTransform)sibling);
        buttons.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
        var centre = (buttons[0].anchoredPosition.y + buttons[^1].anchoredPosition.y) * 0.5f;
        var top = centre + buttons.Count * 0.5f * continueSpacing; // Rows: buttons.Count + 1.
        var playIndex = buttons.IndexOf((RectTransform)playButton.transform);

        for (var i = 0; i < buttons.Count; i++)
        {
            var row = i < playIndex ? i : i + 1;
            shifted.Add(buttons[i]);
            shiftOffsets.Add(top - row * continueSpacing - buttons[i].anchoredPosition.y);
            shiftedWritten.Add(new Vector2(float.NaN, float.NaN)); // Not shifted yet.
            Shrink(buttons[i]);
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

    // Five rows need smaller buttons to fit the band; Continue copies Play after this.
    private void Shrink(RectTransform button)
    {
        button.sizeDelta = new Vector2(button.sizeDelta.x, compactHeight);
        foreach (var tmp in button.GetComponentsInChildren<TMP_Text>(true))
            tmp.fontSize = compactFontSize;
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
