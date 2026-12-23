using System.Collections;
using UnityEngine;

namespace Yanki.Scenario.Scares
{
    public enum ScareSound
    {
        BranchSnap,
        GlassTap,
        Whisper,
        ChairScrape,
        Knock,
        Scream,
        Growl,
        LightsBuzz,
        Footsteps,
        Breath,
        DoorCreak,
        FloorCreak,
        HeavyStep,
        RadioCall,
        GlassBreak,
        CreatureScream,
        CreatureGrowl,
        DistantScream,
        Gore,
        Swish,
        Laugh,
        Moan,
        Siren,
        CarDoor
    }

    /// <summary>How hard a stinger hits: a glimpse, a scare, or the kind that ends a run.</summary>
    public enum StingerKind
    {
        Soft,
        Mid,
        Big,
        /// <summary>Someone suddenly right in front of the player: a shrill bowed screech, very short.</summary>
        Jolt,
        /// <summary>The creature itself, seen: a long sour string swell under a deep hit.</summary>
        Dread,
        /// <summary>
        /// The Echo glimpsed: short and nasty. A bowed screech and a hard hit, cut off after about
        /// a second and a half (no long tail: the silence after it does the rest).
        /// </summary>
        Echo
    }

    /// <summary>
    /// Positional horror sounds. Recorded clips where the project has them, synthesized ones
    /// otherwise (branch snaps, glass taps, the stinger and the heartbeat), so every "what was that?"
    /// line has a real sound in front of it.
    /// </summary>
    public class ScareAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip whisper;
        [SerializeField] private AudioClip scream;
        [SerializeField] private AudioClip growl;
        [SerializeField] private AudioClip knock;
        [SerializeField] private AudioClip lightsBuzz;
        [SerializeField] private AudioClip footsteps;
        [SerializeField] private AudioClip stingerClip;
        [SerializeField] private AudioSource heartSource;
        [SerializeField] private HorrorSounds library;

        private AudioClip branch, glass, scrape, stinger, heart, breath, doorCreak, floorCreak, heavyStep, radioCall, siren, carDoor;

        private void Awake()
        {
            if (library != null) HorrorSounds.Instance = library;
            branch = Synth.BranchSnap();
            glass = Synth.GlassTap();
            scrape = Synth.ChairScrape();
            stinger = stingerClip != null ? stingerClip : Synth.Stinger();
            heart = Synth.Heartbeat();
            breath = Synth.Breath();
            doorCreak = Synth.Creak("DoorCreak", 2.2f, new[] { 520f, 1180f, 2350f }, 22f, 85f, 7);
            floorCreak = Synth.Creak("FloorCreak", 1.1f, new[] { 190f, 430f, 960f }, 14f, 45f, 9);
            heavyStep = Synth.HeavyStep();
            radioCall = Synth.RadioCall();
            siren = Synth.Siren();
            carDoor = Synth.CarDoor();
            if (heartSource != null)
            {
                heartSource.clip = heart;
                heartSource.loop = true;
                heartSource.spatialBlend = 0f;
                heartSource.volume = 0f;
            }
        }

        private AudioClip Lib(System.Func<HorrorSounds, AudioClip[]> set) => library != null ? HorrorSounds.Pick(set(library)) : null;

        private AudioClip Clip(ScareSound sound)
        {
            switch (sound)
            {
                case ScareSound.BranchSnap: return branch;
                case ScareSound.GlassTap: return glass;
                case ScareSound.ChairScrape: return scrape;
                case ScareSound.Whisper: return whisper;
                case ScareSound.Scream: return scream;
                case ScareSound.Growl: return growl;
                case ScareSound.Knock: return knock != null ? knock : glass;
                case ScareSound.LightsBuzz: return lightsBuzz;
                case ScareSound.Footsteps: return footsteps;
                case ScareSound.Breath: return breath;
                case ScareSound.DoorCreak: return Lib(l => l.doorCreaks) ?? doorCreak;
                case ScareSound.FloorCreak: return Lib(l => l.floorCreaks) ?? floorCreak;
                case ScareSound.HeavyStep: return heavyStep;
                case ScareSound.RadioCall: return radioCall;
                case ScareSound.GlassBreak: return Lib(l => l.glassBreak) ?? glass;
                case ScareSound.CreatureScream: return Lib(l => l.creatureScream) ?? scream;
                case ScareSound.CreatureGrowl: return Lib(l => l.creatureGrowl) ?? growl;
                case ScareSound.DistantScream: return Lib(l => l.distantScream) ?? scream;
                case ScareSound.Gore: return Lib(l => l.gore);
                case ScareSound.Swish: return Lib(l => l.swish);
                case ScareSound.Laugh: return Lib(l => l.laugh);
                case ScareSound.Moan: return Lib(l => l.moans) ?? whisper;
                case ScareSound.Siren: return siren;
                case ScareSound.CarDoor: return carDoor;
                default: return null;
            }
        }

        /// <summary>A one-shot 3D sound at a point: audible from far, clearly placed left/right.</summary>
        public AudioSource PlayAt(ScareSound sound, Vector3 position, float volume = 1f, float maxDistance = 70f)
        {
            AudioClip clip = Clip(sound);
            if (clip == null) return null;
            var go = new GameObject("Scare_" + sound);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume * 1.2f);
            source.spread = 40f;
            source.priority = 10;
            // Placed in the world: it fades with distance and is muffled by every wall and floor
            // between it and the player (a scream from the forest is heard indoors, dull and far).
            Yanki.Atmosphere.AudioOcclusion.Attach(source, Mathf.Clamp(maxDistance * 0.08f, 3f, 9f), Mathf.Max(maxDistance, 40f) * 2f);
            // Long recordings (ambience-length whispers, growls) are played as a short, loud cut.
            float length = clip.length;
            if (clip.length > MaxCut)
            {
                source.time = LoudestStart(clip, MaxCut);
                length = MaxCut;
                StartCoroutine(FadeOut(source, length));
            }
            source.Play();
            // Everything else steps back while it plays: the scare must cut through the storm.
            Yanki.Core.AudioMix.Duck(0.22f, Mathf.Min(length, 4f));
            Destroy(go, length + 0.3f);
            return source;
        }

        private const float MaxCut = 5f;
        private static readonly System.Collections.Generic.Dictionary<AudioClip, float> loudest =
            new System.Collections.Generic.Dictionary<AudioClip, float>();

        /// <summary>Start of the loudest window of a long clip (cached); 0 if it cannot be read.</summary>
        private static float LoudestStart(AudioClip clip, float window)
        {
            if (loudest.TryGetValue(clip, out float cached)) return cached;
            float best = 0f;
            int frames = clip.samples, ch = clip.channels;
            var data = new float[frames * ch];
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.GetData(data, 0))
            {
                int step = clip.frequency / 4, win = Mathf.Min(frames, (int)(window * clip.frequency));
                double bestSum = -1;
                for (int start = 0; start + win <= frames; start += step)
                {
                    double sum = 0;
                    for (int i = start; i < start + win; i += 64) sum += Mathf.Abs(data[i * ch]);
                    if (sum > bestSum) { bestSum = sum; best = start / (float)clip.frequency; }
                }
            }
            else best = Random.Range(0f, Mathf.Max(0f, clip.length - window));
            loudest[clip] = best;
            return best;
        }

        private static System.Collections.IEnumerator FadeOut(AudioSource source, float length)
        {
            var occluder = source.GetComponent<Yanki.Atmosphere.AudioOcclusion>();
            float start = occluder != null ? occluder.BaseVolume : source.volume;
            yield return new WaitForSeconds(length - 0.8f);
            for (float t = 0f; t < 0.8f && source != null; t += Time.deltaTime)
            {
                if (occluder != null) occluder.BaseVolume = start * (1f - t / 0.8f);
                else source.volume = start * (1f - t / 0.8f);
                yield return null;
            }
        }

        /// <summary>The hit when something is seen: a low boom with a screech on top, not positional.</summary>
        public void Stinger(float volume = 0.9f) => Stinger(volume >= 0.95f ? StingerKind.Big : StingerKind.Mid, volume);

        /// <summary>
        /// A recorded stinger in the player's head: a deep hit, with a shrill one on top for the
        /// big ones. Everything else drops away under it for a moment.
        /// </summary>
        public void Stinger(StingerKind kind, float volume = 1f)
        {
            Yanki.Core.AudioMix.Duck(kind == StingerKind.Big ? 0.05f : 0.15f, kind == StingerKind.Big ? 4f : 2.5f);
            if (library == null)
            {
                if (stinger != null) Play2D(stinger, volume);
                return;
            }
            switch (kind)
            {
                case StingerKind.Big:
                    Play2D(HorrorSounds.Pick(library.bigHits), volume);
                    Play2D(HorrorSounds.Pick(library.highHits), volume * 0.75f);
                    // Under it, out-of-tune strings that keep ringing after the hit is over.
                    Play2D(HorrorSounds.Pick(library.stringStings), volume * 0.7f, Random.Range(0.9f, 1.02f));
                    break;
                case StingerKind.Jolt:
                    Play2D(StringStab(), volume);
                    Play2D(HorrorSounds.Pick(library.highHits), volume * 0.55f, 1.05f);
                    Play2D(HorrorSounds.Pick(library.swish), volume * 0.35f, 0.8f);
                    break;
                case StingerKind.Dread:
                    Play2D(HorrorSounds.Pick(library.bigHits), volume * 0.85f, 0.85f);
                    Play2D(HorrorSounds.Pick(library.stringStings), volume * 0.9f, Random.Range(0.82f, 0.9f));
                    Play2D(StringStab(), volume * 0.5f, 0.6f);
                    break;
                case StingerKind.Echo:
                    Cut(Play2D(StringStab(), volume, Random.Range(0.94f, 1.04f)), 1.5f);
                    Cut(Play2D(HorrorSounds.Pick(library.highHits), volume * 0.8f, 1.08f), 1.2f);
                    Cut(Play2D(HorrorSounds.Pick(library.bigHits), volume * 0.75f, 1.1f), 1.4f);
                    break;
                case StingerKind.Mid:
                    Play2D(HorrorSounds.Pick(library.hits), volume * 0.95f);
                    // A low boom under it, so it lands in the chest and not only the ears.
                    Play2D(HorrorSounds.Pick(library.bigHits), volume * 0.4f, 1.15f);
                    break;
                default:
                    Play2D(HorrorSounds.Pick(library.hits), volume * 0.55f, 0.9f);
                    break;
            }
        }

        private static AudioClip stringStab;

        /// <summary>
        /// A bowed screech: a dissonant cluster of strings high up, attacked hard with the bow's
        /// scrape in it, a nervous vibrato, sliding down a little as it dies. Under a second.
        /// </summary>
        public static AudioClip StringStab()
        {
            if (stringStab != null) return stringStab;
            const int rate = 44100;
            const float length = 0.95f;
            int count = (int)(rate * length);
            var data = new float[count];
            float[] notes = { 1318.5f, 1396.9f, 1479.98f, 659.25f, 698.46f };
            float[] gains = { 0.32f, 0.3f, 0.2f, 0.22f, 0.18f };
            var phases = new float[notes.Length];
            var random = new System.Random(311);
            float low = 0f, high = 0f, prev = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float attack = Mathf.Clamp01(t / 0.018f);
                float env = attack * Mathf.Exp(-t * 2.6f) * (0.75f + 0.25f * Mathf.Exp(-t * 14f));
                float slide = 1f - 0.06f * Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.7f);
                float sample = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float vibrato = 1f + 0.007f * Mathf.Sin(2f * Mathf.PI * (6.3f + n * 0.4f) * t + n);
                    phases[n] += notes[n] * slide * vibrato / rate;
                    phases[n] -= Mathf.Floor(phases[n]);
                    float saw = 2f * phases[n] - 1f;
                    sample += saw * gains[n];
                }
                // The bow: a rasp of noise strongest at the attack.
                float noise = (float)random.NextDouble() * 2f - 1f;
                sample += noise * (0.25f * Mathf.Exp(-t * 18f) + 0.04f);
                // Body of the instrument: soften the top, take away the mud.
                low += (sample - low) * 0.35f;
                high = 0.97f * (high + low - prev);
                prev = low;
                data[i] = Mathf.Clamp(high * env * 1.6f, -1f, 1f);
            }
            stringStab = AudioClip.Create("StringStab", count, 1, rate, false);
            stringStab.SetData(data, 0);
            return stringStab;
        }

        /// <summary>A sound in the player's own head (not placed): stingers, their own breath and screams.</summary>
        /// <summary>Fades a playing one-shot out after a set time (a stinger with its tail cut).</summary>
        public void Cut(AudioSource source, float afterSeconds, float fade = 0.25f)
        {
            if (source != null) StartCoroutine(CutRoutine(source, afterSeconds, fade));
        }

        private static IEnumerator CutRoutine(AudioSource source, float after, float fade)
        {
            yield return new WaitForSeconds(after);
            if (source == null) yield break;
            float start = source.volume;
            for (float t = 0f; t < fade && source != null; t += Time.deltaTime)
            {
                source.volume = start * (1f - t / fade);
                yield return null;
            }
            if (source != null) source.Stop();
        }

        public AudioSource Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return null;
            var go = new GameObject("Scare2D_" + clip.name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 0f;
            source.volume = Mathf.Clamp01(volume);
            source.pitch = pitch;
            source.priority = 0;
            source.ignoreListenerPause = false;
            source.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
            return source;
        }

        /// <summary>A random clip from the library (null if the library is missing).</summary>
        public AudioClip LibraryClip(System.Func<HorrorSounds, AudioClip[]> set) => Lib(set);

        /// <summary>0 silent .. 1 pounding. Call every frame or set once; it eases by itself.</summary>
        public float Heart { get; set; }

        private float lastHeartChoice = -1f;

        private void Update()
        {
            if (heartSource == null) return;
            // Recorded heartbeat: slow while uneasy, the fast one once it races.
            if (library != null)
            {
                AudioClip want = Heart > 0.62f ? HorrorSounds.Pick(library.heartFast) : HorrorSounds.Pick(library.heartSlow);
                if (want != null && heartSource.clip != want && (heartSource.clip == heart || !heartSource.isPlaying || Mathf.Abs(Heart - lastHeartChoice) > 0.15f))
                {
                    bool playing = heartSource.isPlaying;
                    heartSource.clip = want;
                    lastHeartChoice = Heart;
                    if (playing) heartSource.Play();
                }
            }
            float target = Mathf.Clamp01(Heart) * 0.85f;
            heartSource.volume = Mathf.MoveTowards(heartSource.volume, target, Time.deltaTime * 0.5f);
            heartSource.pitch = library != null ? 0.95f + Heart * 0.15f : 0.9f + Heart * 0.45f;
            if (heartSource.volume > 0.001f && !heartSource.isPlaying) heartSource.Play();
            else if (heartSource.volume <= 0.001f && heartSource.isPlaying) heartSource.Stop();
        }

#if UNITY_EDITOR
        public void Configure(AudioSource heartbeat, AudioClip whisperClip, AudioClip screamClip, AudioClip growlClip,
                              AudioClip knockClip, AudioClip buzzClip, AudioClip stepsClip, AudioClip stinger)
        {
            heartSource = heartbeat;
            whisper = whisperClip;
            scream = screamClip;
            growl = growlClip;
            knock = knockClip;
            lightsBuzz = buzzClip;
            footsteps = stepsClip;
            stingerClip = stinger;
        }

        public void ConfigureLibrary(HorrorSounds sounds) => library = sounds;
#endif

        /// <summary>Procedural clips for sounds the project has no recording of.</summary>
        private static class Synth
        {
            private const int Rate = 44100;

            private static AudioClip Make(string name, float[] data)
            {
                float peak = 0.0001f;
                foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
                for (int i = 0; i < data.Length; i++) data[i] /= peak;
                AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
                clip.SetData(data, 0);
                return clip;
            }

            public static AudioClip BranchSnap()
            {
                var random = new System.Random(11);
                var data = new float[(int)(Rate * 0.9f)];
                // A crack (sharp noise burst), splinters, then the dull thud of the branch landing.
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)Rate;
                    float noise = (float)random.NextDouble() * 2f - 1f;
                    float crack = noise * Mathf.Exp(-t * 90f);
                    float splinter = t > 0.03f && t < 0.25f ? noise * Mathf.Exp(-(t - 0.03f) * 18f) * 0.35f * (Mathf.Sin(t * 900f) > 0.6f ? 1f : 0.2f) : 0f;
                    float thud = t > 0.42f ? Mathf.Sin(2f * Mathf.PI * 70f * (t - 0.42f)) * Mathf.Exp(-(t - 0.42f) * 22f) * 0.5f : 0f;
                    data[i] = crack + splinter + thud;
                }
                return Make("BranchSnap", data);
            }

            public static AudioClip GlassTap()
            {
                var data = new float[(int)(Rate * 1.6f)];
                float[] taps = { 0f, 0.42f, 0.71f };
                foreach (float start in taps)
                {
                    int s0 = (int)(start * Rate);
                    for (int i = 0; i < Rate * 0.4f && s0 + i < data.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float ring = Mathf.Sin(2f * Mathf.PI * 2350f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 3720f * t) * 0.35f;
                        data[s0 + i] += ring * Mathf.Exp(-t * 26f) + Mathf.Sin(2f * Mathf.PI * 160f * t) * Mathf.Exp(-t * 80f) * 0.5f;
                    }
                }
                return Make("GlassTap", data);
            }

            public static AudioClip ChairScrape()
            {
                var random = new System.Random(5);
                var data = new float[(int)(Rate * 1.3f)];
                float phase = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.25f));
                    float freq = 120f + 40f * Mathf.Sin(t * 9f) + 30f * (float)random.NextDouble();
                    phase += 2f * Mathf.PI * freq / Rate;
                    float judder = Mathf.Sin(phase) > 0.2f ? 1f : -0.6f;
                    data[i] = (judder * 0.5f + ((float)random.NextDouble() * 2f - 1f) * 0.4f) * env;
                }
                return Make("ChairScrape", data);
            }

            /// <summary>A slow, wet breath right by the ear: in, a held beat, a long rattling out.</summary>
            public static AudioClip Breath()
            {
                var random = new System.Random(31);
                int n = (int)(Rate * 4.2f);
                var data = new float[n];
                float low = 0f, band = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    // Inhale 0-1.3 s, hold, exhale 1.8-4.2 s.
                    float env = t < 1.3f ? Mathf.Sin(t / 1.3f * Mathf.PI) * 0.7f
                              : t < 1.8f ? 0f
                              : Mathf.Sin((t - 1.8f) / 2.4f * Mathf.PI);
                    float freq = t < 1.3f ? 1400f : 700f + 300f * Mathf.Sin(t * 3f);
                    float f = 2f * Mathf.Sin(Mathf.PI * freq / Rate);
                    float white = (float)random.NextDouble() * 2f - 1f;
                    low += f * band;
                    band += f * (white - low - 0.7f * band);
                    // A throaty rattle on the way out.
                    float rattle = t > 1.8f ? 0.6f + 0.4f * Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 23f)) : 1f;
                    data[i] = band * env * rattle * 0.9f;
                }
                return Make("Breath", data);
            }

            /// <summary>
            /// A dissonant orchestral stab: low strings and brass on a semitone cluster hit hard,
            /// high violins tremolo on a four-note cluster above, one violin screeching upward,
            /// and a sub thump under it all. Peak normalised.
            /// </summary>
            public static AudioClip Stinger()
            {
                var random = new System.Random(3);
                const float length = 3.4f;
                var data = new float[(int)(Rate * length)];
                float[] low = { 65.41f, 69.3f, 92.5f };              // C2, C#2, F#2 (tritone)
                float[] high = { 1046.5f, 1108.7f, 1174.7f, 1244.5f }; // C6..D#6 cluster
                float peak = 0f;
                float lp = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)Rate;
                    // Sforzando: hard bite, falls to a held level, then dies away.
                    float sfz = Mathf.Clamp01(t * 80f) * (0.35f + 0.65f * Mathf.Exp(-t * 9f)) * Mathf.Exp(-t * 0.9f);
                    float lows = 0f;
                    for (int n = 0; n < low.Length; n++)
                        for (int h = 1; h <= 7; h++)
                            lows += Mathf.Sin(2f * Mathf.PI * low[n] * h * t * (1f + n * 0.0013f)) / h;
                    lows *= 0.16f * sfz;

                    float swell = Mathf.Clamp01(t * 14f) * Mathf.Exp(-t * 0.8f);
                    float tremolo = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 13f * t);
                    float highs = 0f;
                    for (int n = 0; n < high.Length; n++)
                    {
                        float vib = 1f + 0.006f * Mathf.Sin(2f * Mathf.PI * (5.6f + n * 0.4f) * t + n);
                        for (int h = 1; h <= 4; h++) highs += Mathf.Sin(2f * Mathf.PI * high[n] * vib * h * t) / (h * h);
                    }
                    highs *= 0.075f * swell * tremolo;

                    // One violin dragged upward and out of tune.
                    float glide = 1500f + 650f * Mathf.Clamp01(t / 1.3f);
                    float screech = (Mathf.Sin(2f * Mathf.PI * glide * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * glide * 2.01f * t))
                                    * 0.09f * Mathf.Clamp01((t - 0.15f) * 4f) * Mathf.Exp(-t * 1.1f);
                    float thump = Mathf.Sin(2f * Mathf.PI * (46f - t * 8f) * t) * Mathf.Exp(-t * 3.2f) * 0.8f;
                    float bow = ((float)random.NextDouble() * 2f - 1f) * 0.05f * swell;   // rosin noise
                    float x = lows + highs + screech + thump + bow;
                    lp += (x - lp) * 0.55f;   // take the digital edge off
                    data[i] = lp * Mathf.Clamp01((length - t) * 3f);
                    peak = Mathf.Max(peak, Mathf.Abs(data[i]));
                }
                float gain = 0.95f / Mathf.Max(0.01f, peak);
                for (int i = 0; i < data.Length; i++) data[i] *= gain;
                return Make("Stinger", data);
            }

            public static AudioClip Heartbeat()
            {
                var data = new float[(int)(Rate * 0.9f)];
                float[] beats = { 0f, 0.22f };
                for (int b = 0; b < beats.Length; b++)
                {
                    int s0 = (int)(beats[b] * Rate);
                    for (int i = 0; i < Rate * 0.25f && s0 + i < data.Length; i++)
                    {
                        float t = i / (float)Rate;
                        data[s0 + i] += Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 18f) * (b == 0 ? 1f : 0.7f);
                    }
                }
                return Make("Heartbeat", data);
            }

            /// <summary>
            /// Stick-slip friction (a hinge, a floorboard): a train of tiny impulses whose rate swells
            /// and dies, ringing a few wooden resonances. Rate jitter makes it groan instead of buzz.
            /// </summary>
            public static AudioClip Creak(string name, float seconds, float[] modes, float minRate, float maxRate, int seed)
            {
                var random = new System.Random(seed);
                int count = (int)(Rate * seconds);
                var data = new float[count];
                int m = modes.Length;
                var y1 = new double[m];
                var y2 = new double[m];
                float next = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)Rate;
                    float u = t / seconds;
                    // Swell: slow start, peak past the middle, a few late slips.
                    float shape = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.1f))), 1.4f);
                    float rate = Mathf.Lerp(minRate, maxRate, shape) * (1f + 0.35f * Mathf.Sin(t * 9f + (float)random.NextDouble()));
                    float x = 0f;
                    next -= 1f / Rate;
                    if (next <= 0f && shape > 0.02f)
                    {
                        x = (0.6f + (float)random.NextDouble() * 0.4f) * shape;
                        next = 1f / rate * (0.75f + (float)random.NextDouble() * 0.5f);
                    }
                    x += ((float)random.NextDouble() * 2f - 1f) * 0.004f * shape;
                    double sum = 0;
                    for (int k = 0; k < m; k++)
                    {
                        double f = modes[k] * (1f + 0.06f * Mathf.Sin(t * 2.3f + k));
                        double r = System.Math.Exp(-System.Math.PI * (40.0 + k * 30.0) / Rate);
                        double y = 2.0 * r * System.Math.Cos(2.0 * System.Math.PI * f / Rate) * y1[k] - r * r * y2[k] + x;
                        y2[k] = y1[k];
                        y1[k] = y;
                        sum += y / (k + 1);
                    }
                    data[i] = (float)sum;
                }
                return Make(name, data);
            }

            /// <summary>A heavy step on boards overhead: a low thump, the board's give, a little dust.</summary>
            public static AudioClip HeavyStep()
            {
                var random = new System.Random(23);
                var data = new float[(int)(Rate * 0.55f)];
                float low = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)Rate;
                    float thump = Mathf.Sin(2f * Mathf.PI * (55f + 30f * Mathf.Exp(-t * 30f)) * t) * Mathf.Exp(-t * 11f);
                    float noise = (float)random.NextDouble() * 2f - 1f;
                    low += (noise - low) * 0.06f;
                    float knock = low * Mathf.Exp(-t * 35f) * 2.5f;
                    data[i] = thump * 0.9f + knock;
                }
                return Make("HeavyStep", data);
            }

            /// <summary>An incoming call on the set: squelch, three call tones, squelch.</summary>
            /// <summary>A police siren wailing far off, rising and falling.</summary>
            public static AudioClip Siren()
            {
                var data = new float[Rate * 6];
                float phase = 0f, lp = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)Rate;
                    float sweep = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / 3f);
                    float f = Mathf.Lerp(620f, 1250f, sweep);
                    phase += f / Rate;
                    float x = Mathf.Sin(2f * Mathf.PI * phase) + 0.3f * Mathf.Sin(4f * Mathf.PI * phase);
                    lp += (x - lp) * 0.2f;
                    float env = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((6f - t) * 2f);
                    data[i] = lp * env;
                }
                return Make("Siren", data);
            }

            /// <summary>A heavy truck door shut in the cold: a dull slam with a metal rattle.</summary>
            public static AudioClip CarDoor()
            {
                var random = new System.Random(57);
                var data = new float[(int)(Rate * 0.9f)];
                float lp = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)Rate;
                    float noise = (float)random.NextDouble() * 2f - 1f;
                    float thud = Mathf.Sin(2f * Mathf.PI * 72f * t) * Mathf.Exp(-t * 14f);
                    float rattle = noise * Mathf.Exp(-t * 30f) * 0.5f + Mathf.Sin(2f * Mathf.PI * 410f * t) * Mathf.Exp(-t * 22f) * 0.15f;
                    lp += (thud + rattle - lp) * 0.25f;
                    data[i] = lp;
                }
                return Make("CarDoor", data);
            }

            public static AudioClip RadioCall()
            {
                var random = new System.Random(31);
                var data = new float[(int)(Rate * 1.5f)];
                float hp = 0f, lp = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)Rate;
                    float noise = (float)random.NextDouble() * 2f - 1f;
                    float squelch = (t < 0.25f || t > 1.25f) ? 0.55f : 0.12f;
                    float tone = 0f;
                    for (int k = 0; k < 3; k++)
                    {
                        float start = 0.3f + k * 0.3f;
                        if (t >= start && t < start + 0.2f)
                        {
                            float f = k == 1 ? 1350f : 1050f;
                            float env = Mathf.Clamp01((t - start) * 200f) * Mathf.Clamp01((start + 0.2f - t) * 200f);
                            tone = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.35f * env;
                        }
                    }
                    float x = noise * squelch + tone;
                    // Band-limit like a speaker in a metal case.
                    hp += (x - hp) * 0.06f;
                    float band = x - hp;
                    lp += (band - lp) * 0.35f;
                    data[i] = lp;
                }
                return Make("RadioCall", data);
            }
        }
    }
}
