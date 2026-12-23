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
        [SerializeField, Range(0f, 1f)] private float faceVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float radioVolume = 0.95f;
        [SerializeField, Range(0f, 1f)] private float thoughtVolume = 0.32f;
        [SerializeField, Range(0f, 1f)] private float barkVolume = 0.7f;

        private VoiceSynth synth;
        private VoiceSynth radioSynth;
        private AudioSource radioStatic;
        private VoiceSynth lastSynth;
        // Barks and overheard talk come out of the speaker's own body, in the room.
        private VoiceSynth roomSynth;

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

        /// <summary>
        /// Radio voices come out of the set on the radio desk: heard across the room, dull from
        /// the next floor (AudioOcclusion). Built once the scare anchors exist.
        /// </summary>
        private void Start()
        {
            var director = Yanki.Scenario.Scares.ScareDirector.Instance;
            if (director == null || !director.TryAnchor("radio_desk", out Transform desk)) return;
            var go = new GameObject("RadioVoiceSynth");
            go.transform.SetParent(desk, false);
            var source = go.AddComponent<AudioSource>();
            source.priority = 5;
            radioSynth = go.AddComponent<VoiceSynth>();
            Yanki.Atmosphere.AudioOcclusion.Attach(source, 2.2f, 40f);
            source.spread = 60f;

            var staticGo = new GameObject("RadioStatic");
            staticGo.transform.SetParent(desk, false);
            radioStatic = staticGo.AddComponent<AudioSource>();
            radioStatic.clip = staticSource != null && staticSource.clip != null ? staticSource.clip : CreateStatic();
            radioStatic.loop = true;
            radioStatic.playOnAwake = false;
            radioStatic.volume = staticSource != null ? staticSource.volume : 0.6f;
            Yanki.Atmosphere.AudioOcclusion.Attach(radioStatic, 2f, 30f);
        }

        public void BeginLine(DialogueMode mode, float pitch)
        {
            if (synth == null) return;
            VoiceSynth target = mode == DialogueMode.Radio && radioSynth != null ? radioSynth : synth;
            if (lastSynth != null && lastSynth != target) lastSynth.EndLine();
            lastSynth = target;
            float volume = mode == DialogueMode.Thought ? thoughtVolume
                         : mode == DialogueMode.Radio ? radioVolume
                         : mode == DialogueMode.Bark ? barkVolume
                         : faceVolume;
            target.BeginLine(pitch, volume, mode == DialogueMode.Radio, mode == DialogueMode.Thought);
        }

        /// <summary>
        /// A line in the speaker's own voice (a man, a woman, old or young; the operator's thoughts
        /// in a voice nobody else has). Radio lines come from the set; a bark with a body to come
        /// from is heard from where that person stands.
        /// </summary>
        public void BeginLine(DialogueMode mode, string speakerId, float pitch, Transform from)
        {
            if (synth == null) return;
            VoiceSynth target = mode == DialogueMode.Radio && radioSynth != null ? radioSynth : synth;
            if (mode == DialogueMode.Bark && from != null)
            {
                EnsureRoomSynth();
                roomSynth.transform.SetParent(from, false);
                roomSynth.transform.localPosition = Vector3.up * 1.6f;
                target = roomSynth;
            }
            if (lastSynth != null && lastSynth != target) lastSynth.EndLine();
            lastSynth = target;
            VoiceProfile profile = VoiceProfiles.For(speakerId);
            // The operator (thinking or talking): his own murmur, louder than anyone's thoughts.
            float volume = profile.inner ? operatorVolume
                         : mode == DialogueMode.Thought ? innerVolume
                         : mode == DialogueMode.Radio ? radioVolume
                         : mode == DialogueMode.Bark ? (target == roomSynth ? 1f : barkVolume)
                         : faceVolume;
            target.BeginLine(profile, volume, mode == DialogueMode.Radio, mode == DialogueMode.Thought && !profile.inner);
        }

        [SerializeField, Range(0f, 1f)] private float innerVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float operatorVolume = 0.85f;

        private void EnsureRoomSynth()
        {
            if (roomSynth != null) return;
            var go = new GameObject("RoomVoiceSynth");
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            if (faceSource != null) source.outputAudioMixerGroup = faceSource.outputAudioMixerGroup;
            source.priority = 6;
            roomSynth = go.AddComponent<VoiceSynth>();
            // Heard in the room, fading with distance and dulled through walls.
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 16f;
            source.dopplerLevel = 0f;
            Yanki.Atmosphere.AudioOcclusion.Attach(source, 1.5f, 16f);
        }

        public void Character(char c) => (lastSynth != null ? lastSynth : synth)?.Character(c);

        /// <summary>A laugh after the line (stage directions like "[Güler.]"); a woman's laugh is pitched up.</summary>
        public void Laugh(DialogueMode mode, bool female)
        {
            if (synth == null) return;
            float volume = mode == DialogueMode.Radio ? radioVolume : mode == DialogueMode.Bark ? barkVolume : faceVolume;
            VoiceSynth target = mode == DialogueMode.Radio && radioSynth != null ? radioSynth
                              : lastSynth == roomSynth && roomSynth != null ? roomSynth : synth;
            target.Laugh(female ? 7 : 5, female, volume, mode == DialogueMode.Radio);
        }

        public void EndLine() => (lastSynth != null ? lastSynth : synth)?.EndLine();

        /// <summary>Old per-letter API; the murmur is driven by Character() now.</summary>
        public void Blip(DialogueMode mode, float basePitch) { }

        public void SetRadioStatic(bool on)
        {
            if (radioStatic != null)
            {
                if (on && !radioStatic.isPlaying) radioStatic.Play();
                else if (!on && radioStatic.isPlaying) radioStatic.Stop();
                return;
            }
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
