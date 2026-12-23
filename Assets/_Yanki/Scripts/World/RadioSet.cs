using UnityEngine;
using Yanki.Atmosphere;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Player;

namespace Yanki.World
{
    /// <summary>
    /// The kitchen radio. Each press moves the dial to the next station, then off: two music
    /// stations (synthesised: an old waltz, a country tune), the Fort Nelson news, a late-night
    /// folklore programme and an empty channel of static. Speech shows as subtitles from the
    /// "broadcast" speaker. Once, some night from day 3, it switches itself on: static, then a voice.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class RadioSet : MonoBehaviour, IInteractable
    {
        private static readonly string[] Stations = { "CKNL 560 — Vals gecesi", "Kuzey Country", "CFNL Haber", "Gece Yarısı Hikâyeleri", "Boş kanal" };
        private const string Speaker = "broadcast";
        private const string ScareFlag = "radio_scare_done";

        [SerializeField] private Light dialLight;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        private int station = -1;      // -1 = off
        private float talkTimer;
        private int talkIndex;
        private AudioSource source;
        private bool possessed;
        private float scareCheck = 5f;

        private static AudioClip waltz, country, staticClip;

        public string Prompt => station < 0 ? "Radyoyu aç" : station == Stations.Length - 1 ? "Radyoyu kapat" : "Kanalı değiştir";
        public bool CanInteract => !possessed;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            if (waltz == null)
            {
                waltz = RadioMusic.Waltz();
                country = RadioMusic.Country();
                staticClip = RadioMusic.Static();
            }
            SetStation(-1);
        }

        public void Interact()
        {
            int next = station + 1;
            SetStation(next >= Stations.Length ? -1 : next);
        }

        private void SetStation(int index)
        {
            station = index;
            if (dialLight != null) dialLight.enabled = station >= 0;
            if (source == null) return;
            source.Stop();
            if (station < 0) return;
            // A burst of static while the dial moves.
            source.PlayOneShot(staticClip, volume * 0.8f);
            source.clip = station == 0 ? waltz : station == 1 ? country : staticClip;
            level = station <= 1 ? volume : volume * (station == 4 ? 0.6f : 0.15f);
            source.SetVolume(level);
            source.loop = true;
            source.PlayDelayed(0.4f);
            talkTimer = 1.2f;
            if (Game.Dialogue != null && !Game.Dialogue.IsBusy)
                StartCoroutine(Game.Dialogue.SayLines(DialogueRunner.OperatorId, new[] { "[" + Stations[station] + "]" }, DialogueMode.Thought));
        }

        private float level;

        private void Update()
        {
            // Station music sits under dialogue like the rest of the room.
            if (station >= 0 && !possessed) source.SetVolume(level * Yanki.Core.AudioMix.Ambient);

            // News and the night programme talk in turns.
            if ((station == 2 || station == 3) && Game.Dialogue != null)
            {
                talkTimer -= Time.deltaTime;
                if (talkTimer <= 0f && !Game.Dialogue.IsBusy && NearPlayer(9f))
                {
                    string key = (station == 2 ? "ch.news." : "ch.podcast.") + (talkIndex++ % 6);
                    Game.Dialogue.Bark(Speaker, key);
                    talkTimer = 9f;
                }
            }

            // Once, a song playing near the player sinks into something else.
            if ((station == 0 || station == 1) && !possessed && Game.World != null && Game.World.day >= 2 && !Game.World.HasFlag(DemonicFlag))
            {
                demonicCheck -= Time.deltaTime;
                if (demonicCheck <= 0f)
                {
                    demonicCheck = 4f;
                    if (NearPlayer(6f) && Yanki.Scenario.StoryDay.CalmForSmallScare && Random.value < 0.25f) StartCoroutine(SinkIntoSomethingElse());
                }
            }

            // The night it turns on by itself.
            if (station < 0 && !possessed && Game.World != null && Game.World.day >= 3 && !Game.World.HasFlag(ScareFlag))
            {
                scareCheck -= Time.deltaTime;
                if (scareCheck <= 0f)
                {
                    scareCheck = 5f;
                    if (NearPlayer(7f) && Yanki.Scenario.StoryDay.CalmForSmallScare && Random.value < 0.12f) StartCoroutine(TurnOnByItself());
                }
            }
        }

        private const string DemonicFlag = "radio.demonic";
        private float demonicCheck = 20f;

        /// <summary>
        /// The song slows and drops in pitch, goes muffled and torn as if played from under the
        /// floor, something breathes under it; then it stops dead, dial light off.
        /// </summary>
        private System.Collections.IEnumerator SinkIntoSomethingElse()
        {
            possessed = true;
            Game.World.SetFlag(DemonicFlag);
            // (Unity's fake-null objects make ?? unsafe here.)
            var lowPass = GetComponent<AudioLowPassFilter>();
            if (lowPass == null) lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            var tear = GetComponent<AudioDistortionFilter>();
            if (tear == null) tear = gameObject.AddComponent<AudioDistortionFilter>();
            lowPass.enabled = true;
            tear.enabled = true;
            var director = Yanki.Scenario.Scares.ScareDirector.Instance;
            const float seconds = 7f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                source.pitch = Mathf.Lerp(1f, 0.52f, k * k);
                lowPass.cutoffFrequency = Mathf.Lerp(22000f, 650f, Mathf.Sqrt(k));
                tear.distortionLevel = Mathf.Lerp(0f, 0.75f, k);
                source.SetVolume(level * Mathf.Lerp(1f, 1.5f, k));
                if (director != null)
                {
                    director.Cam.Dread = k * 0.45f;
                    if (director.Audio != null) director.Audio.Heart = k * 0.5f;
                }
                if (t > 3.5f && t - Time.deltaTime <= 3.5f && director != null)
                    director.SoundAt(Yanki.Scenario.Scares.ScareSound.Breath, transform.position, 0.9f, 15f);
                yield return null;
            }
            // Dead stop.
            source.Stop();
            source.PlayOneShot(SynthClips.Click(), 0.9f);
            source.pitch = 1f;
            lowPass.enabled = false;
            tear.enabled = false;
            if (dialLight != null) dialLight.enabled = false;
            station = -1;
            if (director != null)
            {
                director.Cam.Shake(0.35f, 0.6f);
                director.Cam.Dread = 0f;
                if (director.Audio != null) director.Audio.Heart = 0.3f;
            }
            yield return new WaitForSeconds(1.2f);
            if (Game.Dialogue != null) yield return Game.Dialogue.SayLines(DialogueRunner.OperatorId,
                new[] { "...Bu şarkı böyle değildi.", "Kendi kendine kapandı." }, DialogueMode.Thought);
            if (director != null && director.Audio != null) director.Audio.Heart = 0f;
            possessed = false;
        }

        private System.Collections.IEnumerator TurnOnByItself()
        {
            possessed = true;
            Game.World.SetFlag(ScareFlag);
            if (dialLight != null) dialLight.enabled = true;
            source.clip = staticClip;
            source.SetVolume(volume);
            source.loop = true;
            source.Play();
            yield return new WaitForSeconds(2.5f);
            source.SetVolume(volume * 0.35f);
            if (Game.Dialogue != null) yield return Game.Dialogue.Say(Speaker, "ch.scare", DialogueMode.Radio);
            yield return new WaitForSeconds(1.5f);
            source.Stop();
            source.PlayOneShot(SynthClips.Click(), 0.8f);
            if (dialLight != null) dialLight.enabled = false;
            yield return new WaitForSeconds(0.8f);
            if (Game.Dialogue != null) yield return Game.Dialogue.Think("radio.selfOn.after");
            station = -1;
            possessed = false;
        }

        private bool NearPlayer(float distance) =>
            Game.Player != null && Vector3.Distance(Game.Player.transform.position, transform.position) < distance;

#if UNITY_EDITOR
        public void Configure(Light dial) => dialLight = dial;
#endif
    }

    /// <summary>Tinny AM-radio music and static, synthesised (no recordings).</summary>
    public static class RadioMusic
    {
        private const int Rate = 22050;

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Plays a note list (semitones from A3, -99 = rest) as plucked tones over a bass, band-limited like AM.</summary>
        private static float[] Render(int[] melody, int[] bass, float beat, int beatsPerBar, float decay, int seed)
        {
            int n = (int)(melody.Length * beat * Rate);
            var d = new float[n];
            var r = new System.Random(seed);
            for (int k = 0; k < melody.Length; k++)
            {
                if (melody[k] == -99) continue;
                float f = 220f * Mathf.Pow(2f, melody[k] / 12f);
                int start = (int)(k * beat * Rate);
                int len = Mathf.Min(n - start, (int)(beat * 1.8f * Rate));
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)Rate;
                    float tone = Mathf.Sin(2f * Mathf.PI * f * t) + 0.4f * Mathf.Sin(4f * Mathf.PI * f * t) + 0.2f * Mathf.Sin(6f * Mathf.PI * f * t);
                    d[start + i] += tone * Mathf.Exp(-t * decay) * 0.22f;
                }
            }
            int bars = melody.Length / beatsPerBar;
            for (int b = 0; b < bars; b++)
            {
                float f = 110f * Mathf.Pow(2f, bass[b % bass.Length] / 12f);
                for (int beatInBar = 0; beatInBar < beatsPerBar; beatInBar++)
                {
                    int start = (int)((b * beatsPerBar + beatInBar) * beat * Rate);
                    float level = beatInBar == 0 ? 0.3f : 0.12f;
                    float ff = beatInBar == 0 ? f : f * 1.5f;
                    int len = Mathf.Min(n - start, (int)(beat * Rate));
                    for (int i = 0; i < len; i++)
                    {
                        float t = i / (float)Rate;
                        d[start + i] += Mathf.Sin(2f * Mathf.PI * ff * t) * Mathf.Exp(-t * 6f) * level;
                    }
                }
            }
            // AM radio: no lows, no highs, a little hiss and crackle.
            float hp = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                hp += (d[i] - hp) * 0.04f;
                float band = d[i] - hp;
                lp += (band - lp) * 0.35f;
                float hiss = ((float)r.NextDouble() * 2f - 1f) * 0.015f;
                float crackle = r.NextDouble() < 0.0004 ? ((float)r.NextDouble() - 0.5f) * 0.5f : 0f;
                d[i] = Mathf.Clamp(lp * 1.4f + hiss + crackle, -1f, 1f);
            }
            return d;
        }

        public static AudioClip Waltz()
        {
            int[] melody = { 3, 7, 10, 12, 10, 7, 8, 7, 5, 3, -99, -99, 2, 5, 8, 10, 8, 5, 7, 5, 3, 2, -99, -99,
                             3, 7, 10, 15, 14, 12, 10, 12, 8, 7, 5, 3, 5, 3, 2, 3, -99, -99, -99, -99, -99, -99, -99, -99 };
            int[] bass = { -9, -9, -14, -14, -9, -16, -14, -9, -9, -9, -9, -9, -9, -9, -9, -9 };
            return Make("RadioWaltz", Render(melody, bass, 0.42f, 3, 3.5f, 21));
        }

        public static AudioClip Country()
        {
            int[] melody = { 0, 4, 7, 4, 9, 7, 4, 2, 0, 2, 4, 2, 0, -99, -3, -99, 5, 9, 12, 9, 7, 4, 2, 4, 0, -99, 0, -99, -99, -99, -99, -99 };
            int[] bass = { -12, -7, -12, -5, -7, -12, -5, -12 };
            return Make("RadioCountry", Render(melody, bass, 0.28f, 4, 7f, 22));
        }

        public static AudioClip Static()
        {
            var r = new System.Random(23);
            int n = Rate * 3;
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float x = (float)r.NextDouble() * 2f - 1f;
                lp += (x - lp) * 0.5f;
                float wobble = 0.6f + 0.4f * Mathf.Sin(i / (float)Rate * Mathf.PI * 2f * 0.66f);
                d[i] = lp * 0.35f * wobble + (r.NextDouble() < 0.001 ? (float)r.NextDouble() * 0.6f : 0f);
            }
            return Make("RadioStatic", d);
        }
    }
}
