using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// Lays a humanoid character out as a body: the animator stops and the limbs are aimed into a
    /// slack, asymmetric pose (one arm flung out, one across the belly, a knee fallen sideways, the
    /// head turned) instead of a stiff standing pose tipped over. Works from a T-pose or any idle.
    /// Call <see cref="Apply"/> while the character still stands at its spot; then lay the root
    /// down (rotate -90 degrees about its local x so it lies on its back).
    /// </summary>
    public class CorpsePose : MonoBehaviour
    {
        [SerializeField] private int variant;

        private Animator animator;
        private bool applied;

        public bool IsApplied => applied;

        public void Apply()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return;
            animator.enabled = false;

            Transform root = transform;
            bool mirror = (variant & 1) == 1;
            float m = mirror ? -1f : 1f;
            Vector3 Dir(float x, float y, float z) => root.TransformDirection(new Vector3(x * m, y, z).normalized);

            HumanBodyBones leftArm = mirror ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm;
            HumanBodyBones leftFore = mirror ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm;
            HumanBodyBones leftHand = mirror ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;
            HumanBodyBones rightArm = mirror ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
            HumanBodyBones rightFore = mirror ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
            HumanBodyBones rightHand = mirror ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
            HumanBodyBones leftThigh = mirror ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg;
            HumanBodyBones leftShin = mirror ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg;
            HumanBodyBones leftFoot = mirror ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot;
            HumanBodyBones rightThigh = mirror ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg;
            HumanBodyBones rightShin = mirror ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg;
            HumanBodyBones rightFoot = mirror ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;

            // Standing frame: x = character's right, y = up, z = facing (up to the sky once laid down).
            Aim(leftArm, leftFore, Dir(-0.78f, -0.5f, 0.12f));      // flung out
            Aim(leftFore, leftHand, Dir(-0.75f, -0.05f, 0.45f));     // palm turned up
            Aim(rightArm, rightFore, Dir(0.28f, -0.95f, 0.18f));     // along the side
            Aim(rightFore, rightHand, Dir(-0.45f, 0.3f, 0.85f));     // across the belly
            Aim(leftThigh, leftShin, Dir(-0.16f, -0.98f, 0.02f));
            Aim(leftShin, leftFoot, Dir(-0.2f, -0.97f, -0.05f));
            Aim(rightThigh, rightShin, Dir(0.48f, -0.78f, 0.38f));   // knee fallen out
            Aim(rightShin, rightFoot, Dir(0.12f, -0.88f, -0.45f));

            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
                head.rotation = Quaternion.AngleAxis(38f * m, root.up) * Quaternion.AngleAxis(-12f * m, root.forward) * head.rotation;
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest != null) chest.rotation = Quaternion.AngleAxis(-8f * m, root.up) * chest.rotation;
            applied = true;
        }

        /// <summary>Hands the skeleton back to the animator (for a character reused alive).</summary>
        public void Restore()
        {
            if (!applied) return;
            if (animator == null) animator = GetComponent<Animator>();
            if (animator != null)
            {
                animator.enabled = true;
                animator.Rebind();
            }
            applied = false;
        }

        private void Aim(HumanBodyBones bone, HumanBodyBones child, Vector3 direction)
        {
            Transform b = animator.GetBoneTransform(bone);
            Transform c = animator.GetBoneTransform(child);
            if (b == null || c == null) return;
            Vector3 current = c.position - b.position;
            if (current.sqrMagnitude < 1e-6f) return;
            b.rotation = Quaternion.FromToRotation(current, direction) * b.rotation;
        }

#if UNITY_EDITOR
        public void Configure(int poseVariant) => variant = poseVariant;
#endif
    }
}
