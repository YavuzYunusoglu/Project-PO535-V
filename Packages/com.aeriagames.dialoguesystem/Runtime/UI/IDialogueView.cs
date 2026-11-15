namespace DialogueSystem
{
    // Anything that can display a dialogue. Call runner.Advance() / runner.Choose() from the view.
    public interface IDialogueView
    {
        void Open(DialogueRunner runner, DialogueGraph graph);
        void ShowLine(DialogueLine line);
        void ShowChoices(DialogueChoiceSet choices);
        void Close();

        // Called while the dialogue waits for an event (e.g. a choice started an animation).
        void SetWaiting(bool waiting) { }
    }
}
