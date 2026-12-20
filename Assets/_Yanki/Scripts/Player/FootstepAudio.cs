using UnityEngine;
using Yanki.Atmosphere;

namespace Yanki.Player
{
    /// <summary>
    /// Footsteps for the player and NPCs, by surface: boards (recorded steps on an old wooden floor,
    /// pitched and varied, and now and then a recorded board squeak under the weight),
    /// snow (synthesised crunch: a soft thump under a burst of tiny ice crackles) and concrete
    /// (dry scuff). Running is louder, shorter and heavier. The player steps on PlayerMotor's
    /// footstep event; anything else steps by the distance it travels.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class FootstepAudio : MonoBehaviour
    {
        private enum Surface { Wood, Snow, Hard }

        [SerializeField] private PlayerMotor motor;
        [SerializeField] private AudioClip woodStep;
        [SerializeField] private AudioClip[] woodSteps;
        [SerializeField] private AudioClip[] woodCreaks;
        [SerializeField, Range(0f, 1.5f)] private float volume = 0.9f;
        [SerializeField] private float walkStride = 0.75f;
        [SerializeField] private float runStride = 1.15f;
        [SerializeField] private float runSpeed = 2.6f;

        private static AudioClip[] snowWalk, snowRun, hardSteps, woodWalk, woodRun, creaks;
        private AudioSource source;
        private Vector3 lastPosition;
        private float travelled;
        private int lastIndex = -1;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (motor == null)
            {
                // NPC: positional, audible across a room, gone at the far side of the yard.
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 1.5f;
                source.maxDistance = 22f;
            }
            else source.spatialBlend = 0f;
            if (snowWalk == null) BuildClips();
            lastPosition = transform.position;
        }

        private void OnEnable()
        {
            if (motor != null) motor.Footstep += OnMotorStep;
            lastPosition = transform.position;
        }

        private void OnDisable()
        {
            if (motor != null) motor.Footstep -= OnMotorStep;
        }

        private void OnMotorStep() => Step(motor.IsRunning);

        private void Update()
        {
            if (motor != null) return;
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance > 2f || Time.deltaTime <= 0f) { travelled = 0f; return; }   // teleported
            float speed = distance / Time.deltaTime;
            if (speed < 0.3f) return;
            bool running = speed > runSpeed;
            travelled += distance;
            if (travelled >= (running ? runStride : walkStride))
            {
                travelled = 0f;
                Step(running);
            }
        }

        public void Step(bool running)
        {
            if (source == null) return;
            Surface surface = Probe();
            AudioClip clip;
            float pitch = Random.Range(0.92f, 1.08f);
            float gain = volume * (running ? 1.25f : 1f);
            switch (surface)
            {
                case Surface.Snow:
                    clip = Pick(running ? snowRun : snowWalk);
                    gain *= 1.1f;
                    break;
                case Surface.Hard:
                    clip = Pick(hardSteps);
                    gain *= 0.8f;
                    break;
                default:
                    // Boards: recorded steps on a wooden floor; the synthesized knocks only if none are set.
                    if (woodSteps != null && woodSteps.Length > 0) clip = Pick(woodSteps);
                    else clip = woodStep != null ? woodStep : Pick(running ? woodRun : woodWalk);
                    pitch = Random.Range(0.86f, 1.02f) * (running ? 1.05f : 1f);
                    gain *= running ? 0.95f : 0.8f;
                    // Old boards give under the weight now and then: a low, slow squeak, never every step.
                    if (woodCreaks != null && woodCreaks.Length > 0 && Random.value < (running ? 0.05f : 0.09f))
                        StartCoroutine(CreakAfter(Random.Range(0.06f, 0.18f), gain * Random.Range(0.25f, 0.45f)));
                    break;
            }
            if (clip == null) return;
            source.pitch = pitch;
            source.PlayOneShot(clip, gain);
        }

        private System.Collections.IEnumerator CreakAfter(float delay, float gain)
        {
            yield return new WaitForSeconds(delay);
            if (source == null) yield break;
            AudioClip creak = woodCreaks[Random.Range(0, woodCreaks.Length)];
            // A second source would be cleaner, but one-shots on this one already mix; pitch is per
            // source, so the creak goes out through a short-lived temporary one.
            var go = new GameObject("BoardCreak");
            go.transform.position = transform.position;
            var temp = go.AddComponent<AudioSource>();
            temp.spatialBlend = source.spatialBlend;
            temp.rolloffMode = AudioRolloffMode.Linear;
            temp.minDistance = 1.5f;
            temp.maxDistance = 18f;
            temp.pitch = Random.Range(0.62f, 0.82f);
            temp.PlayOneShot(creak, gain);
            Destroy(go, creak.length / temp.pitch + 0.2f);
        }

        private AudioClip Pick(AudioClip[] clips)
        {
            int i = Random.Range(0, clips.Length);
            if (i == lastIndex) i = (i + 1) % clips.Length;
            lastIndex = i;
            return clips[i];
        }

        private Surface Probe()
        {
            // The player's pivot is the middle of its capsule; NPC pivots are at their feet.
            // Cast from above either and take the first hit that is not this body.
            Vector3 origin = transform.position + Vector3.up * 1f;
            bool indoor = InteriorVolume.InsulationAt(transform.position) > 0.3f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 2.8f, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestDistance = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform.root)) continue;
                if (hit.distance < bestDistance) { bestDistance = hit.distance; best = hit; }
            }
            if (best.collider == null) return indoor ? Surface.Wood : Surface.Snow;
            if (best.collider is TerrainCollider || best.collider.GetComponentInParent<SnowSurface>() != null)
                return indoor ? Surface.Wood : Surface.Snow;
            Renderer renderer = best.collider.GetComponent<Renderer>();
            if (renderer == null) renderer = best.collider.GetComponentInParent<Renderer>();
            string name = renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.name : string.Empty;
            if (name.Contains("Concrete") || name.Contains("Foundation") || name.Contains("Metal")) return Surface.Hard;
            if (!indoor && (name.Contains("Outdoor") || name.Contains("Snow") || name.Length == 0)) return Surface.Snow;   // snowy steps, yard
            return Surface.Wood;
        }

        // ------------------------------------------------------------------ synthesis

        private static void BuildClips()
        {
            snowWalk = new AudioClip[5];
            snowRun = new AudioClip[5];
            hardSteps = new AudioClip[4];
            for (int i = 0; i < 5; i++)
            {
                snowWalk[i] = Crunch("SnowWalk" + i, 0.34f, 0.9f, 1100 + i * 37);
                snowRun[i] = Crunch("SnowRun" + i, 0.22f, 1.2f, 2100 + i * 41);
            }
            for (int i = 0; i < 4; i++) hardSteps[i] = Scuff("Hard" + i, 3100 + i * 13);
            woodWalk = new AudioClip[5];
            woodRun = new AudioClip[5];
            for (int i = 0; i < 5; i++)
            {
                woodWalk[i] = Board("WoodWalk" + i, 0.8f, 4100 + i * 17);
                woodRun[i] = Board("WoodRun" + i, 1.15f, 5100 + i * 19);
            }
            creaks = new AudioClip[3];
            for (int i = 0; i < 3; i++) creaks[i] = BoardCreak("Creak" + i, 6100 + i * 7);
        }

        /// <summary>
        /// A step on old floorboards: the heel knocks the board (a hollow ~140 Hz body and a woody
        /// ~450 Hz/1.1 kHz knock), the toe follows ~80 ms later, softer. No hiss: boards are not snow.
        /// </summary>
        private static AudioClip Board(string name, float force, int seed)
        {
            const int rate = 44100;
            int n = (int)(rate * 0.32f);
            var data = new float[n];
            var random = new System.Random(seed);
            float toe = 0.07f + (float)random.NextDouble() * 0.03f;
            float body = 130f + (float)random.NextDouble() * 30f;
            float knockF = 420f + (float)random.NextDouble() * 80f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float heelEnv = Mathf.Exp(-t * 32f);
                float tt = Mathf.Max(0f, t - toe);
                float toeEnv = t >= toe ? Mathf.Exp(-tt * 45f) * 0.45f : 0f;
                float hollow = Mathf.Sin(2f * Mathf.PI * body * t) * (heelEnv + toeEnv * 0.6f);
                float knock = Mathf.Sin(2f * Mathf.PI * knockF * t) * (Mathf.Exp(-t * 70f) + (t >= toe ? Mathf.Exp(-tt * 90f) * 0.5f : 0f)) * 0.5f;
                float ring = Mathf.Sin(2f * Mathf.PI * 1120f * t) * Mathf.Exp(-t * 120f) * 0.15f;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.12f;
                float scuff = lp * (Mathf.Exp(-t * 50f) + toeEnv) * 0.25f;
                data[i] = Mathf.Clamp((hollow * 0.8f + knock + ring + scuff) * force * 0.6f, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A short board creak under the weight (stick-slip ringing a low wooden mode).</summary>
        private static AudioClip BoardCreak(string name, int seed)
        {
            const int rate = 44100;
            int n = (int)(rate * 0.45f);
            var data = new float[n];
            var random = new System.Random(seed);
            double y1 = 0, y2 = 0;
            float f = 260f + (float)random.NextDouble() * 120f;
            double r = System.Math.Exp(-System.Math.PI * 60.0 / rate);
            float next = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float shape = Mathf.Sin(Mathf.PI * t / 0.45f);
                float x = 0f;
                next -= 1f / rate;
                if (next <= 0f) { x = shape; next = 1f / Mathf.Lerp(18f, 55f, shape) * (0.8f + (float)random.NextDouble() * 0.4f); }
                double c = 2.0 * r * System.Math.Cos(2.0 * System.Math.PI * f * (1f + 0.08f * t) / rate);
                double y = c * y1 - r * r * y2 + x;
                y2 = y1;
                y1 = y;
                data[i] = (float)y;
            }
            float peak = 0.0001f;
            foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.6f;
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Snow: compacting crackle (dense, then thinning) over a muffled heel thump.</summary>
        private static AudioClip Crunch(string name, float seconds, float force, int seed)
        {
            const int rate = 44100;
            int n = (int)(rate * seconds);
            var data = new float[n];
            var random = new System.Random(seed);
            float low = 0f, band = 0f, thumpPhase = 0f;
            float heel = 0.06f + (float)random.NextDouble() * 0.03f;     // heel then toe
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                // Crackle density: two bursts (heel, then the roll onto the toes).
                float burst = Mathf.Exp(-Mathf.Pow((t - 0.02f) / 0.035f, 2f)) + 0.8f * Mathf.Exp(-Mathf.Pow((t - heel - 0.05f) / 0.05f, 2f));
                float grain = random.NextDouble() < 0.05 + 0.35 * burst ? (float)(random.NextDouble() * 2.0 - 1.0) : 0f;
                // Band-pass the grains (~1.8 kHz) so it reads as packed snow, not static.
                float f = 0.24f, q = 0.9f;
                low += f * band;
                float high = grain - low - q * band;
                band += f * high;
                float crackle = band * 1.6f * burst;
                thumpPhase += 2f * Mathf.PI * (70f + 40f * Mathf.Exp(-t * 30f)) / rate;
                float thump = Mathf.Sin(thumpPhase) * Mathf.Exp(-t * 26f) * 0.5f;
                data[i] = Mathf.Clamp((crackle + thump) * force * 0.7f, -1f, 1f) * Mathf.Clamp01((seconds - t) * 30f);
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Concrete or metal: a short dry scuff with a hard heel click.</summary>
        private static AudioClip Scuff(string name, int seed)
        {
            const int rate = 44100;
            int n = (int)(rate * 0.18f);
            var data = new float[n];
            var random = new System.Random(seed);
            float prev = 0f, thumpPhase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float hp = noise - prev;
                prev = noise;
                float scuff = hp * Mathf.Exp(-t * 28f) * 0.35f;
                thumpPhase += 2f * Mathf.PI * 110f / rate;
                float click = Mathf.Sin(thumpPhase) * Mathf.Exp(-t * 60f) * 0.6f;
                data[i] = Mathf.Clamp(scuff + click, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

#if UNITY_EDITOR
        public void Configure(AudioClip wood, float stepVolume, AudioClip[] steps = null, AudioClip[] boardCreaks = null)
        {
            woodStep = wood;
            volume = stepVolume;
            woodSteps = steps;
            woodCreaks = boardCreaks;
        }
#endif
    }
}
