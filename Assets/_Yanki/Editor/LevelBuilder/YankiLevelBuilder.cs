using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Builds the whole YANKI level from code: terrain with road and mountains, the relay tower
    /// (ProBuilder), yard, forest, atmosphere rig and the sheriff's car. Re-running replaces
    /// everything under the generated roots, so the level can be iterated on safely.
    /// Menu: Yanki/Build Level.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        public const string GeneratedFolder = "Assets/_Yanki/Generated";
        private const string LevelRootName = "--- LEVEL ---";
        private const string AtmosphereRootName = "--- ATMOSPHERE ---";

        // Tower reference heights (metres)
        private const float GroundFloor = 2.2f;     // top of ground-floor slab
        private const float WallHeight = 2.8f;
        private const float Ceiling = GroundFloor + WallHeight; // 5.0
        private const float RoofTop = Ceiling + 0.3f;           // 5.3
        private const float BasementFloor = -0.6f;
        private const float BasementCeiling = 2.0f;
        private const float ExtWall = 0.25f;

        // Player capsule (pivot at its centre) and eye height above that centre: eyes at 1.62 m.
        private const float PlayerHeight = 1.75f;
        private const float PlayerEyeAboveCenter = 0.68f; // + 0.08 skin width = eyes 1.64 m above the floor
        private const float IntWall = 0.12f;

        private static Transform levelRoot;
        private static readonly List<GameObject> created = new List<GameObject>();

        [MenuItem("Yanki/Build Level")]
        public static void BuildLevel()
        {
            EnsureFolders();
            Random.InitState(1986);
            CreateTextures();
            CreateMaterials();
            BuildCharacterAssets();

            RemoveOldLevel();
            levelRoot = new GameObject(LevelRootName).transform;

            BuildTerrain();
            BuildTower();
            BuildYard();
            BuildForest();
            BuildCar();
            BuildAtmosphere();
            WireGameplay();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[Yanki] Level built.");
        }

        private static void EnsureFolders()
        {
            foreach (string folder in new[] { GeneratedFolder, GeneratedFolder + "/Textures", GeneratedFolder + "/Materials", GeneratedFolder + "/Meshes" })
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
                    AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
                }
            }
        }

        /// <summary>Removes the old reused level and anything a previous build generated.</summary>
        private static void RemoveOldLevel()
        {
            string[] names =
            {
                LevelRootName, AtmosphereRootName, "TelsizDesk", "MedicineDesk", "RadarDesk", "Bilgisayar", "FuseBox",
                "Door Parent", "===========ENVIRONMENT============", "=============SOUNDS===============",
                "--- TASK ZONES ---", "Directional Light", "Global Volume"
            };
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (string name in names)
                {
                    if (root.name != name) continue;
                    Object.DestroyImmediate(root);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ hierarchy helpers

        private static Transform Group(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : levelRoot, false);
            return go.transform;
        }

        private static void MarkStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                                                       StaticEditorFlags.OccludeeStatic | StaticEditorFlags.NavigationStatic |
                                                       StaticEditorFlags.ReflectionProbeStatic);
        }

        // ------------------------------------------------------------------ ProBuilder boxes

        /// <summary>Axis-aligned ProBuilder box between two corners, one material.</summary>
        private static GameObject Box(string name, Transform parent, Vector3 min, Vector3 max, Material material, bool collider = true)
        {
            return BoxFaces(name, parent, min, max, material, material, material, null, Vector3.zero, collider);
        }

        /// <summary>
        /// Axis-aligned ProBuilder box with materials per face direction. If outside is set, side faces
        /// pointing away from outwardFrom use it (exterior siding vs. interior paint on one wall).
        /// </summary>
        private static GameObject BoxFaces(string name, Transform parent, Vector3 min, Vector3 max,
                                           Material top, Material bottom, Material sides,
                                           Material outside, Vector3 outwardFrom, bool collider = true)
        {
            Vector3 a = Vector3.Min(min, max);
            Vector3 b = Vector3.Max(min, max);
            Vector3 size = b - a;
            if (size.x < 0.001f || size.y < 0.001f || size.z < 0.001f) return null;

            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = (a + b) * 0.5f;

            var topFaces = new List<Face>();
            var bottomFaces = new List<Face>();
            var sideFaces = new List<Face>();
            var outsideFaces = new List<Face>();

            foreach (Face face in pb.faces)
            {
                AutoUnwrapSettings uv = face.uv;
                uv.useWorldSpace = true;
                face.uv = uv;

                Vector3 normal = UnityEngine.ProBuilder.Math.Normal(pb, face);
                if (normal.y > 0.5f) topFaces.Add(face);
                else if (normal.y < -0.5f) bottomFaces.Add(face);
                else
                {
                    if (outside != null)
                    {
                        Vector3 center = Vector3.zero;
                        foreach (int index in face.distinctIndexes) center += pb.positions[index];
                        center = center / face.distinctIndexes.Count + pb.transform.position;
                        Vector3 away = center - outwardFrom;
                        away.y = 0f;
                        if (Vector3.Dot(normal, away) > 0f)
                        {
                            outsideFaces.Add(face);
                            continue;
                        }
                    }
                    sideFaces.Add(face);
                }
            }

            pb.SetMaterial(topFaces, top);
            pb.SetMaterial(bottomFaces, bottom);
            pb.SetMaterial(sideFaces, sides);
            if (outsideFaces.Count > 0) pb.SetMaterial(outsideFaces, outside);
            pb.ToMesh();
            pb.Refresh();

            if (collider) pb.gameObject.AddComponent<MeshCollider>();
            MarkStatic(pb.gameObject);
            return pb.gameObject;
        }

        /// <summary>A thin box from one point to another (beams, rails, fence boards, guy wires).</summary>
        private static GameObject Beam(string name, Transform parent, Vector3 from, Vector3 to, float width, float height,
                                       Material material, bool collider = false)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 0.001f) return null;

            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(width, height, length));
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(delta / length, Mathf.Abs(delta.y / length) > 0.99f ? Vector3.forward : Vector3.up));
            WorldUV(pb);
            pb.SetMaterial(pb.faces, material);
            pb.ToMesh();
            pb.Refresh();
            if (collider) pb.gameObject.AddComponent<BoxCollider>();
            return pb.gameObject;
        }

        private static GameObject Cylinder(string name, Transform parent, Vector3 baseCenter, float radius, float height,
                                           int sides, Material material, Quaternion rotation, bool collider = false)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, sides, radius, height, 0, -1);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.SetPositionAndRotation(baseCenter + rotation * (Vector3.up * height * 0.5f), rotation);
            WorldUV(pb);
            pb.SetMaterial(pb.faces, material);
            pb.ToMesh();
            pb.Refresh();
            if (collider) pb.gameObject.AddComponent<MeshCollider>().convex = true;
            return pb.gameObject;
        }

        private static GameObject Cone(string name, Transform parent, Vector3 baseCenter, float radius, float height,
                                       int sides, Material material, float yaw = 0f)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateCone(PivotLocation.Center, radius, height, sides);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.SetPositionAndRotation(baseCenter + Vector3.up * height * 0.5f, Quaternion.Euler(0f, yaw, 0f));
            WorldUV(pb);
            pb.SetMaterial(pb.faces, material);
            pb.ToMesh();
            pb.Refresh();
            return pb.gameObject;
        }

        /// <summary>Stairs rising along +Z before rotation. size = (width, height, run).</summary>
        private static GameObject Stairs(string name, Transform parent, Vector3 center, Vector3 size, int steps,
                                         float yaw, Material material)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateStair(PivotLocation.Center, size, steps, true);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            WorldUV(pb);
            pb.SetMaterial(pb.faces, material);
            pb.ToMesh();
            pb.Refresh();
            pb.gameObject.AddComponent<MeshCollider>();
            MarkStatic(pb.gameObject);
            return pb.gameObject;
        }

        private static void WorldUV(ProBuilderMesh pb)
        {
            foreach (Face face in pb.faces)
            {
                AutoUnwrapSettings uv = face.uv;
                uv.useWorldSpace = true;
                face.uv = uv;
            }
        }

        // ------------------------------------------------------------------ walls

        private struct Opening
        {
            public float center;   // along the wall, world coordinate (x for X-walls, z for Z-walls)
            public float width;
            public float bottom;   // above wall base
            public float top;      // above wall base

            public Opening(float center, float width, float bottom, float top)
            {
                this.center = center;
                this.width = width;
                this.bottom = bottom;
                this.top = top;
            }
        }

        private static Opening Door(float center, float width = 1.0f) => new Opening(center, width, 0f, 2.1f);
        private static Opening Window(float center, float width = 1.2f, float sill = 0.9f, float top = 2.1f) => new Opening(center, width, sill, top);

        /// <summary>
        /// Wall running along X at a fixed Z (or along Z at a fixed X when alongX is false),
        /// cut into pieces around door and window openings.
        /// </summary>
        private static void Wall(string name, Transform parent, bool alongX, float fixedCoord, float from, float to,
                                 float baseY, float height, float thickness, Material inside, Material outside,
                                 Vector3 buildingCenter, params Opening[] openings)
        {
            var sorted = new List<Opening>(openings);
            sorted.Sort((x, y) => x.center.CompareTo(y.center));

            Transform wallGroup = Group(name, parent);
            float cursor = from;
            int piece = 0;

            System.Action<float, float, float, float> addPiece = (a, b, y0, y1) =>
            {
                if (b - a < 0.005f || y1 - y0 < 0.005f) return;
                Vector3 min = alongX ? new Vector3(a, baseY + y0, fixedCoord - thickness * 0.5f) : new Vector3(fixedCoord - thickness * 0.5f, baseY + y0, a);
                Vector3 max = alongX ? new Vector3(b, baseY + y1, fixedCoord + thickness * 0.5f) : new Vector3(fixedCoord + thickness * 0.5f, baseY + y1, b);
                BoxFaces(name + "_" + piece++, wallGroup, min, max, inside, inside, inside, outside, buildingCenter);
            };

            foreach (Opening opening in sorted)
            {
                float o0 = opening.center - opening.width * 0.5f;
                float o1 = opening.center + opening.width * 0.5f;
                addPiece(cursor, o0, 0f, height);
                addPiece(o0, o1, 0f, opening.bottom);
                addPiece(o0, o1, opening.top, height);
                cursor = o1;
            }
            addPiece(cursor, to, 0f, height);
        }

        /// <summary>Glass pane with a painted frame and a cross mullion, set into a wall opening.</summary>
        private static void WindowPane(string name, Transform parent, bool alongX, float fixedCoord, Opening opening,
                                       float baseY, bool frost = true)
        {
            Transform group = Group(name, parent);
            float y0 = baseY + opening.bottom;
            float y1 = baseY + opening.top;
            float c0 = opening.center - opening.width * 0.5f;
            float c1 = opening.center + opening.width * 0.5f;
            const float frame = 0.06f;
            const float depth = 0.1f;

            System.Func<float, float, float, float, float, Vector3[]> corners = (a, b, ya, yb, d) =>
            {
                Vector3 min = alongX ? new Vector3(a, ya, fixedCoord - d) : new Vector3(fixedCoord - d, ya, a);
                Vector3 max = alongX ? new Vector3(b, yb, fixedCoord + d) : new Vector3(fixedCoord + d, yb, b);
                return new[] { min, max };
            };

            Vector3[] glass = corners(c0, c1, y0, y1, 0.01f);
            GameObject pane = Box("Glass", group, glass[0], glass[1], frost ? matGlass : matGlassClear, false);
            if (pane != null)
            {
                pane.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var col = pane.AddComponent<BoxCollider>();
            }

            Vector3[] f;
            f = corners(c0, c1, y0, y0 + frame, depth); Box("Sill", group, f[0], f[1], matTrim, false);
            f = corners(c0, c1, y1 - frame, y1, depth); Box("Head", group, f[0], f[1], matTrim, false);
            f = corners(c0, c0 + frame, y0, y1, depth); Box("JambA", group, f[0], f[1], matTrim, false);
            f = corners(c1 - frame, c1, y0, y1, depth); Box("JambB", group, f[0], f[1], matTrim, false);
            float mid = (c0 + c1) * 0.5f;
            f = corners(mid - 0.025f, mid + 0.025f, y0, y1, depth * 0.6f); Box("Mullion", group, f[0], f[1], matTrim, false);
            float midY = (y0 + y1) * 0.5f + 0.15f;
            f = corners(c0, c1, midY - 0.025f, midY + 0.025f, depth * 0.6f); Box("Transom", group, f[0], f[1], matTrim, false);
        }

        /// <summary>Door frame plus a door leaf hinged on one side, opened by openAngle degrees.</summary>
        private static GameObject DoorLeaf(string name, Transform parent, bool alongX, float fixedCoord, Opening opening,
                                           float baseY, float openAngle, Material leafMaterial)
        {
            Transform group = Group(name, parent);
            float w = opening.width - 0.04f;
            float h = opening.top - 0.02f;
            float hingeCoord = opening.center - opening.width * 0.5f + 0.02f;

            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(group, false);
            hinge.position = alongX ? new Vector3(hingeCoord, baseY, fixedCoord) : new Vector3(fixedCoord, baseY, hingeCoord);
            hinge.rotation = Quaternion.Euler(0f, alongX ? 0f : -90f, 0f);

            ProBuilderMesh leaf = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(w, h, 0.05f));
            leaf.gameObject.name = "Leaf";
            leaf.transform.SetParent(hinge, false);
            leaf.transform.localPosition = new Vector3(w * 0.5f, h * 0.5f, 0f);
            WorldUV(leaf);
            leaf.SetMaterial(leaf.faces, leafMaterial);
            leaf.ToMesh();
            leaf.Refresh();
            leaf.gameObject.AddComponent<BoxCollider>();

            GameObject knob = Cylinder("Knob", leaf.transform, Vector3.zero, 0.03f, 0.14f, 6, matBrass, Quaternion.Euler(90f, 0f, 0f));
            knob.transform.localPosition = new Vector3(w * 0.5f - 0.08f, -0.05f, 0f);

            hinge.localRotation = hinge.localRotation * Quaternion.Euler(0f, openAngle, 0f);
            return group.gameObject;
        }

        // ------------------------------------------------------------------ lights

        private static Light PointLight(string name, Transform parent, Vector3 position, Color color, float intensity,
                                        float range, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return light;
        }

        /// <summary>Ceiling fixture: cord, shade and an emissive bulb with its point light.</summary>
        private static Light CeilingLamp(string name, Transform parent, Vector3 ceilingPoint, float intensity, float range, bool shadows = false)
        {
            Transform group = Group(name, parent);
            Beam("Cord", group, ceilingPoint, ceilingPoint + Vector3.down * 0.3f, 0.015f, 0.015f, matMetalDark);
            Cone("Shade", group, ceilingPoint + Vector3.down * 0.47f, 0.22f, 0.2f, 8, matMetalDark);
            GameObject bulb = Box("Bulb", group, ceilingPoint + new Vector3(-0.05f, -0.57f, -0.05f), ceilingPoint + new Vector3(0.05f, -0.47f, 0.05f), matBulb, false);
            bulb.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return PointLight("Light", group, ceilingPoint + Vector3.down * 0.65f, WarmLight, intensity, range, shadows);
        }

        private static readonly Color WarmLight = new Color(1f, 0.74f, 0.46f);

        // ------------------------------------------------------------------ assets

        private static Mesh SaveMesh(Mesh mesh, string fileName)
        {
            string path = GeneratedFolder + "/Meshes/" + fileName + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                // Clear first and re-assign the vertices afterwards: CopySerialized alone leaves the
                // old GPU buffers alive when the vertex count changes (stale geometry on screen).
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                Bounds bounds = mesh.bounds;
                existing.vertices = existing.vertices;
                existing.bounds = bounds;
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
