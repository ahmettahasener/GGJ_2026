using UnityEngine;

namespace Yanki.Scenario
{
    /// <summary>
    /// Keeps a seated humanoid driving:
    /// - pelvis settled on the seat cushion (the sitting clip is a chair pose, so the root is moved
    ///   once so the hips land on <see cref="seatPoint"/>);
    /// - both hands on the steering wheel rim at ten and two, fingers curled around it;
    /// - feet on the floor/pedals;
    /// - eyes on the road with only a small, slow head drift.
    /// Needs "IK Pass" on the Animator's base layer. Points are in the parent's local space
    /// (the car body), so the pose rides along with the body shake.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class DriverPose : MonoBehaviour
    {
        [Header("Seat")]
        [Tooltip("Where the pelvis (hips bone) should rest, in the parent's local space.")]
        [SerializeField] private Vector3 seatPoint = new Vector3(-0.45f, 1.02f, 0.5f);
        [SerializeField] private bool fitToSeat = true;
        [Tooltip("Removes the sideways lean of the sitting clip (0 = as animated, 1 = square to the seat).")]
        [SerializeField, Range(0f, 1f)] private float uprightBody = 1f;

        [Header("Hands")]
        [SerializeField] private Transform steeringWheel;
        [Tooltip("Rim radius of the steering wheel (the wheel's axis is its local +Y, top of the rim is local +Z).")]
        [SerializeField] private float rimRadius = 0.185f;
        [Tooltip("Grip angle from the top of the rim (60 = ten and two).")]
        [SerializeField] private float gripAngle = 60f;
        [SerializeField, Range(0f, 1f)] private float handWeight = 1f;
        [Tooltip("Wrist offset from the rim: x = towards the driver along the wheel axis, y = outwards from the centre.")]
        [SerializeField] private Vector2 wristOffset = new Vector2(0.065f, 0.03f);
        [Tooltip("Finger curl in degrees per joint (proximal, intermediate, distal).")]
        [SerializeField] private Vector3 fingerCurl = new Vector3(55f, 70f, 45f);
        [SerializeField] private float thumbCurl = 25f;
        [Tooltip("Flip if the fingers bend backwards on this rig.")]
        [SerializeField] private float curlSign = 1f;

        [Header("Feet (parent local space)")]
        [SerializeField] private Vector3 leftFoot = new Vector3(-0.58f, 0.72f, 1.12f);
        [SerializeField] private Vector3 rightFoot = new Vector3(-0.33f, 0.74f, 1.18f);
        [SerializeField, Range(0f, 1f)] private float footWeight = 0.85f;

        [Header("Gaze")]
        [SerializeField] private float lookDistance = 25f;
        [Tooltip("Maximum head drift in degrees (yaw, pitch).")]
        [SerializeField] private Vector2 headDrift = new Vector2(5f, 2f);
        [SerializeField] private float driftSpeed = 0.1f;
        [Tooltip("Set by the intro while the sheriff talks to the passenger: turns the head a little to the right.")]
        [Range(0f, 1f)] public float glanceAtPassenger;

        private static readonly HumanBodyBones[][] LeftFingers =
        {
            new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
            new[] { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
            new[] { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
            new[] { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
        };

        private static readonly HumanBodyBones[][] RightFingers =
        {
            new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
            new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
            new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
        };

        /// <summary>
        /// Per-hand calibration. Humanoid IK rotations use the avatar's normalised hand frame, which
        /// differs per rig; instead of guessing it, the first frame leaves the hand rotation to the
        /// animation, measures where the fingers actually point, and derives the conversion.
        /// </summary>
        private struct HandState
        {
            public bool probing, ready;
            public Quaternion probeGoal;
            public Quaternion boneToGoal;
            public Vector3 rim;
        }

        private Animator animator;
        private float seed;
        private bool seated;
        private HandState leftHand, rightHand;

        public Transform SteeringWheel => steeringWheel;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            seed = Random.value * 100f;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null) return;

            // The sitting clip slumps sideways; a driver sits square to the wheel.
            if (uprightBody > 0f)
            {
                Vector3 forward = transform.forward;
                Vector3 bodyUp = Vector3.ProjectOnPlane(animator.bodyRotation * Vector3.up, forward);
                Vector3 seatUp = Vector3.ProjectOnPlane(transform.up, forward);
                Quaternion fix = Quaternion.FromToRotation(bodyUp, seatUp);
                animator.bodyRotation = Quaternion.Slerp(Quaternion.identity, fix, uprightBody) * animator.bodyRotation;
            }

            if (steeringWheel != null)
            {
                Grip(AvatarIKGoal.LeftHand, -1f, ref leftHand);
                Grip(AvatarIKGoal.RightHand, 1f, ref rightHand);
            }

            Transform parent = transform.parent;
            if (parent != null)
            {
                SetFoot(AvatarIKGoal.LeftFoot, parent.TransformPoint(leftFoot));
                SetFoot(AvatarIKGoal.RightFoot, parent.TransformPoint(rightFoot));
            }

            float t = Time.time * driftSpeed;
            float yaw = (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f * headDrift.x + glanceAtPassenger * 30f;
            float pitch = (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f * headDrift.y;
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Vector3 eye = head != null ? head.position : transform.position + Vector3.up * 1.2f;
            Vector3 dir = transform.rotation * Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
            animator.SetLookAtWeight(1f, 0.05f, 0.85f, 1f, 0.7f);
            animator.SetLookAtPosition(eye + dir * lookDistance);
        }

        private void LateUpdate()
        {
            if (animator == null) return;
            if (fitToSeat && !seated) FitToSeat();
            if (steeringWheel != null)
            {
                Calibrate(LeftFingers, HumanBodyBones.LeftHand, ref leftHand);
                Calibrate(RightFingers, HumanBodyBones.RightHand, ref rightHand);
                CurlFingers(LeftFingers, HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal, leftHand.rim);
                CurlFingers(RightFingers, HumanBodyBones.RightHand, HumanBodyBones.RightThumbProximal, rightHand.rim);
            }
        }

        /// <summary>Moves the root once so the animated pelvis sits on the seat point.</summary>
        public void FitToSeat()
        {
            if (animator == null) animator = GetComponent<Animator>();
            Transform hips = animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            Transform parent = transform.parent;
            if (hips == null || parent == null) return;
            transform.position += parent.TransformPoint(seatPoint) - hips.position;
            seated = true;
        }

        /// <summary>Rim point for one hand; side = -1 left, +1 right.</summary>
        private Vector3 RimPoint(float side, out Vector3 radialOut, out Vector3 axis)
        {
            float a = gripAngle * Mathf.Deg2Rad;
            Vector3 local = new Vector3(side * Mathf.Sin(a), 0f, Mathf.Cos(a));
            radialOut = steeringWheel.TransformDirection(local).normalized;
            axis = steeringWheel.up; // points from the wheel towards the driver
            return steeringWheel.position + radialOut * rimRadius;
        }

        private void Grip(AvatarIKGoal goal, float side, ref HandState state)
        {
            Vector3 rim = RimPoint(side, out Vector3 radialOut, out Vector3 axis);
            state.rim = rim;
            Vector3 wrist = rim + axis * wristOffset.x + radialOut * wristOffset.y;
            animator.SetIKPositionWeight(goal, handWeight);
            animator.SetIKPosition(goal, wrist);

            if (!state.ready)
            {
                // Probe frame: keep the animated hand rotation and remember it.
                state.probeGoal = animator.GetIKRotation(goal);
                state.probing = true;
                animator.SetIKRotationWeight(goal, 0f);
                return;
            }

            // Knuckles reach forward over the rim and slightly in; the index side points round the rim
            // towards twelve o'clock.
            Vector3 knuckles = (-axis * 0.7f - radialOut * 0.5f).normalized;
            float a = gripAngle * Mathf.Deg2Rad;
            Vector3 topward = steeringWheel.TransformDirection(new Vector3(-side * Mathf.Cos(a), 0f, Mathf.Sin(a))).normalized;
            Quaternion desired = Quaternion.LookRotation(knuckles, topward);
            animator.SetIKRotationWeight(goal, handWeight * 0.9f);
            animator.SetIKRotation(goal, desired * state.boneToGoal);
        }

        /// <summary>After the probe frame: measure the hand and work out the goal rotation that gives a wanted pose.</summary>
        private void Calibrate(HumanBodyBones[][] fingers, HumanBodyBones handBone, ref HandState state)
        {
            if (!state.probing || state.ready) return;
            Transform hand = animator.GetBoneTransform(handBone);
            Transform index = animator.GetBoneTransform(fingers[0][0]);
            Transform middle = animator.GetBoneTransform(fingers[1][0]);
            Transform little = animator.GetBoneTransform(fingers[3][0]);
            if (hand == null || index == null || middle == null || little == null) return;
            Quaternion measured = Quaternion.LookRotation(middle.position - hand.position, index.position - little.position);
            // measured = probeGoal * K  =>  goal for a wanted frame D is D * inverse(K).
            state.boneToGoal = Quaternion.Inverse(measured) * state.probeGoal;
            state.ready = true;
            state.probing = false;
        }

        private void SetFoot(AvatarIKGoal goal, Vector3 position)
        {
            animator.SetIKPositionWeight(goal, footWeight);
            animator.SetIKRotationWeight(goal, 0f);
            animator.SetIKPosition(goal, position);
        }

        /// <summary>Bends the finger joints towards the rim so the hand closes around it.</summary>
        private void CurlFingers(HumanBodyBones[][] fingers, HumanBodyBones handBone, HumanBodyBones thumbBone, Vector3 rim)
        {
            Transform hand = animator.GetBoneTransform(handBone);
            Transform middle = animator.GetBoneTransform(fingers[1][0]);
            if (hand == null || middle == null) return;

            Vector3 along = (middle.position - hand.position).normalized;
            // The rim sits on the palm side, so bending towards it closes the hand whatever the rig's axes.
            Vector3 towardRim = Vector3.ProjectOnPlane(rim - hand.position, along).normalized;
            if (towardRim.sqrMagnitude < 0.5f) return;
            Vector3 curlAxis = Vector3.Cross(along, towardRim).normalized * curlSign;

            foreach (HumanBodyBones[] finger in fingers)
            {
                for (int j = 0; j < finger.Length; j++)
                {
                    Transform bone = animator.GetBoneTransform(finger[j]);
                    if (bone == null) continue;
                    float angle = j == 0 ? fingerCurl.x : j == 1 ? fingerCurl.y : fingerCurl.z;
                    bone.rotation = Quaternion.AngleAxis(angle * handWeight, curlAxis) * bone.rotation;
                }
            }

            Transform thumb = animator.GetBoneTransform(thumbBone);
            if (thumb != null) thumb.rotation = Quaternion.AngleAxis(thumbCurl * handWeight, curlAxis) * thumb.rotation;
        }

#if UNITY_EDITOR
        /// <summary>Editor builder hook.</summary>
        public void Configure(Transform wheel, Vector3 seat, Vector3 leftFootLocal, Vector3 rightFootLocal, float rim)
        {
            steeringWheel = wheel;
            seatPoint = seat;
            leftFoot = leftFootLocal;
            rightFoot = rightFootLocal;
            rimRadius = rim;
        }
#endif
    }
}
