using System;

namespace DialogueSystem
{
    // Optional. Put a component with this on a panel to animate its open / close.
    public interface IPanelTransition
    {
        bool IsHiding { get; }
        void Show();
        void Hide(Action hidden = null);
    }
}
