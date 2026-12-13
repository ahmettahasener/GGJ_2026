using UnityEngine;
using Yanki.Core;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Feeds the Yanki/FullScreen/AerialHaze pass: ground mist between the trees and thin air
    /// that layers the ridges as silhouettes. Mist thickens with the weather's fog and snow
    /// channels and at dusk; each day can add its own extra gloom (day 1 is not a postcard).
    /// </summary>
    [ExecuteAlways]
    public class AerialHaze : MonoBehaviour
    {
        private static readonly int TintId = Shader.PropertyToID("_YankiHazeTint");
        private static readonly int MistId = Shader.PropertyToID("_YankiHazeMist");
        private static readonly int AirId = Shader.PropertyToID("_YankiHazeAir");
        private static readonly int GroundId = Shader.PropertyToID("_YankiHazeGround");

        [Header("Ground mist (between the trees)")]
        [SerializeField] private float mistDensity = 0.0065f;
        [SerializeField, Range(0f, 1f)] private float mistMaxOpacity = 0.6f;
        [Tooltip("1 / metres: how fast the mist thins with height above the ground layer.")]
        [SerializeField] private float mistFalloff = 0.035f;
        [SerializeField] private float mistStart = 18f;
        [SerializeField] private float mistGround = -8f;

        [Header("Air (ridge layering)")]
        [SerializeField] private float airDensity = 0.00055f;
        [SerializeField, Range(0f, 1f)] private float airMaxOpacity = 0.85f;
        [SerializeField] private float airFalloff = 0.0028f;
        [SerializeField] private float airBase = -20f;

        [Header("Colour")]
        [Tooltip("Multiplies the fog colour: slightly darker and colder reads as threat, not postcard.")]
        [SerializeField] private Color tint = new Color(0.86f, 0.9f, 0.96f);
        [SerializeField, Range(0f, 1f)] private float strength = 1f;

        [Header("Mood per day (index 0 = day 1): extra mist")]
        [SerializeField] private float[] dayExtraMist = { 0.55f, 0.35f, 0.45f, 0.3f, 0.5f, 0.6f, 0.55f, 0.6f, 0.2f, 0.7f };

        private void OnEnable() => Apply();
        private void OnDisable() => Shader.SetGlobalVector(TintId, Vector4.zero);
        private void Update() => Apply();

        private void Apply()
        {
            float fog = 0f, snow = 0f;
            if (Game.Weather != null)
            {
                fog = Game.Weather.Current.fog;
                snow = Game.Weather.Current.snow;
            }
            int day = Game.World != null ? Game.World.day : 1;
            float extra = dayExtraMist != null && dayExtraMist.Length > 0
                ? dayExtraMist[Mathf.Clamp(day - 1, 0, dayExtraMist.Length - 1)] : 0f;

            // Dusk and night: the mist settles.
            float night = 0f;
            if (Game.Clock != null)
            {
                float hour = Game.Clock.Hour24;
                night = Mathf.Clamp01(Mathf.InverseLerp(15.5f, 18.5f, hour) + Mathf.InverseLerp(8.5f, 6f, hour));
            }

            float mistBoost = 1f + extra + fog * 1.6f + snow * 0.5f + night * 0.6f;
            Shader.SetGlobalVector(TintId, new Vector4(tint.r, tint.g, tint.b, strength));
            Shader.SetGlobalVector(MistId, new Vector4(mistDensity * mistBoost,
                Mathf.Clamp01(mistMaxOpacity + extra * 0.15f + fog * 0.25f), mistFalloff, mistStart));
            Shader.SetGlobalVector(AirId, new Vector4(airDensity * (1f + fog * 0.8f + snow * 0.4f), airMaxOpacity, airFalloff, airBase));
            Shader.SetGlobalFloat(GroundId, mistGround);
        }
    }
}
