using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// What is left after the roof: a severed limb cut from the victim's own body (a copy of the
    /// skinned model with everything but the limb collapsed away, so it wears their sleeve and
    /// their skin), blood round it, and a drag trail over the parapet, down to the yard and away
    /// across the snow to the trees, widening where the body was put down and taken up again.
    /// </summary>
    public static class RoofGore
    {
        /// <summary>
        /// Leaves one forearm-and-hand of <paramref name="body"/> lying at <paramref name="at"/>
        /// (pointing along <paramref name="along"/>), in a pool of blood. Returns the new object.
        /// </summary>
        public static GameObject SeveredLimb(GameObject body, Vector3 at, Vector3 along, bool left = true)
        {
            if (body == null) return null;
            Animator source = body.GetComponent<Animator>();
            if (source == null || !source.isHuman) return null;

            bool wasActive = body.activeSelf;
            GameObject copy = Object.Instantiate(body);
            body.SetActive(wasActive);
            copy.name = "SeveredLimb";
            copy.SetActive(true);
            foreach (Behaviour b in copy.GetComponentsInChildren<Behaviour>(true))
                if (!(b is Animator)) b.enabled = false;
            foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            // Scripts first, at once (the resident brain requires the agent), then the agent.
            foreach (MonoBehaviour m in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(m);
            var agent = copy.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) Object.DestroyImmediate(agent);

            Animator animator = copy.GetComponent<Animator>();
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform limb = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            animator.enabled = false;
            if (hips == null || limb == null)
            {
                Object.Destroy(copy);
                return null;
            }

            // The limb leaves the skeleton; everything still in it shrinks to nothing (the
            // elbow's blended skin pinches shut into a ragged stump).
            limb.SetParent(copy.transform, true);
            hips.localScale = Vector3.zero;
            foreach (SkinnedMeshRenderer r in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
            foreach (MeshRenderer r in copy.GetComponentsInChildren<MeshRenderer>(true))
                if (!r.transform.IsChildOf(limb)) r.enabled = false;

            // The elbow a little bent, as it fell.
            Transform fore = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            if (fore != null) fore.localRotation *= Quaternion.Euler(0f, 0f, left ? -25f : 25f);

            // Lying on its side on the roof.
            along.y = 0f;
            if (along.sqrMagnitude < 0.01f) along = Vector3.forward;
            Vector3 down = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : at;
            limb.position = down + Vector3.up * 0.05f;
            limb.rotation = Quaternion.LookRotation(Vector3.up, along) * Quaternion.Euler(0f, 0f, 90f);
            // The bone's own axis runs along the arm; lay that axis along the ground.
            Transform hand = limb.childCount > 0 ? limb.GetChild(0) : null;
            if (hand != null)
            {
                Vector3 axis = (hand.position - limb.position).normalized;
                limb.rotation = Quaternion.FromToRotation(axis, along.normalized) * limb.rotation;
                limb.position = down + Vector3.up * 0.05f;
            }

            BloodSpray.Pool(down, along, 0.45f, 0.2f);
            BloodSpray.Pool(down - along * 0.3f + Vector3.Cross(Vector3.up, along) * 0.2f, -along, 0.3f, 0.2f);
            return copy;
        }

        /// <summary>
        /// Blood from the parapet down the wall to the ground below, then a drag trail on across
        /// the snow along <paramref name="away"/> for <paramref name="length"/> metres. Here and
        /// there it widens and pools (set down, picked up again).
        /// </summary>
        public static void DragTrail(Vector3 parapet, Vector3 away, float length)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) return;
            away.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, away);

            // Over the edge: smears on the parapet, then runs down the outer wall.
            BloodSpray.Pool(parapet - away * 0.4f, away, 0.35f, 0.1f);
            BloodSpray.Burst(parapet + away * 0.3f + Vector3.up * 0.2f, (away * 0.15f + Vector3.down).normalized, 40, 3f, 12f);

            // The ground below the drop.
            Vector3 start = parapet + away * 0.8f;
            if (!Physics.Raycast(start + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 40f, ~0, QueryTriggerInteraction.Ignore)) return;
            Vector3 p = ground.point;
            BloodSpray.Pool(p, away, 0.9f, 0.1f);

            // Across the yard: short elongated smears every ~0.7 m, slightly wandering, with a
            // wider patch every few metres.
            float wander = 0f;
            int seed = Mathf.RoundToInt(parapet.x * 31f + parapet.z * 17f);
            for (float d = 1.2f; d < length; d += 0.3f)
            {
                wander += Mathf.Sin(d * 0.37f + seed) * 0.12f;
                wander = Mathf.Clamp(wander, -1.6f, 1.6f);
                Vector3 at = p + away * d + side * wander;
                if (!Physics.Raycast(new Vector3(at.x, p.y + 6f, at.z), Vector3.down, out RaycastHit g, 14f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool patchHere = Mathf.Repeat(d + seed, 6.3f) < 0.3f;
                float radius = patchHere ? 0.55f : 0.13f + 0.05f * Mathf.PerlinNoise(d * 0.5f, seed);
                BloodSpray.Pool(g.point, away, radius, 0.1f);
                // Two thinner furrows either side: heels, or hands, dragged through the snow.
                if (!patchHere && Mathf.Repeat(d, 0.6f) < 0.3f)
                {
                    BloodSpray.Pool(g.point + side * 0.28f, away, 0.06f, 0.1f);
                    BloodSpray.Pool(g.point - side * 0.26f, away, 0.05f, 0.1f);
                }
            }
        }
    }
}
