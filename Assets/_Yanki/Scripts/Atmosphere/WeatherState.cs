using System;
using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>Named weather moods a scenario can ask for. Each maps to a WeatherState.</summary>
    public enum WeatherKind
    {
        Clear,
        Overcast,
        LightSnow,
        Snowfall,
        Fog,
        Storm,
        Blizzard
    }

    /// <summary>
    /// Weather as four independent channels (0..1), so snow, wind, fog and cloud cover can change
    /// on their own: snow can start before the wind rises, fog can roll in on a calm morning,
    /// a blizzard can ease into plain snowfall and then clear.
    /// </summary>
    [Serializable]
    public struct WeatherState
    {
        [Range(0f, 1f)] public float snow;
        [Range(0f, 1f)] public float wind;
        [Range(0f, 1f)] public float fog;
        [Range(0f, 1f)] public float clouds;

        public WeatherState(float snow, float wind, float fog, float clouds)
        {
            this.snow = snow;
            this.wind = wind;
            this.fog = fog;
            this.clouds = clouds;
        }

        /// <summary>How stormy it feels: drives sky darkness, storm audio and the snow trail fill rate.</summary>
        public float Storminess => Mathf.Clamp01(Mathf.Max(wind, snow * 0.85f));

        public static WeatherState Preset(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Clear: return new WeatherState(0f, 0.08f, 0f, 0.15f);
                case WeatherKind.Overcast: return new WeatherState(0f, 0.18f, 0.1f, 0.7f);
                case WeatherKind.LightSnow: return new WeatherState(0.22f, 0.2f, 0.12f, 0.6f);
                case WeatherKind.Snowfall: return new WeatherState(0.5f, 0.3f, 0.25f, 0.8f);
                case WeatherKind.Fog: return new WeatherState(0.08f, 0.06f, 0.95f, 0.85f);
                case WeatherKind.Storm: return new WeatherState(0.75f, 0.72f, 0.35f, 0.95f);
                case WeatherKind.Blizzard: return new WeatherState(1f, 1f, 0.5f, 1f);
                default: return new WeatherState(0.25f, 0.25f, 0.15f, 0.6f);
            }
        }

        /// <summary>Old single-slider storm value (0 = light snow, 1 = whiteout) as a full state.</summary>
        public static WeatherState FromIntensity(float intensity)
        {
            float i = Mathf.Clamp01(intensity);
            return new WeatherState(
                Mathf.Lerp(0.15f, 1f, i),
                i,
                Mathf.Lerp(0.1f, 0.5f, i * i),
                Mathf.Lerp(0.55f, 1f, Mathf.Sqrt(i)));
        }

        public static WeatherState Lerp(WeatherState a, WeatherState b, float t)
        {
            return new WeatherState(
                Mathf.Lerp(a.snow, b.snow, t),
                Mathf.Lerp(a.wind, b.wind, t),
                Mathf.Lerp(a.fog, b.fog, t),
                Mathf.Lerp(a.clouds, b.clouds, t));
        }

        public override string ToString() => $"snow {snow:0.00} wind {wind:0.00} fog {fog:0.00} clouds {clouds:0.00}";
    }
}
