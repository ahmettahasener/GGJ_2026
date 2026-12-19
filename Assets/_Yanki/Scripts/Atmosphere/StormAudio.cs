using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Procedural blizzard sound, synthesised on the audio thread so it never loops audibly:
    /// - low rumble (brown noise, low-pass)
    /// - hiss of driven snow (band-passed white noise, brighter in gusts)
    /// - two resonant "howls" that glide with the gusts (wind around the tower)
    /// - a slow "breath" so the wind rises and falls on its own between scripted gusts
    /// Indoors everything is low-passed and quieter, as if heard through walls. A thin shell (the
    /// car) keeps more of it: the body booms in the gusts and the door seals whistle.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class StormAudio : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.8f;
        [SerializeField] private float rumbleGain = 0.85f;
        [SerializeField] private float hissGain = 1.6f;
        [SerializeField] private float howlGain = 0.3f;
        [SerializeField] private float howlBaseFrequency = 320f;
        [SerializeField] private float indoorCutoff = 520f;
        [SerializeField] private float indoorSmoothing = 1.5f;
        [SerializeField] private float buffetGain = 1.4f;
        [SerializeField] private float whistleGain = 0.34f;

        private struct Svf
        {
            public float low, band;

            /// <summary>Chamberlin state-variable filter. Returns band-pass; low-pass stays in .low.</summary>
            public float Process(float input, float f, float q)
            {
                low += f * band;
                float high = input - low - q * band;
                band += f * high;
                return band;
            }
        }

        // Written on the main thread, read on the audio thread.
        private volatile float storm;
        private volatile float gust;
        private volatile float indoor;
        private volatile float duck = 1f;

        private float indoorTarget;
        private float sampleRate = 48000f;
        private uint rng = 0x9E3779B9u;

        // DSP state (audio thread only), per channel up to stereo.
        private readonly float[] brown = new float[2];
        private readonly Svf[] rumbleFilter = new Svf[2];
        private readonly Svf[] hissFilter = new Svf[2];
        private readonly Svf[] howlFilterA = new Svf[2];
        private readonly Svf[] howlFilterB = new Svf[2];
        private readonly Svf[] wallFilter = new Svf[2];
        private readonly Svf[] buffetFilter = new Svf[2];
        private readonly Svf[] whistleFilter = new Svf[2];
        private float smoothStorm, smoothGust, smoothIndoor;
        private float howlWobblePhase;
        private float breath, breathTarget, breathTimer;

        private void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            AudioSource source = GetComponent<AudioSource>();
            source.clip = AudioClip.Create("StormCarrier", 1024, 1, (int)sampleRate, false);
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = true;
            if (Application.isPlaying && !source.isPlaying) source.Play();
        }

        public void SetStorm(float intensity, float gustAmount)
        {
            storm = Mathf.Clamp01(intensity);
            gust = Mathf.Clamp01(gustAmount);
        }

        public void SetIndoor(bool isIndoor) => indoorTarget = isIndoor ? 1f : 0f;

        /// <summary>0 = outdoors, 1 = thick walls; in between for thin shelters like the car.</summary>
        public void SetIndoor(float insulation) => indoorTarget = Mathf.Clamp01(insulation);

        private void Update()
        {
            indoor = Mathf.MoveTowards(indoor, indoorTarget, Time.deltaTime / Mathf.Max(0.05f, indoorSmoothing));
            duck = Yanki.Core.AudioMix.Ambient;
        }

        private float White()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (rng & 0xFFFFFF) / 8388608f - 1f;
        }

        private float Coefficient(float frequency)
        {
            return 2f * Mathf.Sin(Mathf.PI * Mathf.Min(frequency, sampleRate / 6.5f) / sampleRate);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            int usedChannels = Mathf.Min(channels, 2);
            float smoothing = 1f / (sampleRate * 0.25f);
            float breathSmoothing = 1f / (sampleRate * 3.5f);

            for (int i = 0; i < frames; i++)
            {
                smoothStorm += (storm - smoothStorm) * smoothing;
                smoothGust += (gust - smoothGust) * smoothing;
                smoothIndoor += (indoor - smoothIndoor) * smoothing;

                // Slow swells every 5-11 s (short swells read as breathing, not wind).
                breathTimer -= 1f / sampleRate;
                if (breathTimer <= 0f)
                {
                    breathTimer = 5f + (White() * 0.5f + 0.5f) * 6f;
                    float r = White() * 0.5f + 0.5f;
                    breathTarget = r * r;
                }
                breath += (breathTarget - breath) * breathSmoothing;

                float s = smoothStorm;
                float g = Mathf.Max(smoothGust, breath * s * 0.45f);
                float shelter = smoothIndoor;
                // Thin shells (around 0.5) boom and whistle; open air and thick walls do not.
                float shell = Mathf.Clamp01(shelter * (1f - shelter) * 4f);

                float hissF = Coefficient(900f + 2600f * g * (0.4f + s));
                howlWobblePhase += 0.37f / sampleRate * 6.2831853f;
                float wobble = Mathf.Sin(howlWobblePhase) * 0.08f;
                float howlFreq = howlBaseFrequency * (1f + 0.9f * g * s + wobble);
                float howlFA = Coefficient(howlFreq);
                float howlFB = Coefficient(howlFreq * 1.48f);
                float rumbleF = Coefficient(160f + 220f * s);
                float buffetF = Coefficient(130f + 90f * g);
                float whistleF = Coefficient(1150f + 700f * g);
                // Walls cut the highs; the cutoff falls exponentially with insulation.
                float wallF = Coefficient(16000f * Mathf.Pow(indoorCutoff / 16000f, shelter));

                float rumbleAmp = rumbleGain * (0.25f + 0.75f * s) * (0.7f + 0.5f * g);
                float hissAmp = hissGain * s * (0.35f + 0.9f * g) * (1f - shelter * 0.5f);
                float howlAmp = howlGain * Mathf.Max(0f, s - 0.15f) * (0.25f + g * g * 1.4f);
                float buffetAmp = buffetGain * shell * s * (0.15f + g * g * 1.6f);
                float whistleAmp = whistleGain * shell * Mathf.Max(0f, s - 0.3f) * g;
                float gain = masterVolume * Mathf.Lerp(1f, 0.3f, shelter * shelter) * duck;

                for (int c = 0; c < channels; c++)
                {
                    int ch = Mathf.Min(c, usedChannels - 1);
                    if (c >= 2)
                    {
                        data[i * channels + c] = data[i * channels + 1];
                        continue;
                    }

                    float white = White();
                    brown[ch] = brown[ch] * 0.996f + white * 0.06f;

                    float rumble = rumbleFilter[ch].Process(brown[ch], rumbleF, 0.8f) * 1.6f;
                    float hiss = hissFilter[ch].Process(white, hissF, 1.2f);
                    float howl = howlFilterA[ch].Process(white, howlFA, 0.05f) * 0.6f
                               + howlFilterB[ch].Process(white, howlFB, 0.07f) * 0.35f;
                    float buffet = buffetFilter[ch].Process(brown[ch], buffetF, 0.35f);
                    float whistle = whistleFilter[ch].Process(white, whistleF, 0.03f);

                    float mix = rumble * rumbleAmp + hiss * hissAmp + howl * howlAmp;
                    wallFilter[ch].Process(mix, wallF, 1.1f);
                    // The body panels and seals are inside the wall filter: they are heard directly.
                    float output = Mathf.Lerp(mix, wallFilter[ch].low, Mathf.Clamp01(shelter * 1.6f))
                                 + buffet * buffetAmp + whistle * whistleAmp;

                    // Soft clip keeps peaks of strong gusts from crackling.
                    output *= gain;
                    output = output / (1f + Mathf.Abs(output));
                    data[i * channels + c] = output;
                }
            }
        }
    }
}
