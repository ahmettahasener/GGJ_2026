using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// Turns a humanoid character into a physics ragdoll at runtime (no prefab setup needed):
    /// rigidbodies, colliders and character joints on the main bones, the animator off. Used for
    /// bodies that fall (out of the wardrobe), so the arms and legs drop with weight instead of
    /// staying in a pose. Once it has settled the bones are frozen, so the player cannot kick it.
    /// </summary>
    public static class Ragdoll
    {
        private struct Part
        {
            public HumanBodyBones bone, child, parent;
            public float radius, mass;
            public bool sphere, box;
            public Vector2 twist, swing;
        }

        private static readonly Part[] Parts =
        {
            new Part { bone = HumanBodyBones.Hips, child = HumanBodyBones.Spine, parent = HumanBodyBones.LastBone, radius = 0.15f, mass = 12f, box = true },
            new Part { bone = HumanBodyBones.Chest, child = HumanBodyBones.Neck, parent = HumanBodyBones.Hips, radius = 0.16f, mass = 14f, box = true, twist = new Vector2(-15f, 15f), swing = new Vector2(20f, 10f) },
            new Part { bone = HumanBodyBones.Head, child = HumanBodyBones.LastBone, parent = HumanBodyBones.Chest, radius = 0.11f, mass = 5f, sphere = true, twist = new Vector2(-30f, 30f), swing = new Vector2(35f, 25f) },
            new Part { bone = HumanBodyBones.LeftUpperArm, child = HumanBodyBones.LeftLowerArm, parent = HumanBodyBones.Chest, radius = 0.05f, mass = 2.5f, twist = new Vector2(-60f, 60f), swing = new Vector2(80f, 40f) },
            new Part { bone = HumanBodyBones.LeftLowerArm, child = HumanBodyBones.LeftHand, parent = HumanBodyBones.LeftUpperArm, radius = 0.045f, mass = 2f, twist = new Vector2(-100f, 0f), swing = new Vector2(10f, 10f) },
            new Part { bone = HumanBodyBones.RightUpperArm, child = HumanBodyBones.RightLowerArm, parent = HumanBodyBones.Chest, radius = 0.05f, mass = 2.5f, twist = new Vector2(-60f, 60f), swing = new Vector2(80f, 40f) },
            new Part { bone = HumanBodyBones.RightLowerArm, child = HumanBodyBones.RightHand, parent = HumanBodyBones.RightUpperArm, radius = 0.045f, mass = 2f, twist = new Vector2(-100f, 0f), swing = new Vector2(10f, 10f) },
            new Part { bone = HumanBodyBones.LeftUpperLeg, child = HumanBodyBones.LeftLowerLeg, parent = HumanBodyBones.Hips, radius = 0.075f, mass = 7f, twist = new Vector2(-20f, 70f), swing = new Vector2(30f, 20f) },
            new Part { bone = HumanBodyBones.LeftLowerLeg, child = HumanBodyBones.LeftFoot, parent = HumanBodyBones.LeftUpperLeg, radius = 0.055f, mass = 4f, twist = new Vector2(-90f, 0f), swing = new Vector2(5f, 5f) },
            new Part { bone = HumanBodyBones.RightUpperLeg, child = HumanBodyBones.RightLowerLeg, parent = HumanBodyBones.Hips, radius = 0.075f, mass = 7f, twist = new Vector2(-20f, 70f), swing = new Vector2(30f, 20f) },
            new Part { bone = HumanBodyBones.RightLowerLeg, child = HumanBodyBones.RightFoot, parent = HumanBodyBones.RightUpperLeg, radius = 0.055f, mass = 4f, twist = new Vector2(-90f, 0f), swing = new Vector2(5f, 5f) },
        };

        /// <summary>Makes the body limp and pushes it (world-space impulse at the chest). Returns the chest body.</summary>
        public static Rigidbody Drop(GameObject body, Vector3 push)
        {
            var animator = body.GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return null;
            animator.enabled = false;
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            foreach (Collider c in body.GetComponents<Collider>()) c.enabled = false;

            var made = new Dictionary<HumanBodyBones, Rigidbody>();
            foreach (Part p in Parts)
            {
                Transform t = animator.GetBoneTransform(p.bone);
                if (t == null && p.bone == HumanBodyBones.Chest) t = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (t == null) continue;
                Transform end = p.child != HumanBodyBones.LastBone ? animator.GetBoneTransform(p.child) : null;
                Vector3 endWorld = end != null ? end.position : t.position + t.up * p.radius * 2f;
                if (p.bone == HumanBodyBones.Hips) endWorld = Vector3.Lerp(t.position, endWorld, 1f);

                Collider col;
                Vector3 localEnd = t.InverseTransformPoint(endWorld);
                if (p.sphere)
                {
                    var s = t.gameObject.AddComponent<SphereCollider>();
                    s.radius = p.radius / Mathf.Max(0.0001f, t.lossyScale.x);
                    s.center = t.InverseTransformPoint(t.position + Vector3.up * p.radius * 0.6f);
                    col = s;
                }
                else if (p.box)
                {
                    var b = t.gameObject.AddComponent<BoxCollider>();
                    b.center = localEnd * 0.5f;
                    float r = p.radius / Mathf.Max(0.0001f, t.lossyScale.x);
                    Vector3 size = new Vector3(r * 2f, r * 2f, r * 1.4f);
                    int axis = LongAxis(localEnd);
                    size[axis] = Mathf.Max(Mathf.Abs(localEnd[axis]), r);
                    b.size = size;
                    col = b;
                }
                else
                {
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    int axis = LongAxis(localEnd);
                    c.direction = axis;
                    c.center = localEnd * 0.5f;
                    c.radius = p.radius / Mathf.Max(0.0001f, t.lossyScale.x);
                    c.height = localEnd.magnitude + c.radius;
                    col = c;
                }
                col.enabled = true;

                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = p.mass;
                rb.linearDamping = 0.15f;
                rb.angularDamping = 0.9f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                made[p.bone] = rb;

                if (p.parent != HumanBodyBones.LastBone && made.TryGetValue(p.parent, out Rigidbody parentBody))
                {
                    var j = t.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = parentBody;
                    j.axis = Vector3.right;
                    j.swingAxis = Vector3.forward;
                    j.lowTwistLimit = new SoftJointLimit { limit = p.twist.x };
                    j.highTwistLimit = new SoftJointLimit { limit = p.twist.y };
                    j.swing1Limit = new SoftJointLimit { limit = p.swing.x };
                    j.swing2Limit = new SoftJointLimit { limit = p.swing.y };
                    j.enablePreprocessing = false;
                    j.enableProjection = true;
                }
            }

            // Limbs of one body never push each other apart.
            var cols = body.GetComponentsInChildren<Collider>();
            foreach (Collider a in cols)
                foreach (Collider b in cols)
                    if (a != b && a.attachedRigidbody != null && b.attachedRigidbody != null) Physics.IgnoreCollision(a, b);

            made.TryGetValue(HumanBodyBones.Chest, out Rigidbody chest);
            if (chest != null) chest.AddForce(push, ForceMode.Impulse);
            return chest;
        }

        /// <summary>Waits for the body to lie still (or a few seconds), then freezes the bones where they are.</summary>
        public static IEnumerator SettleAndFreeze(GameObject body, float maxSeconds = 5f)
        {
            var bodies = body.GetComponentsInChildren<Rigidbody>();
            yield return new WaitForSeconds(1.2f);
            for (float t = 1.2f; t < maxSeconds; t += 0.25f)
            {
                bool still = true;
                foreach (Rigidbody rb in bodies) if (rb != null && rb.linearVelocity.sqrMagnitude > 0.01f) { still = false; break; }
                if (still) break;
                yield return new WaitForSeconds(0.25f);
            }
            foreach (Rigidbody rb in bodies) if (rb != null) rb.isKinematic = true;
        }

        private static int LongAxis(Vector3 v)
        {
            Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            return a.x > a.y && a.x > a.z ? 0 : a.y > a.z ? 1 : 2;
        }
    }
}
