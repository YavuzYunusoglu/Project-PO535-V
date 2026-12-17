using System.Collections.Generic;

namespace Tutorial
{
    // While the guided tutorial runs, keyboard shortcuts only work for what the current step points at.
    public static class TutorialGate
    {
        public static bool Active { get; private set; }

        private static readonly HashSet<object> allowed = new();

        public static void Begin() => Active = true;

        public static void End()
        {
            Active = false;
            allowed.Clear();
        }

        public static void Allow(params object[] sources)
        {
            allowed.Clear();
            foreach (var source in sources)
                if (source != null) allowed.Add(source);
        }

        // Shortcut owners (documents, the rule book) ask before reacting to a key.
        public static bool Allows(object source) => !Active || allowed.Contains(source);
    }
}
