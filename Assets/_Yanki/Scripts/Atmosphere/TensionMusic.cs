using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// The score. Underneath, synthesised on the audio thread: a soft pipe-organ drone that drifts
    /// between minor chords, now and then a lone violin line, a high tremolo cluster when tense.
    /// Over it, recorded horror music (CC0, OpenGameArt): long dread pieces come and go with
    /// silences between them, louder as the days get worse; when something hunts the player a
    /// pursuit track slams in and rides the panic, and drains away when it is over.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class TensionMusic : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.16f;
        [SerializeField, Range(0f, 1f)] private float intensity = 0.25f;
        [SerializeField] private float chordSeconds = 14f;
        [SerializeField] private AudioClip[] dreadTracks;
        [SerializeField] private AudioClip[] chaseTracks;
        [SerializeField, Range(0f, 1f)] private float dreadVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] private float chaseVolume = 0.8f;
        [SerializeField] private Vector2 dreadSilence = new Vector2(25f, 70f);
        [SerializeField] private Vector2 dreadLength = new Vector2(120f, 220f);

        // Chord roots in semitones from D2 (D minor drift: Dm, Bb, Gm, A(sus), Dm(add9)...).
        private static readonly int[][] Chords =
        {
            new[] { 0, 7, 12, 15 },
            new[] { -4, 3, 8, 12 },
            new[] { -7, 0, 5, 10 },
            new[] { -5, 2, 7, 14 },
            new[] { 0, 7, 14, 15 },
            new[] { -2, 5, 10, 13 },
        };

        // Violin phrase notes in semitones from D4; the last is the "wrong" one held longest.
        private static readonly int[][] Phrases =
        {
            new[] { 0, 3, 1 },
            new[] { 7, 5, 6 },
            new[] { 3, 2, -1 },
            new[] { 10, 8, 7, 8 },
        };

        private const float D2 = 73.416f;
        private const float D4 = 293.66f;

        private volatile float intensityShared;
        private volatile float panicShared;
        private float pulsePhase, pulseEnv;
        private volatile float volumeShared;
        private float sampleRate = 48000f;
        private uint rng = 0x2545F491u;

        // Organ state.
        private readonly float[] organPhase = new float[8];
        private readonly float[] organFreq = new float[4];
        private readonly float[] organTarget = new float[4];
        private int chordIndex;
        private float chordTimer;

        // Violin state.
        private float violinPhase, violinFreq, violinTarget, violinEnv, violinEnvTarget, vibratoPhase;
        private float violinLp, violinBand, violinLow;
        private int[] phrase;
        private int phraseNote;
        private float noteTimer, restTimer = 8f;

        // Tremolo cluster.
        private float clusterPhaseA, clusterPhaseB, tremoloPhase, clusterEnv;

        private float organLp;

        private void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            AudioSource source = GetComponent<AudioSource>();
            source.clip = AudioClip.Create("MusicCarrier", 1024, 1, (int)sampleRate, false);
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = true;
            source.volume = 1f;
            if (Application.isPlaying && !source.isPlaying) source.Play();
            SetChord(0, true);
            dreadSource = MakeTrackSource("DreadTrack", 30);
            chaseSource = MakeTrackSource("ChaseTrack", 15);
        }

        private AudioSource dreadSource, chaseSource;
        private float dreadLevel, chaseLevel, calmFor;
        private int lastDread = -1;

        private AudioSource MakeTrackSource(string sourceName, int priority)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var track = go.AddComponent<AudioSource>();
            track.playOnAwake = false;
            track.loop = false;
            track.spatialBlend = 0f;
            track.priority = priority;
            track.volume = 0f;
            return track;
        }

        private void Start()
        {
            if (dreadTracks != null && dreadTracks.Length > 0) StartCoroutine(DreadLoop());
        }

        /// <summary>A dread piece, then a silence, then another; never the same one twice running.</summary>
        private System.Collections.IEnumerator DreadLoop()
        {
            yield return new WaitForSeconds(Random.Range(15f, 30f));
            while (true)
            {
                int pick = Random.Range(0, dreadTracks.Length);
                if (dreadTracks.Length > 1 && pick == lastDread) pick = (pick + 1) % dreadTracks.Length;
                lastDread = pick;
                AudioClip clip = dreadTracks[pick];
                if (clip != null)
                {
                    dreadSource.clip = clip;
                    dreadSource.time = 0f;
                    dreadSource.Play();
                    float length = Mathf.Min(clip.length, Random.Range(dreadLength.x, dreadLength.y));
                    for (float t = 0f; t < length && dreadSource.isPlaying; t += Time.deltaTime)
                    {
                        // Fades in over 8 s, out over the last 10.
                        dreadLevel = Mathf.Min(Mathf.Clamp01(t / 8f), Mathf.Clamp01((length - t) / 10f));
                        yield return null;
                    }
                    dreadLevel = 0f;
                    dreadSource.Stop();
                }
                yield return new WaitForSeconds(Random.Range(dreadSilence.x, dreadSilence.y));
            }
        }

        /// <summary>The pursuit track follows the panic: in hard, out slowly once it has been calm a while.</summary>
        private void UpdateChase(float panic)
        {
            if (chaseSource == null || chaseTracks == null || chaseTracks.Length == 0) return;
            if (panic > 0.2f)
            {
                calmFor = 0f;
                if (!chaseSource.isPlaying)
                {
                    chaseSource.clip = chaseTracks[Random.Range(0, chaseTracks.Length)];
                    chaseSource.loop = true;
                    chaseSource.time = 0f;
                    chaseSource.Play();
                }
                chaseLevel = Mathf.MoveTowards(chaseLevel, Mathf.Lerp(0.55f, 1f, panic), Time.deltaTime * 3f);
            }
            else
            {
                calmFor += Time.deltaTime;
                if (calmFor > 1.5f) chaseLevel = Mathf.MoveTowards(chaseLevel, 0f, Time.deltaTime * 0.4f);
                if (chaseLevel <= 0f && chaseSource.isPlaying) chaseSource.Stop();
            }
            // Under the stingers like everything else, but never all the way down mid-chase.
            chaseSource.volume = chaseVolume * chaseLevel * Mathf.Max(0.5f, Yanki.Core.AudioMix.Ambient);
        }

        public static TensionMusic Instance { get; private set; }

        /// <summary>
        /// 0..1 chase panic, set every frame by whatever is hunting the player: the score jumps to
        /// full intensity, gets louder (above the ducking), the tremolo races, and a low pounding
        /// pulse comes in, faster the closer it gets.
        /// </summary>
        public float Panic { get; set; }

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>0 = almost only the organ, 1 = violin present and a tremolo cluster on top.</summary>
        public float Intensity
        {
            get => intensity;
            set => intensity = Mathf.Clamp01(value);
        }

        private void Update()
        {
            // Days get worse: the score leans in a little more each day of the shift.
            if (Yanki.Core.Game.World != null)
                intensity = Mathf.MoveTowards(intensity, Mathf.Clamp01(0.1f + Yanki.Core.Game.World.day * 0.08f), Time.deltaTime * 0.05f);
            float panic = Mathf.Clamp01(Panic);
            intensityShared = Mathf.Max(intensity, panic);
            panicShared = panic;
            UpdateChase(panic);
            // The recorded dread pieces sit back while the chase plays; the organ drone thins
            // under them.
            if (dreadSource != null)
                dreadSource.volume = dreadVolume * dreadLevel * Mathf.Lerp(0.6f, 1.1f, intensity) * (1f - chaseLevel) * Yanki.Core.AudioMix.Ambient;
            float under = 1f - dreadLevel * 0.5f - chaseLevel * 0.6f;
            volumeShared = masterVolume * Mathf.Max(0.2f, under) * Mathf.Lerp(Yanki.Core.AudioMix.Ambient, 2.6f, panic);
        }

#if UNITY_EDITOR
        public void ConfigureTracks(AudioClip[] dread, AudioClip[] chase)
        {
            dreadTracks = dread;
            chaseTracks = chase;
        }
#endif

        private void SetChord(int index, bool snap)
        {
            chordIndex = index % Chords.Length;
            int[] chord = Chords[chordIndex];
            for (int v = 0; v < 4; v++)
            {
                organTarget[v] = D2 * Mathf.Pow(2f, chord[v] / 12f);
                if (snap) organFreq[v] = organTarget[v];
            }
        }

        private float White()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (rng & 0xFFFFFF) / 8388608f - 1f;
        }

        private float Random01() => White() * 0.5f + 0.5f;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            float dt = 1f / sampleRate;
            float inten = intensityShared;
            float vol = volumeShared;
            float panic = panicShared;
            const float twoPi = 6.2831853f;

            for (int i = 0; i < frames; i++)
            {
                // --- chord drift: voices glide slowly to the next chord.
                chordTimer += dt;
                if (chordTimer >= chordSeconds)
                {
                    chordTimer = 0f;
                    SetChord(chordIndex + 1 + (Random01() < 0.3f ? 1 : 0), false);
                }

                float organ = 0f;
                for (int v = 0; v < 4; v++)
                {
                    organFreq[v] += (organTarget[v] - organFreq[v]) * dt * 0.6f;
                    // Flue pipe: fundamental, a quiet octave and a faint twelfth, slightly detuned pair.
                    organPhase[v] += organFreq[v] * dt;
                    organPhase[v + 4] += organFreq[v] * 1.003f * dt;
                    if (organPhase[v] > 1f) organPhase[v] -= 1f;
                    if (organPhase[v + 4] > 1f) organPhase[v + 4] -= 1f;
                    float p = organPhase[v] * twoPi, q = organPhase[v + 4] * twoPi;
                    organ += Mathf.Sin(p) * 0.5f + Mathf.Sin(q) * 0.5f + Mathf.Sin(p * 2f) * 0.18f + Mathf.Sin(p * 3f) * 0.06f;
                }
                // Breathing swell so the drone never sits completely still.
                float swell = 0.75f + 0.25f * Mathf.Sin(chordTimer / chordSeconds * Mathf.PI);
                organ *= 0.12f * swell;
                organLp += (organ - organLp) * 0.08f;

                // --- violin: rests, then a phrase of long bowed notes.
                if (phrase == null)
                {
                    restTimer -= dt;
                    violinEnvTarget = 0f;
                    if (restTimer <= 0f)
                    {
                        phrase = Phrases[(int)(Random01() * Phrases.Length) % Phrases.Length];
                        phraseNote = 0;
                        noteTimer = 0f;
                    }
                }
                else
                {
                    noteTimer -= dt;
                    if (noteTimer <= 0f)
                    {
                        if (phraseNote >= phrase.Length)
                        {
                            phrase = null;
                            restTimer = Mathf.Lerp(22f, 9f, inten) + Random01() * 10f;
                        }
                        else
                        {
                            bool last = phraseNote == phrase.Length - 1;
                            violinTarget = D4 * Mathf.Pow(2f, phrase[phraseNote] / 12f);
                            if (violinFreq <= 0f) violinFreq = violinTarget;
                            noteTimer = (last ? 6.5f : 3.2f) + Random01() * 1.5f;
                            violinEnvTarget = last ? 0.9f : 0.7f;
                            phraseNote++;
                        }
                    }
                }

                // Portamento between notes, bow swells in and out slowly.
                violinFreq += (violinTarget - violinFreq) * dt * 3f;
                float bowRate = violinEnvTarget > violinEnv ? 0.45f : 0.25f;
                violinEnv += (violinEnvTarget - violinEnv) * dt * bowRate;
                if (phrase != null && noteTimer < 1.2f) violinEnv *= 1f - dt * 0.6f;

                vibratoPhase += dt * 5.2f;
                float vibrato = 1f + Mathf.Sin(vibratoPhase * twoPi) * 0.006f * Mathf.Clamp01(violinEnv * 1.5f);
                violinPhase += violinFreq * vibrato * dt;
                if (violinPhase > 1f) violinPhase -= 1f;
                float saw = 2f * violinPhase - 1f;
                // Body resonance (~1 kHz band) plus bow noise, then a soft low-pass.
                float bodyF = 2f * Mathf.Sin(Mathf.PI * 1100f / sampleRate);
                float input = saw + White() * 0.05f;
                violinLow += bodyF * violinBand;
                violinBand += bodyF * (input - violinLow - 0.9f * violinBand);
                float violinRaw = violinLow * 0.6f + violinBand * 0.5f;
                violinLp += (violinRaw - violinLp) * 0.25f;
                float violin = violinLp * violinEnv * (0.05f + 0.07f * inten);

                // --- high tremolo cluster (two close notes) only when tense.
                clusterEnv += ((inten > 0.55f ? (inten - 0.55f) * 2f : 0f) - clusterEnv) * dt * (0.2f + panic * 4f);
                clusterPhaseA += 1174.7f * dt;
                clusterPhaseB += 1244.5f * dt;
                tremoloPhase += (11f + panic * 10f) * dt;
                if (clusterPhaseA > 1f) clusterPhaseA -= 1f;
                if (clusterPhaseB > 1f) clusterPhaseB -= 1f;
                float tremolo = 0.5f + 0.5f * Mathf.Sin(tremoloPhase * twoPi);
                float cluster = (Mathf.Sin(clusterPhaseA * twoPi) + Mathf.Sin(clusterPhaseB * twoPi)) * tremolo * clusterEnv * 0.015f * (1f + panic * 3f);

                // --- chase pulse: a low drum-like thud, 1.4 to 3.4 beats a second with panic.
                float pulse = 0f;
                if (panic > 0.01f)
                {
                    pulsePhase += (1.4f + panic * 2f) * dt;
                    if (pulsePhase >= 1f) { pulsePhase -= 1f; pulseEnv = 1f; }
                    pulseEnv *= 1f - dt * 9f;
                    pulse = Mathf.Sin(pulsePhase * twoPi * 55f) * pulseEnv * panic * 0.05f;
                }

                float sample = (organLp + violin + cluster + pulse) * vol * 3f;
                sample = sample / (1f + Mathf.Abs(sample));
                for (int ch = 0; ch < channels; ch++) data[i * channels + ch] = sample;
            }
        }
    }
}
