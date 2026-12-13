using System.Collections.Generic;
using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Keeps a top-down "trail depth" texture over the yard. Feet and tyres stamp into it,
    /// the Yanki/SnowGround shader sinks the snow there, and falling snow slowly fills prints
    /// back in (faster in a storm), so tracks tell where someone walked recently.
    /// </summary>
    public class SnowTrailSystem : MonoBehaviour
    {
        private const int MaxStampsPerBlit = 16;
        private static readonly int TrailMapId = Shader.PropertyToID("_YankiTrailMap");
        private static readonly int TrailAreaId = Shader.PropertyToID("_YankiTrailArea");
        private static readonly int RefillId = Shader.PropertyToID("_Refill");
        private static readonly int StampCountId = Shader.PropertyToID("_StampCount");
        private static readonly int StampsId = Shader.PropertyToID("_Stamps");
        private static readonly int StampShapeId = Shader.PropertyToID("_StampShape");

        private struct PendingStamp
        {
            public Vector4 stamp;
            public Vector4 shape;
        }

        [SerializeField] private Shader stampShader;
        [Tooltip("World XZ centre of the area that records tracks.")]
        [SerializeField] private Vector2 areaCenter = Vector2.zero;
        [SerializeField] private float areaSize = 128f;
        [SerializeField] private int resolution = 1024;

        [Header("Refill (fraction of full depth per second)")]
        [SerializeField] private float calmRefill = 0.002f;
        [SerializeField] private float stormRefill = 0.03f;

        private static SnowTrailSystem instance;
        private readonly List<PendingStamp> pending = new List<PendingStamp>();
        private readonly Vector4[] stampBuffer = new Vector4[MaxStampsPerBlit];
        private readonly Vector4[] shapeBuffer = new Vector4[MaxStampsPerBlit];
        private RenderTexture current;
        private RenderTexture scratch;
        private Material material;
        private float refillAccumulated;

        public static bool IsActive => instance != null;

        private void OnEnable()
        {
            instance = this;
            if (stampShader == null) stampShader = Shader.Find("Hidden/Yanki/SnowStamp");
            material = new Material(stampShader) { hideFlags = HideFlags.HideAndDontSave };

            RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)
                ? RenderTextureFormat.RHalf : RenderTextureFormat.R8;
            current = CreateTexture(format);
            scratch = CreateTexture(format);
            Clear();

            Vector2 min = areaCenter - Vector2.one * (areaSize * 0.5f);
            Shader.SetGlobalVector(TrailAreaId, new Vector4(min.x, min.y, 1f / areaSize, 1f));
            Shader.SetGlobalTexture(TrailMapId, current);
        }

        private void OnDisable()
        {
            if (instance == this) instance = null;
            Shader.SetGlobalVector(TrailAreaId, Vector4.zero);
            if (current != null) current.Release();
            if (scratch != null) scratch.Release();
            if (material != null) Destroy(material);
        }

        private RenderTexture CreateTexture(RenderTextureFormat format)
        {
            RenderTexture texture = new RenderTexture(resolution, resolution, 0, format)
            {
                name = "YankiSnowTrail",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.Create();
            return texture;
        }

        /// <summary>Wipes all tracks (a night of snowfall).</summary>
        public void Clear()
        {
            RenderTexture previous = RenderTexture.active;
            foreach (RenderTexture texture in new[] { current, scratch })
            {
                if (texture == null) continue;
                RenderTexture.active = texture;
                GL.Clear(false, true, Color.black);
            }
            RenderTexture.active = previous;
        }

        public static void ClearAll()
        {
            if (instance != null) instance.Clear();
        }

        /// <summary>
        /// Press an elliptical print into the snow.
        /// width = half width in metres, aspect = length / width, yawDegrees = facing,
        /// depth 0..1 of the full snow depth, softness 0..1 of the edge.
        /// </summary>
        public static void Stamp(Vector3 worldPosition, float width, float aspect, float yawDegrees, float depth, float softness = 0.45f)
        {
            if (instance == null) return;
            instance.Enqueue(worldPosition, width, aspect, yawDegrees, depth, softness);
        }

        private void Enqueue(Vector3 worldPosition, float width, float aspect, float yawDegrees, float depth, float softness)
        {
            Vector2 min = areaCenter - Vector2.one * (areaSize * 0.5f);
            Vector2 uv = (new Vector2(worldPosition.x, worldPosition.z) - min) / areaSize;
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return;

            float yaw = yawDegrees * Mathf.Deg2Rad;
            pending.Add(new PendingStamp
            {
                stamp = new Vector4(uv.x, uv.y, width / areaSize, Mathf.Clamp01(depth)),
                shape = new Vector4(Mathf.Cos(yaw), Mathf.Sin(yaw), Mathf.Max(0.1f, aspect), Mathf.Clamp01(softness))
            });
        }

        private void LateUpdate()
        {
            float storm = Yanki.Core.Game.Weather != null ? Yanki.Core.Game.Weather.GustedIntensity : 0.3f;
            refillAccumulated += Mathf.Lerp(calmRefill, stormRefill, storm) * Time.deltaTime;

            // Blit when there is something to stamp, or enough refill for a visible change.
            if (pending.Count == 0 && refillAccumulated < 0.004f) return;

            int index = 0;
            do
            {
                int count = Mathf.Min(MaxStampsPerBlit, pending.Count - index);
                for (int i = 0; i < MaxStampsPerBlit; i++)
                {
                    if (i < count)
                    {
                        stampBuffer[i] = pending[index + i].stamp;
                        shapeBuffer[i] = pending[index + i].shape;
                    }
                    else
                    {
                        stampBuffer[i] = Vector4.zero;
                        shapeBuffer[i] = Vector4.zero;
                    }
                }

                material.SetFloat(RefillId, refillAccumulated);
                material.SetInt(StampCountId, count);
                material.SetVectorArray(StampsId, stampBuffer);
                material.SetVectorArray(StampShapeId, shapeBuffer);
                Graphics.Blit(current, scratch, material);

                RenderTexture swap = current;
                current = scratch;
                scratch = swap;

                refillAccumulated = 0f;
                index += count;
            }
            while (index < pending.Count);

            pending.Clear();
            Shader.SetGlobalTexture(TrailMapId, current);
        }
    }
}
