using UnityEngine;

namespace Yanki.Dialogue
{
    /// <summary>
    /// Character "voices" without voice acting: an unintelligible murmur (VoiceSynth) that follows
    /// the typed text syllable by syllable, like the mumbled speech of indie horror games.
    /// Radio lines are band-limited and crunchy, with a static hiss loop underneath; inner thoughts
    /// are a faint whisper. Everything is generated at runtime, so no audio assets are required.
    /// (The class keeps its old name so scene references stay intact.)
    /// </summary>
    public class BlipVoice : MonoBehaviour
    {
        [SerializeField] private AudioSource faceSource;
        [SerializeField] private AudioSource radioSource;
        [SerializeField] private AudioSource staticSource;
        [SerializeField, Range(0f, 1f)] private float faceVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float radioVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float thoughtVolume = 0.12f;
        [SerializeField, Range(0f, 1f)] private float barkVolume = 0.35f;

        private VoiceSynth synth;

        private void Awake()
        {
            var go = new GameObject("VoiceSynth");
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            if (faceSource != null) source.outputAudioMixerGroup = faceSource.outputAudioMixerGroup;
            source.priority = 5;
            synth = go.AddComponent<VoiceSynth>();

            if (staticSource != null)
            {
                staticSource.clip = CreateStatic();
                staticSource.loop = true;
                staticSource.playOnAwake = false;
            }
        }

        public void BeginLine(DialogueMode mode, float pitch)
        {
            if (synth == null) return;
            float volume = mode == DialogueMode.Thought ? thoughtVolume
                         : mode == DialogueMode.Radio ? radioVolume
                         : mode == DialogueMode.Bark ? barkVolume
                         : faceVolume;
            synth.BeginLine(pitch, volume, mode == DialogueMode.Radio, mode == DialogueMode.Thought);
        }

        public void Character(char c) => synth?.Character(c);

        public void EndLine() => synth?.EndLine();

        /// <summary>Old per-letter API; the murmur is driven by Character() now.</summary>
        public void Blip(DialogueMode mode, float basePitch) { }

        public void SetRadioStatic(bool on)
        {
            if (staticSource == null) return;
            if (on && !staticSource.isPlaying) staticSource.Play();
            else if (!on && staticSource.isPlaying) staticSource.Stop();
        }

        private static AudioClip CreateStatic()
        {
            const int sampleRate = 22050;
            const float length = 2f;
            int count = Mathf.CeilToInt(sampleRate * length);
            var data = new float[count];
            var random = new System.Random(1979);
            float previous = 0f;

            for (int i = 0; i < count; i++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                previous = Mathf.Lerp(previous, white, 0.35f); // crude low-pass: softer hiss
                float crackle = random.NextDouble() < 0.0008 ? (float)random.NextDouble() * 0.8f : 0f;
                data[i] = previous * 0.12f + crackle;
            }

            AudioClip clip = AudioClip.Create("RadioStatic", count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
