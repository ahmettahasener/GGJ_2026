using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// A window pane that can be smashed in: the pane goes, shards fly into the room and skid
    /// across the floor, a few jagged teeth stay stuck in the frame, and the glass sound plays
    /// where it happened. Added at runtime to a window's "Glass" quad.
    /// </summary>
    public class BreakableGlass : MonoBehaviour
    {
        public bool IsBroken { get; private set; }

        /// <summary>Smashes the pane; <paramref name="inward"/> points into the room.</summary>
        public void Break(Vector3 inward)
        {
            if (IsBroken) return;
            IsBroken = true;
            var paneRenderer = GetComponent<MeshRenderer>();
            Material glass = paneRenderer != null ? paneRenderer.sharedMaterial : null;
            if (paneRenderer != null) paneRenderer.enabled = false;
            foreach (Collider c in GetComponents<Collider>()) c.enabled = false;

            Vector3 size = transform.lossyScale;
            Vector3 right = transform.right * size.x * 0.5f;
            Vector3 up = transform.up * size.y * 0.5f;
            Vector3 centre = transform.position;
            inward.y = 0f;
            inward.Normalize();

            // Teeth left in the frame: thin triangles along the edges.
            for (int i = 0; i < 7; i++)
            {
                float along = Random.Range(-0.9f, 0.9f);
                bool vertical = i % 2 == 0;
                Vector3 edge = vertical
                    ? centre + right * (i % 4 == 0 ? -1f : 1f) + up * along
                    : centre + up * (i % 4 == 1 ? -1f : 1f) + right * along;
                Vector3 towardsCentre = (centre - edge).normalized;
                MakeShard(edge, towardsCentre * Random.Range(0.12f, 0.3f), Random.Range(0.06f, 0.14f), glass, false, inward);
            }
            // Shards thrown in.
            for (int i = 0; i < 16; i++)
            {
                Vector3 at = centre + right * Random.Range(-0.8f, 0.8f) + up * Random.Range(-0.8f, 0.8f);
                MakeShard(at, Random.onUnitSphere * Random.Range(0.06f, 0.14f), Random.Range(0.05f, 0.12f), glass, true, inward);
            }

            var director = Scenario.Scares.ScareDirector.Instance;
            if (director != null)
            {
                director.SoundAt(Scenario.Scares.ScareSound.GlassBreak, centre, 1f, 90f);
                if (director.Audio != null)
                {
                    AudioClip fall = director.Audio.LibraryClip(l => l.glassFall);
                    if (fall != null)
                    {
                        var go = new GameObject("GlassFall");
                        go.transform.position = centre + inward * 0.6f - Vector3.up * 0.8f;
                        var source = go.AddComponent<AudioSource>();
                        source.clip = fall;
                        source.volume = 0.8f;
                        Atmosphere.AudioOcclusion.Attach(source, 3f, 50f);
                        source.PlayDelayed(0.25f);
                        Destroy(go, fall.length + 0.6f);
                    }
                }
            }
        }

        private void MakeShard(Vector3 at, Vector3 spanA, float width, Material glass, bool flying, Vector3 inward)
        {
            var go = new GameObject("Shard");
            go.transform.SetParent(transform.parent, true);
            go.transform.position = at;
            var mesh = new Mesh();
            Vector3 spanB = Vector3.Cross(spanA.normalized, transform.forward) * width;
            mesh.vertices = new[] { Vector3.zero, spanA, spanA * 0.4f + spanB };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 1 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = glass;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!flying) return;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.08f, 0.08f, 0.01f);
            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.05f;
            body.linearVelocity = inward * Random.Range(2.5f, 5.5f) + Vector3.up * Random.Range(0f, 1.5f) + Random.insideUnitSphere * 1.2f;
            body.angularVelocity = Random.insideUnitSphere * 18f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Destroy(body, 6f);
        }
    }
}
