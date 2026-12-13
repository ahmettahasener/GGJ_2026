using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Tunable weather data: how stormy each day is and what "calm" and "blizzard" mean
    /// for particles, fog and wind. WeatherController blends between the two ends.
    /// </summary>
    [CreateAssetMenu(menuName = "Yanki/Weather Profile", fileName = "WeatherProfile")]
    public class WeatherProfile : ScriptableObject
    {
        [Header("Storm per day (index 0 = day 1)")]
        [Tooltip("0 = light snowfall, 1 = whiteout blizzard. Day 9 is the worst storm.")]
        [SerializeField] private float[] dayIntensity = { 0.25f, 0.2f, 0.35f, 0.3f, 0.5f, 0.45f, 0.65f, 0.75f, 1f, 0.35f };
        [SerializeField] private float intensityChangePerSecond = 0.05f;

        [Header("Gusts")]
        [SerializeField, Range(0f, 0.5f)] private float gustVariation = 0.18f;
        [SerializeField] private float gustPeriod = 7f;

        [Header("Wind")]
        [SerializeField] private float windDirectionYaw = 230f;
        [SerializeField] private float windDirectionWander = 25f;
        [SerializeField] private float windSpeedCalm = 1.2f;
        [SerializeField] private float windSpeedStorm = 15f;

        [Header("Snowfall")]
        [SerializeField] private float snowRateCalm = 250f;
        [SerializeField] private float snowRateStorm = 5000f;
        [SerializeField] private float driftRateStorm = 900f;
        [SerializeField, Range(0f, 1f)] private float snowCoverage = 0.92f;

        [Header("Fog (exponential squared)")]
        [SerializeField] private float fogDensityCalm = 0.0009f;
        [SerializeField] private float fogDensityStorm = 0.065f;
        [Tooltip("Extra density of plain mist (the fog channel) on top of the snow haze.")]
        [SerializeField] private float fogDensityMist = 0.03f;

        [Header("Transitions")]
        [Tooltip("Seconds for the weather to settle when a new day starts without a fade.")]
        [SerializeField] private float dayChangeSeconds = 90f;

        [Header("Sky")]
        [SerializeField] private float cloudSpeedCalm = 0.006f;
        [SerializeField] private float cloudSpeedStorm = 0.05f;

        public float IntensityChangePerSecond => intensityChangePerSecond;
        public float GustVariation => gustVariation;
        public float GustPeriod => gustPeriod;
        public float WindDirectionYaw => windDirectionYaw;
        public float WindDirectionWander => windDirectionWander;
        public float SnowCoverage => snowCoverage;
        public float DayChangeSeconds => dayChangeSeconds;

        public WeatherState GetDayState(int day) => WeatherState.FromIntensity(GetDayIntensity(day));

        public float GetDayIntensity(int day)
        {
            if (dayIntensity == null || dayIntensity.Length == 0) return 0.3f;
            int index = Mathf.Clamp(day - 1, 0, dayIntensity.Length - 1);
            return Mathf.Clamp01(dayIntensity[index]);
        }

        public float WindSpeed(float wind) => Mathf.Lerp(windSpeedCalm, windSpeedStorm, wind * wind);
        /// <summary>Flakes per second; none at all when the snow channel is near zero.</summary>
        public float SnowRate(float snow) => snow < 0.02f ? 0f : Mathf.Lerp(snowRateCalm, snowRateStorm, Mathf.Pow(snow, 1.4f)) * Mathf.InverseLerp(0.02f, 0.12f, snow);
        /// <summary>Ground drift needs both wind and loose snow.</summary>
        public float DriftRate(float wind) => driftRateStorm * Mathf.Max(0f, wind - 0.25f) / 0.75f;
        /// <summary>Haze from falling/blowing snow (whiteout 0..1) plus mist (fog channel 0..1).</summary>
        public float FogDensity(float whiteout, float mist) =>
            Mathf.Lerp(fogDensityCalm, fogDensityStorm, whiteout * whiteout * whiteout) + fogDensityMist * mist * mist;
        public float FogDensity(float intensity) => FogDensity(intensity, 0f);
        public float CloudSpeed(float intensity) => Mathf.Lerp(cloudSpeedCalm, cloudSpeedStorm, intensity);
    }
}
