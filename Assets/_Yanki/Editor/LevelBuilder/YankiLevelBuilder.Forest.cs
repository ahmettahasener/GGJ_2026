using UnityEditor;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ProBuilder;
using Yanki.Atmosphere;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Pine forest.
    /// - With realistic conifer prefabs in the project (Conifers [BOTD]: LODs, WindZone sway), the
    ///   trees become Unity Terrain tree instances: layered stands over the hills to the horizon,
    ///   thinning at the tree line, drawn with LODs and culled by the terrain.
    /// - Without them, ProBuilder pines are instanced by ForestRenderer as before.
    /// Placement is the same for both: a few trees in the yard, a dense wall at the yard edge,
    /// then belts and clearings out to the fog.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private const int NearVariants = 6;
        private const int DeadVariant = 6;
        private const int FarVariantStart = 7;
        private const int FarVariants = 2;
        private const float ChunkSize = 48f;
        private const float ForestRadius = 1950f;

        private struct TreeSpot
        {
            public Vector3 position;
            public float scale;      // 1 = average adult tree
            public bool far;         // beyond the near forest
            public bool dead;
        }

        private static void BuildForest()
        {
            Transform forestRoot = Group("Forest");
            List<TreeSpot> spots = PlaceTrees();

            // Colliders only where the player can walk.
            Transform colliders = Group("TreeColliders", forestRoot);
            foreach (TreeSpot spot in spots)
            {
                if (spot.far || new Vector2(spot.position.x, spot.position.z + 2f).magnitude > 60f) continue;
                var c = new GameObject("TreeCollider");
                c.transform.SetParent(colliders, false);
                c.transform.position = spot.position + Vector3.up * 1.5f;
                var capsule = c.AddComponent<CapsuleCollider>();
                capsule.radius = 0.3f * spot.scale;
                capsule.height = 3f;
            }

            List<GameObject> conifers = FindConiferPrefabs();
            if (conifers.Count > 0 && unityTerrain != null) PlantTerrainTrees(forestRoot, spots, conifers);
            else BuildInstancedForest(forestRoot, spots);            BuildUndergrowth(Group("Undergrowth", forestRoot), spots);
        }

        /// <summary>
        /// Forest floor: snow-capped rocks, boulders, stumps, fallen trunks, dead shrubs and dry
        /// branches poking out of the snow, thickest around tree bases. Scanned props with an
        /// LODGroup each, so they drop out at distance; colliders only near the playable area.
        /// </summary>
        private static void BuildUndergrowth(Transform root, List<TreeSpot> spots)
        {
            var state = Random.state;
            Random.InitState(4242);
            var center = new Vector2(0f, -2f);

            // Around tree trunks: shrubs and branches hugging the base.
            int nearTree = 0;
            foreach (TreeSpot spot in spots)
            {
                if (spot.far) continue;
                float d = (new Vector2(spot.position.x, spot.position.z) - center).magnitude;
                if (d > 150f || Random.value > 0.14f) continue;
                Vector2 off = Random.insideUnitCircle.normalized * Random.Range(0.8f, 2.2f);
                float x = spot.position.x + off.x, z = spot.position.z + off.y;
                if (IsBlockedForUndergrowth(x, z)) continue;
                string id = Random.value < 0.55f ? (Random.value < 0.5f ? "shrub_01" : "shrub_02") : "dry_branches_medium_01";
                float scale = id == "shrub_02" ? Random.Range(0.35f, 0.6f) : Random.Range(0.8f, 1.3f);
                Scatter(root, id, x, z, scale, false, -0.05f);
                nearTree++;
            }

            // Open ground: rocks, boulders, stumps, fallen trunks.
            (string id, int count, float min, float max, bool solid, float sink)[] kinds =
            {
                ("rock_07", 110, 1.5f, 4f, false, -0.05f),
                ("rock_09", 80, 2f, 5f, false, -0.02f),
                ("boulder_01", 45, 0.6f, 1.6f, true, -0.25f),
                ("rock_moss_set_01", 6, 0.35f, 0.55f, true, -0.3f),
                ("tree_stump_01", 35, 0.45f, 0.75f, true, -0.08f),
                ("tree_stump_02", 35, 0.45f, 0.75f, true, -0.08f),
                ("dead_tree_trunk", 30, 0.9f, 1.5f, true, -0.1f),
                ("dry_branches_medium_01", 90, 0.8f, 1.4f, false, -0.04f),
                ("shrub_01", 90, 0.8f, 1.4f, false, -0.05f),
            };
            foreach (var kind in kinds)
            {
                for (int i = 0; i < kind.count; i++)
                {
                    float r = Mathf.Lerp(14f, 160f, Mathf.Pow(Random.value, 1.4f));
                    float a = Random.value * Mathf.PI * 2f;
                    float x = center.x + Mathf.Cos(a) * r, z = center.y + Mathf.Sin(a) * r;
                    if (IsBlockedForUndergrowth(x, z)) continue;
                    bool collide = kind.solid && r < 70f;
                    Scatter(root, kind.id, x, z, Random.Range(kind.min, kind.max), collide, kind.sink);
                }
            }
            Random.state = state;
            Debug.Log($"[Yanki] Undergrowth: {root.childCount} props ({nearTree} at tree bases)");
        }

        private static bool IsBlockedForUndergrowth(float x, float z)
        {
            if (IsNearRoad(x, z, 4.5f)) return true;
            if (x > -11f && x < 11f && z > -14f && z < 15f) return true;
            if (Vector3.Distance(new Vector3(x, 0f, z), OuthousePos) < 3f) return true;
            if (Vector3.Distance(new Vector3(x, 0f, z), WoodshedPos) < 4.5f) return true;
            if (Vector3.Distance(new Vector3(x, 0f, z), MastPos) < 4f) return true;
            if (Vector3.Distance(new Vector3(x, 0f, z), FuelTankPos) < 3f) return true;
            if (Vector3.Distance(new Vector3(x, 0f, z), new Vector3(DeerPos.x, 0f, DeerPos.z)) < 7f) return true;
            return false;
        }

        private static void Scatter(Transform root, string id, float x, float z, float scale, bool collider, float sink)
        {
            float y = GroundHeight(x, z) + sink * scale;
            GameObject go = Prop(id, root, new Vector3(x, y, z), Random.value * 360f, scale, collider, 1f);
            KeepOneVariant(go, x, z);
            // Lean with the slope a little so nothing floats on one side.
            go.transform.rotation = Quaternion.Euler(Random.Range(-4f, 4f), go.transform.eulerAngles.y, Random.Range(-4f, 4f));
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            ThinOut(go);
        }

        /// <summary>
        /// Some Poly Haven models are a showcase row of variants (shrub_01 holds nine shrubs side by
        /// side in one LOD). A scattered instance keeps a single one, picked from its position so the
        /// layout stays the same on every rebuild; the heavy variants come up less often.
        /// </summary>
        private static void KeepOneVariant(GameObject go, float x, float z)
        {
            LODGroup group = go.GetComponentInChildren<LODGroup>();
            if (group == null) return;
            LOD[] lods = group.GetLODs();
            if (lods.Length != 1) return;
            var variants = new List<Renderer>();
            foreach (Renderer r in lods[0].renderers) if (r != null) variants.Add(r);
            if (variants.Count < 2) return;

            uint hash = (uint)(Mathf.RoundToInt(x * 37.3f) * 73856093) ^ (uint)(Mathf.RoundToInt(z * 51.7f) * 19349663);
            Renderer pick = null;
            for (int attempt = 0; attempt < 4 && pick == null; attempt++)
            {
                hash = hash * 1664525u + 1013904223u;
                Renderer candidate = variants[(int)((hash >> 8) % (uint)variants.Count)];
                bool heavy = TriangleCount(candidate) > 20000;
                if (!heavy || attempt == 3 || ((hash >> 4) & 3u) == 0u) pick = candidate;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Renderer r in variants)
                if (r != pick) Object.DestroyImmediate(r.gameObject);
            Vector3 local = pick.transform.localPosition;
            pick.transform.localPosition = new Vector3(0f, local.y, 0f);
            lods[0].renderers = new[] { pick };
            group.SetLODs(lods);
            group.RecalculateBounds();

            // The collider was sized around the whole row: fit it to the one that is left.
            var box = go.GetComponent<BoxCollider>();
            if (box != null)
            {
                Quaternion rotation = go.transform.rotation;
                go.transform.rotation = Quaternion.identity;
                Bounds b = pick.bounds;
                box.center = go.transform.InverseTransformPoint(b.center);
                box.size = b.size / Mathf.Max(0.001f, go.transform.localScale.x);
                go.transform.rotation = rotation;
            }
        }

        private static int TriangleCount(Renderer renderer)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return 0;
            int count = 0;
            for (int i = 0; i < filter.sharedMesh.subMeshCount; i++) count += (int)filter.sharedMesh.GetIndexCount(i) / 3;
            return count;
        }

        /// <summary>
        /// Undergrowth costs more than it shows: in the mist a branch or a stone is gone long before
        /// it is a pixel tall. Culls it sooner and keeps small pieces out of the shadow maps.
        /// </summary>
        private static void ThinOut(GameObject go)
        {
            LODGroup group = go.GetComponentInChildren<LODGroup>();
            Bounds bounds = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            float size = any ? Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) : 1f;
            if (group != null)
            {
                LOD[] lods = group.GetLODs();
                if (lods.Length > 0)
                {
                    float cull = size < 0.6f ? 0.05f : size < 2f ? 0.03f : 0.015f;
                    lods[lods.Length - 1].screenRelativeTransitionHeight = Mathf.Max(cull, lods[lods.Length - 1].screenRelativeTransitionHeight);
                    for (int i = lods.Length - 2; i >= 0; i--)
                        lods[i].screenRelativeTransitionHeight = Mathf.Max(lods[i].screenRelativeTransitionHeight, lods[i + 1].screenRelativeTransitionHeight + 0.01f);
                    group.SetLODs(lods);
                }
            }
            if (size < 0.8f)
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static List<TreeSpot> PlaceTrees()
        {
            var spots = new List<TreeSpot>();
            Random.State previous = Random.state;
            Random.InitState(4242);

            // Yard: a handful of lone pines and small groups between the buildings.
            for (int i = 0; i < 1600; i++)
            {
                float x = InnerCenter.x + Random.Range(-46f, 46f);
                float z = InnerCenter.y + Random.Range(-46f, 46f);
                float r = new Vector2(x, z + 2f).magnitude;
                if (r < 14f || r > 44f) continue;
                float groups = Mathf.PerlinNoise(x * 0.07f + 31f, z * 0.07f + 7f);
                float density = 0.08f + Smooth(0.42f, 0.68f, groups) * 0.6f + Smooth(26f, 44f, r) * 0.25f;
                if (Random.value > density) continue;
                if (IsBlockedForTree(x, z, r) || YardPathMask(x, z) > 0.05f) continue;
                if (TooClose(spots, x, z, 3.6f)) continue;
                spots.Add(new TreeSpot { position = new Vector3(x, GroundHeight(x, z) - 0.2f, z), scale = Random.Range(0.5f, 1.2f) });
            }

            // Near forest: the dark wall around the yard, out to 260 m.
            const float spacing = 4.2f;
            for (float gx = -262f; gx <= 262f; gx += spacing)
            {
                for (float gz = -270f; gz <= 254f; gz += spacing)
                {
                    float x = gx + Random.Range(-1.8f, 1.8f);
                    float z = gz + Random.Range(-1.8f, 1.8f);
                    float r = new Vector2(x, z + 2f).magnitude;
                    if (r < 42f || r > 262f) continue;
                    float density = Smooth(42f, 60f, r) * 0.85f + 0.1f;
                    density *= Mathf.Lerp(0.45f, 1.3f, Mathf.PerlinNoise(x * 0.018f + 4f, z * 0.018f + 9f));
                    if (Random.value > density) continue;
                    if (IsBlockedForTree(x, z, r)) continue;
                    float scale = Random.Range(0.75f, 1.35f) * Mathf.Lerp(0.85f, 1.12f, Smooth(40f, 120f, r));
                    spots.Add(new TreeSpot
                    {
                        position = new Vector3(x, GroundHeight(x, z) - 0.25f, z),
                        scale = scale,
                        dead = Random.value < 0.035f
                    });
                    // Young spruce in the gaps: hides the trunk lines, keeps the forest dark at eye level.
                    if (Random.value < 0.45f)
                    {
                        float ux = x + Random.Range(-2.1f, 2.1f), uz = z + Random.Range(-2.1f, 2.1f);
                        if (!IsBlockedForTree(ux, uz, r))
                            spots.Add(new TreeSpot { position = new Vector3(ux, GroundHeight(ux, uz) - 0.2f, uz), scale = Random.Range(0.3f, 0.6f) });
                    }
                }
            }

            // Far forest: belts of taiga over the hills with clearings and bogs, thinning towards the
            // tree line on the mountains. Every ridge reads as a darker band through the fog.
            const float farSpacing = 8.5f;
            for (float gx = -ForestRadius; gx <= ForestRadius; gx += farSpacing)
            {
                for (float gz = -ForestRadius; gz <= ForestRadius; gz += farSpacing)
                {
                    float x = InnerCenter.x + gx + Random.Range(-3.5f, 3.5f);
                    float z = InnerCenter.y + gz + Random.Range(-3.5f, 3.5f);
                    float r = new Vector2(x, z + 2f).magnitude;
                    if (r < 250f || r > ForestRadius) continue;
                    float h = GroundHeight(x, z);
                    float slope = (Mathf.Abs(GroundHeight(x + 4f, z) - h) + Mathf.Abs(GroundHeight(x, z + 4f) - h)) * 0.5f;
                    float treeLine = Smooth(300f, 170f, h);
                    float belts = Smooth(0.36f, 0.55f, Mathf.PerlinNoise(x * 0.0045f + 17f, z * 0.0045f + 3f));
                    float patches = Mathf.Lerp(0.55f, 1.15f, Mathf.PerlinNoise(x * 0.02f, z * 0.02f));
                    float density = 0.9f * treeLine * Smooth(3.2f, 1.4f, slope) * Mathf.Lerp(0.18f, 1f, belts) * patches;
                    if (Random.value > density) continue;
                    if (IsNearRoad(x, z, 7.5f)) continue;
                    spots.Add(new TreeSpot
                    {
                        position = new Vector3(x, h - 0.4f, z),
                        scale = Random.Range(0.8f, 1.45f) * Mathf.Lerp(1f, 0.75f, Smooth(120f, 230f, h)),
                        far = true,
                        dead = Random.value < 0.02f
                    });
                }
            }

            Random.state = previous;
            return spots;
        }

        private static bool TooClose(List<TreeSpot> spots, float x, float z, float distance)
        {
            float d2 = distance * distance;
            for (int i = spots.Count - 1; i >= 0; i--)
            {
                float dx = spots[i].position.x - x, dz = spots[i].position.z - z;
                if (dx * dx + dz * dz < d2) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ realistic conifers

        private static List<GameObject> FindConiferPrefabs()
        {
            var result = new List<GameObject>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab"))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                string lower = path.ToLowerInvariant();
                if (!lower.Contains("botd") && !lower.Contains("conifer")) continue;
                if (lower.Contains("demo") || lower.Contains("billboard") || lower.Contains("sample")) continue;
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null && prefab.GetComponentInChildren<LODGroup>() != null) result.Add(prefab);
            }
            result.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return result;
        }

        private static void PlantTerrainTrees(Transform forestRoot, List<TreeSpot> spots, List<GameObject> conifers)
        {
            TerrainData data = unityTerrain.terrainData;
            var prototypes = new TreePrototype[conifers.Count];
            for (int i = 0; i < conifers.Count; i++) prototypes[i] = new TreePrototype { prefab = conifers[i], bendFactor = 1f };
            data.treePrototypes = prototypes;

            // Prototype heights, so each spot can pick a tree whose size suits it.
            var heights = new float[conifers.Count];
            for (int i = 0; i < conifers.Count; i++)
            {
                Bounds b = new Bounds();
                bool first = true;
                foreach (Renderer rr in conifers[i].GetComponentsInChildren<Renderer>())
                {
                    if (first) { b = rr.bounds; first = false; } else b.Encapsulate(rr.bounds);
                }
                heights[i] = Mathf.Max(1f, b.size.y);
            }

            Vector3 origin = unityTerrain.transform.position;
            Vector3 size = data.size;
            var instances = new List<TreeInstance>(spots.Count);
            Transform yardTrees = null;
            int objects = 0;
            Random.State previous = Random.state;
            Random.InitState(777);
            foreach (TreeSpot spot in spots)
            {
                // Aim for 14-26 m adults (taiga spruce/pine), with the prototype's own height factored out.
                float target = 19f * spot.scale * Random.Range(0.85f, 1.2f);
                int proto = PickConifer(conifers, spot.dead ? "bare" : target < 12f ? "small" : Random.value < 0.35f ? "tall" : "medium");
                float s = Mathf.Clamp(target / heights[proto], 0.5f, 2.2f);
                if (spot.dead) s *= 0.8f;
                float shade = Random.Range(0.78f, 1f);
                float yaw = Random.value * 360f;
                // The terrain has a hole under the yard mesh and drops trees there: place those as objects.
                if (Mathf.Abs(spot.position.x - InnerCenter.x) < InnerHalf + 1f && Mathf.Abs(spot.position.z - InnerCenter.y) < InnerHalf + 1f)
                {
                    if (yardTrees == null) yardTrees = Group("YardTrees", forestRoot);
                    var tree = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(conifers[proto], yardTrees);
                    tree.transform.SetPositionAndRotation(spot.position, Quaternion.Euler(0f, yaw, 0f));
                    tree.transform.localScale = new Vector3(s * Random.Range(0.9f, 1.1f), s, s * Random.Range(0.9f, 1.1f));
                    UnityEditor.GameObjectUtility.SetStaticEditorFlags(tree, UnityEditor.StaticEditorFlags.OccludeeStatic);
                    objects++;
                    continue;
                }
                instances.Add(new TreeInstance
                {
                    position = new Vector3((spot.position.x - origin.x) / size.x, 0f, (spot.position.z - origin.z) / size.z),
                    prototypeIndex = proto,
                    widthScale = s * Random.Range(0.9f, 1.1f),
                    heightScale = s,
                    rotation = yaw * Mathf.Deg2Rad,
                    color = new Color(shade, shade, shade, 1f),
                    lightmapColor = Color.white
                });
            }
            Random.state = previous;
            data.SetTreeInstances(instances.ToArray(), true);   // snap to the terrain
            unityTerrain.Flush();
            UnityEditor.EditorUtility.SetDirty(data);
            Debug.Log($"[Yanki] Forest: {instances.Count} terrain trees + {objects} yard trees from {conifers.Count} conifer prototypes.");
        }

        private static int PickConifer(List<GameObject> conifers, string kind)
        {
            for (int i = 0; i < conifers.Count; i++)
                if (conifers[i].name.ToLowerInvariant().Contains(kind)) return i;
            // Unknown pack layout: any living tree.
            for (int i = 0; i < conifers.Count; i++)
                if (!conifers[i].name.ToLowerInvariant().Contains("bare")) return i;
            return 0;
        }

        // ------------------------------------------------------------------ fallback: ProBuilder pines

        private static void BuildInstancedForest(Transform forestRoot, List<TreeSpot> spots)
        {
            var meshes = new List<Mesh>();
            for (int i = 0; i < NearVariants; i++) meshes.Add(SaveMesh(MakePine(i, false), "Tree_Pine" + i));
            meshes.Add(SaveMesh(MakeDeadTree(), "Tree_Dead"));
            for (int i = 0; i < FarVariants; i++) meshes.Add(SaveMesh(MakePine(100 + i, true), "Tree_Far" + i));

            var chunkMap = new Dictionary<Vector2Int, ForestRenderer.Chunk>();
            foreach (TreeSpot spot in spots)
            {
                int variant = spot.dead ? DeadVariant
                    : spot.far ? FarVariantStart + Random.Range(0, FarVariants)
                    : Random.Range(0, NearVariants);
                AddTree(chunkMap, spot.position, Random.value * 360f, spot.scale * (spot.far ? 1.3f : 1f), variant);
            }

            var chunks = new List<ForestRenderer.Chunk>(chunkMap.Values);
            foreach (ForestRenderer.Chunk chunk in chunks)
                chunk.castShadows = chunk.bounds.SqrDistance(new Vector3(0f, 0f, -2f)) < 90f * 90f;

            var renderer = forestRoot.gameObject.AddComponent<ForestRenderer>();
            renderer.Configure(meshes.ToArray(), matTree, chunks);
            Debug.Log($"[Yanki] Forest (instanced fallback): {spots.Count} trees, {chunks.Count} chunks.");
        }

        private static bool IsBlockedForTree(float x, float z, float r)
        {
            var p = new Vector3(x, 0f, z);
            if (IsNearRoad(x, z, Random.Range(6.5f, 9f))) return true;
            if (x > -10.5f && x < 10.5f && z > -13f && z < 14f) return true;                      // tower + steps
            if (Vector3.Distance(p, OuthousePos) < 4f) return true;
            if (Vector3.Distance(p, WoodshedPos) < 5.5f) return true;
            if (Vector3.Distance(p, MastPos) < 6f) return true;
            if (Vector3.Distance(p, FuelTankPos) < 3.5f) return true;           // fuel tank
            if (Vector3.Distance(p, LampPostPos) < 3f) return true;
            if (IsInDeerSightLine(x, z)) return true;                                            // lookout -> deer
            return false;
        }

        private static void AddTree(Dictionary<Vector2Int, ForestRenderer.Chunk> map, Vector3 position, float yaw, float scale, int variant)
        {
            var key = new Vector2Int(Mathf.FloorToInt(position.x / ChunkSize), Mathf.FloorToInt(position.z / ChunkSize));
            if (!map.TryGetValue(key, out ForestRenderer.Chunk chunk))
            {
                chunk = new ForestRenderer.Chunk { bounds = new Bounds(position, Vector3.zero) };
                map[key] = chunk;
            }
            chunk.trees.Add(new ForestRenderer.Tree { position = position, yaw = yaw, scale = scale, variant = variant });
            chunk.bounds.Encapsulate(position);
            chunk.bounds.Encapsulate(position + new Vector3(3f, 16f * scale, 3f));
            chunk.bounds.Encapsulate(position - new Vector3(3f, 0f, 3f));
        }

        // ------------------------------------------------------------------ tree meshes

        private class MeshBuilder
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int> triangles = new List<int>();

            /// <summary>Appends a ProBuilder shape, baked with its transform; colour per vertex.</summary>
            public void Add(ProBuilderMesh pb, System.Func<Vector3, Color> color)
            {
                pb.ToMesh();
                pb.Refresh();
                Mesh mesh = pb.GetComponent<MeshFilter>().sharedMesh;
                Transform t = pb.transform;
                int offset = vertices.Count;
                Vector3[] v = mesh.vertices;
                Vector3[] n = mesh.normals;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 world = t.TransformPoint(v[i]);
                    vertices.Add(world);
                    normals.Add(t.TransformDirection(n[i]));
                    colors.Add(color(world));
                }
                for (int s = 0; s < mesh.subMeshCount; s++)
                    foreach (int index in mesh.GetTriangles(s)) triangles.Add(index + offset);
                Object.DestroyImmediate(pb.gameObject);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static Mesh MakePine(int seed, bool lowPoly)
        {
            Random.State previous = Random.state;
            Random.InitState(seed * 7919 + 13);

            float height = Random.Range(8f, 13.5f);
            float trunkRadius = Random.Range(0.17f, 0.28f);
            int tiers = lowPoly ? 2 : Random.Range(4, 7);
            int sides = lowPoly ? 5 : 7;
            Color bark = new Color(0.3f, 0.23f, 0.17f) * Random.Range(0.85f, 1.1f);
            Color needles = new Color(0.12f, 0.2f, 0.14f) * Random.Range(0.8f, 1.15f);
            needles.a = 1f;
            bark.a = 1f;

            var builder = new MeshBuilder();
            System.Func<Color, System.Func<Vector3, Color>> tint = c => p =>
            {
                Color k = c;
                k.a = Mathf.Pow(Mathf.Clamp01(p.y / height), 1.6f);
                return k;
            };

            ProBuilderMesh trunk = ShapeGenerator.GenerateCylinder(PivotLocation.Center, lowPoly ? 4 : 6, trunkRadius, height * 0.45f, 0, -1);
            trunk.transform.position = new Vector3(0f, height * 0.225f, 0f);
            builder.Add(trunk, tint(bark));

            for (int k = 0; k < tiers; k++)
            {
                float t = tiers == 1 ? 0f : k / (float)(tiers - 1);
                float radius = Mathf.Lerp(lowPoly ? 2.6f : 2.4f, 0.7f, t) * Random.Range(0.9f, 1.1f);
                float coneHeight = lowPoly ? height * 0.6f : Mathf.Lerp(3.4f, 2.2f, t);
                float baseY = Mathf.Lerp(height * 0.18f, height - coneHeight, t);
                ProBuilderMesh cone = ShapeGenerator.GenerateCone(PivotLocation.Center, radius, coneHeight, sides);
                cone.transform.SetPositionAndRotation(new Vector3(Random.Range(-0.08f, 0.08f), baseY + coneHeight * 0.5f, Random.Range(-0.08f, 0.08f)),
                                                      Quaternion.Euler(Random.Range(-3f, 3f), Random.value * 360f, Random.Range(-3f, 3f)));
                Color c = needles * Mathf.Lerp(0.85f, 1.1f, t);
                c.a = 1f;
                builder.Add(cone, tint(c));
            }

            Random.state = previous;
            return builder.Build(lowPoly ? "TreeFar" : "TreePine");
        }

        private static Mesh MakeDeadTree()
        {
            Random.State previous = Random.state;
            Random.InitState(666);
            const float height = 9f;
            var builder = new MeshBuilder();
            Color bark = new Color(0.36f, 0.33f, 0.3f);
            System.Func<Vector3, Color> tint = p =>
            {
                Color k = bark;
                k.a = Mathf.Pow(Mathf.Clamp01(p.y / height), 1.4f);
                return k;
            };

            ProBuilderMesh trunk = ShapeGenerator.GenerateCone(PivotLocation.Center, 0.25f, height, 6);
            trunk.transform.position = new Vector3(0f, height * 0.5f, 0f);
            builder.Add(trunk, tint);
            for (int i = 0; i < 9; i++)
            {
                float y = Random.Range(2.5f, height - 1.5f);
                float length = Mathf.Lerp(2.2f, 0.6f, y / height);
                Vector3 dir = Quaternion.Euler(Random.Range(-35f, -10f), Random.value * 360f, 0f) * Vector3.forward;
                ProBuilderMesh branch = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(0.07f, 0.07f, length));
                branch.transform.SetPositionAndRotation(new Vector3(0f, y, 0f) + dir * length * 0.5f, Quaternion.LookRotation(dir));
                builder.Add(branch, tint);
            }
            Random.state = previous;
            return builder.Build("TreeDead");
        }
    }
}
