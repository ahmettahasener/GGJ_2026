using UnityEngine;
using Yanki.Core;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Drives the weather from four channels (snow, wind, fog, clouds; see WeatherState): snow particles,
    /// ground drift, fog density, wind (trees and particles), cloud cover and motion, snow cover and
    /// storm audio. Every change is a timed, eased blend from wherever the weather is right now, so
    /// snow can start, a storm build into a blizzard, ease off, clear or fog over without popping.
    /// The day's weather comes from WeatherProfile; scenarios call TransitionTo / ReturnToDayWeather.
    /// Runs in edit mode too, so the scene previews the chosen day.
    /// </summary>
    [ExecuteAlways]
    public class WeatherController : MonoBehaviour
    {
        private static readonly int SnowCoverageId = Shader.PropertyToID("_YankiSnowCoverage");
        private static readonly int WindId = Shader.PropertyToID("_YankiWind");
        private static readonly int WindDirId = Shader.PropertyToID("_YankiWindDir");
        private static readonly int StormId = Shader.PropertyToID("_YankiStorm");
        private static readonly int SnowfallId = Shader.PropertyToID("_YankiSnowfall");
        private static readonly int CloudOffsetId = Shader.PropertyToID("_YankiCloudOffset");
        private static readonly int InteriorCountId = Shader.PropertyToID("_YankiInteriorCount");
        private static readonly int InteriorMinId = Shader.PropertyToID("_YankiInteriorMin");
        private static readonly int InteriorMaxId = Shader.PropertyToID("_YankiInteriorMax");

        [SerializeField] private WeatherProfile profile;

        [Header("Particles (follow the camera)")]
        [SerializeField] private Transform particleRig;
        [SerializeField] private ParticleSystem snowFall;
        [SerializeField] private ParticleSystem snowDrift;
        [Tooltip("Large faint puffs that make gusts visible as moving sheets of snow.")]
        [SerializeField] private ParticleSystem snowGusts;
        [SerializeField] private float rigHeight = 9f;

        [Header("Audio")]
        [SerializeField] private StormAudio stormAudio;

        [Header("Trees")]
        [Tooltip("Drives terrain/SpeedTree-style tree sway: gentle in calm weather, thrashing in the storm.")]
        [SerializeField] private WindZone windZone;

        [Header("Edit-mode preview")]
        [SerializeField, Range(1, 10)] private int previewDay = 1;
        [Tooltip("Preview a named weather instead of the day's (edit mode only).")]
        [SerializeField] private bool previewKind;
        [SerializeField] private WeatherKind previewWeather = WeatherKind.Storm;

        private readonly Vector4[] interiorMin = new Vector4[InteriorVolume.MaxVolumes];
        private readonly Vector4[] interiorMax = new Vector4[InteriorVolume.MaxVolumes];
        private Vector4 cloudOffset;
        private bool subscribed;
        private int currentDay = 1;

        // Transition: eased blend from 'from' to 'to', started after an optional delay.
        private WeatherState from;
        private WeatherState to;
        private float transitionStart;
        private float transitionSeconds = 1f;
        private float clock;
        private float treeWind = -1f;

        /// <summary>The weather right now (after easing, before gusts).</summary>
        public WeatherState Current { get; private set; }
        /// <summary>Where the current transition is heading.</summary>
        public WeatherState Target => to;
        public bool IsTransitioning => clock < transitionStart + transitionSeconds;
        /// <summary>While a scripted sequence owns the weather, day changes do not touch it.</summary>
        public bool ScriptedHold { get; set; }

        /// <summary>Smoothed storm strength without gusts (0..1).</summary>
        public float Intensity { get; private set; }
        /// <summary>Gloom including the current gust: how dark and wild it feels (sky, light, audio).</summary>
        public float GustedIntensity { get; private set; }
        public float Gust { get; private set; }
        public Vector3 WindDirection { get; private set; } = Vector3.forward;
        public float WindSpeed { get; private set; }

        private void Awake()
        {
            if (Application.isPlaying) Game.Register(this);
        }

        private void OnEnable()
        {
            WeatherState start = PreviewState();
            Snap(start);
            Apply(0f);
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            TrySubscribe();
            int day = Game.World != null ? Game.World.day : previewDay;
            SetDay(day, true);
        }

        private void OnDestroy()
        {
            if (subscribed && Game.Flow != null) Game.Flow.DayStarted -= OnDayStarted;
        }

        private void TrySubscribe()
        {
            if (subscribed || Game.Flow == null) return;
            Game.Flow.DayStarted += OnDayStarted;
            subscribed = true;
        }

        private void OnDayStarted(int day) => SetDay(day, true);

        // ------------------------------------------------------------------ public API

        /// <summary>Sets the weather for a day. Snap = jump there (used across the sleep fade).</summary>
        public void SetDay(int day, bool snap)
        {
            currentDay = day;
            if (profile == null || ScriptedHold) return;
            WeatherState state = profile.GetDayState(day);
            if (snap) Snap(state);
            else TransitionTo(state, profile.DayChangeSeconds);
        }

        /// <summary>Blends smoothly from the current weather to a named one.</summary>
        public void TransitionTo(WeatherKind kind, float seconds, float delay = 0f) =>
            TransitionTo(WeatherState.Preset(kind), seconds, delay);

        /// <summary>Blends smoothly from the current weather (even mid-transition) to a state.</summary>
        public void TransitionTo(WeatherState state, float seconds, float delay = 0f)
        {
            from = Current;
            to = state;
            transitionStart = clock + Mathf.Max(0f, delay);
            transitionSeconds = Mathf.Max(0.01f, seconds);
        }

        /// <summary>Back to the day's normal weather, e.g. after a scripted storm passes.</summary>
        public void ReturnToDayWeather(float seconds, float delay = 0f)
        {
            ScriptedHold = false;
            if (profile == null) return;
            TransitionTo(profile.GetDayState(currentDay), seconds, delay);
        }

        /// <summary>Jumps to a state with no blend (behind a fade or at load).</summary>
        public void Snap(WeatherState state)
        {
            from = to = Current = state;
            transitionStart = clock;
            transitionSeconds = 0.01f;
            Intensity = state.Storminess;
        }

        public void Snap(WeatherKind kind) => Snap(WeatherState.Preset(kind));

        /// <summary>Old single-slider API: storm strength 0..1 over a blend time.</summary>
        public void SetOverride(float intensity, float blendSeconds) =>
            TransitionTo(WeatherState.FromIntensity(intensity), blendSeconds);

        public void ClearOverride(float blendSeconds) => ReturnToDayWeather(blendSeconds);

        // ------------------------------------------------------------------ update

        private WeatherState PreviewState()
        {
            if (previewKind) return WeatherState.Preset(previewWeather);
            return profile != null ? profile.GetDayState(previewDay) : WeatherState.FromIntensity(0.3f);
        }

        private void Update()
        {
            float dt = Application.isPlaying ? Time.deltaTime : 0f;

            if (Application.isPlaying)
            {
                TrySubscribe();
                clock += dt;
                float t = Mathf.Clamp01((clock - transitionStart) / transitionSeconds);
                // Smootherstep: eases in and out so the change never starts or stops abruptly.
                float eased = t * t * t * (t * (t * 6f - 15f) + 10f);
                Current = WeatherState.Lerp(from, to, eased);
            }
            else
            {
                Current = PreviewState();
            }

            Intensity = Current.Storminess;
            Apply(dt);
        }

        private void LateUpdate()
        {
            FollowCamera();
        }

        private void Apply(float dt)
        {
            if (profile == null) return;

            float time = Application.isPlaying ? Time.time : 0f;
            WeatherState w = Current;

            // Gusts: layered Perlin so they swell and drop irregularly; only felt when there is wind.
            float period = Mathf.Max(0.5f, profile.GustPeriod);
            float n = Mathf.PerlinNoise(time / period, 0.37f) * 0.7f + Mathf.PerlinNoise(time / (period * 0.31f), 4.1f) * 0.3f;
            Gust = Mathf.Clamp01((n - 0.35f) * 1.8f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.35f, w.wind));
            float gustedWind = Mathf.Clamp01(w.wind + (Gust - 0.4f) * profile.GustVariation * (0.4f + w.wind));

            float gloom = Mathf.Max(Mathf.Max(gustedWind, w.snow * 0.85f), Mathf.Max(w.clouds * 0.75f, w.fog * 0.6f));
            GustedIntensity = Mathf.Clamp01(gloom);

            float yaw = profile.WindDirectionYaw + (Mathf.PerlinNoise(time * 0.02f, 9.3f) - 0.5f) * 2f * profile.WindDirectionWander;
            WindDirection = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            WindSpeed = profile.WindSpeed(gustedWind);

            // Shader globals
            float wind01 = Mathf.Clamp01(WindSpeed / 15f);
            Shader.SetGlobalFloat(SnowCoverageId, profile.SnowCoverage);
            Shader.SetGlobalFloat(WindId, wind01);
            Shader.SetGlobalVector(WindDirId, WindDirection);
            Shader.SetGlobalFloat(SnowfallId, w.snow);
            if (windZone != null)
            {
                windZone.transform.rotation = Quaternion.LookRotation(WindDirection);
                // The tree shaders (CTI) bend every tree by the same global strength, so anything fast
                // in it makes the whole forest lean in lockstep. The strength follows the weather only
                // slowly and stays modest; the motion that differs per tree (branch sway, which has a
                // phase of its own on each tree) carries the storm instead. No global pulse.
                float ease = Application.isPlaying ? 1f - Mathf.Exp(-dt / 6f) : 1f;
                treeWind = Mathf.Lerp(treeWind < 0f ? wind01 : treeWind, wind01, ease);
                windZone.windMain = Mathf.Lerp(0.12f, 0.5f, treeWind);
                windZone.windTurbulence = Mathf.Lerp(0.35f, 1.1f, treeWind);
                windZone.windPulseMagnitude = 0.03f;
                windZone.windPulseFrequency = 0.04f;
            }
            Shader.SetGlobalFloat(StormId, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.95f, GustedIntensity)));

            float cloudSpeed = profile.CloudSpeed(Mathf.Max(gustedWind, 0.15f));
            cloudOffset.x += WindDirection.x * cloudSpeed * dt;
            cloudOffset.y += WindDirection.z * cloudSpeed * dt;
            cloudOffset.z += WindDirection.x * cloudSpeed * 0.6f * dt;
            cloudOffset.w += WindDirection.z * cloudSpeed * 0.6f * dt;
            Shader.SetGlobalVector(CloudOffsetId, cloudOffset);

            UploadInteriors();

            // Fog density: snow haze (needs snow, thickened by wind) plus mist. Colour belongs to DayNightCycle.
            float whiteout = Mathf.Clamp01(w.snow * Mathf.Lerp(0.55f, 1f, gustedWind));
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = profile.FogDensity(whiteout, w.fog);

            ApplyParticles(w, gustedWind);

            if (stormAudio != null)
            {
                stormAudio.SetStorm(gustedWind, Gust);
                Camera cam = Camera.main;
                if (cam != null) stormAudio.SetIndoor(InteriorVolume.InsulationAt(cam.transform.position));
            }
        }

        private void ApplyParticles(WeatherState w, float gustedWind)
        {
            Vector3 windVelocity = WindDirection * WindSpeed;

            if (snowFall != null)
            {
                ParticleSystem.EmissionModule emission = snowFall.emission;
                emission.rateOverTime = profile.SnowRate(w.snow);
                ParticleSystem.VelocityOverLifetimeModule velocity = snowFall.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = windVelocity.x;
                velocity.z = windVelocity.z;
                velocity.y = -1.2f - gustedWind * 1.5f;
            }

            if (snowDrift != null)
            {
                ParticleSystem.EmissionModule emission = snowDrift.emission;
                emission.rateOverTime = profile.DriftRate(gustedWind);
                ParticleSystem.VelocityOverLifetimeModule velocity = snowDrift.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = windVelocity.x * 1.3f;
                velocity.z = windVelocity.z * 1.3f;
                velocity.y = 0.2f;
            }

            if (snowGusts != null)
            {
                ParticleSystem.EmissionModule emission = snowGusts.emission;
                emission.rateOverTime = profile.DriftRate(gustedWind) * 0.05f * (0.3f + Gust);
                ParticleSystem.VelocityOverLifetimeModule velocity = snowGusts.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = windVelocity.x * 1.1f;
                velocity.z = windVelocity.z * 1.1f;
                velocity.y = 0f;
            }
        }

        private void FollowCamera()
        {
            if (particleRig == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            // Emit upwind so flakes are around the camera by the time they reach eye height.
            Vector3 upwind = -WindDirection * Mathf.Min(WindSpeed * 0.8f, 10f);
            Vector3 position = cam.transform.position + upwind;
            position.y = cam.transform.position.y + rigHeight;
            particleRig.SetPositionAndRotation(position, Quaternion.identity);
        }

        private void UploadInteriors()
        {
            int count = Mathf.Min(InteriorVolume.Active.Count, InteriorVolume.MaxVolumes);
            for (int i = 0; i < InteriorVolume.MaxVolumes; i++)
            {
                if (i < count)
                {
                    Bounds b = InteriorVolume.Active[i].WorldBounds;
                    interiorMin[i] = b.min;
                    interiorMax[i] = b.max;
                }
                else
                {
                    interiorMin[i] = Vector4.zero;
                    interiorMax[i] = Vector4.zero;
                }
            }
            Shader.SetGlobalFloat(InteriorCountId, count);
            Shader.SetGlobalVectorArray(InteriorMinId, interiorMin);
            Shader.SetGlobalVectorArray(InteriorMaxId, interiorMax);
        }
    }
}
