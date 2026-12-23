using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Living residents: a NavMesh over the tower, a walking brain with each guest's odd habit
    /// (npc_karakterleri.md), breath that steams in the cold, and the spots they wander to.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        /// <summary>The habit each guest can be caught at (the red herring that makes them look like the Echo).</summary>
        private static readonly Dictionary<string, string> GuestHabits = new Dictionary<string, string>
        {
            { "june", "bag" }, { "danny", "window" }, { "walt", "basement" },
            { "claire", "radio" }, { "benny", "bite" }, { "agnes", "axe" },
            { "marta", "window" }, { "hank", "axe" }, { "irene", "bag" }, { "owen", "radio" }
        };

        /// <summary>Story characters who walk but have no habit (they are never residents).</summary>
        private static readonly HashSet<string> Walkers = new HashSet<string> { "technician", "sheriff", "officerA", "officerB", "bigman" };

        private static void AddResidentLife(GameObject body, string id)
        {
            AddBreath(body);
            if (!GuestHabits.TryGetValue(id, out string habit))
            {
                if (!Walkers.Contains(id)) return;
                habit = null;
            }
            var agent = body.AddComponent<NavMeshAgent>();
            agent.radius = 0.28f;
            agent.height = 1.8f;
            agent.baseOffset = 0f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            body.AddComponent<ResidentBrain>().Configure(id, habit);
        }

        /// <summary>A small puff of steam from the mouth (suppressed at runtime when this is the Echo).</summary>
        private static void AddBreath(GameObject body)
        {
            var animator = body.GetComponent<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) return;
            var go = new GameObject("Breath");
            go.transform.SetParent(head, false);
            go.transform.position = head.position + body.transform.forward * 0.11f - Vector3.up * 0.06f;
            go.transform.rotation = Quaternion.LookRotation(body.transform.forward + Vector3.down * 0.25f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
            main.startColor = new Color(0.92f, 0.94f, 0.97f, 0.22f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.02f;
            main.maxParticles = 40;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.01f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3f);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/JMO Assets/Cartoon FX Remaster/CFXR Assets/Graphics/cfxr smoke cloud x4 ab blurred.mat");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.AddComponent<BreathVapor>();
        }

        private static void AddResidentSpots(GuestCast cast, Transform spots, float gf)
        {
            cast.AddSpot("stove_stand", Spot(spots, "stove_stand", new Vector3(-6.0f, gf, -0.6f), -90f));
            cast.AddSpot("guest_window", Spot(spots, "guest_window", new Vector3(-1.5f, gf, -5.35f), 180f));
            cast.AddSpot("entrance_inside", Spot(spots, "entrance_inside", new Vector3(EntranceX, gf, -5.0f), 180f));
            cast.AddSpot("radio_desk_stand", Spot(spots, "radio_desk_stand", new Vector3(4.9f, gf, 10.1f), 0f));
            cast.AddSpot("basement_stair", Spot(spots, "basement_stair", new Vector3(-1.5f, BasementFloor, 3.0f), 90f));
            // Windows to look out of, and the radio room (only while its door stands open).
            cast.AddSpot("guest_window_west", Spot(spots, "guest_window_west", new Vector3(-7.4f, gf, -2.6f), 270f));
            cast.AddSpot("small_window", Spot(spots, "small_window", new Vector3(-7.4f, gf, 3.3f), 270f));
            cast.AddSpot("radio_window_west", Spot(spots, "radio_window_west", new Vector3(2.55f, gf, 8.75f), 270f));
            cast.AddSpot("radio_window_east", Spot(spots, "radio_window_east", new Vector3(7.45f, gf, 8.75f), 90f));
            cast.AddSpot("radio_watch", Spot(spots, "radio_watch", new Vector3(5.4f, gf, 9.45f), -25f));
            // Other places to sit during the day (the sofas between the south windows and the rocking
            // chair), so people move about the room without standing in the way or staring at the
            // stove. Not the table chairs: they are pushed in too close to sit on without the legs
            // going through the table.
            cast.AddSpot("seat_sofa0", Spot(spots, "seat_sofa0", new Vector3(-2.6f, gf, -5.3f), 0f), true);
            cast.AddSpot("seat_sofa1", Spot(spots, "seat_sofa1", new Vector3(0.1f, gf, -5.3f), 0f), true);
            cast.AddSpot("seat_sofa2", Spot(spots, "seat_sofa2", new Vector3(0.9f, gf, -5.3f), 0f), true);
            cast.AddSpot("seat_rocking", Spot(spots, "seat_rocking", new Vector3(-4.33f, gf, -4.56f), 25f), true);
            // Where someone gone missing is found: the fuse room's chair (facing the fuse box wall),
            // the edge of the small room's bed (facing the wall).
            cast.AddSpot("seat_fusechair", Spot(spots, "seat_fusechair", new Vector3(-2.95f, BasementFloor, 1.2f), -90f), true);
            cast.AddSpot("seat_smallbed", Spot(spots, "seat_smallbed", new Vector3(-7.08f, gf, 4.6f), 90f), true);
        }

        /// <summary>
        /// One walkable surface for the tower, the porch steps, the yard and the near forest, so
        /// people walk the same ground the player does: down the steps, out through the gaps in the
        /// fence, between the trunks. Doors are left out (residents open them as they pass), the
        /// player's invisible boundary is left out (it holds the player, nobody else), fences are
        /// carved as not-walkable strips (posts alone would let paths slip between them).
        /// </summary>
        private static void BakeTowerNavMesh()
        {
            var go = new GameObject("TowerNavMesh");
            go.transform.SetParent(levelRoot, false);
            var surface = go.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 9f, -2f);
            surface.size = new Vector3(140f, 42f, 140f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideTileSize = true;
            surface.tileSize = 128;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.09f;
            Transform boundary = levelRoot.Find("Yard/Boundary");
            if (boundary == null)
            {
                GameObject found = GameObject.Find("Boundary");
                boundary = found != null ? found.transform : null;
            }
            if (boundary != null)
                foreach (Collider wall in boundary.GetComponentsInChildren<Collider>(true))
                    wall.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            foreach (Door door in Object.FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var modifier = door.gameObject.AddComponent<NavMeshModifier>();
                modifier.ignoreFromBuild = true;
            }
            // Story zones and interior volumes are triggers, not floors or walls.
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!c.isTrigger || c.GetComponent<NavMeshModifier>() != null) continue;
                c.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            }
            KeepFurnitureOffTheNavMesh();
            AddClimbBlockers();
            SetHumanoidAgentRadius(0.25f, 0.5f);
            surface.BuildNavMesh();
            if (surface.navMeshData != null)
            {
                string path = GeneratedFolder + "/Yanki_TowerNavMesh.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(surface.navMeshData, path);
            }
        }

        // Floors and steps (walked on); everything else in the tower is something to walk round.
        private static readonly string[] WalkableNames = { "Flight", "Landing", "Step", "Slab", "Floor", "Porch", "Ramp", "Ground", "Terrain" };

        /// <summary>
        /// With a 0.5 m climb the NavMesh ran over the chairs, the crates, the wood box and the
        /// suitcases, and people walked across them. Every solid piece of furniture in and round
        /// the tower is marked not walkable, so its footprint is a hole people go round.
        /// </summary>
        private static void KeepFurnitureOffTheNavMesh()
        {
            int notWalkable = NavMesh.GetAreaFromName("Not Walkable");
            if (notWalkable < 0) notWalkable = 1;
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.isTrigger || c.GetComponentInParent<NavMeshModifier>() != null) continue;
                if (c.GetComponentInParent<Animator>() != null) continue;
                Bounds b = c.bounds;
                if (Mathf.Abs(b.center.x) > 10f || b.center.z < -9f || b.center.z > 14f) continue;
                // Floors: thin or big. Steps and landings: by name.
                if (b.size.y <= 0.22f || Mathf.Max(b.size.x, b.size.z) > 3f) continue;
                string name = c.name;
                bool walkable = false;
                foreach (string w in WalkableNames)
                    if (name.Contains(w)) walkable = true;
                if (walkable) continue;
                var modifier = c.gameObject.AddComponent<NavMeshModifier>();
                modifier.applyToChildren = false;
                modifier.overrideArea = true;
                modifier.area = notWalkable;
            }
        }

        /// <summary>
        /// Chairs and the stair rails: low enough (or sloped enough, the rails along the basement
        /// flights) that the player's capsule rode up onto them. Each gets a tall invisible wall
        /// round it (60 cm over the top), on Ignore Raycast so looking at things goes through it.
        /// </summary>
        private static void AddClimbBlockers()
        {
            var targets = new List<Collider>();
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.isTrigger) continue;
                string parent = c.transform.parent != null ? c.transform.parent.name : "";
                bool chair = c.name == "Chair" || c.name == "FuseChair";
                bool rail = parent == "StairRailing" || (parent == "Stairs" && c.name.StartsWith("Rail"));
                if (chair || rail) targets.Add(c);
            }
            foreach (Collider c in targets)
            {
                Bounds b = c.bounds;
                var go = new GameObject("NoClimb");
                go.transform.SetParent(c.transform, true);
                go.layer = 2; // Ignore Raycast
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;
                go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, c.transform.lossyScale.x), 1f / Mathf.Max(0.0001f, c.transform.lossyScale.y), 1f / Mathf.Max(0.0001f, c.transform.lossyScale.z));
                var box = go.AddComponent<BoxCollider>();
                // Well over a step, still under eye lines (people looking across the room).
                float top = b.max.y + 0.6f;
                float bottom = b.min.y + 0.05f;
                // World-aligned (the parent may be turned): undo the parent's rotation.
                go.transform.rotation = Quaternion.identity;
                box.center = go.transform.InverseTransformPoint(new Vector3(b.center.x, (top + bottom) * 0.5f, b.center.z));
                Vector3 size = new Vector3(Mathf.Max(b.size.x, 0.06f), top - bottom, Mathf.Max(b.size.z, 0.06f));
                box.size = new Vector3(size.x / go.transform.lossyScale.x, size.y / go.transform.lossyScale.y, size.z / go.transform.lossyScale.z);
                go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            }
        }

        /// <summary>The default 0.5 m radius closes the tower's narrow doorways and corridor.</summary>
        private static void SetHumanoidAgentRadius(float radius, float climb)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty agent = so.FindProperty("m_Settings.Array.data[0]");
            if (agent == null) return;
            agent.FindPropertyRelative("agentRadius").floatValue = radius;
            agent.FindPropertyRelative("agentClimb").floatValue = climb;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
