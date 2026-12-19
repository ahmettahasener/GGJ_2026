using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Yanki.World;

namespace Yanki.Scenario.Scares
{
    /// <summary>
    /// The camera half of a scare, owned and ticked by ScareDirector (not a component):
    ///  - trauma shake: Perlin rotation on the camera, strength = trauma², decays over time,
    ///    plus a floor that stays while something is close (the chase);
    ///  - dread: a post-process layer (dark vignette, aberration, grain, drained colour) eased
    ///    towards a target, for long stretches of fear rather than the one-frame punch.
    /// The shake is applied on top of whatever the player motor wrote this frame and removed again,
    /// so it never drifts the view.
    /// </summary>
    public class ScareCamera
    {
        private const float MaxAngle = 6.5f;

        private float trauma;
        private float decayPerSecond = 1f;
        private float seed = Random.value * 100f;
        private Transform shaken;
        private Quaternion written = Quaternion.identity;
        private Quaternion offset = Quaternion.identity;

        private readonly Volume dreadVolume;
        private float dread;

        /// <summary>0..1 continuous shake that does not decay (set it every frame while it applies).</summary>
        public float ShakeFloor { get; set; }

        /// <summary>0..1 target for the dread layer; eases there by itself.</summary>
        public float Dread { get; set; }

        private float pulseUntil, pulseStrength, pulseRate;

        /// <summary>
        /// A racing heartbeat felt in the view: a double thump (lub-dub) at the given beats per
        /// minute, a small push in and a dip, no rattling. For shocks that should feel like the
        /// pulse jumping rather than an earthquake.
        /// </summary>
        public void Pulse(float strength, float seconds, float bpm = 140f)
        {
            pulseStrength = Mathf.Clamp01(strength);
            pulseUntil = Time.time + seconds;
            pulseRate = bpm / 60f;
            pulseStart = Time.time;
        }

        private float pulseStart;

        private float PulseNow()
        {
            if (Time.time >= pulseUntil) return 0f;
            float remaining = Mathf.Clamp01((pulseUntil - Time.time) / 1.5f);
            float beat = ((Time.time - pulseStart) * pulseRate) % 1f;
            // Lub at 0, dub at 0.28: two quick decaying bumps.
            float lub = Mathf.Exp(-beat * 26f);
            float dub = beat > 0.28f ? Mathf.Exp(-(beat - 0.28f) * 30f) * 0.6f : 0f;
            return (lub + dub) * pulseStrength * remaining;
        }

        public ScareCamera(Transform parent)
        {
            var go = new GameObject("ScareDreadVolume");
            go.transform.SetParent(parent, false);
            dreadVolume = go.AddComponent<Volume>();
            dreadVolume.isGlobal = true;
            dreadVolume.priority = 45f;
            dreadVolume.weight = 0f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.55f);
            vignette.smoothness.Override(0.9f);
            vignette.color.Override(new Color(0.08f, 0f, 0f));
            profile.Add<ChromaticAberration>(true).intensity.Override(0.55f);
            FilmGrain grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.75f);
            ColorAdjustments colour = profile.Add<ColorAdjustments>(true);
            colour.saturation.Override(-45f);
            colour.contrast.Override(18f);
            profile.Add<LensDistortion>(true).intensity.Override(-0.18f);
            dreadVolume.sharedProfile = profile;
        }

        /// <summary>Adds a jolt: amount 0..1 (0.3 a start, 1 a full jumpscare), gone after seconds.</summary>
        public void Shake(float amount, float seconds)
        {
            trauma = Mathf.Clamp01(Mathf.Max(trauma, amount));
            decayPerSecond = 1f / Mathf.Max(0.1f, seconds);
        }

        public void Tick(float dt)
        {
            trauma = Mathf.Max(0f, trauma - decayPerSecond * dt);
            dread = Mathf.MoveTowards(dread, Mathf.Clamp01(Dread), dt * (Dread > dread ? 1.2f : 0.35f));
            if (dreadVolume != null) dreadVolume.weight = dread;
            ApplyShake();
        }

        private void ApplyShake()
        {
            Camera cam = Camera.main;
            Transform t = cam != null ? cam.transform : null;
            if (t != shaken)
            {
                shaken = t;
                written = t != null ? t.localRotation : Quaternion.identity;
                offset = Quaternion.identity;
            }
            if (t == null) return;

            // If nothing else wrote the rotation since our last frame, take our offset back out.
            Quaternion baseRotation = t.localRotation == written ? t.localRotation * Quaternion.Inverse(offset) : t.localRotation;
            float amount = Mathf.Max(trauma, ShakeFloor);
            if (BinocularView.Active) amount *= 0.4f;
            float k = amount * amount * MaxAngle;
            float time = Time.time * 18f;
            offset = k > 0.0001f
                ? Quaternion.Euler((Mathf.PerlinNoise(seed, time) - 0.5f) * 2f * k,
                                   (Mathf.PerlinNoise(seed + 13f, time) - 0.5f) * 2f * k,
                                   (Mathf.PerlinNoise(seed + 29f, time) - 0.5f) * 1.2f * k)
                : Quaternion.identity;
            // Heartbeat: the view dips a fraction of a degree on every beat.
            float pulse = PulseNow();
            if (pulse > 0.0001f) offset *= Quaternion.Euler(pulse * 1.6f, 0f, pulse * 0.3f);
            t.localRotation = baseRotation * offset;
            written = t.localRotation;
        }
    }
}
