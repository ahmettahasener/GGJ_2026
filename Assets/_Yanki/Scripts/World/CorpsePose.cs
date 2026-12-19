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

        private static readonly int SnowAmountId = Shader.PropertyToID("_SnowAmount");
        private static readonly int BloodAmountId = Shader.PropertyToID("_BloodAmount");
        private static readonly int BloodCenterId = Shader.PropertyToID("_BloodCenter");
        private static readonly int BloodRadiusId = Shader.PropertyToID("_BloodRadius");

        private Animator animator;
        private bool applied;
        private MaterialPropertyBlock block;
        private readonly System.Collections.Generic.List<(Transform bone, Vector3 position, Quaternion rotation)> faceRest =
            new System.Collections.Generic.List<(Transform, Vector3, Quaternion)>();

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
            DeadFace(head);
            SetAlive(false);
            applied = true;
        }

        /// <summary>
        /// Blood over the throat and chest (someone killed, not just fallen). Call after Apply.
        /// </summary>
        public void Bloody(float amount)
        {
            if (animator == null) animator = GetComponent<Animator>();
            Transform neck = animator != null ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            Transform chest = animator != null ? animator.GetBoneTransform(HumanBodyBones.UpperChest) : null;
            if (chest == null && animator != null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            // The throat, a little down towards the chest.
            Vector3 woundWorld = neck != null ? (chest != null ? Vector3.Lerp(neck.position, chest.position, 0.35f) : neck.position) : transform.position + transform.up * 1.4f;
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (!(r is SkinnedMeshRenderer)) continue;
                // Skinned vertices are in the root bone's space.
                Transform space = r is SkinnedMeshRenderer smr && smr.rootBone != null ? smr.rootBone : r.transform;
                Vector3 wound = space.InverseTransformPoint(woundWorld);
                block ??= new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                block.SetFloat(BloodAmountId, amount);
                block.SetVector(BloodCenterId, wound);
                block.SetFloat(BloodRadiusId, 0.2f / Mathf.Max(0.01f, space.lossyScale.x));
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// The face of someone dead (Rocketbox facial rig, where present): lids almost shut with a
        /// sliver of eye under them, the jaw hanging slack. The head bone's local -X points up.
        /// </summary>
        private void DeadFace(Transform head)
        {
            faceRest.Clear();
            if (head == null) return;
            void Move(string bone, Vector3 offset, float jawDegrees = 0f)
            {
                Transform t = head.Find(bone);
                if (t == null) return;
                faceRest.Add((t, t.localPosition, t.localRotation));
                t.localPosition += offset;
                if (jawDegrees != 0f) t.localRotation *= Quaternion.Euler(0f, 0f, -jawDegrees);
            }
            Move("Bip01 LEyeBlinkTop", new Vector3(0.0115f, 0f, 0f));
            Move("Bip01 REyeBlinkTop", new Vector3(0.0115f, 0f, 0f));
            Move("Bip01 LEyeBlinkBottom", new Vector3(-0.0015f, 0f, 0f));
            Move("Bip01 REyeBlinkBottom", new Vector3(-0.0015f, 0f, 0f));
            Move("Bip01 MJaw", Vector3.zero, 10f);
            // Brows fall slack.
            Move("Bip01 LInnerEyebrow", new Vector3(0.002f, 0f, 0f));
            Move("Bip01 RInnerEyebrow", new Vector3(0.002f, 0f, 0f));
        }

        /// <summary>
        /// The living extras off: no breath, no gaze, and no snow settling on the up-facing side
        /// (lying on its back the whole front faces the sky and turned white).
        /// </summary>
        private void SetAlive(bool alive)
        {
            foreach (BreathVapor breath in GetComponentsInChildren<BreathVapor>(true))
            {
                breath.enabled = alive;
                var ps = breath.GetComponent<ParticleSystem>();
                if (!alive && ps != null) ps.Clear();
            }
            foreach (LookAtPlayer look in GetComponentsInChildren<LookAtPlayer>(true)) look.enabled = alive;
            block ??= new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                // Clothes and hat as well as the body (not the breath particles).
                if (r is ParticleSystemRenderer || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(SnowAmountId)) continue;
                if (alive)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                r.GetPropertyBlock(block);
                block.SetFloat(SnowAmountId, 0f);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>Hands the skeleton back to the animator (for a character reused alive).</summary>
        public void Restore()
        {
            if (!applied) return;
            foreach (var rest in faceRest)
            {
                if (rest.bone == null) continue;
                rest.bone.localPosition = rest.position;
                rest.bone.localRotation = rest.rotation;
            }
            faceRest.Clear();
            SetAlive(true);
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
