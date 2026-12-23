using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Yanki.Atmosphere;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The last pass over the built level, for frame rate:
    ///  - architecture that never moves (walls, floors, stairs, fences, sheds: standard URP
    ///    materials only, nothing a script holds or moves) is marked for static batching;
    ///  - small clutter is kept out of the shadow maps;
    ///  - the RenderBudget gets the outdoor dressing, the window glass and the outer doors, for
    ///    fog-distance and through-the-window culling at run time.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        /// <summary>Objects scripts look up by name and move (never batch these).</summary>
        private static readonly HashSet<string> MovedByName = new HashSet<string>
        {
            "FuseChair", "EchoRock", "EchoRockPeek", "ClueFocus", "InterrogationStage", "Glass", "Inspectables"
        };

        /// <summary>Groups whose fixed pieces are batched (the forest is left to LOD and culling).</summary>
        private static readonly string[] BatchedGroups = { "Tower", "Yard", "Story" };

        private static void OptimizeLevel()
        {
            HashSet<Transform> held = HeldByScripts();
            Transform tower = levelRoot.Find("Tower");
            Transform terrainGroup = levelRoot.Find("Terrain");
            var interiors = new List<Bounds>();
            foreach (InteriorVolume v in Object.FindObjectsByType<InteriorVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Bounds b = v.GetComponent<Collider>() != null ? v.GetComponent<Collider>().bounds : new Bounds(v.transform.position, Vector3.zero);
                b.Expand(0.3f);
                interiors.Add(b);
            }

            var outdoor = new List<Renderer>();
            var outdoorFar = new List<Renderer>();
            var panes = new List<Renderer>();
            int batched = 0, unshadowed = 0;
            foreach (MeshRenderer r in levelRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool fixedInPlace = IsFixedInPlace(r.transform, held);
                Bounds b = r.bounds;
                float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));

                // Cups, papers, bottles: their shadows are a few pixels; the casting is not.
                if (size < 0.35f && r.shadowCastingMode == ShadowCastingMode.On)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    unshadowed++;
                }

                bool inTower = tower != null && r.transform.IsChildOf(tower);
                if (r.name == "Glass" && inTower && IsQuad(r)) panes.Add(r);

                if (fixedInPlace && InBatchedGroup(r.transform) && UsesStockShaders(r))
                {
                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags | StaticEditorFlags.BatchingStatic);
                    batched++;
                }
                else if (!fixedInPlace)
                {
                    // Built as static by Box(); a drawer, a hatch or a door would freeze in place.
                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags & ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic));
                }

                if (!fixedInPlace || inTower || Inside(interiors, b.center)) continue;
                if (terrainGroup != null && r.transform.IsChildOf(terrainGroup)) outdoorFar.Add(r);
                else outdoor.Add(r);
            }

            var go = new GameObject("RenderBudget");
            go.transform.SetParent(levelRoot, false);
            var doorsOut = new List<Door>();
            if (entranceDoor != null) doorsOut.Add(entranceDoor);
            if (lookoutDoor != null) doorsOut.Add(lookoutDoor);
            go.AddComponent<RenderBudget>().Configure(outdoor.ToArray(), outdoorFar.ToArray(), panes.ToArray(), doorsOut.ToArray());
            Debug.Log($"[Yanki] Optimize: {batched} renderers static-batched, {unshadowed} small casters out of shadows, " +
                      $"{outdoor.Count}+{outdoorFar.Count} outdoor renderers culled by fog/windows, {panes.Count} window portals.");
        }

        /// <summary>
        /// Never moves: no script of ours on it or above it, no physics, no animation, nothing a
        /// script field points at (or sits under), and no name a script looks up.
        /// </summary>
        private static bool IsFixedInPlace(Transform t, HashSet<Transform> held)
        {
            foreach (MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
            {
                if (mb == null) continue;
                string ns = mb.GetType().Namespace ?? "";
                // Mesh text, decals and the like regenerate their mesh: only ProBuilder's own is inert.
                if (!ns.StartsWith("UnityEngine.ProBuilder")) return false;
            }
            for (Transform p = t; p != null && p != levelRoot; p = p.parent)
            {
                if (held.Contains(p) || MovedByName.Contains(p.name)) return false;
                if (p.GetComponent<Rigidbody>() != null || p.GetComponent<Animator>() != null || p.GetComponent<ParticleSystem>() != null) return false;
                foreach (MonoBehaviour mb in p.GetComponents<MonoBehaviour>())
                    if (mb != null && (mb.GetType().Namespace ?? "").StartsWith("Yanki")) return false;
            }
            return true;
        }

        /// <summary>Every transform one of our components points at in a serialized field.</summary>
        private static HashSet<Transform> HeldByScripts()
        {
            var held = new HashSet<Transform>();
            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || !(mb.GetType().Namespace ?? "").StartsWith("Yanki")) continue;
                var so = new SerializedObject(mb);
                SerializedProperty it = so.GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                    Object o = it.objectReferenceValue;
                    if (o is GameObject g) held.Add(g.transform);
                    else if (o is Component c) held.Add(c.transform);
                }
            }
            return held;
        }

        private static bool InBatchedGroup(Transform t)
        {
            foreach (string name in BatchedGroups)
            {
                Transform group = levelRoot.Find(name);
                if (group != null && t.IsChildOf(group)) return true;
            }
            return false;
        }

        /// <summary>
        /// Batching bakes the vertices into world space (the object origin becomes the world's):
        /// fine for the stock URP shaders, for SnowLit when its wind is off (the origin only seeds
        /// the sway), and for PropLit without blood (the blood pattern is laid out in object space).
        /// </summary>
        private static bool UsesStockShaders(Renderer r)
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || m.shader == null) return false;
                string shader = m.shader.name;
                if (shader.StartsWith("Universal Render Pipeline/")) continue;
                if (shader == "Yanki/SnowLit" && (!m.HasProperty("_WindStrength") || m.GetFloat("_WindStrength") <= 0f)) continue;
                if (shader == "Yanki/PropLit" && (!m.HasProperty("_BloodAmount") || m.GetFloat("_BloodAmount") <= 0.001f)) continue;
                return false;
            }
            return true;
        }

        private static bool IsQuad(Renderer r)
        {
            MeshFilter f = r.GetComponent<MeshFilter>();
            return f != null && f.sharedMesh != null && f.sharedMesh.name == "Quad";
        }

        private static bool Inside(List<Bounds> volumes, Vector3 point)
        {
            foreach (Bounds b in volumes)
                if (b.Contains(point)) return true;
            return false;
        }
    }
}
