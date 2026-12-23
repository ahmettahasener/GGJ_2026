using System.Collections.Generic;
using UnityEngine;

namespace Yanki.Dialogue
{
    /// <summary>
    /// Unintelligible "murmur" voice, the way many indie horror games voice their characters:
    /// a breathy glottal buzz shaped by vowel formants, with consonant hisses and taps, driven
    /// syllable by syllable from the text being typed. It sounds like a person talking in the next
    /// room (or on a bad radio) without any words being understood. Runs on the audio thread.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VoiceSynth : MonoBehaviour
    {
        public enum Sound : byte { None, Vowel, Fricative, Plosive, Nasal, Liquid, Pause, LaughHa, LaughGap }

        private struct Phone
        {
            public Sound sound;
            public byte vowel;
        }

        private struct Svf
        {
            public float low, band;

            public float Process(float input, float f, float q)
            {
                low += f * band;
                float high = input - low - q * band;
                band += f * high;
                return band;
            }
        }

        // Turkish vowels a e ı i o ö u ü: F1, F2, F3 (adult male, Hz).
        private static readonly Vector3[] Formants =
        {
            new Vector3(700f, 1220f, 2600f), // a
            new Vector3(520f, 1800f, 2550f), // e
            new Vector3(420f, 1500f, 2450f), // ı
            new Vector3(300f, 2200f, 2950f), // i
            new Vector3(500f, 880f, 2450f),  // o
            new Vector3(440f, 1550f, 2300f), // ö
            new Vector3(340f, 820f, 2350f),  // u
            new Vector3(300f, 1650f, 2250f), // ü
        };

        [SerializeField] private float masterGain = 0.9f;

        private readonly Queue<Phone> pending = new Queue<Phone>();
        private readonly object gate = new object();

        // Main thread -> audio thread
        private volatile float baseF0 = 120f;
        private volatile float formantScale = 1f;
        private volatile bool radio;
        private volatile bool whisper;
        private volatile float volume;
        private volatile bool speaking;
        // Voice character (sex, age, the operator's inner voice).
        private volatile float tremorDepth;
        private volatile float tremorRate = 5.5f;
        private volatile float jitter = 0.008f;
        private volatile float breath = 0.12f;
        private volatile float slowness = 1f;
        private volatile bool inner;
        private float chorusPhase;
        private volatile bool ending;
        private volatile float laughLift = 1f;

        /// <summary>Loudest recent output sample (decays); diagnostics and tests read it.</summary>
        public float OutputPeak => outputPeak;
        private volatile float outputPeak;

        private float sampleRate = 48000f;
        private uint rng = 0x1234567u;

        // Audio-thread state
        private float glottalPhase;
        private float f1 = 500f, f2 = 1500f, f3 = 2500f;
        private Vector3 targetFormants = new Vector3(500f, 1500f, 2500f);
        private float voiced, voicedTarget;
        private float noiseLevel, noiseTarget, noiseFreq = 4000f;
        private float nasalHum;
        private int eventSamplesLeft;
        private float intonation, intonationTarget;
        private float lineTime;
        private float smoothVolume;
        private float lowpass, radioHp, radioLp;
        private Svf formant1, formant2, formant3, hiss;

        private void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            AudioSource source = GetComponent<AudioSource>();
            source.clip = AudioClip.Create("VoiceCarrier", 1024, 1, (int)sampleRate, false);
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = true;
            source.volume = 1f;
            if (!source.isPlaying) source.Play();
        }

        /// <summary>Starts a line: speaker pitch (database voice pitch ~0.8..1.3), radio or whisper colouring.</summary>
        public void BeginLine(float pitch, float lineVolume, bool overRadio, bool whispered)
        {
            // Low male voices around 95 Hz, higher voices up to ~210 Hz; formants rise a little with pitch.
            baseF0 = Mathf.Clamp(95f + (pitch - 0.8f) * 230f, 70f, 260f);
            formantScale = Mathf.Clamp(1f + (pitch - 1f) * 0.55f, 0.85f, 1.2f);
            tremorDepth = 0f;
            jitter = 0.008f;
            breath = 0.12f;
            slowness = 1f;
            inner = false;
            StartLine(lineVolume, overRadio, whispered);
        }

        /// <summary>
        /// Starts a line in a speaker's own voice. Men around 95-140 Hz, women 175-230 Hz with
        /// shorter vocal tracts (higher formants) and more air; the old shake (a slow tremor, an
        /// unsteady pitch), breathe more and speak more slowly. The operator's inner voice is a
        /// low, closed-mouth hum, doubled and muffled, like hearing oneself think aloud.
        /// </summary>
        public void BeginLine(VoiceProfile profile, float lineVolume, bool overRadio, bool whispered)
        {
            float h = Mathf.Clamp01(profile.height);
            bool female = profile.sex == VoiceSex.Female;
            float f0;
            float scale;
            if (female)
            {
                f0 = profile.Elderly ? Mathf.Lerp(158f, 188f, h) : Mathf.Lerp(178f, 232f, h);
                scale = profile.Elderly ? 1.11f : profile.Young ? 1.2f : 1.16f;
            }
            else
            {
                f0 = profile.Elderly ? Mathf.Lerp(104f, 128f, h) : profile.Young ? Mathf.Lerp(112f, 142f, h) : Mathf.Lerp(88f, 128f, h);
                scale = profile.Young ? 1.04f : profile.Elderly ? 0.97f : 1f;
            }
            baseF0 = f0;
            formantScale = scale;
            tremorDepth = profile.Elderly ? (female ? 0.045f : 0.035f) : 0f;
            tremorRate = profile.Elderly ? 5.2f + h : 5.5f;
            jitter = profile.Elderly ? 0.022f : profile.Young ? 0.006f : 0.009f;
            breath = female ? (profile.Elderly ? 0.3f : 0.2f) : (profile.Elderly ? 0.24f : 0.1f);
            slowness = profile.Elderly ? 1.18f : profile.Young ? 0.92f : 1f;
            inner = profile.inner;
            if (inner)
            {
                // The operator: a low, hoarse, half-swallowed murmur. Nobody else sounds like this,
                // so whenever it is heard the player knows it is him.
                baseF0 = 92f;
                formantScale = 0.9f;
                breath = 0.16f;
                jitter = 0.018f;
                slowness = 1.15f;
            }
            StartLine(lineVolume, overRadio, whispered && !inner);
        }

        private void StartLine(float lineVolume, bool overRadio, bool whispered)
        {
            radio = overRadio;
            whisper = whispered;
            laughLift = 1f;
            volume = lineVolume;
            lock (gate) pending.Clear();
            ending = false;
            speaking = true;
            // The carrier stops if the dialogue UI was hidden (object disabled) since the last line.
            AudioSource carrier = GetComponent<AudioSource>();
            if (carrier != null && carrier.enabled && gameObject.activeInHierarchy && !carrier.isPlaying) carrier.Play();
        }

        /// <summary>
        /// A laugh in the speaker's voice: breathy "ha" pulses that rise, then fall away. A woman's
        /// laugh is lifted well above the speaker's pitch (the radio's "a woman laughs" moments).
        /// Plays after whatever is queued, then the voice falls silent.
        /// </summary>
        public void Laugh(int pulses, bool female, float lineVolume, bool overRadio)
        {
            lock (gate)
            {
                for (int i = 0; i < pulses; i++)
                {
                    pending.Enqueue(new Phone { sound = Sound.LaughHa, vowel = (byte)i });
                    pending.Enqueue(new Phone { sound = Sound.LaughGap, vowel = (byte)i });
                }
            }
            laughLift = female ? 1.9f : 1.15f;
            radio = overRadio;
            whisper = false;
            volume = lineVolume;
            ending = true;
            speaking = true;
            AudioSource carrier = GetComponent<AudioSource>();
            if (carrier != null && carrier.enabled && gameObject.activeInHierarchy && !carrier.isPlaying) carrier.Play();
        }

        /// <summary>Line fully shown: finish the sounds already queued, then fall silent.</summary>
        public void EndLine()
        {
            ending = true;
        }

        /// <summary>Feeds one typed character; letters become sounds, punctuation a breath pause.</summary>
        public void Character(char c)
        {
            Phone e = Classify(char.ToLowerInvariant(c));
            if (e.sound == Sound.None) return;
            lock (gate)
            {
                if (pending.Count < 24) pending.Enqueue(e);
            }
        }

        private static Phone Classify(char c)
        {
            switch (c)
            {
                case 'a': case 'â': return Vowel(0);
                case 'e': return Vowel(1);
                case 'ı': return Vowel(2);
                case 'i': case 'î': return Vowel(3);
                case 'o': return Vowel(4);
                case 'ö': return Vowel(5);
                case 'u': case 'û': return Vowel(6);
                case 'ü': case 'y': return Vowel(7);
                case 's': case 'ş': case 'z': case 'f': case 'h': case 'c': case 'ç': case 'j': case 'v':
                    return new Phone { sound = Sound.Fricative };
                case 'p': case 't': case 'k': case 'b': case 'd': case 'g':
                    return new Phone { sound = Sound.Plosive };
                case 'm': case 'n':
                    return new Phone { sound = Sound.Nasal };
                case 'l': case 'r': case 'ğ':
                    return new Phone { sound = Sound.Liquid };
                case '.': case ',': case '?': case '!': case '…': case ';': case ':': case '—':
                    return new Phone { sound = Sound.Pause };
                default:
                    return new Phone { sound = Sound.None };
            }
        }

        private static Phone Vowel(int index) => new Phone { sound = Sound.Vowel, vowel = (byte)index };

        private float White()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (rng & 0xFFFFFF) / 8388608f - 1f;
        }

        private float Coefficient(float frequency) =>
            2f * Mathf.Sin(Mathf.PI * Mathf.Min(frequency, sampleRate / 6.5f) / sampleRate);

        private void NextEvent()
        {
            Phone e;
            int backlog;
            lock (gate)
            {
                if (pending.Count == 0)
                {
                    if (ending) speaking = false;
                    // Nothing typed lately: let the voice trail off.
                    voicedTarget = 0f;
                    noiseTarget = 0f;
                    eventSamplesLeft = (int)(sampleRate * 0.02f);
                    return;
                }
                e = pending.Dequeue();
                backlog = pending.Count;
            }

            // Text types faster than people speak: squeeze sounds when the queue builds up.
            float ms = sampleRate / 1000f * Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(backlog / 10f)) * slowness;
            switch (e.sound)
            {
                case Sound.Vowel:
                    targetFormants = Formants[e.vowel] * formantScale;
                    voicedTarget = 1f;
                    noiseTarget = 0.04f;
                    // The inner voice hums through a closed mouth: every vowel half-nasal.
                    nasalHum = inner ? 0.7f : 0f;
                    // Each vowel nudges the melody; stressed-sounding rises and falls.
                    intonationTarget = (White() * 0.5f) * 0.12f;
                    eventSamplesLeft = (int)(ms * (70f + (White() * 0.5f + 0.5f) * 50f));
                    break;
                case Sound.Fricative:
                    voicedTarget = inner ? 0.35f : 0.15f;
                    noiseTarget = inner ? 0.08f : 0.55f;
                    noiseFreq = 3200f + (White() * 0.5f + 0.5f) * 2600f;
                    eventSamplesLeft = (int)(ms * 45f);
                    break;
                case Sound.Plosive:
                    voicedTarget = 0f;
                    noiseTarget = inner ? 0.1f : 0.9f;
                    noiseFreq = 1800f + (White() * 0.5f + 0.5f) * 1500f;
                    eventSamplesLeft = (int)(ms * 18f);
                    break;
                case Sound.Nasal:
                    targetFormants = new Vector3(260f, 1100f, 2300f) * formantScale;
                    voicedTarget = 0.55f;
                    noiseTarget = 0f;
                    nasalHum = 1f;
                    eventSamplesLeft = (int)(ms * 40f);
                    break;
                case Sound.Liquid:
                    targetFormants = new Vector3(380f, 1300f, 2000f) * formantScale;
                    voicedTarget = 0.7f;
                    noiseTarget = 0f;
                    eventSamplesLeft = (int)(ms * 30f);
                    break;
                case Sound.LaughHa:
                    targetFormants = Formants[e.vowel % 3 == 2 ? 1 : 0] * formantScale * (laughLift > 1.5f ? 1.12f : 1f);
                    voicedTarget = 1f;
                    noiseTarget = 0.35f;     // breathy
                    noiseFreq = 1600f;
                    // Up on the first pulses, then sliding down: the shape of a real laugh.
                    intonationTarget = 0.28f - e.vowel * 0.055f;
                    eventSamplesLeft = (int)(sampleRate * (0.085f + (e.vowel % 2) * 0.02f));
                    return;
                case Sound.LaughGap:
                    voicedTarget = 0f;
                    noiseTarget = 0.18f;     // the "h" of the next ha
                    noiseFreq = 1400f;
                    eventSamplesLeft = (int)(sampleRate * (0.055f + e.vowel * 0.006f));
                    return;
                case Sound.Pause:
                    voicedTarget = 0f;
                    noiseTarget = 0.02f;
                    intonationTarget = -0.06f;
                    eventSamplesLeft = (int)(ms * 160f);
                    break;
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            float peak = outputPeak;
            float glide = 1f / (sampleRate * 0.03f);   // formant glide ~30 ms
            float envAttack = 1f / (sampleRate * 0.012f);
            float envRelease = 1f / (sampleRate * 0.05f);
            float volSmooth = 1f / (sampleRate * 0.08f);
            float lpCoef = radio ? 0f : 1f - Mathf.Exp(-2f * Mathf.PI * (inner ? 1500f : 2400f) / sampleRate);
            float radioHpCoef = 1f - Mathf.Exp(-2f * Mathf.PI * 450f / sampleRate);
            float radioLpCoef = 1f - Mathf.Exp(-2f * Mathf.PI * 2700f / sampleRate);

            for (int i = 0; i < frames; i++)
            {
                if (--eventSamplesLeft <= 0)
                {
                    if (speaking) NextEvent();
                    else
                    {
                        voicedTarget = 0f;
                        noiseTarget = 0f;
                        eventSamplesLeft = 256;
                        lock (gate) pending.Clear();
                    }
                }

                smoothVolume += ((speaking ? volume : 0f) - smoothVolume) * volSmooth;
                f1 += (targetFormants.x - f1) * glide;
                f2 += (targetFormants.y - f2) * glide;
                f3 += (targetFormants.z - f3) * glide;
                voiced += (voicedTarget - voiced) * (voicedTarget > voiced ? envAttack : envRelease);
                noiseLevel += (noiseTarget - noiseLevel) * (noiseTarget > noiseLevel ? envAttack * 2f : envRelease);
                intonation += (intonationTarget - intonation) * glide * 0.3f;
                lineTime += 1f / sampleRate;

                // Glottal source: a softened sawtooth with jitter (vocal fry at low levels), slow drift.
                float drift = Mathf.Sin(lineTime * 2.1f) * 0.03f + Mathf.Sin(lineTime * 0.7f) * 0.04f;
                float tremor = tremorDepth > 0f ? Mathf.Sin(lineTime * 6.2831853f * tremorRate) * tremorDepth : 0f;
                float f0 = baseF0 * laughLift * (1f + intonation + drift + tremor + White() * jitter);
                glottalPhase += f0 / sampleRate;
                if (glottalPhase >= 1f) glottalPhase -= 1f;
                float saw = 1f - 2f * glottalPhase;
                float pulse = saw * saw * saw;                 // rounder than a saw: fewer harsh highs
                if (inner)
                {
                    // A second, slightly detuned voice under the first: one's own voice heard from inside.
                    chorusPhase += f0 * 0.993f / sampleRate;
                    if (chorusPhase >= 1f) chorusPhase -= 1f;
                    float saw2 = 1f - 2f * chorusPhase;
                    pulse = pulse * 0.6f + saw2 * saw2 * saw2 * 0.5f;
                }
                float white = White();
                // Old voices shimmer: the loudness wobbles a little from cycle to cycle.
                if (tremorDepth > 0f) pulse *= 1f + tremor * 3f;
                float source = whisper ? white * 0.6f : pulse * (1f - breath * 0.5f) + white * breath;

                float a = formant1.Process(source, Coefficient(f1), 0.22f);
                float b = formant2.Process(source, Coefficient(f2), 0.16f);
                float c = formant3.Process(source, Coefficient(f3), 0.12f);
                float vowel = a * 1f + b * 0.55f + c * 0.25f;
                if (nasalHum > 0f) vowel = Mathf.Lerp(vowel, a * 1.3f, 0.6f);

                float fric = hiss.Process(white, Coefficient(noiseFreq), 0.6f);
                float sample = vowel * voiced * 0.5f + fric * noiseLevel * 0.25f;

                if (radio)
                {
                    radioHp += (sample - radioHp) * radioHpCoef;
                    float band = sample - radioHp;
                    radioLp += (band - radioLp) * radioLpCoef;
                    sample = Mathf.Clamp(radioLp * 3.4f, -0.9f, 0.9f);
                }
                else
                {
                    lowpass += (sample - lowpass) * lpCoef;
                    sample = lowpass;
                }

                sample *= smoothVolume * masterGain;
                sample = sample / (1f + Mathf.Abs(sample));
                for (int ch = 0; ch < channels; ch++) data[i * channels + ch] = sample;
                float magnitude = Mathf.Abs(sample);
                peak = magnitude > peak ? magnitude : peak * 0.99995f;
            }
            outputPeak = peak;
        }
    }
}
