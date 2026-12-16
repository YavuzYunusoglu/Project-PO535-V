using UnityEngine;

namespace DialogueSystem
{
    // Plays typing blips and voice over clips.
    public class DialogueAudio : MonoBehaviour
    {
        // Game side volume (e.g. an effects slider), multiplies blip and voice volumes.
        public static float VolumeScale = 1f;

        [SerializeField]
        private AudioSource blipSource;
        [SerializeField]
        private AudioSource voiceSource;

        private void Awake()
        {
            if (blipSource == null) blipSource = CreateSource();
            if (voiceSource == null) voiceSource = CreateSource();
        }

        private AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        // Called for every revealed character.
        public void PlayBlip(DialogueLine line, DialogueSettings settings, char character, int revealedCount)
        {
            if (!settings.useBlips || char.IsWhiteSpace(character)) return;
            if (settings.useVoiceClips && line.voiceClip != null) return; // Voice over replaces blips.
            if (revealedCount % Mathf.Max(1, settings.blipEveryNCharacters) != 0) return;

            var clip = line.speaker != null && line.speaker.blipClip != null ? line.speaker.blipClip : settings.defaultBlip;
            if (clip == null) return;

            var basePitch = line.speaker != null ? line.speaker.blipPitch : 1f;
            blipSource.pitch = basePitch + Random.Range(settings.blipPitchVariation.x, settings.blipPitchVariation.y);
            blipSource.PlayOneShot(clip, settings.blipVolume * VolumeScale);
        }

        public void PlayVoice(DialogueLine line, DialogueSettings settings)
        {
            voiceSource.Stop();
            if (!settings.useVoiceClips || line.voiceClip == null) return;
            voiceSource.clip = line.voiceClip;
            voiceSource.volume = settings.voiceVolume * VolumeScale;
            voiceSource.Play();
        }

        public void StopAll()
        {
            if (blipSource != null) blipSource.Stop();
            if (voiceSource != null) voiceSource.Stop();
        }
    }
}
