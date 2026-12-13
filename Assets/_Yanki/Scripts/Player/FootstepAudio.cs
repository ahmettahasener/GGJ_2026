using UnityEngine;
using Yanki.Atmosphere;

namespace Yanki.Player
{
    /// <summary>
    /// Footsteps for the player and NPCs, by surface: boards (recorded step, pitched and varied),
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
        [SerializeField, Range(0f, 1.5f)] private float volume = 0.9f;
        [SerializeField] private float walkStride = 0.75f;
        [SerializeField] private float runStride = 1.15f;
        [SerializeField] private float runSpeed = 2.6f;

        private static AudioClip[] snowWalk, snowRun, hardSteps;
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
                    clip = woodStep != null ? woodStep : Pick(hardSteps);
                    pitch *= running ? 1.08f : 0.96f;
                    break;
            }
            source.pitch = pitch;
            source.PlayOneShot(clip, gain);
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
            if (!Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                return Surface.Snow;
            if (hit.collider is TerrainCollider || hit.collider.GetComponentInParent<SnowSurface>() != null) return Surface.Snow;
            var renderer = hit.collider.GetComponent<Renderer>();
            string name = renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.name : string.Empty;
            if (name.Contains("Concrete") || name.Contains("Foundation") || name.Contains("Metal")) return Surface.Hard;
            if (name.Contains("Outdoor") && InteriorVolume.InsulationAt(transform.position) <= 0.01f) return Surface.Snow;   // snowy steps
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
        public void Configure(AudioClip wood, float stepVolume)
        {
            woodStep = wood;
            volume = stepVolume;
        }
#endif
    }
}
