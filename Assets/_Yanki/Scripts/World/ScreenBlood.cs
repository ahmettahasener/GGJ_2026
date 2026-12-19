using UnityEngine;
using UnityEngine.UI;

namespace Yanki.World
{
    /// <summary>
    /// Blood on the lens: each hit throws a ragged splash with a spray of droplets onto the view,
    /// and thin runs crawl down the glass from it, slowing as they go, a bead at each tip. Drawn by
    /// one procedural full-screen image (shader Hidden/Yanki/ScreenBlood) on its own overlay canvas
    /// (under the fader).
    /// </summary>
    public class ScreenBlood : MonoBehaviour
    {
        private const int MaxHits = 12;
        private static readonly int HitsId = Shader.PropertyToID("_Hits");
        private static readonly int HitCountId = Shader.PropertyToID("_HitCount");
        private static readonly int NowId = Shader.PropertyToID("_Now");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");

        /// <summary>Set from a scene reference so the shader is in the build.</summary>
        public static Shader ShaderAsset { get; set; }

        private static ScreenBlood instance;
        private RawImage image;
        private Material material;
        private readonly Vector4[] hits = new Vector4[MaxHits];
        private int hitCount;

        public static ScreenBlood Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("ScreenBlood");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            go.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            instance = go.AddComponent<ScreenBlood>();
            instance.Build(go.GetComponent<RectTransform>());
            return instance;
        }

        private void Build(RectTransform root)
        {
            Shader shader = ShaderAsset != null ? ShaderAsset : Shader.Find("Hidden/Yanki/ScreenBlood");
            if (shader == null)
            {
                Debug.LogWarning("[ScreenBlood] Shader Hidden/Yanki/ScreenBlood is missing.");
                return;
            }
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var go = new GameObject("Blood", typeof(RectTransform), typeof(RawImage));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(root, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            image = go.GetComponent<RawImage>();
            image.material = material;
            image.raycastTarget = false;
            image.enabled = false;
        }

        /// <summary>Throws <paramref name="count"/> splashes onto the view; strength grows them.</summary>
        public void Hit(int count, float strength)
        {
            if (material == null) return;
            for (int i = 0; i < count; i++)
            {
                // Mostly towards the middle of the view, a little high (blood thrown at the face).
                Vector2 at = new Vector2(Random.Range(0.12f, 0.88f), Random.Range(0.3f, 0.92f));
                float size = Random.Range(0.07f, 0.15f) * Mathf.Lerp(0.7f, 1.5f, strength);
                // Staggered by a few hundredths of a second, so a blow lands as a burst.
                var hit = new Vector4(at.x, at.y, size, Time.time + i * Random.Range(0.02f, 0.05f));
                if (hitCount < MaxHits) hits[hitCount++] = hit;
                else hits[Random.Range(0, MaxHits)] = hit;
            }
            image.enabled = true;
            Apply();
        }

        private void Update()
        {
            if (material == null || hitCount == 0) return;
            material.SetFloat(NowId, Time.time);
            material.SetFloat(AspectId, Screen.height > 0 ? (float)Screen.width / Screen.height : 1.7778f);
        }

        private void Apply()
        {
            material.SetVectorArray(HitsId, hits);
            material.SetFloat(HitCountId, hitCount);
            material.SetFloat(NowId, Time.time);
            material.SetFloat(AspectId, Screen.height > 0 ? (float)Screen.width / Screen.height : 1.7778f);
        }

        public void Clear()
        {
            hitCount = 0;
            for (int i = 0; i < MaxHits; i++) hits[i] = Vector4.zero;
            if (material != null) Apply();
            if (image != null) image.enabled = false;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (material != null) Destroy(material);
        }
    }
}
