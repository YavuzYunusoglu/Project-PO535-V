using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace DialogueSystem
{
    // Scene entry point of the dialogue system. Starts dialogues, drives the view and fires bound events.
    [DefaultExecutionOrder(-50)]
    public class DialogueRunner : MonoBehaviour
    {
        //------------- Refs -------------\\
        public static DialogueRunner Main { get; private set; }

        [SerializeField]
        private DialogueSettings settings;
        [Tooltip("A component implementing IDialogueView (e.g. DialogueView).")]
        [SerializeField]
        private MonoBehaviour view;

        [Header("Events")]
        [Tooltip("Result / event key bindings. Works like Button OnClick.")]
        [SerializeField]
        private List<DialogueEventBinding> eventBindings = new();
        [SerializeField]
        private DialogueStringEvent onDialogueResult = new();
        [SerializeField]
        private UnityEvent onDialogueStarted = new();
        [SerializeField]
        private UnityEvent onDialogueEnded = new();

        private DialogueProcessor processor;
        private IDialogueView dialogueView;
        private Action<string> pendingCallback;

        //------------- Public State -------------\\
        public DialogueSettings Settings => settings != null ? settings : DialogueSettings.Default;
        public DialogueVariableStore Variables => DialogueVariableStore.Session;
        public DialogueProcessor Processor => EnsureProcessor();
        public bool IsRunning => processor != null && processor.IsRunning;
        public DialogueGraph CurrentGraph => processor?.Graph;
        public DialogueChoiceSet CurrentChoices => processor?.CurrentChoices;
        public List<DialogueEventBinding> EventBindings => eventBindings;

        //------------- C# Events -------------\\
        public event Action<DialogueGraph> OnDialogueStarted;
        public event Action<DialogueLine> OnLine;
        public event Action<DialogueChoiceSet> OnChoices;
        public event Action<DialogueChoice> OnChoiceSelected;
        public event Action<string> OnEventTriggered;
        public event Action<DialogueGraph, string> OnDialogueEnded;

        //------------- Setup -------------\\
        private void Awake()
        {
            if (Main == null) Main = this;
            EnsureProcessor();
            dialogueView = view as IDialogueView;
            if (view != null && dialogueView == null)
                Debug.LogError($"[Dialogue] {view.GetType().Name} does not implement IDialogueView.", this);
        }

        private void OnDestroy()
        {
            if (Main == this) Main = null;
        }

        private DialogueProcessor EnsureProcessor()
        {
            if (processor != null) return processor;
            processor = new DialogueProcessor(DialogueVariableStore.Session, Settings);
            processor.Started += HandleStarted;
            processor.LineShown += HandleLine;
            processor.ChoicesShown += HandleChoices;
            processor.ChoiceSelected += c => OnChoiceSelected?.Invoke(c);
            processor.EventTriggered += HandleEvent;
            processor.Ended += HandleEnded;
            return processor;
        }

        public void SetView(IDialogueView newView) => dialogueView = newView;

        //------------- Control -------------\\
        // onComplete receives the end result (null when the dialogue ended without an end node).
        public bool StartDialogue(DialogueGraph graph, Action<string> onComplete = null)
        {
            EnsureProcessor();
            if (graph == null)
            {
                onComplete?.Invoke(null);
                return false;
            }
            if (processor.IsRunning)
                processor.Stop();

            pendingCallback = onComplete;
            return processor.Start(graph);
        }

        // Inspector friendly version (UnityEvent / Button OnClick).
        public void Play(DialogueGraph graph) => StartDialogue(graph);

        public void Advance() => processor?.Advance();
        public bool Choose(int optionIndex) => processor != null && processor.Choose(optionIndex);
        public bool ChooseVisible(int visibleIndex) => processor != null && processor.ChooseVisible(visibleIndex);
        public void Stop() => processor?.Stop();

        //------------- Variables -------------\\
        public void SetVariable(string name, DialogueValue value) => Variables.Set(name, value);
        public DialogueValue GetVariable(string name) => Variables.Get(name);

        //------------- Bindings From Code -------------\\
        public void AddBinding(string key, UnityAction action)
        {
            var binding = eventBindings.Find(b => b.key == key);
            if (binding == null)
            {
                binding = new DialogueEventBinding { key = key };
                eventBindings.Add(binding);
            }
            binding.onTriggered.AddListener(action);
        }

        public void RemoveBinding(string key, UnityAction action)
            => eventBindings.Find(b => b.key == key)?.onTriggered.RemoveListener(action);

        //------------- Processor Handlers -------------\\
        private void HandleStarted(DialogueGraph graph)
        {
            dialogueView?.Open(this, graph);
            OnDialogueStarted?.Invoke(graph);
            onDialogueStarted.Invoke();
        }

        private void HandleLine(DialogueLine line)
        {
            dialogueView?.ShowLine(line);
            OnLine?.Invoke(line);
        }

        private void HandleChoices(DialogueChoiceSet choices)
        {
            dialogueView?.ShowChoices(choices);
            OnChoices?.Invoke(choices);
        }

        private void HandleEvent(string key)
        {
            OnEventTriggered?.Invoke(key);
            InvokeBindings(key);
        }

        private void HandleEnded(DialogueGraph graph, string result)
        {
            dialogueView?.Close();

            var callback = pendingCallback;
            pendingCallback = null;

            OnDialogueEnded?.Invoke(graph, result);
            onDialogueEnded.Invoke();
            if (!string.IsNullOrEmpty(result))
            {
                onDialogueResult.Invoke(result);
                InvokeBindings(result);
            }
            callback?.Invoke(result);
        }

        private void InvokeBindings(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            // Copy, a listener may add bindings.
            foreach (var binding in eventBindings.ToArray())
            {
                if (binding.key == key)
                    binding.onTriggered.Invoke();
            }
        }
    }
}
