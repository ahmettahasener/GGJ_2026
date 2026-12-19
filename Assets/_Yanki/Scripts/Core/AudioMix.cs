using UnityEngine;

namespace Yanki.Core
{
    /// <summary>
    /// The game's mix bus, kept deliberately simple: storm, score and room ambience read
    /// <see cref="Ambient"/> and scale themselves by it. Anything that must be heard (a line of
    /// dialogue, a scare sound, a stinger) calls <see cref="Duck"/> so the bed drops underneath it,
    /// the way a mixer side-chains music under voice. Ducks overlap: the deepest one wins until it
    /// expires; the bed comes back slowly so the cut is felt, not heard.
    /// </summary>
    public static class AudioMix
    {
        private static float duckLevel = 1f;
        private static float duckUntil;
        private static float current = 1f;
        private static int lastFrame = -1;

        /// <summary>Holds the ambience at <paramref name="level"/> (0..1) for <paramref name="seconds"/>.</summary>
        public static void Duck(float level, float seconds)
        {
            float now = Time.unscaledTime;
            if (now >= duckUntil) duckLevel = 1f;
            duckLevel = Mathf.Min(duckLevel, Mathf.Clamp01(level));
            duckUntil = Mathf.Max(duckUntil, now + seconds);
        }

        /// <summary>Current ambience gain, eased: fast down (~0.15 s), slow back up (~1.5 s).</summary>
        public static float Ambient
        {
            get
            {
                if (Time.frameCount != lastFrame)
                {
                    lastFrame = Time.frameCount;
                    float now = Time.unscaledTime;
                    float target = now < duckUntil ? duckLevel : 1f;
                    if (now >= duckUntil) duckLevel = 1f;
                    float rate = target < current ? 6f : 0.6f;
                    current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime * rate);
                }
                return current;
            }
        }

        /// <summary>Back to a clean mix (new run, scene reload).</summary>
        public static void Reset()
        {
            duckLevel = 1f;
            duckUntil = 0f;
            current = 1f;
        }
    }
}
