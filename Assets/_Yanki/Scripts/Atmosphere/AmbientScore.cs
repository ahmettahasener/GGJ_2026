using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Scenario.Scares;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// The bed under everything, so the tower is never silent: slow dark-ambient loops that
    /// cross-fade into one another (a new one every minute or two), a low room tone indoors, and
    /// now and then something far away outside: a moan in the trees, a breath, a creak in the
    /// boards overhead. It sits under the dialogue (AudioMix ducking) and steps back while a
    /// chase score takes over. Lives on the music object next to TensionMusic.
    /// </summary>
    public class AmbientScore : MonoBehaviour
    {
        [SerializeField] private AudioClip[] beds;
        [SerializeField] private AudioClip[] distant;
        [SerializeField, Range(0f, 1f)] private float bedVolume = 0.34f;
        [SerializeField, Range(0f, 1f)] private float distantVolume = 0.55f;
        [SerializeField] private Vector2 bedSeconds = new Vector2(55f, 110f);
        [SerializeField] private Vector2 distantGap = new Vector2(28f, 70f);
        [SerializeField] private float crossFade = 7f;

        private AudioSource a, b, roomTone;
        private AudioSource active;
        private float level = 1f;
        private int lastBed = -1;

        /// <summary>0..1 extra weight (a scene can lean on the bed; the chase pushes it away).</summary>
        public float Presence { get; set; } = 1f;

        public static AmbientScore Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            a = MakeSource("BedA");
            b = MakeSource("BedB");
            roomTone = MakeSource("RoomTone");
            roomTone.clip = MakeRoomTone();
            roomTone.loop = true;
            roomTone.volume = 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource MakeSource(string sourceName)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.loop = true;
            source.playOnAwake = false;
            source.priority = 40;
            source.volume = 0f;
            return source;
        }

        private void Start()
        {
            if (HorrorSounds.Instance != null)
            {
                if (beds == null || beds.Length == 0) beds = HorrorSounds.Instance.beds;
                if (distant == null || distant.Length == 0) distant = HorrorSounds.Instance.moans;
            }
            roomTone.Play();
            StartCoroutine(BedLoop());
            StartCoroutine(DistantLoop());
        }

        private IEnumerator BedLoop()
        {
            if (beds == null || beds.Length == 0) yield break;
            while (true)
            {
                AudioSource next = active == a ? b : a;
                int pick = Random.Range(0, beds.Length);
                if (beds.Length > 1 && pick == lastBed) pick = (pick + 1) % beds.Length;
                lastBed = pick;
                next.clip = beds[pick];
                next.time = next.clip != null ? Random.Range(0f, Mathf.Max(0f, next.clip.length - 1f)) : 0f;
                next.pitch = Random.Range(0.86f, 1f);
                next.Play();
                AudioSource previous = active;
                active = next;
                for (float t = 0f; t < crossFade; t += Time.deltaTime)
                {
                    float k = t / crossFade;
                    fadeIn = k;
                    yield return null;
                }
                fadeIn = 1f;
                if (previous != null) previous.Stop();
                yield return new WaitForSeconds(Random.Range(bedSeconds.x, bedSeconds.y));
            }
        }

        private float fadeIn = 1f;

        private IEnumerator DistantLoop()
        {
            yield return new WaitForSeconds(Random.Range(20f, 40f));
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(distantGap.x, distantGap.y));
                if (Presence < 0.5f || distant == null || distant.Length == 0) continue;
                AudioClip clip = distant[Random.Range(0, distant.Length)];
                Camera cam = Camera.main;
                if (clip == null || cam == null) continue;
                // Somewhere out in the trees, off to one side; walls muffle it indoors.
                Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 at = cam.transform.position + dir * Random.Range(28f, 45f) + Vector3.up * 2f;
                var go = new GameObject("DistantSound");
                go.transform.position = at;
                var source = go.AddComponent<AudioSource>();
                source.clip = clip;
                source.pitch = Random.Range(0.55f, 0.8f);
                source.volume = distantVolume * Random.Range(0.6f, 1f);
                source.spread = 90f;
                AudioOcclusion.Attach(source, 10f, 140f);
                source.Play();
                Destroy(go, clip.length / source.pitch + 0.3f);
            }
        }

        private void Update()
        {
            // The chase score pushes the bed away; dialogue ducks it like the rest of the room.
            float panic = TensionMusic.Instance != null ? TensionMusic.Instance.Panic : 0f;
            float day = Game.World != null ? Mathf.Clamp01(Game.World.day / 10f) : 0f;
            float target = Mathf.Clamp01(Presence) * (1f - panic * 0.85f) * AudioMix.Ambient;
            level = Mathf.MoveTowards(level, target, Time.deltaTime * 0.6f);
            float bed = bedVolume * (0.85f + day * 0.35f) * level;
            if (active != null) active.volume = bed * fadeIn;
            AudioSource other = active == a ? b : a;
            if (other != null && other.isPlaying) other.volume = bed * (1f - fadeIn);

            // Room tone: only indoors, where the storm is shut out and the silence would show.
            float indoors = Camera.main != null ? InteriorVolume.InsulationAt(Camera.main.transform.position) : 0f;
            roomTone.volume = Mathf.MoveTowards(roomTone.volume, 0.16f * indoors * level, Time.deltaTime * 0.3f);
        }

        /// <summary>Building hum: a low 50 Hz mains drone with its harmonics and a little air.</summary>
        private static AudioClip MakeRoomTone()
        {
            const int rate = 22050;
            const float seconds = 8f;
            int n = (int)(rate * seconds);
            var data = new float[n];
            var random = new System.Random(31);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float hum = Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.18f
                            + Mathf.Sin(2f * Mathf.PI * 150f * t) * 0.06f;
                float wobble = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / seconds * 2f);
                float white = (float)random.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.05f;
                lp2 += (lp - lp2) * 0.05f;
                data[i] = hum * wobble * 0.5f + lp2 * 2.2f;
            }
            // Seamless loop: fade the seam.
            int fade = rate / 4;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[i] = data[i] * k + data[n - fade + i] * (1f - k);
            }
            AudioClip clip = AudioClip.Create("RoomTone", n - fade, 1, rate, false);
            var trimmed = new float[n - fade];
            System.Array.Copy(data, trimmed, n - fade);
            clip.SetData(trimmed, 0);
            return clip;
        }

#if UNITY_EDITOR
        public void Configure(AudioClip[] bedClips, AudioClip[] distantClips)
        {
            beds = bedClips;
            distant = distantClips;
        }
#endif
    }
}
