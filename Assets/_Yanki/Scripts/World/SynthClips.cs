using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>Small synthesized sounds for the chores (no recordings needed).</summary>
    public static class SynthClips
    {
        private const int Rate = 44100;
        private static AudioClip click, chop;

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip Click()
        {
            if (click != null) return click;
            var r = new System.Random(3);
            var d = new float[(int)(Rate * 0.08f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = ((float)r.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f) * 0.8f + Mathf.Sin(t * 2f * Mathf.PI * 1800f) * Mathf.Exp(-t * 120f) * 0.4f;
            }
            return click = Make("Click", d);
        }

        public static AudioClip Chop()
        {
            if (chop != null) return chop;
            var r = new System.Random(9);
            var d = new float[(int)(Rate * 0.5f)];
            float low = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)r.NextDouble() * 2f - 1f;
                low += (n - low) * 0.25f;
                // Woody thunk (fast pitch drop) plus a crack of splitting grain.
                float thunk = Mathf.Sin(2f * Mathf.PI * (180f * t - 120f * t * t)) * Mathf.Exp(-t * 18f);
                float crack = t > 0.03f ? n * Mathf.Exp(-(t - 0.03f) * 30f) * 0.6f : 0f;
                d[i] = (thunk * 0.9f + low * Mathf.Exp(-t * 40f) * 0.8f + crack) * 0.8f;
            }
            return chop = Make("Chop", d);
        }

        public static AudioClip CordPull()
        {
            var r = new System.Random(5);
            var d = new float[(int)(Rate * 0.35f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                // A ratcheting zip: noise bursts at a rising rate.
                float rate = 60f + t * 220f;
                float gate = Mathf.Sin(2f * Mathf.PI * rate * t) > 0.6f ? 1f : 0.2f;
                d[i] = ((float)r.NextDouble() * 2f - 1f) * gate * Mathf.Sin(t / 0.35f * Mathf.PI) * 0.5f;
            }
            return Make("CordPull", d);
        }

        public static AudioClip EngineCough()
        {
            var r = new System.Random(6);
            var d = new float[(int)(Rate * 0.9f)];
            float low = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)r.NextDouble() * 2f - 1f;
                low += (n - low) * 0.08f;
                // A few firing pops slowing down, then nothing.
                float rate = Mathf.Lerp(22f, 6f, t / 0.9f);
                float pop = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * rate * t)), 12f);
                d[i] = (low * 3f * pop + Mathf.Sin(2f * Mathf.PI * 45f * t) * pop * 0.5f) * Mathf.Exp(-t * 2.5f);
            }
            return Make("EngineCough", d);
        }

        public static AudioClip EngineRun()
        {
            var r = new System.Random(7);
            int n = Rate * 2;
            var d = new float[n];
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)r.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.05f;
                // 25 Hz firing (whole cycles in 2 s, so the loop is seamless) with harmonics.
                float firing = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 25f * t)), 6f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.25f + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.1f + low * 2f * firing) * 0.5f;
            }
            return Make("EngineRun", d);
        }

        public static AudioClip Crackle()
        {
            var r = new System.Random(11);
            int n = Rate * 4;
            var d = new float[n];
            float low = 0f, roar = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)r.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.02f;           // the soft roar of the flames
                roar = low * 1.5f;
                float pop = 0f;
                if (r.NextDouble() < 0.0009) pop = 0.8f;  // a crack
                d[i] = roar * 0.6f;
                // Spread a short decaying click from each crack.
                if (pop > 0f)
                {
                    int len = Mathf.Min(n - i, Rate / 60);
                    float amp = pop * (0.4f + (float)r.NextDouble() * 0.6f);
                    for (int j = 0; j < len; j++)
                        d[i + j] += ((float)r.NextDouble() * 2f - 1f) * amp * Mathf.Exp(-j / (Rate * 0.003f));
                }
            }
            // Fade the ends so the loop does not click.
            int fade = Rate / 20;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] *= k;
                d[n - 1 - i] *= k;
            }
            return Make("Crackle", d);
        }

        public static AudioClip Match()
        {
            var r = new System.Random(13);
            var d = new float[(int)(Rate * 0.7f)];
            float low = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)r.NextDouble() * 2f - 1f;
                low += (n - low) * 0.15f;
                // Scrape, a flare, then a soft hiss.
                float scrape = t < 0.12f ? n * 0.7f : 0f;
                float flare = t >= 0.12f ? low * 2.5f * Mathf.Exp(-(t - 0.12f) * 4f) : 0f;
                d[i] = (scrape + flare) * 0.7f;
            }
            return Make("Match", d);
        }

        private static AudioClip water, ding, alarm;
        private static readonly System.Collections.Generic.Dictionary<int, AudioClip> hums =
            new System.Collections.Generic.Dictionary<int, AudioClip>();

        public static void ClickInto(AudioSource source, float pitch)
        {
            if (source == null) return;
            source.pitch = pitch;
            source.PlayOneShot(Click(), 0.6f);
            source.pitch = 1f;
        }

        /// <summary>Running tap: filtered noise with a gurgle, seamless 2 s loop.</summary>
        public static AudioClip Water()
        {
            if (water != null) return water;
            var r = new System.Random(17);
            int n = Rate * 2;
            var d = new float[n];
            float low = 0f, band = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = (float)r.NextDouble() * 2f - 1f;
                float f = 2f * Mathf.Sin(Mathf.PI * (1600f + 500f * Mathf.Sin(t * Mathf.PI * 7f)) / Rate);
                low += f * band;
                band += f * (x - low - 0.5f * band);
                d[i] = band * 0.35f;
            }
            return water = Make("Water", d);
        }

        /// <summary>Electrical hum at a base frequency (whole cycles in 1 s so it loops cleanly).</summary>
        public static AudioClip Hum(float frequency, float level)
        {
            int key = (int)(frequency * 100f + level * 7f);
            if (hums.TryGetValue(key, out AudioClip cached)) return cached;
            var r = new System.Random(key);
            int n = Rate;
            var d = new float[n];
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = (float)r.NextDouble() * 2f - 1f;
                low += (x - low) * 0.02f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * frequency * 2f * t) * 0.25f + low) * level;
            }
            AudioClip clip = Make("Hum" + frequency, d);
            hums[key] = clip;
            return clip;
        }

        public static AudioClip Ding()
        {
            if (ding != null) return ding;
            var d = new float[Rate];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 1318f * t) + Mathf.Sin(2f * Mathf.PI * 2637f * t) * 0.3f) * Mathf.Exp(-t * 4f) * 0.5f;
            }
            return ding = Make("Ding", d);
        }

        /// <summary>An old alarm clock: a fast bell rattle in bursts.</summary>
        public static AudioClip Alarm()
        {
            if (alarm != null) return alarm;
            int n = Rate * 2;
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float burst = (t % 1f) < 0.6f ? 1f : 0f;
                float strike = Mathf.Exp(-(t * 22f % 1f) * 6f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * 2200f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 3100f * t) * 0.3f) * strike * burst * 0.5f;
            }
            return alarm = Make("Alarm", d);
        }
    }
}
