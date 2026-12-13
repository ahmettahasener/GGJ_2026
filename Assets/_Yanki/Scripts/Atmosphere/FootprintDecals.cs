using UnityEngine;
using UnityEngine.Rendering;
using Yanki.Core;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Boot prints in the snow: a ring buffer of small instanced quads with a procedural boot-sole
    /// height map (heel, waist, forefoot, chevron lugs, a rim of pushed-up snow). Prints fill back
    /// in with falling snow: slowly on a calm day, within a minute or two in a storm.
    /// </summary>
    public class FootprintDecals : MonoBehaviour
    {
        private const int MaxPrints = 600;
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        [SerializeField] private Material material;
        [SerializeField] private float calmLifetime = 900f;
        [SerializeField] private float stormLifetime = 100f;

        private static FootprintDecals instance;
        private readonly Matrix4x4[] matrices = new Matrix4x4[MaxPrints];
        private readonly float[] born = new float[MaxPrints];
        private readonly float[] strength = new float[MaxPrints];
        private readonly Matrix4x4[] drawMatrices = new Matrix4x4[MaxPrints];
        private readonly float[] drawFade = new float[MaxPrints];
        private int next;
        private int used;
        private float filled;     // accumulated "snowfall" in lifetimes, so storms fill prints faster
        private Mesh quad;
        private MaterialPropertyBlock block;

        public static bool IsActive => instance != null;

        private void OnEnable()
        {
            instance = this;
            quad = BuildQuad();
            block = new MaterialPropertyBlock();
            if (material != null && material.GetTexture("_PrintTex") == null)
            {
                material = new Material(material) { hideFlags = HideFlags.DontSave };
                material.SetTexture("_PrintTex", BuildPrintTexture());
            }
        }

        private void OnDisable()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Adds one print. width/length in metres; left mirrors the sole.</summary>
        public static void Add(Vector3 position, Vector3 normal, float yawDegrees, bool left, float width = 0.115f,
                               float length = 0.3f, float depth = 1f)
        {
            if (instance == null) return;
            instance.Push(position, normal, yawDegrees, left, width, length, depth);
        }

        private void Push(Vector3 position, Vector3 normal, float yawDegrees, bool left, float width, float length, float depth)
        {
            Quaternion yaw = Quaternion.Euler(0f, yawDegrees, 0f);
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * yaw;
            matrices[next] = Matrix4x4.TRS(position + normal * 0.012f, rotation, new Vector3(left ? -width : width, 1f, length));
            born[next] = filled;
            strength[next] = Mathf.Clamp01(depth);
            next = (next + 1) % MaxPrints;
            used = Mathf.Min(used + 1, MaxPrints);
        }

        private void Update()
        {
            float storm = Game.Weather != null ? Game.Weather.GustedIntensity : 0.3f;
            filled += Time.deltaTime / Mathf.Lerp(calmLifetime, stormLifetime, storm);
            if (material == null || used == 0) return;

            int count = 0;
            for (int i = 0; i < used; i++)
            {
                float fade = strength[i] * (1f - (filled - born[i]));
                if (fade <= 0.02f) continue;
                drawMatrices[count] = matrices[i];
                drawFade[count] = Mathf.Clamp01(fade);
                count++;
            }
            if (count == 0) return;

            block.Clear();
            block.SetFloatArray(FadeId, drawFade);
            Graphics.DrawMeshInstanced(quad, 0, material, drawMatrices, count, block, ShadowCastingMode.Off, false);
        }

        /// <summary>Clears every print (a night of snowfall).</summary>
        public static void ClearAll()
        {
            if (instance == null) return;
            instance.used = 0;
            instance.next = 0;
        }

        private static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "FootprintQuad", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
            return mesh;
        }

        // ------------------------------------------------------------------ boot sole

        /// <summary>Boot sole height map: R = pressed depth, G = pushed-up rim around the print.</summary>
        public static Texture2D BuildPrintTexture()
        {
            const int w = 64, h = 160;
            var tex = new Texture2D(w, h, TextureFormat.RG16, true, true)
            {
                name = "T_BootPrint",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Sole space: u across (-0.5..0.5, inner edge at +), v along (0 heel .. 1 toe).
                    float u = (x + 0.5f) / w - 0.5f;
                    float v = (y + 0.5f) / h;
                    float d = SoleDistance(u, v);                      // < 0 inside
                    float inside = Mathf.Clamp01(-d / 0.03f);
                    float rim = Mathf.Exp(-Mathf.Pow((d - 0.05f) / 0.045f, 2f)) * 0.9f;

                    // Tread: chevron lugs on the forefoot, bars on the heel, a gap at the arch.
                    float tread = 1f;
                    if (v > 0.42f)
                    {
                        float chevron = Mathf.Repeat(v * 11f + Mathf.Abs(u) * 3.2f, 1f);
                        tread = chevron < 0.45f ? 0.72f : 1f;
                    }
                    else if (v < 0.3f)
                    {
                        tread = Mathf.Repeat(v * 14f, 1f) < 0.42f ? 0.75f : 1f;
                    }
                    else tread = 0.55f;                                // arch barely presses
                    float press = inside * tread;
                    // Toe digs a little deeper, heel deepest: weight transfer while walking.
                    press *= Mathf.Lerp(1f, 0.85f, Mathf.InverseLerp(0.1f, 0.6f, v)) + Mathf.InverseLerp(0.75f, 0.95f, v) * 0.1f;
                    byte r = (byte)(Mathf.Clamp01(press) * 255f);
                    byte g = (byte)(Mathf.Clamp01(rim * (1f - inside)) * 255f);
                    pixels[y * w + x] = new Color32(r, g, 0, 255);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>Signed distance (sole units) to a boot outline: heel, waist and forefoot.</summary>
        private static float SoleDistance(float u, float v)
        {
            float heel = Ellipse(u, v, 0f, 0.17f, 0.3f, 0.15f);
            float fore = Ellipse(u, v, 0.03f, 0.67f, 0.4f, 0.28f);
            float waist = Capsule(u, v, 0f, 0.26f, 0.02f, 0.5f, 0.22f);
            return Mathf.Min(heel, Mathf.Min(fore, waist));
        }

        private static float Ellipse(float u, float v, float cu, float cv, float ru, float rv)
        {
            float du = (u - cu) / ru, dv = (v - cv) / rv;
            return (Mathf.Sqrt(du * du + dv * dv) - 1f) * Mathf.Min(ru, rv);
        }

        private static float Capsule(float u, float v, float au, float av, float bu, float bv, float radius)
        {
            var p = new Vector2(u, v);
            var a = new Vector2(au, av);
            var b = new Vector2(bu, bv);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t) - radius;
        }

#if UNITY_EDITOR
        public void Configure(Material printMaterial) => material = printMaterial;
#endif
    }
}
