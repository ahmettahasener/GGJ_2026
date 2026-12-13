using UnityEngine;
using UnityEngine.Rendering;
using Yanki.Core;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Sun, moon, ambient light, fog colour and the procedural sky, all from the game clock.
    /// The sun path is real astronomy for ~56°N in late autumn: it rises around 08:10, climbs
    /// only ~14° at noon and sets before 16:00, so most of the game happens in twilight or dark.
    /// The storm (WeatherController) flattens and greys everything.
    /// </summary>
    [ExecuteAlways]
    public class DayNightCycle : MonoBehaviour
    {
        private static readonly int SunDirId = Shader.PropertyToID("_YankiSunDir");
        private static readonly int MoonDirId = Shader.PropertyToID("_YankiMoonDir");
        private static readonly int DayFactorId = Shader.PropertyToID("_YankiDayFactor");

        [Header("Lights")]
        [SerializeField] private Light sun;
        [SerializeField] private Light moon;
        [SerializeField] private Material skyMaterial;

        [Header("Astronomy")]
        [SerializeField] private float latitude = 56f;
        [SerializeField] private float sunDeclination = -20f;
        [SerializeField] private float moonDeclination = 18f;
        [Tooltip("Hours the moon trails the sun (12 = full moon opposite the sun).")]
        [SerializeField] private float moonLagHours = 11f;
        [Tooltip("World yaw of geographic north.")]
        [SerializeField] private float northYaw = 0f;

        [Header("Intensity")]
        [SerializeField] private float sunIntensity = 1.25f;
        [SerializeField] private float moonIntensity = 0.16f;

        [Header("Colours")]
        [SerializeField] private Color sunLowColor = new Color(1f, 0.52f, 0.3f);
        [SerializeField] private Color sunHighColor = new Color(1f, 0.92f, 0.82f);
        [SerializeField] private Color moonColor = new Color(0.55f, 0.66f, 0.92f);
        [SerializeField] private Color skyAmbientDay = new Color(0.44f, 0.5f, 0.6f);
        [SerializeField] private Color skyAmbientTwilight = new Color(0.32f, 0.3f, 0.42f);
        [SerializeField] private Color skyAmbientNight = new Color(0.035f, 0.045f, 0.08f);
        [SerializeField] private Color fogDay = new Color(0.66f, 0.7f, 0.75f);
        [SerializeField] private Color fogTwilight = new Color(0.38f, 0.36f, 0.45f);
        [SerializeField] private Color fogNight = new Color(0.025f, 0.03f, 0.045f);
        [SerializeField] private Color stormTint = new Color(0.6f, 0.63f, 0.67f);

        [Header("Edit-mode preview")]
        [SerializeField, Range(0f, 24f)] private float previewHour = 11f;

        /// <summary>0 at night, 1 in full daylight.</summary>
        public float DayFactor { get; private set; }
        public float SunElevation { get; private set; }
        public float CurrentHour { get; private set; }

        private void Awake()
        {
            if (Application.isPlaying) Game.Register(this);
        }

        private void OnEnable()
        {
            if (skyMaterial != null) RenderSettings.skybox = skyMaterial;
            Apply();
        }

        private void LateUpdate() => Apply();

        private void OnValidate() => Apply();

        /// <summary>Re-applies lighting now (editor preview, after loading a save).</summary>
        public void ApplyNow() => Apply();

        private void Apply()
        {
            CurrentHour = Application.isPlaying && Game.Clock != null ? Game.Clock.Hour24 : previewHour;
            float storm = Game.Weather != null ? Game.Weather.GustedIntensity : PreviewStorm();

            Vector3 sunDir = CelestialDirection(CurrentHour, sunDeclination, out float sunElevation);
            Vector3 moonDir = CelestialDirection(CurrentHour - moonLagHours, moonDeclination, out float moonElevation);
            SunElevation = sunElevation;

            DayFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-8f, 8f, sunElevation));
            float twilight = Mathf.Clamp01(1f - Mathf.Abs(sunElevation + 2f) / 10f);
            float stormDim = Mathf.Lerp(1f, 0.35f, storm);

            // Sun
            if (sun != null)
            {
                float visible = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3f, 6f, sunElevation));
                sun.transform.rotation = Quaternion.LookRotation(-sunDir);
                sun.color = Color.Lerp(sunLowColor, sunHighColor, Mathf.InverseLerp(0f, 14f, sunElevation));
                sun.intensity = sunIntensity * visible * stormDim;
                sun.shadowStrength = Mathf.Lerp(0.85f, 0.35f, storm);
                sun.enabled = sun.intensity > 0.002f;
            }

            // Moon
            if (moon != null)
            {
                float visible = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2f, 10f, moonElevation)) * (1f - DayFactor);
                moon.transform.rotation = Quaternion.LookRotation(-moonDir);
                moon.color = moonColor;
                moon.intensity = moonIntensity * visible * Mathf.Lerp(1f, 0.25f, storm);
                moon.enabled = moon.intensity > 0.002f;
            }

            // The brighter one is URP's main light (casts shadows, drives the sky's sun disc).
            if (sun != null && moon != null)
                RenderSettings.sun = sun.enabled || !moon.enabled ? sun : moon;

            // Ambient: trilight, cool in storm, very dark at night.
            Color sky = Color.Lerp(skyAmbientNight, skyAmbientDay, DayFactor);
            sky = Color.Lerp(sky, skyAmbientTwilight, twilight * 0.6f);
            Color stormSky = stormTint * Mathf.Lerp(0.06f, 0.75f, DayFactor);
            sky = Color.Lerp(sky, stormSky, storm * 0.7f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = sky * 0.8f;
            RenderSettings.ambientGroundColor = sky * 0.55f;

            Color fog = Color.Lerp(fogNight, fogDay, DayFactor);
            fog = Color.Lerp(fog, fogTwilight, twilight * 0.55f);
            fog = Color.Lerp(fog, stormTint * Mathf.Lerp(0.05f, 0.9f, DayFactor), storm * 0.8f);
            RenderSettings.fogColor = fog;

            Shader.SetGlobalVector(SunDirId, sunDir);
            Shader.SetGlobalVector(MoonDirId, moonDir);
            Shader.SetGlobalFloat(DayFactorId, DayFactor);
        }

        private float PreviewStorm()
        {
            // In edit mode WeatherController is not registered; read the storm global it sets.
            return Mathf.Clamp01(Shader.GetGlobalFloat("_YankiStorm"));
        }

        /// <summary>Direction towards a body for a local solar hour, with its elevation in degrees.</summary>
        private Vector3 CelestialDirection(float hour, float declination, out float elevationDeg)
        {
            float hourAngle = (hour - 12f) * 15f * Mathf.Deg2Rad;
            float lat = latitude * Mathf.Deg2Rad;
            float dec = declination * Mathf.Deg2Rad;

            float sinElevation = Mathf.Sin(lat) * Mathf.Sin(dec) + Mathf.Cos(lat) * Mathf.Cos(dec) * Mathf.Cos(hourAngle);
            float elevation = Mathf.Asin(Mathf.Clamp(sinElevation, -1f, 1f));
            float cosAzimuth = (Mathf.Sin(dec) - sinElevation * Mathf.Sin(lat)) / Mathf.Max(1e-4f, Mathf.Cos(elevation) * Mathf.Cos(lat));
            float azimuth = Mathf.Acos(Mathf.Clamp(cosAzimuth, -1f, 1f));
            if (Mathf.Sin(hourAngle) > 0f) azimuth = 2f * Mathf.PI - azimuth;

            elevationDeg = elevation * Mathf.Rad2Deg;
            Vector3 local = new Vector3(Mathf.Sin(azimuth) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(azimuth) * Mathf.Cos(elevation));
            return Quaternion.Euler(0f, northYaw, 0f) * local;
        }
    }
}
