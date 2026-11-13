namespace DialogueSystem
{
    // Anything that can display a dialogue. Call runner.Advance() / runner.Choose() from the view.
    public interface IDialogueView
    {
        void Open(DialogueRunner runner, DialogueGraph graph);
        void ShowLine(DialogueLine line);
        void ShowChoices(DialogueChoiceSet choices);
        void Close();
    }
}
