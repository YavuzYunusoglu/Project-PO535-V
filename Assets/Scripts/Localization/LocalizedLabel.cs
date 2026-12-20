using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Localization
{
    // Keeps a fixed UI text in the current language. Add it to static labels (buttons, headers, settings rows).
    // Texts filled by code don't need it, they call Loc.T themselves.
    // Labels whose English text is in the Turkish table get this component automatically when a scene loads.
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedLabel : MonoBehaviour
    {
        [Tooltip("English text of the label. Empty uses the text written on the object.")]
        [SerializeField]
        private string source;

        private TMP_Text label;
        private string applied;

        private TMP_Text Label => label != null ? label : label = GetComponent<TMP_Text>();

        public string Source
        {
            get => source;
            set
            {
                source = value;
                applied = null;
                Apply();
            }
        }

        //------------- Setup -------------\\
        private void Awake()
        {
            if (string.IsNullOrEmpty(source)) source = Label.text;
        }

        private void OnEnable()
        {
            Loc.onLanguageChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            Loc.onLanguageChanged -= Apply;
        }

        private void Apply()
        {
            if (string.IsNullOrEmpty(source)) return;
            // Code wrote something else into the label: it owns the text from now on.
            if (applied != null && Label.text != applied) return;
            applied = Loc.T(source);
            Label.text = applied;
        }

        //------------- Auto Binding -------------\\
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                BindAll(root);
        }

        // Adds the component to every text under the object whose English text has a Turkish version.
        // Call it for UI that is spawned at runtime.
        public static void BindAll(GameObject root)
        {
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                var source = text.text;
                if (text.GetComponent<LocalizedLabel>() != null || !Loc.Has(source)) continue;
                // Read before AddComponent: on an active object its OnEnable already writes the Turkish text.
                text.gameObject.AddComponent<LocalizedLabel>().Source = source;
            }
        }
    }
}
