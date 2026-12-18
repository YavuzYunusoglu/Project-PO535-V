using UnityEngine;
using UnityEngine.InputSystem;

namespace UIFeedback
{
    // Simple popup window (e.g. credits). Open / Close are meant for button events, Esc closes it.
    public class UIModalWindow : MonoBehaviour
    {
        //------------- Refs -------------\\
        [Tooltip("Shown / hidden object. Keep it inactive in the scene.")]
        [SerializeField]
        private GameObject window;
        [SerializeField]
        private bool closeWithEscape = true;
        [SerializeField]
        private UISound openSound = UISound.None;

        private static int openCount;
        private static int closedFrame = -1;

        // Lets other Esc users (settings menu) skip the press that closed a window.
        public static bool BlocksEscape => openCount > 0 || closedFrame == Time.frameCount;

        public bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            openCount = 0;
            closedFrame = -1;
        }

        //------------- Setup -------------\\
        private void Awake()
        {
            if (window != null) window.SetActive(false);
        }

        private void OnDestroy()
        {
            if (IsOpen) openCount--;
        }

        private void Update()
        {
            if (IsOpen && closeWithEscape && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !Dev.DevConsole.BlocksInput)
                Close();
        }

        //------------- Core Code -------------\\
        public void Open()
        {
            if (window == null || IsOpen) return;
            IsOpen = true;
            openCount++;
            UIAudio.Play(openSound);
            UIPanelAnimator.ShowPanel(window);
        }

        public void Close()
        {
            if (window == null || !IsOpen) return;
            IsOpen = false;
            openCount--;
            closedFrame = Time.frameCount;
            UIPanelAnimator.HidePanel(window);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }
    }
}
