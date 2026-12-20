using System.Collections.Generic;
using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// Blood thrown through the air that really stains what it hits: a burst of drops flies out
    /// (physics particles, stretched in flight), and wherever one lands a stain is laid on that
    /// surface (shader Yanki/BloodSurface, from Resources). On a wall the stain runs down over the
    /// following seconds; on the floor it stays a splat. <see cref="Pool"/> spreads a pool (from
    /// under a door). Runtime only: one short-lived object per burst.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class BloodSpray : MonoBehaviour
    {
        private const int MaxStainsPerBurst = 45;
        private static Shader surfaceShader;
        private static Material dropMaterial;
        private static Mesh quad;

        private ParticleSystem system;
        private readonly List<ParticleCollisionEvent> events = new List<ParticleCollisionEvent>();
        private int stains;

        /// <summary>Throws <paramref name="drops"/> drops from a point along a direction (metres a second).</summary>
        public static void Burst(Vector3 origin, Vector3 direction, int drops, float speed, float spreadDegrees = 24f)
        {
            EnsureAssets();
            var go = new GameObject("BloodBurst");
            go.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 2.5f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed * 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
            main.startColor = new Color(0.2f, 0.005f, 0.004f, 1f);
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = drops;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)drops, (short)drops, 3, 0.04f) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = spreadDegrees;
            shape.radius = 0.06f;

            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.High;
            collision.lifetimeLoss = 1f;
            collision.bounce = 0f;
            collision.sendCollisionMessages = true;
            collision.collidesWith = ~0;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f;
            renderer.lengthScale = 1.6f;
            renderer.sharedMaterial = dropMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            go.AddComponent<BloodSpray>();
            ps.Play();
            Destroy(go, 4f);
        }

        /// <summary>A pool spreading over the floor at a point, its front pushed along <paramref name="flow"/>.</summary>
        public static GameObject Pool(Vector3 at, Vector3 flow, float radius, float growSeconds)
        {
            EnsureAssets();
            if (!Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)) return null;
            Vector3 along = Vector3.ProjectOnPlane(flow, hit.normal);
            if (along.sqrMagnitude < 1e-4f) along = Vector3.forward;
            // The front can reach 1.8 radii along the flow.
            float w = radius * 2.4f, below = radius * 1.2f, above = radius * 2.2f;
            Material m = Stain(new Vector2(w, below + above), new Vector2(0.5f, below / (below + above)), radius, 0f, Vector2.up, 2f);
            m.SetFloat("_Grow", growSeconds);
            return Lay(hit, along.normalized, (above - below) * 0.5f, new Vector2(w, below + above), m, "BloodPool");
        }

        private void Awake() => system = GetComponent<ParticleSystem>();

        private void OnParticleCollision(GameObject other)
        {
            if (system == null || stains >= MaxStainsPerBurst) return;
            if (other.GetComponent<CharacterController>() != null) return;
            int count = system.GetCollisionEvents(other, events);
            for (int i = 0; i < count && stains < MaxStainsPerBurst; i++)
            {
                ParticleCollisionEvent e = events[i];
                Paint(e.intersection, e.normal, e.velocity, other.transform);
                stains++;
            }
        }

        private static void Paint(Vector3 point, Vector3 normal, Vector3 velocity, Transform parent)
        {
            float speed = velocity.magnitude;
            float r = Mathf.Clamp(0.025f + speed * 0.012f, 0.03f, 0.11f) * Random.Range(0.7f, 1.3f);
            var hit = new RaycastHit { point = point, normal = normal };
            if (normal.y > 0.6f)
            {
                // Floor: a splat stretched along the way it was going.
                Vector3 along = Vector3.ProjectOnPlane(velocity, normal);
                if (along.sqrMagnitude < 1e-4f) along = Random.onUnitSphere;
                float w = r * 3.4f, h = r * 4.6f;
                Material m = Stain(new Vector2(w, h), new Vector2(0.5f, 0.38f), r, 0f, Vector2.up, 0f);
                Lay(hit, Vector3.ProjectOnPlane(along, normal).normalized, h * 0.5f - h * 0.38f, new Vector2(w, h), m, "BloodSplat").transform.SetParent(parent, true);
            }
            else if (normal.y > -0.5f)
            {
                // Wall: a splat, then runs down to (at most) the floor.
                Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
                Vector3 right = Vector3.Cross(up, normal);
                Vector2 dir = new Vector2(Vector3.Dot(velocity, right), Vector3.Dot(velocity, up));
                if (dir.sqrMagnitude < 1e-4f) dir = Vector2.right;
                float drip = Random.Range(0.25f, 1.1f);
                if (Physics.Raycast(point + normal * 0.03f, Vector3.down, out RaycastHit floor, 3f, ~0, QueryTriggerInteraction.Ignore))
                    drip = Mathf.Min(drip, floor.distance - 0.02f);
                drip = Mathf.Max(0.05f, drip);
                float w = r * 3.4f, above = r * 2.2f, below = r * 1.6f + drip;
                Material m = Stain(new Vector2(w, above + below), new Vector2(0.5f, below / (above + below)), r, drip, dir.normalized, 1f);
                Lay(hit, up, (above - below) * 0.5f, new Vector2(w, above + below), m, "BloodRun").transform.SetParent(parent, true);
            }
        }

        private static Material Stain(Vector2 size, Vector2 centre, float radius, float drip, Vector2 dir, float kind)
        {
            var m = new Material(surfaceShader) { name = "M_BloodStain" };
            m.SetVector("_Size", size);
            m.SetVector("_Center", centre);
            m.SetFloat("_Radius", radius);
            m.SetFloat("_DripMax", drip);
            m.SetVector("_Dir", dir);
            m.SetFloat("_Start", Time.timeSinceLevelLoad);
            m.SetFloat("_Seed", Random.Range(1f, 500f));
            m.SetFloat("_Kind", kind);
            return m;
        }

        /// <summary>A quad on the surface: local +y along <paramref name="up"/>, shifted along it by <paramref name="shift"/>.</summary>
        private static GameObject Lay(RaycastHit hit, Vector3 up, float shift, Vector2 size, Material material, string name)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(hit.point + hit.normal * 0.004f + up * shift, Quaternion.LookRotation(-hit.normal, up));
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private static void EnsureAssets()
        {
            if (surfaceShader == null) surfaceShader = Resources.Load<Shader>("BloodSurface");
            if (dropMaterial == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s == null) s = Shader.Find("Sprites/Default");
                dropMaterial = new Material(s) { name = "M_BloodDrop" };
                dropMaterial.SetColor("_BaseColor", new Color(0.16f, 0.004f, 0.003f, 1f));
                dropMaterial.SetFloat("_Surface", 0f);
            }
            if (quad == null)
            {
                quad = new Mesh { name = "BloodStainQuad" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                quad.RecalculateNormals();
                quad.RecalculateBounds();
            }
        }
    }
}
