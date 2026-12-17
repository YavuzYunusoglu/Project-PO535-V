using System;
using System.Collections.Generic;
using Inspect;
using UnityEngine;

namespace Tutorial
{
    // What a step lights up. Everything else stays dark and can't be clicked.
    public enum TutorialTarget
    {
        Nothing,          // Whole screen dark.
        DialogueArea,     // Dialogue box and the choice list.
        CaseHistoryIcon,
        CaseHistoryRows,  // Target Key: case fields, comma separated (e.g. ChronicIllness,RecentMedication).
        RuleBookIcon,
        NextPageButton,
        Note,             // The Note Test's entry in the personal notes.
        ChoiceByEventKey, // Target Key: dialogue event keys, comma separated.
        ChoiceByText,     // Target Key: part of the choice text.
        ObservableResult,
        ValuableResult
    }

    // What moves the tutorial to the next step.
    public enum TutorialCompletion
    {
        Click,             // Anywhere on the screen.
        TestMenuShown,     // A choice list with tests in it appears.
        CaseHistoryOpened,
        CaseHistoryClosed,
        BookOpened,
        BookClosed,
        NotesShown,
        DialogueEvent,     // Complete Key: dialogue event keys, comma separated.
        ResultClosed
    }

    [Serializable]
    public class TutorialStep
    {
        [TextArea(2, 4)]
        public string text;
        [Tooltip("Small line under the text. Click steps show the sequence's continue hint when this is empty.")]
        public string hint;
        public TutorialTarget target;
        public string targetKey;
        [Tooltip("Only for the Note target.")]
        public TestData noteTest;
        public TutorialCompletion completeWhen;
        public string completeKey;
        [Tooltip("Space between the target and the dark area.")]
        public float padding = 12f;
    }

    [CreateAssetMenu(fileName = "TutorialSequence", menuName = "Scriptable Objects/Tutorial Sequence")]
    public class TutorialSequence : ScriptableObject
    {
        public List<TutorialStep> steps = new();
        [Tooltip("Full dark screen after the tutorial character leaves.")]
        [TextArea(2, 4)]
        public string closingText;
        public string continueHint = "Click to continue";
    }
}
