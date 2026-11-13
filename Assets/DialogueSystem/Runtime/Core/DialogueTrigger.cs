using UnityEngine;

namespace DialogueSystem
{
    // Starts a dialogue on Start / OnEnable, or from a Button / UnityEvent through Trigger().
    public class DialogueTrigger : MonoBehaviour
    {
        public enum TriggerMode
        {
            Manual,
            OnStart,
            OnEnable
        }

        [SerializeField]
        private DialogueGraph dialogue;
        [SerializeField]
        private TriggerMode mode = TriggerMode.Manual;
        [Tooltip("Empty uses DialogueRunner.Main.")]
        [SerializeField]
        private DialogueRunner runner;
        [SerializeField]
        private bool onlyOnce;
        [SerializeField]
        private DialogueStringEvent onFinished = new();

        private bool triggered;

        public DialogueGraph Dialogue
        {
            get => dialogue;
            set => dialogue = value;
        }

        private void OnEnable()
        {
            if (mode == TriggerMode.OnEnable) Trigger();
        }

        private void Start()
        {
            if (mode == TriggerMode.OnStart) Trigger();
        }

        public void Trigger() => Trigger(dialogue);

        public void Trigger(DialogueGraph graph)
        {
            if (onlyOnce && triggered) return;
            var target = runner != null ? runner : DialogueRunner.Main;
            if (target == null)
            {
                Debug.LogWarning("[Dialogue] No DialogueRunner in the scene.", this);
                return;
            }
            triggered = true;
            target.StartDialogue(graph, result => onFinished.Invoke(result));
        }
    }
}
