using System.Collections.Generic;
using System.Linq;
using UIFeedback;
using System.Text;
using Core;
using Day;
using TMPro;
using GameOptions;
using Localization;
using Playtest;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RadioSystem
{
    public class RadioManager : MonoBehaviour
    {
        //------------- Refs -------------\\
        [Header("UI")]
        [SerializeField] private GameObject radioLayout;
        [SerializeField] private RadioKnob frequencyKnob;
        [Tooltip("Needle on the dial, moves left/right with the frequency.")]
        [SerializeField] private RectTransform frequencyStick;
        [Tooltip("Stick anchoredPosition.x at min / max frequency.")]
        [SerializeField] private float stickMinX = -164f;
        [SerializeField] private float stickMaxX = 164f;
        [SerializeField] private TextMeshProUGUI frequencyText;
        [SerializeField] private TextMeshProUGUI transcriptText;

        [Header("Hint")]
        [Tooltip("Shown after a channel is found while other channels are still undiscovered. " +
                 "Only its alpha is driven by code, text/font/color/size are edited on the object itself.")]
        [SerializeField] private CanvasGroup hint;
        [SerializeField] private float hintFadeSpeed = 2f;

        [Header("Audio")]
        [SerializeField] private AudioSource staticSource;
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("Looping static clip. If empty, a noise clip is generated at runtime.")]
        [SerializeField] private AudioClip staticClip;
        [SerializeField, Range(0f, 1f)] private float staticMaxVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float staticMinVolume = 0.04f;
        [SerializeField, Range(0f, 1f)] private float voiceMaxVolume = 0.9f;
        [Tooltip("Locked broadcast: the voice goes quiet for the last seconds of every line, like a speaker taking a breath.")]
        [SerializeField, Min(0f)] private float linePause = 0.8f;
        [Tooltip("Silence (seconds) before a looping broadcast starts again from the first line.")]
        [SerializeField, Min(0f)] private float loopPause = 5f;
        [Tooltip("Fade time (seconds) of the voice between lines.")]
        [SerializeField, Min(0.01f)] private float voiceFade = 0.25f;
        [Tooltip("Every line starts at a random point of the mumble clip with a slightly different pitch, so the loop is not heard.")]
        [SerializeField, Range(0f, 0.2f)] private float voicePitchVariation = 0.05f;

        [Header("Tuning")]
        [SerializeField] private float minFrequency = 88f;
        [SerializeField] private float maxFrequency = 108f;
        [Tooltip("Distance (MHz) at which the signal starts to be heard.")]
        [SerializeField] private float signalRange = 5f;
        [Tooltip("Distance (MHz) counted as 'on the frequency'. Player must hold it here for lockHoldTime to lock.")]
        [SerializeField] private float lockTolerance = 0.7f;
        [Tooltip("Seconds the frequency must stay within tolerance before it locks.")]
        [SerializeField] private float lockHoldTime = 0.4f;
        [Tooltip("Max signal before locking, so text/voice is never fully clear until locked.")]
        [SerializeField, Range(0f, 1f)] private float preLockMaxSignal = 0.9f;
        [Tooltip("How fast the signal follows the bar. Higher = snappier.")]
        [SerializeField] private float signalSmoothing = 6f;
        [Tooltip("How fast the slider snaps to the exact frequency once locked.")]
        [SerializeField] private float lockSnapSpeed = 5f;
        [Tooltip("How fast the static fades out once locked (and back in once unlocked).")]
        [SerializeField] private float staticFadeSpeed = 1.5f;

        [Header("Lock Break")]
        [Tooltip("How far (MHz) the knob must be pulled away from a locked channel to break the lock. " +
                 "Keep it above Lock Tolerance, or the channel locks again right after breaking.")]
        [SerializeField] private float breakThreshold = 1.2f;
        [Tooltip("How much of the pull is shown on the needle while still locked (rubber band feel).")]
        [SerializeField, Range(0f, 1f)] private float pullResistance = 0.35f;
        [Tooltip("Seconds without input before a pulled (but not broken) knob springs back.")]
        [SerializeField] private float springBackDelay = 0.3f;
        [SerializeField] private float springBackSpeed = 8f;

        [Header("Pirate Frequency")]
        [Tooltip("Pirate channels get a new random frequency every day instead of the one in their RadioData.")]
        [SerializeField] private bool randomizePirateFrequency = true;
        [Tooltip("Min distance (MHz) between a pirate channel and any other channel, so their signals never overlap.")]
        [SerializeField] private float pirateMinSeparation = 6f;
        [Tooltip("Min distance (MHz) from the previous day's pirate frequency, so it really moves every day.")]
        [SerializeField] private float pirateMinDailyShift = 2f;
        [Tooltip("Keep the pirate frequency this far (MHz) from both ends of the dial.")]
        [SerializeField] private float pirateEdgeMargin = 1f;

        [Header("Cipher")]
        [Tooltip("Unclear letters are shown as cipher text. Seconds between cipher key changes.")]
        [SerializeField] private float cipherRefreshInterval = 0.3f;
        [Tooltip("Used instead while Reduce Motion is on.")]
        [SerializeField] private float reducedMotionCipherInterval = 1f;

        //------------- Types -------------\\
        private class Channel
        {
            public RadioData data;
            public List<string> lines;  // Transcript + every conditional branch that matched
            public List<int> branches;  // Indices of those branches in data.conditionalLines, empty = none
            public float frequency; // Runtime frequency, pirate channels are randomized per day
            public int lineIndex;
            public float lineTimer;
            public float restartTimer; // Silence before a looping broadcast starts again
            public bool finished;
            public bool found;     // Locked at least once
        }

        //------------- State -------------\\
        private readonly List<Channel> channels = new();
        private readonly List<RadioData> loadedRadios = new();
        private readonly List<List<int>> loadedBranches = new();
        private DayData loadedDay;
        private float lastPirateFrequency = -1f;
        private Channel nearest;       // Channel closest to the current frequency
        private Channel lockedChannel; // null when not locked

        private float currentFrequency;
        private float signal;          // Smoothed 0..1
        private float lockBlend;       // 0..1, fades static out while locked
        private float holdTimer;       // Time spent within tolerance before locking
        private float snapFrequency;   // Locked: animates to the channel frequency
        private float pull;            // Locked: how far (MHz) the player turned the knob away
        private float lastKnobInputTime;
        private float hintAlpha;
        private float speechLevel;     // 0..1, voice envelope of the locked broadcast
        private bool hintVisible;

        private float cipherTimer;
        private int cipherTick;
        private readonly StringBuilder builder = new();
        private AudioLowPassFilter voiceLowPass;

        private UIPanelAnimator panelAnimator;
        public bool IsOpen => radioLayout != null && radioLayout.activeInHierarchy && (panelAnimator == null || !panelAnimator.IsHiding);
        public bool IsLocked => lockedChannel != null;
        public bool IsTuned => nearest != null && Distance(nearest) <= lockTolerance;
        // Snapped to the exact frequency and static is gone -> broadcast can play.
        private bool LockComplete => lockedChannel != null && Mathf.Approximately(snapFrequency, lockedChannel.frequency) && lockBlend >= 1f;


        //------------- Events Setup -------------\\
        private void OnEnable()
        {
            if (frequencyKnob != null) frequencyKnob.onValueChanged += OnKnobChanged;
            Loc.onLanguageChanged += OnLanguageChanged;
            if (CoreEventManager.Instance == null) return;
            CoreEventManager.Instance.onGameStarted += LoadCurrentDay;
            CoreEventManager.Instance.onSkippedDay += LoadCurrentDay;
        }

        private void OnDisable()
        {
            if (frequencyKnob != null) frequencyKnob.onValueChanged -= OnKnobChanged;
            Loc.onLanguageChanged -= OnLanguageChanged;
            if (CoreEventManager.Instance == null) return;
            CoreEventManager.Instance.onGameStarted -= LoadCurrentDay;
            CoreEventManager.Instance.onSkippedDay -= LoadCurrentDay;
        }

        private void Awake()
        {
            if (staticClip == null) staticClip = CreateNoiseClip();
            if (voiceSource != null)
            {
                voiceLowPass = voiceSource.GetComponent<AudioLowPassFilter>();
                if (voiceLowPass == null) voiceLowPass = voiceSource.gameObject.AddComponent<AudioLowPassFilter>();
            }
            if (transcriptText != null) transcriptText.richText = false; // Cipher chars must not be parsed as tags.
            SetHintAlpha(0f);
            if (radioLayout != null)
            {
                panelAnimator = radioLayout.GetComponent<UIPanelAnimator>();
                radioLayout.SetActive(false);
            }
        }


        //------------- Core -------------\\
        public void OpenRadio()
        {
            var day = GetRadioDay();
            var dayRadios = GetDayRadios(day);
            var branches = MatchBranches(dayRadios);
            if (!SameRadios(day, dayRadios, branches)) Load(day, dayRadios, branches);

            UIPanelAnimator.ShowPanel(radioLayout);
            if (frequencyKnob != null) frequencyKnob.Interactable = true;
            PlaytestRecorder.RadioOpened();
            StartAudio();
            Refresh(true);
        }

        public void CloseRadio() => Close(false);

        // Hiding the home canvas interrupts the panel coroutine before it can deactivate the radio.
        public void CloseRadioImmediately() => Close(true);

        private void Close(bool immediate)
        {
            if (radioLayout == null || !radioLayout.activeSelf) return;
            if (frequencyKnob != null) frequencyKnob.Interactable = false;
            PlaytestRecorder.RadioClosed();
            StopAudio();
            if (immediate) radioLayout.SetActive(false);
            else UIPanelAnimator.HidePanel(radioLayout);
        }

        public void ToggleRadio()
        {
            if (IsOpen) CloseRadio();
            else OpenRadio();
        }

        // Also called by the dev console after it changes decisions or the ending.
        public void LoadCurrentDay()
        {
            // Same channels (e.g. listened before the door was clicked) -> keep progress.
            var day = GetRadioDay();
            var dayRadios = GetDayRadios(day);
            var branches = MatchBranches(dayRadios);
            if (SameRadios(day, dayRadios, branches)) return;

            Load(day, dayRadios, branches);
            if (IsOpen) StartAudio();
        }

        // Dev console day jump: the day's channels start over (not found yet, new pirate frequency) even on the same day.
        public void ReloadDay()
        {
            loadedDay = null;
            LoadCurrentDay();
        }

        // Dev console: the broadcasts of the radio day and what each one plays.
        public List<string> DescribeCurrentDay()
        {
            LoadCurrentDay();
            var info = new List<string>
            {
                loadedDay == null ? "No day." : $"Radio of day {loadedDay.dayNumber}{(loadedDay.isFinalDay ? " (final day)" : string.Empty)}:"
            };
            if (channels.Count == 0) info.Add("  No channels.");
            for (var i = 0; i < channels.Count; i++)
            {
                var channel = channels[i];
                var data = channel.data;
                var branch = channel.branches.Count > 0
                    ? string.Join(", ", channel.branches.ConvertAll(b => $"branch {b + 1}: {data.conditionalLines[b].condition}"))
                    : data.conditionalLines != null && data.conditionalLines.Count > 0 ? "no branch matched" : "no branches";
                info.Add($"  [{i + 1}] {data.channelType} {data.name} @ {channel.frequency:0.0} MHz, {channel.lines.Count} lines ({branch})" +
                         (channel.found ? ", found" : string.Empty));
            }
            return info;
        }

        // Dev console: turns the dial onto a channel of the day (index as listed by DescribeCurrentDay). It locks like a
        // player tuning in. The radio lives on the home screen, so it only works there.
        public bool DevTune(int index)
        {
            LoadCurrentDay();
            if (index < 0 || index >= channels.Count) return false;
            if (!IsOpen) OpenRadio();
            if (!IsOpen) return false;
            lockedChannel = null;
            pull = 0f;
            holdTimer = 0f;
            SetFrequency(channels[index].frequency);
            nearest = FindNearest();
            return true;
        }

        public int ChannelCount => channels.Count;

        // Radio can be used before the day starts (currentDay is set on door click), so fall back to the first day.
        private static DayData GetRadioDay()
        {
            var dayManager = GameManager.Instance.dayManager;
            var day = dayManager.currentDay;
            if (day == null && dayManager.days.Count > 0) day = dayManager.days[0];
            return day;
        }

        private static List<RadioData> GetDayRadios(DayData day)
        {
            var radios = new List<RadioData>();
            if (day == null) return radios;

            // Final day: the broadcast of the ending the player earned instead of the normal channels.
            if (day.isFinalDay)
            {
                var ending = GameManager.Instance.dayManager.IsGoodEnding() ? day.goodEndingRadio : day.badEndingRadio;
                if (ending != null) radios.Add(ending);
            }
            else if (day.radioChannels != null)
            {
                foreach (var radio in day.radioChannels)
                    if (radio != null) radios.Add(radio);
            }

            // Broadcasts unlocked by earlier decisions.
            if (day.conditionalChannels != null)
            {
                var story = GameManager.Instance.story;
                foreach (var channel in day.conditionalChannels)
                    if (channel != null && channel.radio != null && !radios.Contains(channel.radio) && story.Evaluate(channel.condition, day))
                        radios.Add(channel.radio);
            }
            return radios;
        }

        // Per radio: every conditional branch whose condition is true. Order of the list doesn't decide which one plays,
        // all matches are played one after another (in list order).
        private static List<List<int>> MatchBranches(List<RadioData> radios)
        {
            var story = GameManager.Instance.story;
            var branches = new List<List<int>>();
            foreach (var radio in radios)
            {
                var matches = new List<int>();
                for (var i = 0; radio.conditionalLines != null && i < radio.conditionalLines.Count; i++)
                {
                    var branch = radio.conditionalLines[i];
                    if (branch != null && story.Evaluate(branch.condition, radio)) matches.Add(i);
                }
                branches.Add(matches);
            }
            return branches;
        }

        private bool SameRadios(DayData day, List<RadioData> radios, List<List<int>> branches)
        {
            if (day != loadedDay) return false; // New day -> new pirate frequency even with the same assets.
            if (radios.Count != loadedRadios.Count) return false;
            for (var i = 0; i < radios.Count; i++)
                if (radios[i] != loadedRadios[i] || !branches[i].SequenceEqual(loadedBranches[i])) return false; // Decisions changed -> other lines.
            return true;
        }

        // Transcript plus every matched branch, in the current language.
        private static List<string> BuildLines(RadioData radio, List<int> branches)
        {
            var lines = new List<string>();
            foreach (var line in radio.lines) lines.Add(Loc.T(line));
            foreach (var branch in branches)
                foreach (var line in radio.conditionalLines[branch].lines) lines.Add(Loc.T(line));
            return lines;
        }

        // Same lines in the new language, the broadcast goes on from where it was.
        private void OnLanguageChanged()
        {
            foreach (var channel in channels)
                channel.lines = BuildLines(channel.data, channel.branches);
        }

        private void Load(DayData day, List<RadioData> radios, List<List<int>> branches)
        {
            loadedDay = day;
            loadedRadios.Clear();
            loadedRadios.AddRange(radios);
            loadedBranches.Clear();
            loadedBranches.AddRange(branches);
            channels.Clear();
            for (var i = 0; i < radios.Count; i++)
            {
                var radio = radios[i];
                if (radio.frequency < minFrequency || radio.frequency > maxFrequency)
                    Debug.LogWarning($"[Radio] {radio.name} frequency {radio.frequency} is outside {minFrequency}-{maxFrequency} MHz, it can't be found.", radio);

                var lines = BuildLines(radio, branches[i]);
                channels.Add(new Channel { data = radio, lines = lines, branches = branches[i], frequency = radio.frequency, finished = lines.Count == 0 });
            }
            RandomizePirateFrequencies();
            PlaytestRecorder.RadioLoaded(day != null ? day.dayNumber : 0, channels.ConvertAll(c => (c.data, c.frequency, c.lines.Count)));

            lockedChannel = null;
            signal = 0f;
            lockBlend = 0f;
            holdTimer = 0f;
            pull = 0f;
            hintVisible = false;
            hintAlpha = 0f;
            SetHintAlpha(0f);

            SetFrequency(ValueToFrequency(RandomStartValue()));
            nearest = FindNearest();
        }

        // Pirate stations move around every day. A new frequency is never close to another channel.
        private void RandomizePirateFrequencies()
        {
            if (!randomizePirateFrequency) return;

            foreach (var pirate in channels)
            {
                if (pirate.data.channelType != RadioChannelType.Pirate) continue;

                var min = minFrequency + pirateEdgeMargin;
                var max = maxFrequency - pirateEdgeMargin;
                var best = pirate.frequency;
                var bestGap = float.MinValue;
                for (var attempt = 0; attempt < 60; attempt++)
                {
                    var candidate = Mathf.Round(Random.Range(min, max) * 10f) / 10f; // Dial shows one decimal.
                    var gap = SmallestGap(pirate, candidate);
                    var moved = lastPirateFrequency < 0f || Mathf.Abs(candidate - lastPirateFrequency) >= pirateMinDailyShift;
                    if (gap >= pirateMinSeparation && moved)
                    {
                        best = candidate;
                        break;
                    }

                    // No valid spot yet: keep the one farthest from other channels as a fallback.
                    if (gap > bestGap)
                    {
                        bestGap = gap;
                        best = candidate;
                    }
                }

                pirate.frequency = best;
                lastPirateFrequency = best;
            }
        }

        // Distance to the closest other channel.
        private float SmallestGap(Channel self, float frequency)
        {
            var gap = float.MaxValue;
            foreach (var other in channels)
                if (other != self) gap = Mathf.Min(gap, Mathf.Abs(frequency - other.frequency));
            return gap;
        }

        // Start the knob somewhere away from every channel.
        private float RandomStartValue()
        {
            var value = Random.value;
            for (var attempt = 0; attempt < 30; attempt++)
            {
                var farEnough = true;
                foreach (var channel in channels)
                    if (Mathf.Abs(value - FrequencyToValue(channel.frequency)) < 0.2f) farEnough = false;
                if (farEnough) break;
                value = Random.value;
            }
            return value;
        }

        private float ValueToFrequency(float value) => Mathf.Lerp(minFrequency, maxFrequency, value);
        private float FrequencyToValue(float frequency) => Mathf.InverseLerp(minFrequency, maxFrequency, frequency);
        private float Distance(Channel channel) => Mathf.Abs(currentFrequency - channel.frequency);

        private Channel FindNearest()
        {
            Channel best = null;
            foreach (var channel in channels)
                if (best == null || Distance(channel) < Distance(best)) best = channel;
            return best;
        }

        private void Update()
        {
            if (!IsOpen) return;

            var wasComplete = LockComplete;

            if (lockedChannel != null) UpdateLocked();
            else
            {
                nearest = FindNearest();
                if (IsTuned)
                {
                    holdTimer += Time.deltaTime;
                    if (holdTimer >= lockHoldTime) Lock(nearest);
                }
                else holdTimer = 0f;
            }

            lockBlend = Mathf.MoveTowards(lockBlend, lockedChannel != null ? 1f : 0f, staticFadeSpeed * Time.deltaTime);
            signal = Mathf.Lerp(signal, TargetSignal(), 1f - Mathf.Exp(-signalSmoothing * Time.deltaTime));

            if (!wasComplete && LockComplete)
            {
                OnChannelFound(lockedChannel);
                PlaytestRecorder.RadioLine(lockedChannel.data, lockedChannel.lineIndex, false, false);
            }

            AdvanceTranscript();
            UpdateAudio();
            UpdateHint();
            Refresh(false);
        }

        private float TargetSignal()
        {
            if (nearest == null) return 0f;
            if (lockedChannel != null) return 1f;
            return Mathf.Min(1f - Mathf.Clamp01(Distance(nearest) / signalRange), preLockMaxSignal);
        }

        private void AdvanceTranscript()
        {
            var channel = lockedChannel;
            if (channel == null || channel.finished || !LockComplete) return;

            // Between two rounds of a looping broadcast: the last line stays, the voice is silent.
            if (channel.restartTimer > 0f)
            {
                channel.restartTimer -= Time.deltaTime;
                if (channel.restartTimer > 0f) return;
                channel.lineIndex = 0;
                channel.lineTimer = 0f;
                VaryVoice();
                return;
            }

            var lines = channel.lines;
            channel.lineTimer += Time.deltaTime;
            if (channel.lineTimer < LineDuration(channel.data, lines[channel.lineIndex])) return;

            channel.lineTimer = 0f;
            channel.lineIndex++;
            if (channel.lineIndex < lines.Count)
            {
                PlaytestRecorder.RadioLine(channel.data, channel.lineIndex, false, false);
                VaryVoice();
                return;
            }

            if (channel.data.loop)
            {
                channel.lineIndex = lines.Count - 1;
                channel.restartTimer = Mathf.Max(0.01f, loopPause);
                PlaytestRecorder.RadioLine(channel.data, channel.lineIndex, true, false);
            }
            else
            {
                channel.lineIndex = lines.Count - 1;
                channel.finished = true;
                PlaytestRecorder.RadioLine(channel.data, channel.lineIndex, false, true);
            }
        }

        // The locked voice talks only while a line is read, not in the pause at its end or between rounds.
        private bool IsSpeaking(Channel channel)
        {
            if (channel.finished || channel.restartTimer > 0f || channel.lines.Count == 0) return false;
            var duration = LineDuration(channel.data, channel.lines[channel.lineIndex]);
            return channel.lineTimer < duration - Mathf.Min(linePause, duration * 0.5f);
        }

        // New line: jump to another part of the mumble clip with another pitch. Called while the voice is faded out.
        private void VaryVoice()
        {
            if (voiceSource == null || voiceSource.clip == null) return;
            voiceSource.pitch = 1f + Random.Range(-voicePitchVariation, voicePitchVariation);
            voiceSource.time = Random.Range(0f, voiceSource.clip.length * 0.9f);
        }

        private static float LineDuration(RadioData radio, string line)
        {
            return Mathf.Max(radio.minLineDuration, line.Length * radio.secondsPerCharacter);
        }


        //------------- Knob & Lock -------------\\
        private void OnKnobChanged(float value)
        {
            lastKnobInputTime = Time.time;
            PlaytestRecorder.RadioKnobInput();
            var knobFrequency = ValueToFrequency(value);

            if (lockedChannel == null)
            {
                SetFrequency(knobFrequency, false);
                return;
            }

            // Locked: knob follows the hand, needle only follows a bit. Pull far enough -> lock breaks.
            pull = knobFrequency - snapFrequency;
            if (Mathf.Abs(pull) >= breakThreshold) Unlock(knobFrequency);
            else SetFrequency(snapFrequency + pull * pullResistance, false);
        }

        private void UpdateLocked()
        {
            var target = lockedChannel.frequency;
            snapFrequency = Mathf.Lerp(snapFrequency, target, 1f - Mathf.Exp(-lockSnapSpeed * Time.deltaTime));
            if (Mathf.Abs(snapFrequency - target) < 0.001f) snapFrequency = target;

            // Released without breaking the lock -> spring back onto the channel.
            var idle = frequencyKnob == null || (!frequencyKnob.IsDragging && Time.time - lastKnobInputTime > springBackDelay);
            if (idle)
            {
                pull = Mathf.Lerp(pull, 0f, 1f - Mathf.Exp(-springBackSpeed * Time.deltaTime));
                if (Mathf.Abs(pull) < 0.001f) pull = 0f;
            }

            if (frequencyKnob != null) frequencyKnob.SetValueWithoutNotify(FrequencyToValue(snapFrequency + pull));
            SetFrequency(snapFrequency + pull * pullResistance, false);
        }

        private void Lock(Channel channel)
        {
            lockedChannel = channel;
            nearest = channel;
            snapFrequency = currentFrequency;
            pull = 0f;
            holdTimer = 0f;
            PlaytestRecorder.RadioLocked(channel.data);
            if (IsOpen) UIAudio.Play(UISound.Confirm);
            PlayChannelVoice(channel);
        }

        private void Unlock(float knobFrequency)
        {
            lockedChannel = null;
            pull = 0f;
            holdTimer = 0f;
            SetFrequency(knobFrequency, false);
            nearest = FindNearest();
            PlaytestRecorder.RadioUnlocked();
            if (IsOpen) UIAudio.Play(UISound.ClickSoft);
        }

        private void OnChannelFound(Channel channel)
        {
            if (channel.found) return;
            channel.found = true;

            // Let the player know there is more to find.
            var undiscovered = channels.Exists(c => !c.found);
            hintVisible = undiscovered;
            PlaytestRecorder.RadioChannelFound(channel.data, undiscovered);
        }

        private void SetFrequency(float frequency, bool updateKnob = true)
        {
            currentFrequency = frequency;
            var value = FrequencyToValue(currentFrequency);
            if (updateKnob && frequencyKnob != null) frequencyKnob.SetValueWithoutNotify(value);

            if (frequencyStick != null)
            {
                var position = frequencyStick.anchoredPosition;
                position.x = Mathf.Lerp(stickMinX, stickMaxX, value);
                frequencyStick.anchoredPosition = position;
            }

            if (frequencyText != null) frequencyText.text = $"{currentFrequency:0.0} MHz";
            PlaytestRecorder.RadioFrequency(currentFrequency);
        }


        //------------- Hint -------------\\
        private void UpdateHint()
        {
            if (hint == null) return;
            // Hide once every channel is found.
            if (hintVisible && !channels.Exists(c => !c.found)) hintVisible = false;

            hintAlpha = Mathf.MoveTowards(hintAlpha, hintVisible ? 1f : 0f, hintFadeSpeed * Time.deltaTime);
            SetHintAlpha(hintAlpha);
        }

        private void SetHintAlpha(float alpha)
        {
            if (hint == null) return;
            hint.alpha = alpha;
            hint.interactable = false;
            hint.blocksRaycasts = false;
        }


        //------------- Transcript -------------\\
        private void Refresh(bool force)
        {
            if (transcriptText == null) return;

            cipherTimer -= Time.deltaTime;
            if (cipherTimer <= 0f)
            {
                cipherTimer = GameSettings.ReduceMotion ? reducedMotionCipherInterval : cipherRefreshInterval;
                cipherTick++;
            }

            if (nearest == null || nearest.lines.Count == 0)
            {
                transcriptText.text = string.Empty;
                return;
            }

            var channel = lockedChannel ?? nearest;
            transcriptText.text = Encrypt(channel.lines[channel.lineIndex], signal, channel.lineIndex, cipherTick);
        }

        // Cipher output uses only English letters. Turkish letters are folded to their base letter first.
        private const string LowerAlphabet = "abcdefghijklmnopqrstuvwxyz";
        private const string UpperAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string TurkishLetters = "çğıöşüâîûÇĞİÖŞÜÂÎÛ";
        private const string FoldedLetters = "cgiosuaiuCGIOSUAIU";

        // Each char gets a fixed reveal threshold, so letters appear one by one as the signal gets clearer.
        // Unclear letters are shifted with a short rolling key (Vigenere style), so they read like cipher text.
        private string Encrypt(string line, float clarity, int seed, int tick)
        {
            if (clarity >= 0.999f) return line;

            builder.Clear();
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (Threshold(i, seed) < clarity) builder.Append(c);
                else builder.Append(Shift(c, KeyShift(i % 4, seed, tick)));
            }
            return builder.ToString();
        }

        private static int KeyShift(int keyIndex, int seed, int tick)
        {
            var h = Hash((uint)(keyIndex * 2654435761u) ^ (uint)(seed * 40503 + tick * 9973));
            return 1 + (int)(h % (LowerAlphabet.Length - 1)); // Never 0, a letter never maps to itself.
        }

        private static char Shift(char c, int shift)
        {
            var turkish = TurkishLetters.IndexOf(c);
            if (turkish >= 0) c = FoldedLetters[turkish];

            var index = LowerAlphabet.IndexOf(c);
            if (index >= 0) return LowerAlphabet[(index + shift) % LowerAlphabet.Length];
            index = UpperAlphabet.IndexOf(c);
            if (index >= 0) return UpperAlphabet[(index + shift) % UpperAlphabet.Length];
            if (char.IsDigit(c)) return (char)('0' + (c - '0' + shift) % 10);
            return c; // Spaces and punctuation stay, keeps the sentence shape.
        }

        private static float Threshold(int index, int seed)
        {
            var h = Hash((uint)(index * 73856093) ^ (uint)(seed * 19349663 + 83492791));
            return (h & 0xFFFF) / 65535f * 0.98f; // Keep below 1 so full signal always reveals everything.
        }

        private static uint Hash(uint h)
        {
            unchecked
            {
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return h;
            }
        }


        //------------- Audio -------------\\
        private void StartAudio()
        {
            if (staticSource != null)
            {
                staticSource.clip = staticClip;
                staticSource.loop = true;
                if (!staticSource.isPlaying) staticSource.Play();
            }

            if (voiceSource == null) return;
            voiceSource.Stop();
            voiceSource.clip = null;
            PlayChannelVoice(nearest);
            UpdateAudio();
        }

        private void PlayChannelVoice(Channel channel)
        {
            if (voiceSource == null || channel == null) return;
            var clip = channel.data.mumble;
            if (voiceSource.clip == clip && voiceSource.isPlaying) return;

            voiceSource.clip = clip;
            voiceSource.loop = true;
            if (clip != null && IsOpen) voiceSource.Play();
        }

        private void StopAudio()
        {
            if (staticSource != null) staticSource.Stop();
            if (voiceSource != null) voiceSource.Stop();
        }

        private void UpdateAudio()
        {
            if (lockedChannel == null) PlayChannelVoice(nearest);

            // Smoothstep for a soft "catch" when getting close.
            var s = signal * signal * (3f - 2f * signal);
            // Pulling a locked knob brings some static back, so the player feels it can be broken.
            var pullAmount = lockedChannel != null ? Mathf.Clamp01(Mathf.Abs(pull) / breakThreshold) : 0f;

            if (staticSource != null)
            {
                var baseVolume = Mathf.Lerp(Mathf.Lerp(staticMaxVolume, staticMinVolume, s), 0f, lockBlend);
                staticSource.volume = Mathf.Max(baseVolume, pullAmount * staticMaxVolume * 0.5f) * GameSettings.EffectVolume;
            }

            if (voiceSource != null)
            {
                var channel = lockedChannel ?? nearest;
                var silent = channel == null || channel.finished;
                // While tuning the mumble is continuous so the station can be found, once locked it follows the lines.
                var speaking = !LockComplete || IsSpeaking(lockedChannel);
                speechLevel = Mathf.MoveTowards(speechLevel, speaking ? 1f : 0f, Time.deltaTime / voiceFade);
                voiceSource.volume = silent ? 0f : voiceMaxVolume * s * speechLevel * (1f - pullAmount * 0.5f) * GameSettings.EffectVolume;
                if (voiceLowPass != null) voiceLowPass.cutoffFrequency = Mathf.Lerp(600f, 22000f, s * s * (1f - pullAmount * 0.6f));
            }
        }

        private static AudioClip CreateNoiseClip()
        {
            const int sampleRate = 44100;
            var samples = new float[sampleRate * 2];
            var brown = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var white = Random.value * 2f - 1f;
                brown = Mathf.Clamp(brown + white * 0.02f, -1f, 1f) * 0.998f;
                samples[i] = white * 0.35f + brown * 0.65f; // Hiss + rumble
            }

            var clip = AudioClip.Create("RadioStatic", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
