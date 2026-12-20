using System.Collections.Generic;
using System.Linq;
using Character;
using Day;
using DialogueSystem;
using DialogueSystem.Expressions;
using UnityEngine;

namespace Story
{
    public enum Decision
    {
        Quarantined, // Let in
        Released,    // Sent away
        Arrested     // In custody, outside the quarantine ward
    }

    // Every decision of the run, one per character. The ending, the dev console and the conditional radio read it.
    // Each character also gets a dialogue variable (CharacterData.StoryKey) holding "none", "quarantined", "released" or "arrested",
    // so dialogues and radio conditions can branch on it, e.g. walter == "released" && sophia == "quarantined".
    public class StoryState
    {
        public const string UndecidedValue = "none";
        public const string QuarantinedValue = "quarantined";
        public const string ReleasedValue = "released";

        public const string ArrestedValue = "arrested";
        public const int Capacity = 14;

        public int QuarantinedCount => decisions.Count(pair => pair.Value.decision == Decision.Quarantined);
        public bool IsFull => QuarantinedCount >= Capacity;

        public static string ValueOf(Decision decision) => decision switch
        {
            Decision.Arrested => ArrestedValue,
            Decision.Quarantined => QuarantinedValue,
            _ => ReleasedValue
        };

        private struct Entry
        {
            public Decision decision;
            public int day;
        }

        private readonly Dictionary<CharacterData, Entry> decisions = new();

        private static DialogueVariableStore Variables => DialogueVariableStore.Session;

        public IEnumerable<(CharacterData character, Decision decision, int day)> Decisions
            => decisions.OrderBy(p => p.Value.day).Select(p => (p.Key, p.Value.decision, p.Value.day));

        //------------- Setup -------------\\
        // New run: no decisions, every character's variable is "none" (the session variables outlive the scene).
        public void Initialize(IEnumerable<DayData> days)
        {
            decisions.Clear();
            var keys = new Dictionary<string, CharacterData>();
            foreach (var day in days)
            {
                if (day == null || day.characters == null) continue;
                foreach (var character in day.characters)
                {
                    if (character == null) continue;
                    var key = character.StoryKey;
                    if (keys.TryGetValue(key, out var other))
                    {
                        if (other != character)
                            Debug.LogWarning($"[Story] {character.name} and {other.name} share the story key \"{key}\". Set Story Key on one of them.", character);
                        continue;
                    }
                    keys[key] = character;
                    Variables.Set(key, UndecidedValue);
                }
            }
        }

        //------------- Decisions -------------\\
        // A character decided again (a replayed day) overwrites the old decision, it is never counted twice.
        public void Record(CharacterData character, int day, Decision decision)
        {
            if (character == null) return;
            decisions[character] = new Entry { decision = decision, day = day };
            Variables.Set(character.StoryKey, ValueOf(decision));
        }

        // Dev console: the character is undecided again.
        public void Forget(CharacterData character)
        {
            if (character == null) return;
            decisions.Remove(character);
            Variables.Set(character.StoryKey, UndecidedValue);
        }

        public bool TryGetDecision(CharacterData character, out Decision decision)
        {
            if (character != null && decisions.TryGetValue(character, out var entry))
            {
                decision = entry.decision;
                return true;
            }
            decision = default;
            return false;
        }

        // Forgets the decisions of this day and the days after it, e.g. when the dev console goes back to a day.
        public void RewindFrom(int dayNumber)
        {
            var undone = decisions.Where(p => p.Value.day >= dayNumber).Select(p => p.Key).ToList();
            foreach (var character in undone)
            {
                decisions.Remove(character);
                Variables.Set(character.StoryKey, UndecidedValue);
            }
        }

        public int DiseasedLetInCount()
            => decisions.Count(p => p.Value.decision == Decision.Quarantined && p.Key.isDiseased);

        //------------- Conditions -------------\\
        // Dialogue expression over the story variables. Empty means always true.
        public bool Evaluate(string condition, Object context = null)
            => string.IsNullOrWhiteSpace(condition) || DialogueExpression.EvaluateBool(condition, Variables, context);
    }
}
