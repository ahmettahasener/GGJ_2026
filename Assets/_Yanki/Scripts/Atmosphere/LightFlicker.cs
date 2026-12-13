using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>Organic flicker for fire glow, failing bulbs and the mast beacon.</summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        public enum Style { Fire, Bulb, Beacon }

        [SerializeField] private Style style = Style.Fire;
        [SerializeField] private float amount = 0.35f;
        [SerializeField] private float speed = 6f;

        private Light target;
        private float baseIntensity;
        private float seed;

        private void Awake()
        {
            target = GetComponent<Light>();
            baseIntensity = target.intensity;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            float t = Time.time * speed + seed;
            float factor;
            switch (style)
            {
                case Style.Fire:
                    factor = 1f - amount * Mathf.PerlinNoise(t, seed) - amount * 0.4f * Mathf.PerlinNoise(t * 3.3f, seed + 7f);
                    break;
                case Style.Bulb:
                    // Mostly steady with rare dips.
                    float dip = Mathf.PerlinNoise(t * 0.5f, seed);
                    factor = dip > 0.78f ? Mathf.Lerp(1f, 0.2f, Mathf.PerlinNoise(t * 20f, seed + 3f) * amount * 2f) : 1f;
                    break;
                default:
                    factor = Mathf.Repeat(Time.time + seed, 2f) < 0.6f ? 1f : 0.05f;
                    break;
            }
            target.intensity = baseIntensity * Mathf.Max(0f, factor);
        }
    }
}
