using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// Blood thrown from a blow: rays from the point of impact land on walls, floor and furniture
    /// nearby and leave splats there (flat quads laid on the surface, a little off it so they do not
    /// flicker). The splat texture is drawn once at runtime: a dark wet blot with droplets and a
    /// streak in the direction it flew.
    /// </summary>
    public static class BloodSplatter
    {
        private static Material material;
        private static Mesh quad;

        public static void Splash(Vector3 origin, Vector3 direction, int count, float reach = 2.6f)
        {
            EnsureAssets();
            direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.down;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (direction + Random.insideUnitSphere * 0.9f + Vector3.down * 0.3f).normalized;
                if (!Physics.Raycast(origin, dir, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider is CharacterController) continue;
                float size = Random.Range(0.12f, 0.42f) * Mathf.Lerp(1.2f, 0.6f, hit.distance / reach);
                var go = new GameObject("BloodSplat");
                go.transform.position = hit.point + hit.normal * 0.006f;
                Vector3 streak = Vector3.ProjectOnPlane(dir, hit.normal);
                go.transform.rotation = Quaternion.LookRotation(-hit.normal, streak.sqrMagnitude > 1e-4f ? streak.normalized : Vector3.up);
                go.transform.localScale = new Vector3(size, size * Random.Range(1f, 1.8f), 1f);
                go.transform.SetParent(hit.collider.transform, true);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static void EnsureAssets()
        {
            if (material == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                material = new Material(shader) { name = "M_BloodSplat", mainTexture = MakeTexture(), color = new Color(0.45f, 0.02f, 0.02f, 0.95f) };
                material.renderQueue = 3001;
            }
            if (quad == null)
            {
                quad = new Mesh { name = "BloodQuad" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                quad.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 };
                quad.RecalculateNormals();
                quad.RecalculateBounds();
            }
        }

        /// <summary>A blot with ragged edges, droplets round it and a streak upwards (+V).</summary>
        public static Texture2D MakeTexture(int size = 128, int seed = 7)
        {
            var random = new System.Random(seed);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "T_BloodSplat" };
            var pixels = new Color32[size * size];
            var drops = new Vector3[18];
            for (int i = 0; i < drops.Length; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float d = 0.18f + (float)random.NextDouble() * 0.3f;
                drops[i] = new Vector3(0.5f + Mathf.Cos(a) * d, 0.5f + Mathf.Sin(a) * d * 1.3f, 0.012f + (float)random.NextDouble() * 0.03f);
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float dx = u - 0.5f, dy = (v - 0.45f) * 0.8f;
                    float angle = Mathf.Atan2(dy, dx);
                    float ragged = 0.2f + 0.05f * Mathf.Sin(angle * 7f + 1.3f) + 0.03f * Mathf.Sin(angle * 13f);
                    float blot = Mathf.Clamp01((ragged - Mathf.Sqrt(dx * dx + dy * dy)) * 40f);
                    // Streak: a thinning run upwards from the blot.
                    float streak = v > 0.5f ? Mathf.Clamp01((0.045f * (1.1f - v) - Mathf.Abs(u - 0.5f - 0.03f * Mathf.Sin(v * 9f))) * 60f) : 0f;
                    float drop = 0f;
                    foreach (Vector3 dr in drops)
                        drop = Mathf.Max(drop, Mathf.Clamp01((dr.z - Vector2.Distance(new Vector2(u, v), new Vector2(dr.x, dr.y))) * 120f));
                    float alpha = Mathf.Max(blot, Mathf.Max(streak, drop));
                    float wet = 0.75f + 0.25f * (1f - Mathf.Sqrt(dx * dx + dy * dy) * 3f);
                    pixels[y * size + x] = new Color32((byte)(255 * Mathf.Clamp01(wet)), (byte)(255 * wet * 0.9f), (byte)(255 * wet * 0.9f), (byte)(255 * alpha));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
