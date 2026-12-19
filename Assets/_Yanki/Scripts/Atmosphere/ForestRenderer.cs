using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Draws thousands of trees with GPU instancing from a compact list (position, yaw, scale,
    /// variant) grouped in chunks, culled per camera. Sway and snow come from Yanki/SnowLit.
    /// Works in edit mode too so the scene view shows the forest.
    /// </summary>
    [ExecuteAlways]
    public class ForestRenderer : MonoBehaviour
    {
        [Serializable]
        public struct Tree
        {
            public Vector3 position;
            public float yaw;
            public float scale;
            public int variant;
        }

        [Serializable]
        public class Chunk
        {
            public Bounds bounds;
            public bool castShadows;
            public List<Tree> trees = new List<Tree>();
        }

        private const int BatchSize = 1023;

        [SerializeField] private Mesh[] variants;
        [SerializeField] private Material material;
        [SerializeField] private List<Chunk> chunks = new List<Chunk>();
        [SerializeField] private float maxDrawDistance = 1400f;

        // Per chunk, per variant: ready-made matrices.
        private List<Matrix4x4[][]> matrices;
        private readonly Plane[] planes = new Plane[6];

        public static ForestRenderer Instance { get; private set; }

        /// <summary>The tree nearest to a point (scares hide behind trunks). False if there are none.</summary>
        public bool NearestTree(Vector3 point, float minDistanceFromPoint, out Vector3 trunk)
        {
            trunk = Vector3.zero;
            float best = float.MaxValue;
            foreach (Chunk chunk in chunks)
            {
                if (chunk.bounds.SqrDistance(point) > best) continue;
                foreach (Tree tree in chunk.trees)
                {
                    float d = (tree.position - point).sqrMagnitude;
                    if (d < best && d >= minDistanceFromPoint * minDistanceFromPoint)
                    {
                        best = d;
                        trunk = tree.position;
                    }
                }
            }
            return best < float.MaxValue;
        }

        public int TreeCount
        {
            get
            {
                int count = 0;
                foreach (Chunk chunk in chunks) count += chunk.trees.Count;
                return count;
            }
        }

        private void OnEnable()
        {
            Instance = this;
            BuildMatrices();
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        private void OnValidate() => matrices = null;

        private void BuildMatrices()
        {
            matrices = new List<Matrix4x4[][]>(chunks.Count);
            int variantCount = variants != null ? variants.Length : 0;
            foreach (Chunk chunk in chunks)
            {
                var perVariant = new List<Matrix4x4>[variantCount];
                for (int v = 0; v < variantCount; v++) perVariant[v] = new List<Matrix4x4>();
                foreach (Tree tree in chunk.trees)
                {
                    if (tree.variant < 0 || tree.variant >= variantCount) continue;
                    perVariant[tree.variant].Add(Matrix4x4.TRS(tree.position, Quaternion.Euler(0f, tree.yaw, 0f), Vector3.one * tree.scale));
                }
                var arrays = new Matrix4x4[variantCount][];
                for (int v = 0; v < variantCount; v++) arrays[v] = perVariant[v].ToArray();
                matrices.Add(arrays);
            }
        }

        // Visible trees gathered per camera: [variant * 2 + (castShadows ? 1 : 0)].
        private Matrix4x4[][] gather;
        private int[] gatherCount;
        private Bounds[] gatherBounds;

        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (material == null || variants == null || chunks.Count == 0) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if (matrices == null || matrices.Count != chunks.Count) BuildMatrices();

            int slots = variants.Length * 2;
            if (gather == null || gather.Length != slots)
            {
                gather = new Matrix4x4[slots][];
                for (int i = 0; i < slots; i++) gather[i] = new Matrix4x4[BatchSize];
                gatherCount = new int[slots];
                gatherBounds = new Bounds[slots];
            }
            Array.Clear(gatherCount, 0, slots);

            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            Vector3 camPos = cam.transform.position;
            float maxSqr = maxDrawDistance * maxDrawDistance;

            // Gather every visible chunk first so each variant is a handful of large instanced draws
            // instead of one small draw per chunk.
            for (int c = 0; c < chunks.Count; c++)
            {
                Chunk chunk = chunks[c];
                Bounds cullBounds = chunk.bounds;
                cullBounds.Expand(chunk.castShadows ? 40f : 24f); // casters just off-screen still throw shadows
                if (cullBounds.SqrDistance(camPos) > maxSqr) continue;
                if (!GeometryUtility.TestPlanesAABB(planes, cullBounds)) continue;

                Matrix4x4[][] perVariant = matrices[c];
                for (int v = 0; v < perVariant.Length; v++)
                {
                    Matrix4x4[] list = perVariant[v];
                    if (list.Length == 0) continue;
                    int slot = v * 2 + (chunk.castShadows ? 1 : 0);
                    int needed = gatherCount[slot] + list.Length;
                    if (needed > gather[slot].Length)
                        Array.Resize(ref gather[slot], Mathf.Max(needed, gather[slot].Length * 2));
                    Array.Copy(list, 0, gather[slot], gatherCount[slot], list.Length);
                    if (gatherCount[slot] == 0) gatherBounds[slot] = chunk.bounds;
                    else gatherBounds[slot].Encapsulate(chunk.bounds);
                    gatherCount[slot] = needed;
                }
            }

            for (int slot = 0; slot < slots; slot++)
            {
                int total = gatherCount[slot];
                Mesh mesh = variants[slot / 2];
                if (total == 0 || mesh == null) continue;
                bool shadows = (slot & 1) == 1;
                var rp = new RenderParams(material)
                {
                    camera = cam,
                    worldBounds = gatherBounds[slot],
                    shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    layer = gameObject.layer
                };
                for (int start = 0; start < total; start += BatchSize)
                    Graphics.RenderMeshInstanced(rp, mesh, 0, gather[slot], Mathf.Min(BatchSize, total - start), start);
            }
        }

#if UNITY_EDITOR
        public void Configure(Mesh[] meshes, Material treeMaterial, List<Chunk> treeChunks)
        {
            variants = meshes;
            material = treeMaterial;
            chunks = treeChunks;
            matrices = null;
        }
#endif
    }
}
