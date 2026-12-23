using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using Yanki.Atmosphere;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Ground in two parts:
    /// - the yard: one dense (0.5 m) heightfield mesh around the tower so footprints and tyres sink
    ///   into the snow (Yanki/SnowGround, vertex colors);
    /// - the land: a 4 km Unity Terrain (2 m) with a hole over the yard, same shader in mask mode,
    ///   so it can also be sculpted and painted by hand later.
    /// Shape: the tower on a knoll, taiga hills rolling away in layered ridges, the road in a
    /// valley to the south, and one real mountain range only to the north and east.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        public static readonly Vector2 InnerCenter = new Vector2(0f, -8f);
        public const float InnerHalf = 64f;
        private const float InnerStep = 0.5f;
        private const float WorldHalf = 2048f;

        private const int TerrainResolution = 2049;           // 2 m cells over 4096 m
        private const float TerrainBaseY = -160f;
        private const float TerrainHeightRange = 1000f;
        private const int MaskResolution = 2048;
        private const string TerrainDataPath = GeneratedFolder + "/YankiTerrainData.asset";
        private const string MaskPath = GeneratedFolder + "/Textures/T_GroundMask.asset";

        private static readonly Vector2[] RoadControl =
        {
            new Vector2(0f, -16f), new Vector2(2f, -32f), new Vector2(-6f, -60f), new Vector2(-24f, -100f),
            new Vector2(-30f, -150f), new Vector2(-12f, -200f), new Vector2(20f, -250f), new Vector2(34f, -310f),
            new Vector2(22f, -380f), new Vector2(-8f, -450f), new Vector2(-30f, -530f), new Vector2(-26f, -620f),
            new Vector2(0f, -700f), new Vector2(30f, -800f), new Vector2(40f, -920f), new Vector2(20f, -1050f),
            new Vector2(-10f, -1200f), new Vector2(-20f, -1400f), new Vector2(-10f, -1680f), new Vector2(6f, -1880f),
            new Vector2(10f, -2080f)
        };

        private static List<Vector2> roadPoints;   // from the yard outwards, ~2 m apart
        private static List<float> roadHeights;
        private static float[,] coarseRoadDistance;
        private const float CoarseCell = 10f;

        private static float[] gridX, gridZ;
        private static float[,] gridH;
        private static Terrain unityTerrain;

        // ------------------------------------------------------------------ build

        private static void BuildTerrain()
        {
            Transform terrainRoot = Group("Terrain");
            BuildRoad();
            BuildYardGround(terrainRoot);
            BuildLandTerrain(terrainRoot);
            BuildRocks(terrainRoot);
        }

        private static void BuildYardGround(Transform terrainRoot)
        {
            gridX = BuildAxis(InnerCenter.x);
            gridZ = BuildAxis(InnerCenter.y);
            int nx = gridX.Length, nz = gridZ.Length;
            gridH = new float[nx, nz];
            var roadMask = new float[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    gridH[i, j] = FinalHeight(gridX[i], gridZ[j], out roadMask[i, j]);

            var vertices = new List<Vector3>(nx * nz + 4 * (nx + nz));
            var normals = new List<Vector3>(vertices.Capacity);
            var colors = new List<Color>(vertices.Capacity);
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                {
                    vertices.Add(new Vector3(gridX[i], gridH[i, j], gridZ[j]));

                    int i0 = Mathf.Max(0, i - 1), i1 = Mathf.Min(nx - 1, i + 1);
                    int j0 = Mathf.Max(0, j - 1), j1 = Mathf.Min(nz - 1, j + 1);
                    Vector3 dx = new Vector3(gridX[i1] - gridX[i0], gridH[i1, j] - gridH[i0, j], 0f);
                    Vector3 dz = new Vector3(0f, gridH[i, j1] - gridH[i, j0], gridZ[j1] - gridZ[j0]);
                    Vector3 n = Vector3.Cross(dz, dx).normalized;
                    normals.Add(n);
                    colors.Add(GroundColor(gridX[i], gridZ[j], roadMask[i, j], n.y));
                }
            }

            var triangles = new List<int>((nx - 1) * (nz - 1) * 6);
            for (int i = 0; i < nx - 1; i++)
            {
                for (int j = 0; j < nz - 1; j++)
                {
                    // Open over the basement: lowered ground still sloped up into the room along its walls.
                    if (OverBasement((gridX[i] + gridX[i + 1]) * 0.5f, (gridZ[j] + gridZ[j + 1]) * 0.5f)) continue;
                    int a = i * nz + j, b = i * nz + j + 1, c = (i + 1) * nz + j + 1, d = (i + 1) * nz + j;
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                    triangles.Add(a); triangles.Add(c); triangles.Add(d);
                }
            }

            // Skirt: the terrain around the hole is coarser, so hang the yard's edge 3 m down to
            // close any crack between them.
            var ring = new List<int>();
            for (int j = 0; j < nz; j++) ring.Add(j);                          // i = 0
            for (int i = 1; i < nx; i++) ring.Add(i * nz + nz - 1);            // j = max
            for (int j = nz - 2; j >= 0; j--) ring.Add((nx - 1) * nz + j);     // i = max
            for (int i = nx - 2; i >= 1; i--) ring.Add(i * nz);                // j = 0
            int skirtStart = vertices.Count;
            foreach (int v in ring)
            {
                vertices.Add(vertices[v] + Vector3.down * 3f);
                normals.Add(normals[v]);
                colors.Add(colors[v]);
            }
            for (int k = 0; k < ring.Count; k++)
            {
                int a = ring[k], b = ring[(k + 1) % ring.Count];
                int a2 = skirtStart + k, b2 = skirtStart + (k + 1) % ring.Count;
                triangles.Add(a); triangles.Add(a2); triangles.Add(b2);
                triangles.Add(a); triangles.Add(b2); triangles.Add(b);
            }

            var mesh = new Mesh { name = "YankiGround", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            // Trail displacement only pushes down; give a little room so culling stays correct.
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(0f, 1f, 0f));
            mesh.bounds = bounds;
            mesh = SaveMesh(mesh, "YankiGround");

            var ground = new GameObject("YardGround");
            ground.transform.SetParent(terrainRoot, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = matGround;
            renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;
            ground.AddComponent<SnowSurface>();
            GameObjectUtilityStatic(ground);
        }

        private static Color GroundColor(float x, float z, float road, float normalY)
        {
            float r = new Vector2(x, z).magnitude;
            float packed = Mathf.Max(road, YardPathMask(x, z));
            float patches = Smooth(0.62f, 0.8f, Mathf.PerlinNoise(x * 0.045f + 3.3f, z * 0.045f + 1.7f)) * Smooth(30f, 70f, r) * 0.6f;
            float steep = Smooth(0.82f, 0.62f, normalY);
            return new Color(Mathf.Clamp01(packed), Mathf.Clamp01(Mathf.Max(patches, steep)), 0f, 1f);
        }

        private static void BuildLandTerrain(Transform terrainRoot)
        {
            int res = TerrainResolution;
            float cell = WorldHalf * 2f / (res - 1);
            var origin = new Vector3(InnerCenter.x - WorldHalf, TerrainBaseY, InnerCenter.y - WorldHalf);

            // Heights and the mask come from the same pass (mask = every heightmap cell).
            var heights = new float[res, res];
            var maskPixels = new Color32[MaskResolution * MaskResolution];
            float maskCell = WorldHalf * 2f / MaskResolution;
            for (int j = 0; j < res; j++)
            {
                float z = origin.z + j * cell;
                for (int i = 0; i < res; i++)
                {
                    float x = origin.x + i * cell;
                    float h = FinalHeight(x, z, out float road);
                    // Under the yard mesh: the hole below only opens the collider (the snow shader does not
                    // cut it), so the land is sunk out of sight. It used to show in the generator room.
                    if (Mathf.Abs(x - InnerCenter.x) < InnerHalf - 4f && Mathf.Abs(z - InnerCenter.y) < InnerHalf - 4f) h -= 6f;
                    heights[j, i] = Mathf.Clamp01((h - TerrainBaseY) / TerrainHeightRange);
                }
            }
            for (int j = 0; j < MaskResolution; j++)
            {
                float z = origin.z + (j + 0.5f) * maskCell;
                for (int i = 0; i < MaskResolution; i++)
                {
                    float x = origin.x + (i + 0.5f) * maskCell;
                    float road = 0f;
                    if (CoarseRoadDistance(x, z) < 12f) road = 1f - Smooth(2.4f, 4.2f, RoadDistance(x, z, out _));
                    Color c = GroundColor(x, z, road, 1f);
                    maskPixels[j * MaskResolution + i] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), 0, 255);
                }
            }

            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, TerrainDataPath);
            }
            data.heightmapResolution = res;
            data.size = new Vector3(WorldHalf * 2f, TerrainHeightRange, WorldHalf * 2f);
            data.SetHeights(0, 0, heights);

            // Hole over the yard mesh (holes: true = solid).
            int holeRes = data.holesResolution;
            float holeCell = WorldHalf * 2f / holeRes;
            var solid = new bool[holeRes, holeRes];
            for (int j = 0; j < holeRes; j++)
            {
                float z = origin.z + (j + 0.5f) * holeCell;
                for (int i = 0; i < holeRes; i++)
                {
                    float x = origin.x + (i + 0.5f) * holeCell;
                    solid[j, i] = Mathf.Abs(x - InnerCenter.x) > InnerHalf || Mathf.Abs(z - InnerCenter.y) > InnerHalf;
                }
            }
            data.SetHoles(0, 0, solid);
            EditorUtility.SetDirty(data);

            // Mask texture (linear, RG) for the terrain shader.
            var mask = new Texture2D(MaskResolution, MaskResolution, TextureFormat.RGBA32, true, true)
            {
                name = "T_GroundMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            mask.SetPixels32(maskPixels);
            mask.Apply(true, false);
            AssetDatabase.DeleteAsset(MaskPath);
            AssetDatabase.CreateAsset(mask, MaskPath);

            matTerrain.SetTexture("_MaskMap", mask);
            matTerrain.SetVector("_MaskArea", new Vector4(origin.x, origin.z, 1f / (WorldHalf * 2f), 1f / (WorldHalf * 2f)));
            EditorUtility.SetDirty(matTerrain);

            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "Land";
            go.transform.SetParent(terrainRoot, false);
            go.transform.position = origin;
            unityTerrain = go.GetComponent<Terrain>();
            unityTerrain.materialTemplate = matTerrain;
            unityTerrain.drawInstanced = false;           // custom shader reads real vertex normals
            unityTerrain.heightmapPixelError = 8f;            // far slopes drop to coarse patches
            unityTerrain.basemapDistance = 350f;
            unityTerrain.shadowCastingMode = ShadowCastingMode.On;   // one-sided: half the shadow-map work
            unityTerrain.treeDistance = 1300f;           // the fog has swallowed them well before this
            unityTerrain.treeBillboardDistance = 110f;        // beyond: billboards out to the far ridges
            unityTerrain.treeCrossFadeLength = 30f;
            unityTerrain.treeMaximumFullLODCount = 60;
            unityTerrain.detailObjectDistance = 0f;
            go.AddComponent<SnowSurface>();
            go.layer = 0;
            GameObjectUtilityStatic(go);
        }

        private static void GameObjectUtilityStatic(GameObject go)
        {
            UnityEditor.GameObjectUtility.SetStaticEditorFlags(go, UnityEditor.StaticEditorFlags.NavigationStatic |
                                                                   UnityEditor.StaticEditorFlags.OccludeeStatic);
        }

        private static float[] BuildAxis(float center)
        {
            var values = new List<float>();
            for (float v = -InnerHalf; v <= InnerHalf + 0.001f; v += InnerStep) values.Add(center + v);
            return values.ToArray();
        }

        // ------------------------------------------------------------------ road

        private static void BuildRoad()
        {
            roadPoints = new List<Vector2>();
            for (int s = 0; s < RoadControl.Length - 1; s++)
            {
                Vector2 p0 = RoadControl[Mathf.Max(0, s - 1)];
                Vector2 p1 = RoadControl[s];
                Vector2 p2 = RoadControl[s + 1];
                Vector2 p3 = RoadControl[Mathf.Min(RoadControl.Length - 1, s + 2)];
                int samples = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(p1, p2) / 2f));
                for (int k = 0; k < samples; k++) roadPoints.Add(CatmullRom(p0, p1, p2, p3, k / (float)samples));
            }
            roadPoints.Add(RoadControl[RoadControl.Length - 1]);

            // Coarse distance field for far-reaching effects (valley between the mountains).
            int cells = Mathf.CeilToInt(WorldHalf * 2f / CoarseCell) + 1;
            coarseRoadDistance = new float[cells, cells];
            for (int i = 0; i < cells; i++)
            {
                for (int j = 0; j < cells; j++)
                {
                    var p = new Vector2(InnerCenter.x - WorldHalf + i * CoarseCell, InnerCenter.y - WorldHalf + j * CoarseCell);
                    float best = float.MaxValue;
                    for (int k = 0; k < roadPoints.Count; k += 4) best = Mathf.Min(best, (roadPoints[k] - p).sqrMagnitude);
                    coarseRoadDistance[i, j] = Mathf.Sqrt(best);
                }
            }

            // Road heights: follow the land, smoothed so the grade stays drivable; level into the yard.
            roadHeights = new List<float>(roadPoints.Count);
            foreach (Vector2 p in roadPoints) roadHeights.Add(TerrainHeight(p.x, p.y, CoarseRoadDistance(p.x, p.y)));
            for (int pass = 0; pass < 6; pass++)
            {
                var smoothed = new List<float>(roadHeights);
                for (int k = 0; k < roadHeights.Count; k++)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int o = -10; o <= 10; o++)
                    {
                        int idx = Mathf.Clamp(k + o, 0, roadHeights.Count - 1);
                        sum += roadHeights[idx];
                        count++;
                    }
                    smoothed[k] = sum / count;
                }
                roadHeights = smoothed;
            }
            float along = 0f;
            for (int k = 0; k < roadPoints.Count; k++)
            {
                if (k > 0) along += Vector2.Distance(roadPoints[k - 1], roadPoints[k]);
                roadHeights[k] = Mathf.Lerp(0f, roadHeights[k], Smooth(10f, 45f, along));
            }
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static float CoarseRoadDistance(float x, float z)
        {
            float fx = (x - (InnerCenter.x - WorldHalf)) / CoarseCell;
            float fz = (z - (InnerCenter.y - WorldHalf)) / CoarseCell;
            int n = coarseRoadDistance.GetLength(0);
            int i = Mathf.Clamp(Mathf.FloorToInt(fx), 0, n - 2), j = Mathf.Clamp(Mathf.FloorToInt(fz), 0, n - 2);
            float u = Mathf.Clamp01(fx - i), v = Mathf.Clamp01(fz - j);
            return Mathf.Lerp(Mathf.Lerp(coarseRoadDistance[i, j], coarseRoadDistance[i + 1, j], u),
                              Mathf.Lerp(coarseRoadDistance[i, j + 1], coarseRoadDistance[i + 1, j + 1], u), v);
        }

        /// <summary>Exact distance to the road centreline and the road height there.</summary>
        private static float RoadDistance(float x, float z, out float roadHeight)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            roadHeight = 0f;
            for (int k = 0; k < roadPoints.Count - 1; k++)
            {
                Vector2 a = roadPoints[k], b = roadPoints[k + 1];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
                float d = (a + ab * t - p).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    roadHeight = Mathf.Lerp(roadHeights[k], roadHeights[k + 1], t);
                }
            }
            return Mathf.Sqrt(best);
        }

        // ------------------------------------------------------------------ height

        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Fbm(float x, float z, float freq, int octaves, float seed)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += (Mathf.PerlinNoise(x * freq + seed + 13.1f * o, z * freq + seed * 0.7f + 7.7f * o) - 0.5f) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return sum / norm * 2f; // ~[-1, 1]
        }

        /// <summary>Soft, eroded ridges: rounded crests, long spurs, no needle peaks.</summary>
        private static float Ridges(float x, float z, float freq, float seed)
        {
            // Domain warp bends the ridgelines so they wander like real ranges.
            float wx = Fbm(x, z, freq * 0.6f, 3, seed + 40f) * 0.9f / freq;
            float wz = Fbm(x, z, freq * 0.6f, 3, seed + 90f) * 0.9f / freq;
            float sum = 0f, amp = 1f, norm = 0f, f = freq;
            for (int o = 0; o < 4; o++)
            {
                float n = Mathf.Clamp01(1f - Mathf.Abs(Mathf.PerlinNoise((x + wx) * f + seed + o * 21.3f, (z + wz) * f + seed * 1.3f + o * 9.1f) * 2f - 1f));
                n = Mathf.Pow(n, 1.6f);          // rounder crests than plain ridged noise
                sum += n * amp;
                norm += amp;
                amp *= 0.42f;
                f *= 2.1f;
            }
            return sum / norm;
        }

        /// <summary>Bell-shaped band around the tower at radius centre.</summary>
        private static float Band(float r, float centre, float width)
        {
            float t = (r - centre) / width;
            return Mathf.Exp(-t * t);
        }

        /// <summary>Which bearings a range covers: separate massifs with gaps between them.</summary>
        private static float Massif(float bearing, int layer, float coverage)
        {
            float n = Mathf.PerlinNoise(bearing * 0.021f + layer * 13.7f, layer * 3.1f);
            return Smooth(1f - coverage - 0.12f, 1f - coverage + 0.12f, n);
        }

        /// <summary>Mix of rounded swells (sharpness 0) and ridged peaks (sharpness 1).</summary>
        private static float Peaks(float x, float z, float freq, float seed, float sharpness)
        {
            float ridged = Mathf.Pow(Mathf.Clamp01(Ridges(x, z, freq, seed)), 1.4f);
            float rounded = Fbm(x, z, freq * 1.3f, 3, seed + 7f);
            return Mathf.Lerp(rounded, ridged, sharpness);
        }

        /// <summary>Natural terrain before the road, yard and tower pit are carved in.</summary>
        private static float TerrainHeight(float x, float z, float roadDistanceCoarse)
        {
            float r = new Vector2(x, z).magnitude;
            float valley = Smooth(25f, 260f, roadDistanceCoarse);   // the road runs in a valley floor

            // Tower knoll falling away to the forest.
            float knoll = -Mathf.Clamp01((r - 30f) / 140f) * 14f;

            // Taiga hills: broad swells and smaller knobs, growing with distance into layered ridgelines.
            float swell = Fbm(x, z, 0.0021f, 4, 11f) * 55f;
            float knobs = Fbm(x, z, 0.011f, 3, 47f) * 7f;
            float ridgeWeight = Smooth(250f, 1300f, r);
            float ridgeLines = ridgeWeight > 0f ? (Ridges(x, z, 0.0016f, 3f) - 0.35f) * 120f * ridgeWeight : 0f;
            float hills = (swell + knobs + ridgeLines) * Smooth(35f, 220f, r) * Mathf.Lerp(0.45f, 1f, valley);

            // Layered ranges, one behind the other: rounded forested hills first, then ridges, then
            // the high peaks. Each band breaks into separate massifs along the horizon, so from the
            // lookout every gap shows the next, paler range behind it.
            float bearing = Mathf.Atan2(x, z) * Mathf.Rad2Deg;                  // 0 = north (+z), 90 = east
            float warped = r + (Fbm(x, z, 0.0013f, 3, 71f) - 0.5f) * 260f;
            float mountains = 0f;
            mountains += Band(warped, 560f, 170f) * Massif(bearing, 1, 0.35f) * Fbm(x, z, 0.0042f, 3, 13f) * 120f;
            mountains += Band(warped, 930f, 210f) * Massif(bearing, 2, 0.42f) * Peaks(x, z, 0.0021f, 29f, 0.6f) * 280f;
            mountains += Band(warped, 1360f, 250f) * Massif(bearing, 3, 0.45f) * Peaks(x, z, 0.0014f, 53f, 0.85f) * 460f;
            float north = Smooth(95f, 30f, Mathf.Abs(Mathf.DeltaAngle(bearing, 40f)));
            mountains += Band(warped, 1820f, 230f) * Mathf.Max(north, Massif(bearing, 4, 0.5f)) * Peaks(x, z, 0.0009f, 61f, 1f) * 720f;

            return knoll + hills + mountains * valley;
        }

        private static float FinalHeight(float x, float z, out float roadMask)
        {
            float coarse = CoarseRoadDistance(x, z);
            float h = TerrainHeight(x, z, coarse);
            roadMask = 0f;

            if (coarse < 30f)
            {
                float d = RoadDistance(x, z, out float roadHeight);
                float blend = 1f - Smooth(3.5f, 11f, d);
                h = Mathf.Lerp(h, roadHeight - 0.04f, blend);
                roadMask = 1f - Smooth(2.4f, 4.2f, d);
            }

            // Level yard around the tower.
            float yard = new Vector2(x, z + 2f).magnitude;
            h = Mathf.Lerp(0f, h, Smooth(24f, 42f, yard));
            h += (Mathf.PerlinNoise(x * 0.35f, z * 0.35f) - 0.5f) * 0.08f * Smooth(6f, 14f, yard);

            // Pit under the basement so the ground never shows inside it.
            if (OverBasement(x, z)) h = -1.6f;
            return h;
        }

        private static bool OverBasement(float x, float z) => x > -8f && x < 3f && z > -0.5f && z < 6f;

        /// <summary>Packed snow from the parking spot to the entrance steps, the woodpile and the outhouse.</summary>
        private static float YardPathMask(float x, float z)
        {
            var p = new Vector2(x, z);
            float d = Mathf.Min(SegmentDistance(p, new Vector2(-1f, -18f), new Vector2(6.55f, -11.2f)),
                      Mathf.Min(SegmentDistance(p, new Vector2(6.55f, -11.2f), new Vector2(11f, -11f)),
                                SegmentDistance(p, new Vector2(-1f, -14f), new Vector2(-13f, -4f))));
            float wobble = (Mathf.PerlinNoise(x * 0.4f, z * 0.4f) - 0.5f) * 0.5f;
            return (1f - Smooth(0.5f, 1.3f, d + wobble)) * 0.65f;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Height of the actual ground mesh (matches its triangles) at a point.</summary>
        public static float GroundHeight(float x, float z)
        {
            if (unityTerrain != null && (Mathf.Abs(x - InnerCenter.x) > InnerHalf || Mathf.Abs(z - InnerCenter.y) > InnerHalf))
                return unityTerrain.SampleHeight(new Vector3(x, 0f, z)) + unityTerrain.transform.position.y;
            int i = Mathf.Clamp(System.Array.BinarySearch(gridX, x), -gridX.Length, gridX.Length);
            if (i < 0) i = ~i - 1;
            int j = System.Array.BinarySearch(gridZ, z);
            if (j < 0) j = ~j - 1;
            i = Mathf.Clamp(i, 0, gridX.Length - 2);
            j = Mathf.Clamp(j, 0, gridZ.Length - 2);
            float u = Mathf.Clamp01((x - gridX[i]) / (gridX[i + 1] - gridX[i]));
            float v = Mathf.Clamp01((z - gridZ[j]) / (gridZ[j + 1] - gridZ[j]));
            float a = gridH[i, j], b = gridH[i, j + 1], c = gridH[i + 1, j + 1], d = gridH[i + 1, j];
            return v >= u ? a + u * (c - b) + v * (b - a) : a + u * (d - a) + v * (c - d);
        }

        private static bool IsNearRoad(float x, float z, float distance)
        {
            if (CoarseRoadDistance(x, z) > distance + 15f) return false;
            return RoadDistance(x, z, out _) < distance;
        }

        // ------------------------------------------------------------------ rocks

        private static void BuildRocks(Transform parent)
        {
            Transform rocks = Group("Rocks", parent);
            int placed = 0;
            for (int attempt = 0; attempt < 400 && placed < 70; attempt++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float radius = Random.Range(20f, 140f);
                float x = Mathf.Cos(angle) * radius, z = Mathf.Sin(angle) * radius - 2f;
                if (IsNearRoad(x, z, 7f)) continue;
                float size = Random.Range(0.4f, radius > 40f ? 3.2f : 1.4f);

                ProBuilderMesh pb = ShapeGenerator.GenerateIcosahedron(PivotLocation.Center, 1f, 1, true, false);
                pb.gameObject.name = "Rock";
                pb.transform.SetParent(rocks, false);
                pb.transform.localScale = new Vector3(size * Random.Range(0.9f, 1.5f), size * Random.Range(0.5f, 0.9f), size * Random.Range(0.9f, 1.4f));
                pb.transform.SetPositionAndRotation(new Vector3(x, GroundHeight(x, z) - size * 0.3f, z), Quaternion.Euler(Random.Range(-10f, 10f), Random.value * 360f, Random.Range(-10f, 10f)));
                // Jitter the vertices so rocks are not perfect balls.
                Vector3[] positions = new Vector3[pb.positions.Count];
                for (int k = 0; k < positions.Length; k++)
                {
                    Vector3 p = pb.positions[k];
                    float n = Mathf.PerlinNoise(p.x * 2.1f + attempt, p.z * 2.1f + p.y) * 0.45f + 0.75f;
                    positions[k] = p * n;
                }
                pb.positions = positions;
                WorldUV(pb);
                pb.SetMaterial(pb.faces, matRock);
                pb.ToMesh();
                pb.Refresh();
                if (radius < 60f) pb.gameObject.AddComponent<MeshCollider>();
                MarkStatic(pb.gameObject);
                placed++;
            }
        }
    }
}
