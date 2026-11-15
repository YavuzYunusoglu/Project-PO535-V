using System;

namespace DialogueSystem
{
    // Info about a fired dialogue event. Handlers can call Hold() to make a waiting event pause the dialogue.
    public class DialogueEventContext
    {
        public string Key { get; }
        public DialogueGraph Graph { get; }
        public string NodeId { get; }
        // Index of the picked option, -1 for node enter events and end results.
        public int OptionIndex { get; }
        // True when the event is set to "wait": holds pause the dialogue until they are released.
        public bool WaitRequested { get; }
        public DialogueProcessor Processor { get; }
        public DialogueRunner Runner { get; internal set; }

        public int PendingHolds { get; private set; }
        public bool IsFinished { get; private set; }

        internal int runId;
        internal bool dispatched;
        internal Action<DialogueEventContext> released;

        public DialogueEventContext(string key, DialogueGraph graph, string nodeId, int optionIndex, bool waitRequested, DialogueProcessor processor = null)
        {
            Key = key;
            Graph = graph;
            NodeId = nodeId;
            OptionIndex = optionIndex;
            WaitRequested = waitRequested;
            Processor = processor;
        }

        // Keeps the dialogue paused (if the event waits) until the returned hold is released.
        public DialogueEventHold Hold()
        {
            PendingHolds++;
            return new DialogueEventHold(this);
        }

        internal void Release()
        {
            if (PendingHolds == 0) return;
            PendingHolds--;
            if (PendingHolds == 0)
            {
                IsFinished = true;
                released?.Invoke(this);
            }
        }
    }

    public class DialogueEventHold
    {
        private readonly DialogueEventContext context;
        public bool IsReleased { get; private set; }

        internal DialogueEventHold(DialogueEventContext _context) => context = _context;

        public void Release()
        {
            if (IsReleased) return;
            IsReleased = true;
            context.Release();
        }
    }
}
