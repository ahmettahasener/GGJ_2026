using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Yanki.Atmosphere;

namespace Yanki.World
{
    /// <summary>
    /// Keeps the frame cheap without changing what the player can actually see.
    ///
    /// Fog: nothing is drawn past the distance where the fog has already swallowed it. The terrain
    /// trees' draw distance follows the fog density every moment, and the scanned forest dressing
    /// sits in a CullingGroup with a single distance band at that same distance, so on a foggy
    /// day the trees just past the fog are gone and come back, by distance, in whatever direction
    /// the player walks.
    ///
    /// Indoors: the outside is only seen through windows and open outer doors. Every check, the
    /// openings the camera can really see (in view, near enough, not behind a wall) become
    /// portals; outdoor dressing outside every portal's view cone is not drawn. With no portal in
    /// sight (the basement, a windowless corridor) the terrain and its forest are switched off.
    ///
    /// Shadows: only the few lamps nearest the camera, in the same space, keep their shadow maps
    /// (a point light renders its casters six times).
    ///
    /// It only ever sets Renderer.forceRenderingOff, the terrain draw flags and light shadow modes,
    /// and puts every one of them back when disabled.
    /// </summary>
    public class RenderBudget : MonoBehaviour
    {
        [Tooltip("Fixed dressing outside the tower: culled by fog distance and by the portals.")]
        [SerializeField] private Renderer[] outdoor;
        [Tooltip("Outside the tower but never fog-culled (the distant ranges): portals only.")]
        [SerializeField] private Renderer[] outdoorFar;
        [Tooltip("Window glass of the tower and the lookout (quads): the openings to the outside.")]
        [SerializeField] private Renderer[] windowPanes;
        [Tooltip("Doors to the outside: an opening while they stand open.")]
        [SerializeField] private Door[] outerDoors;

        [Header("Fog")]
        [Tooltip("Exponential-squared fog is ~98% opaque at 2 / density.")]
        [SerializeField] private float fogOpaqueFactor = 1.8f;
        [SerializeField] private float fogMargin = 12f;
        [SerializeField] private float minDrawDistance = 28f;

        [Header("Portals")]
        [SerializeField] private float portalRange = 35f;
        [SerializeField] private float checkInterval = 0.1f;
        [Tooltip("Inside, this close to an outer door, everything outside is drawn already: stepping out never pops trees in.")]
        [SerializeField] private float doorwayWarmup = 5.5f;
        [Tooltip("LOD bias while the outside is only seen through glass (lower = coarser trees).")]
        [SerializeField] private float indoorLodScale = 0.55f;

        [Header("Shadows")]
        [SerializeField] private int shadowedLamps = 2;

        private struct Portal
        {
            public Vector3 c0, c1, c2, c3;
            public Vector3 centre;
            public Bounds bounds;
            public Door door;
            public Renderer glass;
            public bool valid;
        }

        private Camera cam;
        private CullingGroup group;
        private BoundingSphere[] spheres;
        private Renderer[] all;
        private Bounds[] bounds;
        private bool[] fogCulled;
        private bool[] hidden;
        private readonly float[] bands = new float[1];

        private Terrain[] terrains;
        private float[] terrainTreeDistance, terrainBillboard;
        private bool terrainsShown = true;

        private Portal[] panes;
        private Portal[] doors;
        private readonly List<Plane[]> cones = new List<Plane[]>();
        private readonly Plane[] camPlanes = new Plane[6];
        private readonly RaycastHit[] hits = new RaycastHit[16];

        private float fogDistance = -1f;
        private float nextCheck, nextLights, nextLightScan;
        private bool indoors;
        private bool started;
        private float baseLodBias = -1f;

        private Light[] skyLights;
        private bool sealedNow;
        private bool[] sealedVolume;

        private readonly Dictionary<Light, LightShadows> lampShadows = new Dictionary<Light, LightShadows>();
        private readonly List<Light> lampOrder = new List<Light>();

        /// <summary>How far the fog lets anything be seen right now (metres).</summary>
        public float FogDistance => fogDistance;

        /// <summary>True while the camera is inside and nothing outside can be seen at all.</summary>
        public bool OutsideHidden => indoors && cones.Count == 0;

        private void Start()
        {
            var list = new List<Renderer>();
            var fogList = new List<bool>();
            if (outdoor != null) foreach (Renderer r in outdoor) if (r != null) { list.Add(r); fogList.Add(true); }
            if (outdoorFar != null) foreach (Renderer r in outdoorFar) if (r != null) { list.Add(r); fogList.Add(false); }
            all = list.ToArray();
            fogCulled = fogList.ToArray();
            hidden = new bool[all.Length];
            bounds = new Bounds[all.Length];
            spheres = new BoundingSphere[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                bounds[i] = all[i].bounds;
                spheres[i] = new BoundingSphere(bounds[i].center, bounds[i].extents.magnitude);
            }

            terrains = Terrain.activeTerrains;
            terrainTreeDistance = new float[terrains.Length];
            terrainBillboard = new float[terrains.Length];
            for (int i = 0; i < terrains.Length; i++)
            {
                terrainTreeDistance[i] = terrains[i].treeDistance;
                terrainBillboard[i] = terrains[i].treeBillboardDistance;
            }

            panes = new Portal[windowPanes != null ? windowPanes.Length : 0];
            for (int i = 0; i < panes.Length; i++) panes[i] = PaneOf(windowPanes[i]);
            doors = new Portal[outerDoors != null ? outerDoors.Length : 0];
            for (int i = 0; i < doors.Length; i++) doors[i] = DoorOf(outerDoors[i]);
            baseLodBias = QualitySettings.lodBias;

            // Sun and moon: switched off inside a room with no opening at all (the basement),
            // where their shadow pass would only redraw the whole tower for nothing.
            var sky = new List<Light>();
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.enabled) sky.Add(l);
            skyLights = sky.ToArray();

            group = new CullingGroup();
            group.SetBoundingSpheres(spheres);
            group.SetBoundingSphereCount(spheres.Length);
            started = true;
        }

        private void OnDisable() => RestoreAll();

        private void OnDestroy()
        {
            RestoreAll();
            if (group != null)
            {
                group.Dispose();
                group = null;
            }
        }

        private void Update()
        {
            if (!started) return;
            Camera current = Camera.main;
            if (current == null) return;
            if (current != cam)
            {
                cam = current;
                group.targetCamera = cam;
                group.SetDistanceReferencePoint(cam.transform);
            }

            UpdateFog();
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + checkInterval;
                UpdatePortals();
                ApplyVisibility();
            }
            if (Time.unscaledTime >= nextLights)
            {
                nextLights = Time.unscaledTime + 0.3f;
                if (Time.unscaledTime >= nextLightScan)
                {
                    nextLightScan = Time.unscaledTime + 3f;
                    ScanLamps();
                }
                BudgetShadows();
            }
        }

        // ------------------------------------------------------------------ fog

        private void UpdateFog()
        {
            float distance = MaxTreeDistance();
            if (RenderSettings.fog)
            {
                float density = RenderSettings.fogDensity;
                switch (RenderSettings.fogMode)
                {
                    case FogMode.ExponentialSquared:
                        if (density > 1e-6f) distance = fogOpaqueFactor / density + fogMargin;
                        break;
                    case FogMode.Exponential:
                        if (density > 1e-6f) distance = 2f * fogOpaqueFactor / density + fogMargin;
                        break;
                    default:
                        distance = RenderSettings.fogEndDistance + fogMargin;
                        break;
                }
            }
            distance = Mathf.Clamp(distance, minDrawDistance, MaxTreeDistance());
            // The fog breathes with the gusts: follow it in steps, not every frame.
            if (fogDistance > 0f && Mathf.Abs(distance - fogDistance) < fogDistance * 0.06f) return;
            fogDistance = distance;
            bands[0] = fogDistance;
            group.SetBoundingDistances(bands);
            for (int i = 0; i < terrains.Length; i++)
            {
                if (terrains[i] == null) continue;
                terrains[i].treeDistance = Mathf.Min(terrainTreeDistance[i], fogDistance);
                terrains[i].treeBillboardDistance = Mathf.Min(terrainBillboard[i], Mathf.Max(35f, fogDistance * 0.45f));
            }
        }

        private float MaxTreeDistance()
        {
            float max = 300f;
            if (terrainTreeDistance != null)
                foreach (float d in terrainTreeDistance) max = Mathf.Max(max, d);
            return max;
        }

        // ------------------------------------------------------------------ portals

        private void UpdatePortals()
        {
            cones.Clear();
            // Not set up yet (or lost to a script reload mid-play): draw everything as it is.
            if (doors == null || panes == null) return;
            Vector3 eye = cam.transform.position;
            indoors = InteriorVolume.Contains(eye);
            // By an outer door (about to step out): the whole outside is already drawn, so the
            // trees and the ranges are there the moment the door opens, not a frame later.
            if (indoors && NearOuterDoor(eye)) indoors = false;
            ApplyLodBias();
            if (!indoors) return;
            // A wider view than the camera's: a window just off screen already counts, so turning
            // towards it never shows an empty frame before the next check.
            float fov = Mathf.Min(170f, cam.fieldOfView + 40f);
            Matrix4x4 wide = Matrix4x4.Perspective(fov, cam.aspect * 1.3f, cam.nearClipPlane, portalRange + 5f) * cam.worldToCameraMatrix;
            GeometryUtility.CalculateFrustumPlanes(wide, camPlanes);
            for (int i = 0; i < panes.Length; i++) TryPortal(ref panes[i], eye);
            for (int i = 0; i < doors.Length; i++)
            {
                Door door = doors[i].door;
                if (door == null) continue;
                // The frame is measured once, with the leaf shut; an open door is an opening.
                if (!doors[i].valid && !door.IsOpen) doors[i] = DoorOf(door);
                if (door.IsOpen) TryPortal(ref doors[i], eye);
                else if (doors[i].glass != null)
                {
                    // A shut door with glass in it is a window that swings: its pane, where it is now.
                    Portal pane = PaneOfBox(doors[i].glass);
                    TryPortal(ref pane, eye);
                }
            }
        }

        private bool NearOuterDoor(Vector3 eye)
        {
            float r2 = doorwayWarmup * doorwayWarmup;
            for (int i = 0; i < doors.Length; i++)
            {
                if (!doors[i].valid || doors[i].door == null) continue;
                Vector3 d = doors[i].centre - eye;
                if (Mathf.Abs(d.y) < 2.5f && d.x * d.x + d.z * d.z < r2) return true;
            }
            return false;
        }

        private void ApplyLodBias()
        {
            if (baseLodBias <= 0f) return;
            float want = indoors ? baseLodBias * indoorLodScale : baseLodBias;
            if (!Mathf.Approximately(QualitySettings.lodBias, want)) QualitySettings.lodBias = want;
        }

        /// <summary>A thin box (the door's pane): its biggest face, as a portal.</summary>
        private static Portal PaneOfBox(Renderer glass)
        {
            var p = new Portal();
            Transform t = glass.transform;
            Bounds local = glass is MeshRenderer && glass.GetComponent<MeshFilter>() != null && glass.GetComponent<MeshFilter>().sharedMesh != null
                ? glass.GetComponent<MeshFilter>().sharedMesh.bounds
                : new Bounds(Vector3.zero, Vector3.one);
            Vector3 e = local.extents, c = local.center;
            // Drop the thinnest axis.
            if (e.z <= e.x && e.z <= e.y)
            {
                p.c0 = t.TransformPoint(c + new Vector3(-e.x, -e.y, 0f));
                p.c1 = t.TransformPoint(c + new Vector3(e.x, -e.y, 0f));
                p.c2 = t.TransformPoint(c + new Vector3(e.x, e.y, 0f));
                p.c3 = t.TransformPoint(c + new Vector3(-e.x, e.y, 0f));
            }
            else if (e.x <= e.y)
            {
                p.c0 = t.TransformPoint(c + new Vector3(0f, -e.y, -e.z));
                p.c1 = t.TransformPoint(c + new Vector3(0f, -e.y, e.z));
                p.c2 = t.TransformPoint(c + new Vector3(0f, e.y, e.z));
                p.c3 = t.TransformPoint(c + new Vector3(0f, e.y, -e.z));
            }
            else
            {
                p.c0 = t.TransformPoint(c + new Vector3(-e.x, 0f, -e.z));
                p.c1 = t.TransformPoint(c + new Vector3(e.x, 0f, -e.z));
                p.c2 = t.TransformPoint(c + new Vector3(e.x, 0f, e.z));
                p.c3 = t.TransformPoint(c + new Vector3(-e.x, 0f, e.z));
            }
            Finish(ref p);
            return p;
        }

        private void TryPortal(ref Portal p, Vector3 eye)
        {
            if (!p.valid) return;
            if ((p.centre - eye).sqrMagnitude > portalRange * portalRange) return;
            if (!GeometryUtility.TestPlanesAABB(camPlanes, p.bounds)) return;
            if (!Clear(eye, p.centre) && !Clear(eye, Inset(p.c0, p.centre)) && !Clear(eye, Inset(p.c1, p.centre))
                && !Clear(eye, Inset(p.c2, p.centre)) && !Clear(eye, Inset(p.c3, p.centre))) return;
            cones.Add(Cone(eye, p));
        }

        private static Vector3 Inset(Vector3 corner, Vector3 centre) => Vector3.Lerp(corner, centre, 0.12f);

        /// <summary>Nothing solid between the eye and (just short of) the point; people do not count.</summary>
        private bool Clear(Vector3 eye, Vector3 point)
        {
            Vector3 d = point - eye;
            float length = d.magnitude - 0.12f;
            if (length <= 0.05f) return true;
            int count = Physics.RaycastNonAlloc(eye, d / (length + 0.12f), hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c is CharacterController || c.attachedRigidbody != null) continue;
                if (c.GetComponentInParent<NavMeshAgent>() != null || c.GetComponentInParent<Animator>() != null) continue;
                return false;
            }
            return true;
        }

        /// <summary>The view cone from the eye through the opening: four sides plus the opening itself.</summary>
        private static Plane[] Cone(Vector3 eye, Portal p)
        {
            var planes = new Plane[5];
            Vector3[] c = { p.c0, p.c1, p.c2, p.c3 };
            for (int k = 0; k < 4; k++)
            {
                var side = new Plane(eye, c[k], c[(k + 1) % 4]);
                if (!side.GetSide(p.centre)) side = side.flipped;
                // A little slack so a trunk half in the frame is not cut.
                side.distance += 0.25f;
                planes[k] = side;
            }
            Vector3 normal = Vector3.Cross(p.c1 - p.c0, p.c3 - p.c0).normalized;
            if (Vector3.Dot(normal, p.centre - eye) < 0f) normal = -normal;
            planes[4] = new Plane(normal, p.centre - normal * 0.3f);
            return planes;
        }

        private static Portal PaneOf(Renderer pane)
        {
            var p = new Portal();
            if (pane == null) return p;
            Transform t = pane.transform;
            p.c0 = t.TransformPoint(new Vector3(-0.5f, -0.5f, 0f));
            p.c1 = t.TransformPoint(new Vector3(0.5f, -0.5f, 0f));
            p.c2 = t.TransformPoint(new Vector3(0.5f, 0.5f, 0f));
            p.c3 = t.TransformPoint(new Vector3(-0.5f, 0.5f, 0f));
            Finish(ref p);
            return p;
        }

        private static Portal DoorOf(Door door)
        {
            var p = new Portal { door = door };
            if (door == null) return p;
            foreach (Renderer r in door.GetComponentsInChildren<Renderer>(true))
                if (r.name == "DoorGlass") p.glass = r;
            if (door.IsOpen) return p;
            Renderer leaf = door.GetComponentInChildren<Renderer>();
            if (leaf == null) return p;
            Bounds b = leaf.bounds;
            b.Expand(0.15f);
            if (b.size.x < b.size.z)
            {
                float x = b.center.x;
                p.c0 = new Vector3(x, b.min.y, b.min.z);
                p.c1 = new Vector3(x, b.min.y, b.max.z);
                p.c2 = new Vector3(x, b.max.y, b.max.z);
                p.c3 = new Vector3(x, b.max.y, b.min.z);
            }
            else
            {
                float z = b.center.z;
                p.c0 = new Vector3(b.min.x, b.min.y, z);
                p.c1 = new Vector3(b.max.x, b.min.y, z);
                p.c2 = new Vector3(b.max.x, b.max.y, z);
                p.c3 = new Vector3(b.min.x, b.max.y, z);
            }
            Finish(ref p);
            return p;
        }

        private static void Finish(ref Portal p)
        {
            p.centre = (p.c0 + p.c1 + p.c2 + p.c3) * 0.25f;
            var b = new Bounds(p.c0, Vector3.zero);
            b.Encapsulate(p.c1);
            b.Encapsulate(p.c2);
            b.Encapsulate(p.c3);
            b.Expand(0.1f);
            p.bounds = b;
            p.valid = true;
        }

        // ------------------------------------------------------------------ applying

        private void ApplyVisibility()
        {
            bool outsideVisible = !indoors || cones.Count > 0;
            bool sealedRoom = indoors && IsSealed(cam.transform.position);
            if (sealedRoom != sealedNow)
            {
                sealedNow = sealedRoom;
                foreach (Light l in skyLights)
                    if (l != null) l.enabled = !sealedRoom;
            }
            if (outsideVisible != terrainsShown)
            {
                terrainsShown = outsideVisible;
                foreach (Terrain t in terrains)
                {
                    if (t == null) continue;
                    t.drawTreesAndFoliage = outsideVisible;
                    t.drawHeightmap = outsideVisible;
                }
            }

            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                bool show = !fogCulled[i] || group.GetDistance(i) == 0;
                if (show && indoors) show = outsideVisible && InAnyCone(bounds[i]);
                if (show == !hidden[i]) continue;
                hidden[i] = !show;
                r.forceRenderingOff = !show;
            }
        }

        /// <summary>Inside an interior volume that has no window or outer door in it.</summary>
        private bool IsSealed(Vector3 eye)
        {
            IReadOnlyList<InteriorVolume> volumes = InteriorVolume.Active;
            if (sealedVolume == null || sealedVolume.Length != volumes.Count)
            {
                sealedVolume = new bool[volumes.Count];
                for (int v = 0; v < volumes.Count; v++)
                {
                    Bounds b = volumes[v].WorldBounds;
                    b.Expand(0.6f);
                    bool open = false;
                    foreach (Portal p in panes) if (p.valid && b.Contains(p.centre)) open = true;
                    foreach (Portal p in doors) if (p.valid && b.Contains(p.centre)) open = true;
                    sealedVolume[v] = !open;
                }
            }
            bool inside = false;
            for (int v = 0; v < volumes.Count; v++)
            {
                if (!volumes[v].WorldBounds.Contains(eye)) continue;
                if (!sealedVolume[v]) return false;
                inside = true;
            }
            return inside;
        }

        private bool InAnyCone(Bounds b)
        {
            for (int k = 0; k < cones.Count; k++)
                if (GeometryUtility.TestPlanesAABB(cones[k], b)) return true;
            return false;
        }

        // ------------------------------------------------------------------ shadows

        private void ScanLamps()
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l == null || l.type == LightType.Directional || lampShadows.ContainsKey(l)) continue;
                if (l.shadows == LightShadows.None) continue;
                lampShadows[l] = l.shadows;
                lampOrder.Add(l);
            }
            lampOrder.RemoveAll(l => l == null);
        }

        private void BudgetShadows()
        {
            Vector3 eye = cam.transform.position;
            int space = SpaceOf(eye);
            lampOrder.Sort((a, b) => Score(a, eye, space).CompareTo(Score(b, eye, space)));
            int kept = 0;
            foreach (Light l in lampOrder)
            {
                if (l == null) continue;
                bool live = l.enabled && l.gameObject.activeInHierarchy;
                float reach = l.range + 4f;
                float d2 = (l.transform.position - eye).sqrMagnitude;
                // A lamp in another room only casts where the player cannot see; one in the same
                // space (or right by the camera, through a doorway) keeps its shadows.
                bool near = SpaceOf(l.transform.position) == space || d2 < 16f;
                bool keep = live && near && kept < shadowedLamps && d2 < reach * reach;
                if (keep) kept++;
                LightShadows want = keep ? lampShadows[l] : LightShadows.None;
                if (l.shadows != want) l.shadows = want;
            }
        }

        private static float Score(Light l, Vector3 eye, int space)
        {
            if (l == null) return float.MaxValue;
            float d = Vector3.Distance(l.transform.position, eye);
            return SpaceOf(l.transform.position) == space ? d : d + 1000f;
        }

        private static int SpaceOf(Vector3 point)
        {
            IReadOnlyList<InteriorVolume> volumes = InteriorVolume.Active;
            for (int i = 0; i < volumes.Count; i++)
                if (volumes[i].WorldBounds.Contains(point)) return i;
            return -1;
        }

        private void RestoreAll()
        {
            if (all != null)
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && hidden[i]) all[i].forceRenderingOff = false;
                    hidden[i] = false;
                }
            if (terrains != null)
                for (int i = 0; i < terrains.Length; i++)
                {
                    if (terrains[i] == null) continue;
                    terrains[i].drawTreesAndFoliage = true;
                    terrains[i].drawHeightmap = true;
                    terrains[i].treeDistance = terrainTreeDistance[i];
                    terrains[i].treeBillboardDistance = terrainBillboard[i];
                }
            terrainsShown = true;
            if (skyLights != null && sealedNow)
                foreach (Light l in skyLights) if (l != null) l.enabled = true;
            sealedNow = false;
            foreach (KeyValuePair<Light, LightShadows> pair in lampShadows)
                if (pair.Key != null) pair.Key.shadows = pair.Value;
            fogDistance = -1f;
            if (baseLodBias > 0f) QualitySettings.lodBias = baseLodBias;
        }

#if UNITY_EDITOR
        public void Configure(Renderer[] outside, Renderer[] outsideFar, Renderer[] panesOfGlass, Door[] doorsOut)
        {
            outdoor = outside;
            outdoorFar = outsideFar;
            windowPanes = panesOfGlass;
            outerDoors = doorsOut;
        }
#endif
    }
}
