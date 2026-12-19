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
        /// Per-hand grip. IK only places the wrist; the hand bone is then turned directly, using the
        /// rig's own finger layout (measured once in hand space), so no avatar-specific IK frame
        /// has to be guessed.
        /// </summary>
        private struct HandState
        {
            public Vector3 rim;
            public Vector3 knuckles;  // wanted wrist-to-knuckle direction (world)
            public Vector3 topward;   // wanted index-side direction, round the rim towards twelve
            public bool measured;
            public Vector3 fingerLocal; // wrist to middle knuckle, in hand space
            public Vector3 sideLocal;   // little knuckle to index knuckle, in hand space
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
                AlignHand(LeftFingers, HumanBodyBones.LeftHand, ref leftHand);
                AlignHand(RightFingers, HumanBodyBones.RightHand, ref rightHand);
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

        /// <summary>
        /// +1 if the rim's local +X points to the driver's right, -1 if it points to their left
        /// (depends on how the wheel was rotated in the cab). Keeps the left hand on the left half
        /// of the rim instead of the hands crossing over.
        /// </summary>
        private float SideSign()
        {
            Vector3 rimRight = steeringWheel.TransformDirection(Vector3.right);
            return Vector3.Dot(rimRight, transform.right) >= 0f ? 1f : -1f;
        }

        /// <summary>Rim point for one hand; side = -1 left, +1 right (driver's left and right).</summary>
        private Vector3 RimPoint(float side, out Vector3 radialOut, out Vector3 axis)
        {
            side *= SideSign();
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
            // The hand's rotation is set on the bone in LateUpdate (AlignHand), not through IK.
            animator.SetIKRotationWeight(goal, 0f);

            // A fist round the rim from the outside: the wrist sits behind it, the knuckles reach
            // forward past its outer edge (palm facing the wheel centre) so the fingers curl in round
            // the front of it; the index side points round the rim to twelve.
            state.knuckles = (-axis * 0.8f + radialOut * 0.25f).normalized;
            float a = gripAngle * Mathf.Deg2Rad;
            float rimSide = side * SideSign();
            state.topward = steeringWheel.TransformDirection(new Vector3(-rimSide * Mathf.Cos(a), 0f, Mathf.Sin(a))).normalized;
        }

        /// <summary>Turns the hand bone (about the wrist the IK placed) into the grip.</summary>
        private void AlignHand(HumanBodyBones[][] fingers, HumanBodyBones handBone, ref HandState state)
        {
            if (state.knuckles.sqrMagnitude < 0.5f) return;
            Transform hand = animator.GetBoneTransform(handBone);
            if (hand == null) return;
            if (!state.measured)
            {
                Transform index = animator.GetBoneTransform(fingers[0][0]);
                Transform middle = animator.GetBoneTransform(fingers[1][0]);
                Transform little = animator.GetBoneTransform(fingers[3][0]);
                if (index == null || middle == null || little == null) return;
                // Knuckle positions relative to the wrist do not change with the pose.
                state.fingerLocal = hand.InverseTransformDirection(middle.position - hand.position).normalized;
                state.sideLocal = hand.InverseTransformDirection(index.position - little.position).normalized;
                state.measured = true;
            }
            Quaternion rigFrame = Quaternion.LookRotation(state.fingerLocal, state.sideLocal);
            Quaternion wanted = Quaternion.LookRotation(state.knuckles, state.topward);
            Quaternion target = wanted * Quaternion.Inverse(rigFrame);
            hand.rotation = Quaternion.Slerp(hand.rotation, target, handWeight);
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
