using UnityEngine;

namespace GameOptions
{
    // Put next to an AudioSource (e.g. menu music) so its volume follows the matching settings slider.
    [RequireComponent(typeof(AudioSource))]
    public class AudioVolumeChannel : MonoBehaviour
    {
        public enum Channel
        {
            Music,
            Effect,
            UI
        }

        //------------- Settings -------------\\
        [SerializeField]
        private Channel channel = Channel.Music;
        [Tooltip("Volume at 100% on the slider.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float baseVolume = 1f;

        private AudioSource source;

        //------------- Setup -------------\\
        private void Awake()
        {
            source = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            GameSettings.onChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            GameSettings.onChanged -= Apply;
        }

        //------------- Core Code -------------\\
        private void Apply()
        {
            source.volume = baseVolume * channel switch
            {
                Channel.Music => GameSettings.MusicVolume,
                Channel.Effect => GameSettings.EffectVolume,
                _ => GameSettings.UIVolume
            };
        }
    }
}
