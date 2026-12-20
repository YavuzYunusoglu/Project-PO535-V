using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Day;
using GameOptions;
using Inspect;
using Localization;
using TMPro;
using UIFeedback;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Book
{
    public class RuleBook : MonoBehaviour
    {
        //------------- Refs -------------\\
        [SerializeField]
        private TextMeshProUGUI leftPage;
        [SerializeField]
        private TextMeshProUGUI rightPage;
        [SerializeField]
        private PopupDocument document;
        [SerializeField]
        private float nudgeDelay = 0.8f;

        [Header("Medical Reference")]
        [Tooltip("Tests listed on the pages after the rules.")]
        [SerializeField]
        private List<TestData> referenceTests = new();
        [SerializeField]
        private string rulesTitle = "Rules";
        [SerializeField]
        private string referenceTitle = "Personal Notes";
        [TextArea]
        [SerializeField]
        private string referenceIntro = "Not everything is the virus. Check the file first.";
        [Tooltip("Ink of the short margin notes (Confusion Note on each test).")]
        [SerializeField]
        private Color marginNoteInk = new Color32(0x6E, 0x1A, 0x10, 0xFF);
        [Tooltip("Marker behind a margin note the tutorial points at.")]
        [SerializeField]
        private Color highlightColor = new Color(0.95f, 0.8f, 0.3f, 0.28f);
        [Tooltip("Size of the notes (Notes Font parts) compared to the rules text. Fonts differ in how big they look at the same size.")]
        [Range(0.5f, 2f)]
        [SerializeField]
        private float referenceTextScale = 1.5f;
        [Tooltip("Size of the Scribble Font parts compared to the rules text. The title keeps its own bigger size.")]
        [Range(0.5f, 2f)]
        [SerializeField]
        private float scribbleTextScale = 1.15f;
        [Tooltip("Handwriting for the important parts of the notes (test names, symptoms, margin notes). Empty keeps the rules font.")]
        [SerializeField]
        private TMP_FontAsset notesFont;
        [Tooltip("Messier handwriting for the less important parts (title, intro, what a test looks at). Empty uses Notes Font.")]
        [SerializeField]
        private TMP_FontAsset scribbleFont;
        [Tooltip("Bold strokes on the notes pages. Thin handwriting reads better thicker.")]
        [SerializeField]
        private bool notesBold = true;
        [Tooltip("Base font size of the notes pages, the scales above are relative to it. The rules use the pages' own size.")]
        [SerializeField]
        private float notesFontSize = 22f;

        [Header("Page Turning")]
        [Tooltip("Calls PreviousPage. Hidden on the first spread.")]
        [SerializeField]
        private Button previousButton;
        [Tooltip("Calls NextPage. Hidden on the last spread.")]
        [SerializeField]
        private Button nextButton;
        [SerializeField]
        private TMP_Text previousLabel;
        [SerializeField]
        private TMP_Text nextLabel;
        [Tooltip("Optional. Hidden when the book has a single spread.")]
        [SerializeField]
        private TMP_Text pageCounter;
        [Tooltip("{0} is the title of the spread the button goes to.")]
        [SerializeField]
        private string previousFormat = "< {0}";
        [SerializeField]
        private string nextFormat = "{0} >";
        [Tooltip("{0} is the current spread, {1} the spread count.")]
        [SerializeField]
        private string counterFormat = "{0} / {1}";
        [SerializeField]
        private UISound pageTurnSound = UISound.PaperMove;
        [SerializeField]
        private float pageFadeDuration = 0.1f;
        [Tooltip("The next page button pulses until the player opens the reference once.")]
        [SerializeField]
        private float hintPulseScale = 1.12f;
        [SerializeField]
        private float hintPulseSpeed = 4f;

        private const string RuleSeparator = "\n\n";
        private const float MinNotesFit = 0.5f;
        private const float NotesFitStep = 0.05f;

        private readonly List<string[]> spreads = new(); // [left, right] of every spread after the rules.
        private string rulesLeft = string.Empty;
        private string rulesRight = string.Empty;
        private bool rulesLinked;
        private int currentSpread;
        private bool referenceSeen;

        private Coroutine pageTurn;

        private TMP_FontAsset rulesFont;
        private FontStyles rulesFontStyle;
        private float rulesFontSize;
        private float fit = 1f; // Shrink applied to the notes so they stay on one spread.

        private TestData highlightedNote;
        private List<Rule> shownRules;

        // Fires when a notes spread is shown.
        public event Action onNotesShown;
        public PopupDocument Document => document;

        private int SpreadCount => 1 + spreads.Count;

        //------------- Setup -------------\\
        private void Awake()
        {
            rulesFont = leftPage.font;
            rulesFontStyle = leftPage.fontStyle;
            rulesFontSize = leftPage.fontSize;
            // <font="..."> tags look fonts up by name, register it so it does not have to sit in Resources.
            if (scribbleFont != null) MaterialReferenceManager.AddFontAsset(scribbleFont);
            RefreshNavigation();
            Loc.onLanguageChanged += OnLanguageChanged;
        }

        private void OnDestroy()
        {
            Loc.onLanguageChanged -= OnLanguageChanged;
        }

        // Lays the same pages out again in the new language, staying on the open spread.
        private void OnLanguageChanged()
        {
            if (shownRules == null) return;
            LayoutPages();
            ShowSpread(currentSpread);
        }

        private void Update()
        {
            PulseNextHint();

            var keyboard = Keyboard.current;
            if (keyboard == null || document == null || !document.IsOpen || SettingsMenu.BlocksInput || Dev.DevConsole.BlocksInput || !Tutorial.TutorialGate.Allows(this)) return;
            if (keyboard.rightArrowKey.wasPressedThisFrame) NextPage();
            else if (keyboard.leftArrowKey.wasPressedThisFrame) PreviousPage();
        }

        //------------- Core Code -------------\\
        public void ShowRules(List<Rule> rules)
        {
            shownRules = rules;
            LayoutPages();
            // A new day always opens on its rules.
            ShowSpread(0);

            if (document != null) document.Nudge(nudgeDelay);
        }

        private void LayoutPages()
        {
            SetPageStyle(false); // Rules are measured in their own font.
            var blocks = new List<string>();
            foreach (var rule in shownRules)
            {
                if (rule == null) continue;
                blocks.Add($"<b>{Loc.T(rule.ruleName)}</b>\n{Loc.T(rule.description)}");
            }

            // Fill the left page rule by rule, a rule that doesn't fit moves to the right page as a whole.
            // So a header never stays alone at the bottom of the left page.
            var left = new StringBuilder();
            var index = 0;
            for (; index < blocks.Count; index++)
            {
                var candidate = left.Length == 0 ? blocks[index] : left + RuleSeparator + blocks[index];
                if (!Fits(leftPage, candidate)) break;
                left.Clear().Append(candidate);
            }

            if (left.Length == 0 && blocks.Count > 0)
            {
                // First rule alone is taller than a page, fall back to splitting it across pages.
                rulesLinked = true;
                rulesLeft = string.Join(RuleSeparator, blocks);
                rulesRight = string.Empty;
            }
            else
            {
                rulesLinked = false;
                if (index == blocks.Count) index = BalancedSplit(blocks, index);
                rulesLeft = string.Join(RuleSeparator, blocks.GetRange(0, index));
                rulesRight = string.Join(RuleSeparator, blocks.GetRange(index, blocks.Count - index));
            }

            BuildReference();
        }

        // Everything fits on the left page, so share the rules between both pages instead.
        // Picks the split whose two pages are closest in height, on a tie the left page gets more.
        private int BalancedSplit(List<string> blocks, int fallback)
        {
            if (blocks.Count < 2) return fallback;
            var best = fallback;
            var bestDiff = float.MaxValue;
            for (var split = blocks.Count - 1; split >= 1; split--)
            {
                var right = string.Join(RuleSeparator, blocks.GetRange(split, blocks.Count - split));
                if (!Fits(rightPage, right)) break; // Moving more rules right only makes it taller.
                var left = string.Join(RuleSeparator, blocks.GetRange(0, split));
                var diff = Mathf.Abs(Height(leftPage, left) - Height(rightPage, right));
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = split;
                }
            }
            return best;
        }

        // Wired to the page buttons in the scene.
        public void NextPage() => TurnTo(currentSpread + 1);
        public void PreviousPage() => TurnTo(currentSpread - 1);

        // World space box around a test's entry on the visible pages. Used by the tutorial spotlight.
        public bool TryGetNoteBounds(TestData test, out Vector3 worldMin, out Vector3 worldMax)
        {
            worldMin = worldMax = Vector3.zero;
            if (test == null || currentSpread == 0) return false;
            var id = NoteLinkId(test);
            foreach (var page in new[] { leftPage, rightPage })
            {
                var info = page.textInfo;
                if (info == null) continue;
                for (var l = 0; l < info.linkCount; l++)
                {
                    var link = info.linkInfo[l];
                    if (link.GetLinkID() != id) continue;

                    var min = new Vector2(float.MaxValue, float.MaxValue);
                    var max = new Vector2(float.MinValue, float.MinValue);
                    var last = Mathf.Min(link.linkTextfirstCharacterIndex + link.linkTextLength, info.characterCount);
                    for (var c = link.linkTextfirstCharacterIndex; c < last; c++)
                    {
                        var character = info.characterInfo[c];
                        if (!character.isVisible) continue;
                        min = Vector2.Min(min, new Vector2(character.bottomLeft.x, character.descender));
                        max = Vector2.Max(max, new Vector2(character.topRight.x, character.ascender));
                    }
                    if (min.x > max.x) return false;
                    worldMin = page.transform.TransformPoint(min);
                    worldMax = page.transform.TransformPoint(max);
                    return true;
                }
            }
            return false;
        }

        private static string NoteLinkId(TestData test) => $"note_{test.name}";

        // Marks a test's margin note, null clears it. Used by the tutorial.
        public void HighlightNote(TestData test)
        {
            if (highlightedNote == test) return;
            highlightedNote = test;
            if (spreads.Count == 0) return; // Not laid out yet, the next ShowRules picks it up.
            BuildReference();
            ShowSpread(currentSpread);
        }

        public void TurnTo(int spread)
        {
            if (spread < 0 || spread >= SpreadCount || spread == currentSpread) return;
            UIAudio.Play(pageTurnSound);
            Playtest.PlaytestRecorder.RuleBookPageTurned(spread);
            if (pageTurn != null) StopCoroutine(pageTurn);
            pageTurn = StartCoroutine(PageTurn(spread));
        }

        private IEnumerator PageTurn(int spread)
        {
            // Quick fade so the swap reads as a page turn, not a glitch.
            for (var time = 0f; time < pageFadeDuration; time += UITween.DeltaTime)
            {
                SetPageAlpha(1f - time / pageFadeDuration);
                yield return null;
            }
            ShowSpread(spread);
            for (var time = 0f; time < pageFadeDuration; time += UITween.DeltaTime)
            {
                SetPageAlpha(time / pageFadeDuration);
                yield return null;
            }
            SetPageAlpha(1f);
            pageTurn = null;
        }

        private void ShowSpread(int spread)
        {
            currentSpread = Mathf.Clamp(spread, 0, SpreadCount - 1);
            SetPageStyle(currentSpread != 0);
            if (currentSpread == 0)
            {
                SetLinked(rulesLinked);
                leftPage.text = rulesLeft;
                rightPage.text = rulesRight;
            }
            else
            {
                SetLinked(false);
                leftPage.text = spreads[currentSpread - 1][0];
                rightPage.text = spreads[currentSpread - 1][1];
                referenceSeen = true;
                onNotesShown?.Invoke();
            }
            RefreshNavigation();
        }

        // Lays the notes out page by page, an entry that doesn't fit moves to the next page as a whole.
        // The notes must stay on one spread, so the text shrinks step by step until they do.
        private void BuildReference()
        {
            spreads.Clear();
            SetPageStyle(true); // Notes are measured in the handwriting, ShowSpread sets the style back.

            List<string> pages = null;
            for (fit = 1f; fit >= MinNotesFit; fit -= NotesFitStep)
            {
                pages = LayoutNotes();
                if (pages == null || pages.Count <= 2) break;
            }
            fit = Mathf.Max(fit, MinNotesFit);
            if (pages == null) return;

            for (var i = 0; i < pages.Count; i += 2)
                spreads.Add(new[] { pages[i], i + 1 < pages.Count ? pages[i + 1] : string.Empty });
        }

        // Pages of the notes at the current fit, null when there is nothing to show.
        private List<string> LayoutNotes()
        {
            var blocks = new List<string>();
            // Title a bit bigger than the notes themselves, whatever their scale is.
            var header = Scribble($"<b><size={Percent(referenceTextScale * 1.2f)}>{Loc.T(referenceTitle)}</size></b>");
            blocks.Add(string.IsNullOrEmpty(referenceIntro) ? header : $"{header}\n{Scribble(Loc.T(referenceIntro))}");
            foreach (var test in referenceTests)
            {
                if (test == null || !test.HasReference) continue;
                blocks.Add(ReferenceEntry(test));
            }
            if (blocks.Count <= 1) return null;
            var sizeTag = $"<size={Percent(referenceTextScale)}>";
            for (var i = 0; i < blocks.Count; i++)
                blocks[i] = sizeTag + blocks[i] + "</size>";

            var pages = new List<string>();
            var page = new StringBuilder();
            foreach (var block in blocks)
            {
                var candidate = page.Length == 0 ? block : page + RuleSeparator + block;
                if (page.Length > 0 && !Fits(pages.Count % 2 == 0 ? leftPage : rightPage, candidate))
                {
                    pages.Add(page.ToString());
                    page.Clear().Append(block);
                }
                else
                {
                    page.Clear().Append(candidate);
                }
            }
            if (page.Length > 0) pages.Add(page.ToString());
            return pages;
        }

        // TMP <size=%> is relative to the page's base size, so every notes size goes through the fit.
        private string Percent(float scale) => $"{Mathf.RoundToInt(scale * fit * 100f)}%";

        private string ReferenceEntry(TestData test)
        {
            // Written like the doctor's own scribbles: no labels, the margin note in another ink.
            // What the player needs (name, symptom, margin note) stays in the readable hand.
            var entry = new StringBuilder($"<b>{Loc.T(test.DisplayName)}</b>");
            if (!string.IsNullOrEmpty(test.revealedData))
                entry.Append(Scribble($" – {Loc.T(test.revealedData)}"));
            if (!string.IsNullOrEmpty(test.triggeredSymptoms))
                entry.Append($"\n- {Loc.T(test.triggeredSymptoms)}");
            if (!string.IsNullOrEmpty(test.confusionNote))
            {
                var note = $"<color=#{ColorUtility.ToHtmlStringRGB(marginNoteInk)}><i>{Loc.T(test.confusionNote)}</i></color>";
                if (test == highlightedNote) note = $"<mark=#{ColorUtility.ToHtmlStringRGBA(highlightColor)}>{note}</mark>";
                entry.Append($"\n{note}");
            }
            // The link marks where the entry sits on the page, see TryGetNoteBounds.
            return $"<link=\"{NoteLinkId(test)}\">{entry}</link>";
        }

        //------------- Navigation -------------\\
        private void RefreshNavigation()
        {
            var hasPrevious = currentSpread > 0;
            var hasNext = currentSpread < SpreadCount - 1;
            if (previousButton != null) previousButton.gameObject.SetActive(hasPrevious);
            if (nextButton != null) nextButton.gameObject.SetActive(hasNext);
            if (hasPrevious && previousLabel != null) previousLabel.text = Loc.Format(previousFormat, SpreadTitle(currentSpread - 1));
            if (hasNext && nextLabel != null) nextLabel.text = Loc.Format(nextFormat, SpreadTitle(currentSpread + 1));

            if (pageCounter == null) return;
            pageCounter.gameObject.SetActive(SpreadCount > 1);
            pageCounter.text = Loc.Format(counterFormat, currentSpread + 1, SpreadCount);
        }

        private string SpreadTitle(int spread)
        {
            if (spread == 0) return Loc.T(rulesTitle);
            return spreads.Count > 1 ? $"{Loc.T(referenceTitle)} {spread}" : Loc.T(referenceTitle);
        }

        // Shows the player there is more to read, until they look once.
        private void PulseNextHint()
        {
            if (nextLabel == null || nextButton == null) return;
            var labelRect = nextLabel.rectTransform;
            var pulse = !referenceSeen && currentSpread == 0 && nextButton.gameObject.activeSelf && !GameSettings.ReduceMotion;
            var scale = pulse ? 1f + (hintPulseScale - 1f) * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * hintPulseSpeed)) : 1f;
            labelRect.localScale = Vector3.one * scale;
        }

        //------------- Helpers -------------\\
        private void SetLinked(bool linked)
        {
            leftPage.linkedTextComponent = linked ? rightPage : null;
            leftPage.overflowMode = linked ? TextOverflowModes.Linked : TextOverflowModes.Truncate;
            // A page that was linked keeps showing from the overflow point otherwise.
            if (!linked) rightPage.firstVisibleCharacter = 0;
        }

        private TMP_FontAsset NotesFont => notesFont != null ? notesFont : rulesFont;

        private string Scribble(string text)
            => scribbleFont != null
                ? $"<font=\"{scribbleFont.name}\"><size={Percent(scribbleTextScale)}>{text}</size></font>"
                : text;

        // Rules use the pages' own font and style, notes the handwriting.
        private void SetPageStyle(bool notes)
        {
            var font = notes ? NotesFont : rulesFont;
            var style = notes && notesBold ? rulesFontStyle | FontStyles.Bold : rulesFontStyle;
            var size = notes ? notesFontSize : rulesFontSize;
            foreach (var page in new[] { leftPage, rightPage })
            {
                if (font != null) page.font = font;
                page.fontStyle = style;
                page.fontSize = size;
            }
        }

        private void SetPageAlpha(float alpha)
        {
            leftPage.alpha = alpha;
            rightPage.alpha = alpha;
        }

        private static bool Fits(TextMeshProUGUI page, string text)
        {
            var rect = page.rectTransform.rect;
            var margin = page.margin; // x left, y top, z right, w bottom
            return Height(page, text) <= rect.height - margin.y - margin.w;
        }

        // Height the text takes on the page at the page's width.
        private static float Height(TextMeshProUGUI page, string text)
        {
            var rect = page.rectTransform.rect;
            var margin = page.margin;
            return page.GetPreferredValues(text, rect.width - margin.x - margin.z, Mathf.Infinity).y;
        }
    }
}
