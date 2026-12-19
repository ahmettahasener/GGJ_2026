using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Makes a placed sound behave like it is in the building: a few times a second a ray goes
    /// from the listener to the source, and every wall or floor it passes through muffles the
    /// sound (a low-pass that closes with each layer) and takes some of its level. A radio one
    /// floor down is still heard, dull and quiet; in the same room it is clear.
    /// Add it next to any 3D AudioSource (Attach sets sensible distance falloff as well).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AudioOcclusion : MonoBehaviour
    {
        private static readonly float[] CutoffByLayers = { 22000f, 3200f, 1250f, 650f, 420f };
        private static readonly float[] GainByLayers = { 1f, 0.52f, 0.3f, 0.19f, 0.12f };
        private static readonly RaycastHit[] hits = new RaycastHit[24];

        [SerializeField, Range(0f, 1f)] private float strength = 1f;
        [SerializeField] private float interval = 0.09f;

        private AudioSource source;
        private AudioLowPassFilter lowPass;
        private float baseVolume = -1f;
        private float gain = 1f, targetGain = 1f;
        private float cutoff = 22000f, targetCutoff = 22000f;
        private float timer;
        private static int ignoreMask = -2;

        /// <summary>
        /// Volume the source is meant to play at (the occlusion multiplies it). Scripts that set
        /// AudioSource.volume themselves every frame should set this instead.
        /// </summary>
        public float BaseVolume
        {
            get => baseVolume;
            set => baseVolume = value;
        }

        /// <summary>Gives a source a natural 3D falloff and adds occlusion to it.</summary>
        public static AudioOcclusion Attach(AudioSource source, float minDistance, float maxDistance, float occlusion = 1f)
        {
            if (source == null) return null;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = Mathf.Max(0.1f, minDistance);
            source.maxDistance = Mathf.Max(source.minDistance + 1f, maxDistance);
            source.dopplerLevel = 0f;
            var occluder = source.GetComponent<AudioOcclusion>();
            if (occluder == null) occluder = source.gameObject.AddComponent<AudioOcclusion>();
            occluder.strength = occlusion;
            return occluder;
        }

        /// <summary>
        /// Gives every placed (3D) sound already in the scene a natural falloff and occlusion:
        /// doors, the radio, the generator, the stove, people's footsteps. The player's own
        /// sources (2D) are left alone.
        /// </summary>
        public static void ApplyToScene()
        {
            foreach (AudioSource s in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (s == null || s.spatialBlend < 0.5f || s.GetComponent<AudioOcclusion>() != null) continue;
                if (s.GetComponentInParent<Yanki.Player.PlayerMotor>() != null) continue;
                float min = Mathf.Max(1.2f, s.minDistance * 0.9f);
                float max = Mathf.Max(30f, s.maxDistance * 2f);
                Attach(s, min, max);
            }
        }

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            lowPass = GetComponent<AudioLowPassFilter>();
            if (lowPass == null) lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f;
            lowPass.lowpassResonanceQ = 1f;
            if (baseVolume < 0f) baseVolume = source.volume;
            timer = Random.value * interval;
        }

        private void OnEnable()
        {
            // Start already muffled if needed, so a one-shot behind a wall never pops in clear.
            if (source == null) source = GetComponent<AudioSource>();
            Measure();
            gain = targetGain;
            cutoff = targetCutoff;
            Apply();
        }

        private void LateUpdate()
        {
            if (source == null || (!source.isPlaying && gain == targetGain)) return;
            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f)
            {
                timer = interval;
                Measure();
            }
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 9f);
            gain = Mathf.Lerp(gain, targetGain, k);
            cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(cutoff), Mathf.Log(targetCutoff), k));
            Apply();
        }

        private void Apply()
        {
            if (source == null) return;
            if (baseVolume < 0f) baseVolume = source.volume;
            source.volume = baseVolume * gain;
            if (lowPass != null) lowPass.cutoffFrequency = cutoff;
        }

        private void Measure()
        {
            AudioListener listener = ListenerNow();
            if (listener == null || strength <= 0f)
            {
                targetGain = 1f;
                targetCutoff = 22000f;
                return;
            }
            int layers = CountLayers(listener.transform.position, transform.position);
            layers = Mathf.Min(layers, CutoffByLayers.Length - 1);
            targetCutoff = Mathf.Lerp(22000f, CutoffByLayers[layers], strength);
            targetGain = Mathf.Lerp(1f, GainByLayers[layers], strength);
        }

        /// <summary>Number of solid surfaces between two points (both directions, so a wall counts once per side pair).</summary>
        public static int CountLayers(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float distance = dir.magnitude;
            if (distance < 0.3f) return 0;
            dir /= distance;
            if (ignoreMask == -2)
            {
                int npc = LayerMask.NameToLayer("NPC");
                ignoreMask = npc >= 0 ? ~(1 << npc) : ~0;
            }
            int count = Physics.RaycastNonAlloc(from, dir, hits, distance - 0.25f, ignoreMask, QueryTriggerInteraction.Ignore);
            int layers = 0;
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i].collider;
                if (c == null) continue;
                // People, the player's own capsule and window glass do not block sound much.
                if (c is CharacterController) continue;
                string n = c.name;
                if (n.Contains("Glass") || n.Contains("Pane")) continue;
                layers++;
            }
            return layers;
        }

        private static AudioListener cachedListener;

        private static AudioListener ListenerNow()
        {
            if (cachedListener != null && cachedListener.isActiveAndEnabled) return cachedListener;
            cachedListener = FindFirstObjectByType<AudioListener>();
            return cachedListener;
        }
    }
}

namespace Yanki.Atmosphere
{
    public static class AudioOcclusionExtensions
    {
        /// <summary>Sets the volume a source is meant to have; occlusion (if any) is applied on top.</summary>
        public static void SetVolume(this AudioSource source, float volume)
        {
            if (source == null) return;
            var occluder = source.GetComponent<AudioOcclusion>();
            if (occluder != null) occluder.BaseVolume = volume;
            else source.volume = volume;
        }
    }
}
