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
            SetHumanoidAgentRadius(0.25f, 0.5f);
            surface.BuildNavMesh();
            if (surface.navMeshData != null)
            {
                string path = GeneratedFolder + "/Yanki_TowerNavMesh.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(surface.navMeshData, path);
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
