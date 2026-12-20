using System.Collections.Generic;
using UnityEngine;
using Yanki.World;

namespace Yanki.UI
{
    /// <summary>
    /// Notebook portraits drawn from the guests themselves: a temporary camera photographs one
    /// guest's head and shoulders, alone, against a flat backdrop; the photo is then turned into a
    /// pencil sketch (grey only, small detail smoothed away, a few tones of hatching and a loose
    /// outline) on old paper. Taken while they are in the tower and kept for the run.
    /// </summary>
    public static class PortraitSketch
    {
        public const int Width = 150, Height = 172;

        /// <summary>Unused layer the guest is moved to for a moment so only they are in the photo.</summary>
        private const int PhotoLayer = 31;
        private const int Scale = 2;
        private static readonly Color Key = new Color(1f, 0f, 1f, 1f);

        private static readonly Dictionary<string, Texture2D> sketches = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string id) => sketches.TryGetValue(id, out Texture2D t) && t != null ? t : null;

        /// <summary>Photographs and sketches <paramref name="id"/> if not done yet and they are standing in the world.</summary>
        public static Texture2D Ensure(string id)
        {
            Texture2D done = Get(id);
            if (done != null) return done;
            Texture2D photo = Photograph(id);
            if (photo == null) return null;
            Texture2D sketch = Sketch(photo, Hash(id));
            Object.Destroy(photo);
            sketches[id] = sketch;
            return sketch;
        }

        // ------------------------------------------------------------------ photo

        private static Texture2D Photograph(string id)
        {
            GameObject body = GuestCast.Instance != null ? GuestCast.Instance.Body(id) : null;
            if (body == null || !body.activeInHierarchy) return null;
            Animator animator = body.GetComponentInChildren<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) return null;

            // Only this guest on the photo layer.
            Renderer[] renderers = body.GetComponentsInChildren<Renderer>();
            var layers = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                layers[i] = renderers[i].gameObject.layer;
                renderers[i].gameObject.layer = PhotoLayer;
            }

            var camGo = new GameObject("PortraitCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << PhotoLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Key;
            cam.fieldOfView = 19f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 6f;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            // Straight on, a little above eye level, framing the head and the top of the shoulders.
            Vector3 facing = body.transform.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            facing.Normalize();
            Vector3 aim = head.position - Vector3.up * 0.12f;
            cam.transform.position = aim + facing * 2.3f + Vector3.up * 0.02f;
            cam.transform.rotation = Quaternion.LookRotation(aim - cam.transform.position, Vector3.up);

            // A soft key light from the front left so the face reads.
            var lightGo = new GameObject("PortraitLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 4f;
            light.intensity = 2.5f;
            light.cullingMask = 1 << PhotoLayer;
            lightGo.transform.position = cam.transform.position + cam.transform.right * -0.6f + Vector3.up * 0.4f;

            var rt = RenderTexture.GetTemporary(Width * Scale, Height * Scale, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var photo = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            photo.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            photo.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(camGo);
            Object.Destroy(lightGo);

            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].gameObject.layer = layers[i];
            return photo;
        }

        // ------------------------------------------------------------------ sketch

        private static Texture2D Sketch(Texture2D photo, int seed)
        {
            int w = Width, h = Height;
            Color[] src = photo.GetPixels();
            int sw = photo.width;

            // Down to notebook size: grey value and how much of the guest covers each pixel.
            var lum = new float[w * h];
            var mask = new float[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float l = 0f, m = 0f;
                for (int sy = 0; sy < Scale; sy++)
                for (int sx = 0; sx < Scale; sx++)
                {
                    Color c = src[(y * Scale + sy) * sw + x * Scale + sx];
                    bool backdrop = c.r > 0.8f && c.b > 0.8f && c.g < 0.25f;
                    if (backdrop) continue;
                    m += 1f;
                    l += c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                }
                mask[y * w + x] = m / (Scale * Scale);
                lum[y * w + x] = m > 0f ? l / m : 1f;
            }

            // Smooth away the small detail (stitching, stubble, texture noise).
            // The face keeps a little more: eyes, brows, nose and mouth come from a lighter blur.
            float[] fine = Blur(lum, mask, w, h, 1);
            lum = Blur(lum, mask, w, h, 2);
            lum = Blur(lum, mask, w, h, 2);

            // Stretch the tones of the figure itself so dark rooms and bright ones look alike.
            var values = new List<float>();
            for (int i = 0; i < lum.Length; i++) if (mask[i] > 0.5f) values.Add(lum[i]);
            values.Sort();
            float lo = values.Count > 0 ? values[(int)(values.Count * 0.05f)] : 0f;
            float hi = values.Count > 0 ? values[(int)(values.Count * 0.95f)] : 1f;
            float span = Mathf.Max(0.05f, hi - lo);

            var px = new Color[w * h];
            var ink = new Color(0.16f, 0.15f, 0.14f, 1f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                // Paper: grain, foxing, browned edges.
                float grain = Mathf.PerlinNoise(x * 0.4f + seed % 97, y * 0.4f) * 0.05f;
                float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y)) / 16f;
                float brown = 1f - Mathf.Clamp01(edge);
                float fox = Mathf.PerlinNoise(x * 0.07f + seed % 31, y * 0.07f + 7f) > 0.74f ? 0.05f : 0f;
                var paper = new Color(0.88f - grain - fox - brown * 0.16f, 0.84f - grain - fox - brown * 0.2f, 0.74f - grain - fox - brown * 0.28f, 1f);

                float shade = 0f;
                float m = mask[i];
                if (m > 0.02f)
                {
                    float v = Mathf.Clamp01((lum[i] - lo) / span);
                    // Three pencil tones: dark, mid, light; strokes run on a slant.
                    float stroke = Mathf.PerlinNoise((x + y) * 0.1f + seed % 13, (x - y) * 0.85f);
                    float cross = Mathf.PerlinNoise((x - y) * 0.1f + 3f, (x + y) * 0.85f);
                    bool face = y > h * 0.5f;
                    if (face) v = Mathf.Clamp01((fine[i] - lo) / span);
                    if (v < (face ? 0.32f : 0.22f)) shade = 0.52f + (stroke - 0.5f) * 0.3f + (cross > 0.58f ? 0.1f : 0f);
                    else if (v < 0.5f) shade = 0.26f + (stroke - 0.5f) * 0.3f;
                    else shade = stroke > 0.66f ? 0.1f : 0f;
                    shade *= Mathf.Clamp01(m * 1.4f);
                    // Like a quick sketch, the drawing thins out toward the chest: the face carries it.
                    shade *= Mathf.Lerp(0.25f, 1f, Mathf.SmoothStep(0f, 1f, (y - h * 0.08f) / (h * 0.45f)));
                }

                // Outline round the figure, and the strongest inner lines (hairline, jaw, collar).
                float outline = MaskEdge(mask, x, y, w, h) * (Mathf.PerlinNoise(x * 0.15f, y * 0.15f + seed % 17) > 0.2f ? 0.9f : 0.4f)
                                * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(y / (h * 0.3f)));
                bool upper = y > h * 0.5f;
                float inner = m > 0.9f
                    ? (upper ? Mathf.Clamp01((Gradient(fine, x, y, w, h) / span - 0.2f) * 2f) * 0.8f
                             : Mathf.Clamp01((Gradient(lum, x, y, w, h) / span - 0.35f) * 1.6f) * 0.45f)
                    : 0f;
                float dark = Mathf.Clamp01(Mathf.Max(shade, Mathf.Max(outline, inner)));
                px[i] = Color.Lerp(paper, ink, dark * 0.88f);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Sketch" };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static float[] Blur(float[] v, float[] mask, int w, int h, int r)
        {
            var o = new float[v.Length];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (mask[y * w + x] <= 0f) { o[y * w + x] = v[y * w + x]; continue; }
                float s = 0f, n = 0f;
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h || mask[yy * w + xx] <= 0f) continue;
                    s += v[yy * w + xx];
                    n += 1f;
                }
                o[y * w + x] = n > 0f ? s / n : v[y * w + x];
            }
            return o;
        }

        private static float MaskEdge(float[] m, int x, int y, int w, int h)
        {
            float c = At(m, x, y, w, h);
            float g = Mathf.Abs(At(m, x + 1, y, w, h) - At(m, x - 1, y, w, h)) + Mathf.Abs(At(m, x, y + 1, w, h) - At(m, x, y - 1, w, h));
            return c > 0.2f ? Mathf.Clamp01(g * 1.2f) : 0f;
        }

        private static float Gradient(float[] v, int x, int y, int w, int h) =>
            Mathf.Abs(At(v, x + 1, y, w, h) - At(v, x - 1, y, w, h)) + Mathf.Abs(At(v, x, y + 1, w, h) - At(v, x, y - 1, w, h));

        private static float At(float[] v, int x, int y, int w, int h) =>
            v[Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)];

        private static int Hash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }
    }
}
