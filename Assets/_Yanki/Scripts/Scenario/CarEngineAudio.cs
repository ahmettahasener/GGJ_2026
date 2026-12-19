using UnityEngine;

namespace Yanki.Scenario
{
    /// <summary>
    /// A big old pickup heard from the passenger seat, synthesised on the audio thread:
    /// - V8 at low revs: eight firings per two crank turns with uneven strength (the cross-plane
    ///   "burble"), each one a soft thump through the exhaust, low-passed twice so nothing whines;
    /// - tyres on packed snow: short random crunch grains whose density follows the speed,
    ///   over a low tyre roar, with the odd thump when a wheel hits a rut;
    /// - air rushing past the body, growing with speed.
    /// CarIntroSequence feeds it speed and throttle. Storm wind comes from StormAudio.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class CarEngineAudio : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.7f;

        [Header("Engine")]
        [SerializeField] private float idleRpm = 650f;
        [SerializeField] private float rpmPerMetrePerSecond = 85f;
        [SerializeField] private float maxRpm = 2600f;
        [SerializeField] private float engineGain = 1.4f;
        [SerializeField] private float engineCutoff = 420f;
        [SerializeField] private float startStopSeconds = 1.2f;

        [Header("Road")]
        [SerializeField] private float crunchGain = 0f;      // engine only (asked for): no tyre crunch
        [SerializeField] private float crunchGrainsPerSecond = 260f;
        [SerializeField] private float roarGain = 0f;
        [SerializeField] private float thumpGain = 0f;
        [SerializeField] private float airGain = 0f;
        [SerializeField] private float topSpeed = 12f;

        // Relative strength of the eight cylinders in firing order: uneven = V8 burble.
        private static readonly float[] CylinderGain = { 1f, 0.62f, 0.88f, 0.7f, 0.96f, 0.57f, 0.92f, 0.74f };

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

        private struct Grain
        {
            public float env, decay, f, panL, panR;
            public Svf filter;
        }

        // Main thread -> audio thread
        private volatile float targetRpm;
        private volatile float targetLoad;
        private volatile float targetSpeed;
        private volatile float targetOn = 1f;

        private float sampleRate = 48000f;
        private uint rng = 0x2545F491u;

        // Audio thread state
        private float rpm, load, speed01, on;
        private float phase;
        private int cylinder;
        private float pulseGain = 1f;
        private float dc;
        private float brownA, brownB;
        private Svf engineA, engineB, exhaust, roarL, roarR, air;
        private readonly Grain[] grains = new Grain[3];
        private int nextGrain;
        private float thumpEnv, thumpPhase, thumpFreq, thumpTimer = 1f;
        private volatile int crankSamples;
        private float crankPhase, whinePhase;
        private Svf crankFilter;

        private void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            targetRpm = rpm = idleRpm;
            AudioSource source = GetComponent<AudioSource>();
            source.clip = AudioClip.Create("EngineCarrier", 1024, 1, (int)sampleRate, false);
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = true;
            source.volume = 1f;
            if (Application.isPlaying && !source.isPlaying) source.Play();
        }

        /// <summary>Speed in m/s and throttle 0..1 (positive acceleration = load).</summary>
        public void SetDrive(float metresPerSecond, float throttle)
        {
            float rpmTarget = idleRpm + Mathf.Max(0f, metresPerSecond) * rpmPerMetrePerSecond;
            targetRpm = Mathf.Min(maxRpm, rpmTarget * (1f + 0.06f * Mathf.Clamp01(throttle)));
            targetLoad = Mathf.Clamp01(0.2f + throttle * 0.8f);
            targetSpeed = Mathf.Clamp01(metresPerSecond / Mathf.Max(1f, topSpeed));
        }

        /// <summary>Starts or stops the engine (fades over a second or so).</summary>
        public void SetRunning(bool running) => targetOn = running ? 1f : 0f;

        /// <summary>The starter motor turning the engine over for a moment, before it catches.</summary>
        public void Crank(float seconds = 1.1f) => crankSamples = (int)(seconds * sampleRate);

        /// <summary>
        /// Heard from outside (the sheriff arriving or leaving): placed at the truck, fading with
        /// distance and muffled by walls. Inside the cab it is all around the player.
        /// </summary>
        public void SetOutside(bool outside)
        {
            AudioSource source = GetComponent<AudioSource>();
            if (outside)
            {
                Yanki.Atmosphere.AudioOcclusion.Attach(source, 5f, 160f);
                source.spread = 70f;
            }
            else
            {
                source.spatialBlend = 0f;
                var occluder = GetComponent<Yanki.Atmosphere.AudioOcclusion>();
                if (occluder != null) occluder.enabled = false;
                var lowPass = GetComponent<AudioLowPassFilter>();
                if (lowPass != null) lowPass.cutoffFrequency = 22000f;
                source.volume = 1f;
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

        private float Coefficient(float frequency) =>
            2f * Mathf.Sin(Mathf.PI * Mathf.Min(frequency, sampleRate / 6.5f) / sampleRate);

        private void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            float smooth = 1f / (sampleRate * 0.35f);
            float dcSmooth = 1f / (sampleRate * 0.1f);
            float onStep = 1f / (sampleRate * Mathf.Max(0.05f, startStopSeconds));

            for (int i = 0; i < frames; i++)
            {
                rpm += (targetRpm - rpm) * smooth;
                load += (targetLoad - load) * smooth;
                speed01 += (targetSpeed - speed01) * smooth;
                on = Mathf.MoveTowards(on, targetOn, onStep);
                // When stopping, the engine winds down before it goes quiet.
                float liveRpm = rpm * Mathf.Lerp(0.4f, 1f, on);
                float white = White();

                // ---- engine: one pulse per firing, 4 per crank turn
                float firing = liveRpm / 60f * 4f;
                phase += firing / sampleRate;
                if (phase >= 1f)
                {
                    phase -= 1f;
                    cylinder = (cylinder + 1) & 7;
                    pulseGain = CylinderGain[cylinder] * (0.9f + 0.2f * Random01());
                }
                // A rounded thump (raised-cosine attack, slow decay), not a sawtooth.
                float attack = Mathf.Clamp01(phase * 22f);
                float pulse = (0.5f - 0.5f * Mathf.Cos(attack * Mathf.PI)) * Mathf.Exp(-phase * 4f) * pulseGain;
                float fe = Coefficient(engineCutoff * (0.75f + 0.5f * load) + liveRpm * 0.08f);
                engineA.Process(pulse, fe, 0.6f);
                engineB.Process(engineA.low, fe, 0.9f);
                dc += (engineB.low - dc) * dcSmooth;
                float engine = engineB.low - dc;
                // Exhaust breath: noise shaped by the pulses, low and soft.
                float burble = exhaust.Process(white * pulse, Coefficient(320f + 260f * load), 1.0f) * (0.5f + load * 0.9f);
                float engineOut = (engine * engineGain + burble * 0.5f) * on;

                // ---- road: tyre roar (brown noise, low), decorrelated left and right
                brownA = brownA * 0.993f + white * 0.06f;
                brownB = brownB * 0.993f + White() * 0.06f;
                float roarF = Coefficient(160f + 260f * speed01);
                float roarBandL = roarL.Process(brownA, roarF, 0.9f);
                float roarBandR = roarR.Process(brownB, roarF, 0.9f);
                float roarAmp = roarGain * speed01 * (0.6f + 0.4f * speed01);

                // ---- snow crunch: short noise grains, density follows speed
                float grainChance = crunchGrainsPerSecond * speed01 * (0.4f + 0.6f * speed01) / sampleRate;
                if (Random01() < grainChance)
                {
                    float tau = 0.0015f + 0.004f * Random01();
                    float pan = Random01();
                    Grain g = grains[nextGrain];
                    g.env = 0.35f + 0.65f * Random01();
                    g.decay = Mathf.Exp(-1f / (sampleRate * tau));
                    g.f = Coefficient(700f + 2200f * Random01());
                    g.panL = Mathf.Sqrt(1f - pan);
                    g.panR = Mathf.Sqrt(pan);
                    grains[nextGrain] = g;
                    nextGrain = (nextGrain + 1) % grains.Length;
                }
                float crunchL = 0f, crunchR = 0f;
                for (int k = 0; k < grains.Length; k++)
                {
                    if (grains[k].env < 1e-4f) continue;
                    float v = grains[k].filter.Process(white * grains[k].env, grains[k].f, 0.5f);
                    grains[k].env *= grains[k].decay;
                    crunchL += v * grains[k].panL;
                    crunchR += v * grains[k].panR;
                }

                // ---- ruts: an occasional low thump, more often at speed
                thumpTimer -= speed01 / sampleRate;
                if (thumpTimer <= 0f)
                {
                    thumpTimer = 0.25f + Random01() * 0.9f;
                    thumpEnv = 0.4f + 0.6f * Random01();
                    thumpFreq = 85f + 45f * Random01();
                    thumpPhase = 0f;
                }
                thumpPhase += thumpFreq / sampleRate;
                if (thumpPhase >= 1f) thumpPhase -= 1f;
                float thump = Mathf.Sin(thumpPhase * 6.2831853f) * thumpEnv * thumpGain;
                thumpEnv *= 0.99975f;

                // ---- air over the body
                float rush = air.Process(white, Coefficient(450f + 500f * speed01), 0.8f) * airGain * speed01 * speed01;

                // ---- starter: a geared whine and the engine turning over in uneven chugs
                float crank = 0f;
                if (crankSamples > 0)
                {
                    crankSamples--;
                    crankPhase += 4.2f / sampleRate;
                    if (crankPhase >= 1f) crankPhase -= 1f;
                    whinePhase += (310f + 40f * Mathf.Sin(crankPhase * 6.2831853f)) / sampleRate;
                    if (whinePhase >= 1f) whinePhase -= 1f;
                    float chug = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(crankPhase * 6.2831853f)), 3f);
                    float whine = Mathf.Sin(whinePhase * 6.2831853f) * 0.12f;
                    crank = (crankFilter.Process(white, Coefficient(260f), 0.7f) * 1.6f * chug + whine * (0.5f + 0.5f * chug)) * 0.8f;
                }

                float common = engineOut + thump + rush + crank;
                float left = (common + roarBandL * roarAmp * 2f + crunchL * crunchGain) * masterVolume;
                float right = (common + roarBandR * roarAmp * 2f + crunchR * crunchGain) * masterVolume;
                left /= 1f + Mathf.Abs(left);
                right /= 1f + Mathf.Abs(right);

                for (int c = 0; c < channels; c++)
                    data[i * channels + c] = c == 1 ? right : (c == 0 ? left : (left + right) * 0.5f);
            }
        }
    }
}
