using UnityEngine;
using UnityEngine.AI;
using Yanki.Core;

namespace Yanki.World
{
    /// <summary>
    /// Small pieces of acting for a visitor at the door, so what the questions talk about is what
    /// the player sees through the glass: an axe really in the hand, hands lifted to show them, an
    /// arm held against the body, a look back at the trees, eyes on the snow, the Echo's dead stare,
    /// leaning in to breathe on the glass. Arms move by humanoid IK from the idle pose (eased in and
    /// out), the head through LookAtPlayer, the axe is placed in the fist after animation.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class GuestActing : MonoBehaviour
    {
        // Hatchet model: handle along +Y from the butt (y 0) to the head (y 0.44..0.63), edge to +Z.
        // Carried head down, gripped a hand's width above the butt; raised, gripped near the butt.
        private static readonly Vector3 CarryGrip = new Vector3(0f, 0.12f, -0.07f);
        private static readonly Vector3 RaisedGrip = new Vector3(0f, 0.08f, -0.07f);

        private Animator animator;
        private LookAtPlayer look;
        private Transform rightHand, leftHand, rightLowerArm;
        private GameObject axe;

        private string idle;
        private string act;
        private float rightWeight, leftWeight;
        private Vector3 rightGoal, leftGoal;
        private float idleTimer;
        private bool glancing;
        private Vector3 leanOffset, leanTarget;
        private float actStarted;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            look = GetComponent<LookAtPlayer>();
            if (animator != null && animator.isHuman)
            {
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                rightLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }
        }

        // ------------------------------------------------------------------ props

        /// <summary>Puts a hatchet in the right hand (or takes it away).</summary>
        public void HoldAxe(GameObject prefab, bool on)
        {
            if (on && axe == null && prefab != null)
            {
                axe = Instantiate(prefab, transform);
                axe.name = "HeldAxe";
                foreach (Collider c in axe.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (LODGroup lod in axe.GetComponentsInChildren<LODGroup>()) lod.enabled = false;
            }
            if (axe != null) axe.SetActive(on);
        }

        public bool HasAxe => axe != null && axe.activeSelf;

        /// <summary>For "swing": where the blow lands (world point).</summary>
        public Vector3 StrikeTarget { get; set; }

        /// <summary>For "swing": 0 = axe raised over the head, 1 = blow landed.</summary>
        public float SwingPhase { get; set; }

        // ------------------------------------------------------------------ acting

        /// <summary>Starts the "waiting at the door" behaviour (null = just stand and look).</summary>
        public void BeginDoorWait(string idleBehaviour)
        {
            idle = idleBehaviour;
            act = null;
            idleTimer = Random.Range(3f, 6f);
            glancing = false;
            if (look != null)
            {
                look.ClearLook();
                look.FixedStare = idle == "stare";
            }
        }

        public void EndDoorWait()
        {
            idle = null;
            act = null;
            if (look != null)
            {
                look.ClearLook();
                look.FixedStare = false;
            }
            leanTarget = Vector3.zero;
        }

        /// <summary>Acts something out while answering. Held until EndPerform.</summary>
        public void Perform(string what)
        {
            act = what;
            actStarted = Time.time;
            glancing = false;
            if (look != null) look.ClearLook();
            switch (what)
            {
                case "look_back":
                    if (look != null) look.LookAt(ShoulderPoint(), 0.55f);
                    break;
                case "look_down":
                    if (look != null) look.LookAt(transform.position + transform.forward * 0.9f + transform.right * 0.3f, 0.05f);
                    break;
                case "stare":
                    if (look != null) look.FixedStare = true;
                    break;
                case "lean_in":
                    leanTarget = transform.forward * 0.28f;
                    break;
            }
        }

        private Vector3 peekRight, peekLeft;

        public bool IsPeeking => act == "peek";

        /// <summary>
        /// Holding on at a window from outside: the right hand flat on the glass, the left on the
        /// wall beside the frame, eyes on the player. Held until EndPerform (the hands let go first).
        /// </summary>
        public void Peek(Vector3 rightHandAt, Vector3 leftHandAt)
        {
            peekRight = rightHandAt;
            peekLeft = leftHandAt;
            Perform("peek");
            if (look != null) look.FixedStare = true;
        }

        /// <summary>The right hand on a door handle (outside), wrenching it; held until EndPerform.</summary>
        public void GrabHandle(Vector3 handleAt, Door door = null)
        {
            grabAt = handleAt;
            grabDoor = door;
            Strain = 0f;
            Perform("grab_handle");
            if (look != null) look.FixedStare = true;
        }

        private Door grabDoor;

        /// <summary>A hand out to a door handle for a moment (opening a door), then back down.</summary>
        public void TouchHandle(Door door, float seconds = 0.9f)
        {
            if (door == null || act != null) return;
            // The handle on this side of the leaf.
            float side = door.SideOf(transform.position) >= 0f ? -0.07f : 0.07f;
            grabAt = door.OutsidePoint(door.HandlePoint(), side);
            grabDoor = null;
            Strain = 0f;
            Perform("grab_handle");
            touchUntil = Time.time + seconds;
        }

        private float touchUntil = -1f;

        /// <summary>
        /// Wrenching at the handle: positive throws the shoulders back (pulling), negative drives
        /// them forward into the door (a shoulder against it). Applied to the spine after animation.
        /// </summary>
        public float Strain { get; set; }

        /// <summary>
        /// Knocks on a door in front of them: a half step in, the forearm comes up with the elbow
        /// bent and out to the side, the hand closes into a fist at face height, and the knuckles
        /// hit the glass three or four times, each hit making the sound. Ends by itself.
        /// </summary>
        public void Knock(Door door)
        {
            if (door == null) return;
            knockDoor = door;
            if (knocking != null) StopCoroutine(knocking);
            knocking = StartCoroutine(KnockRoutine(door));
        }

        /// <summary>True from the hand going up until it is down again.</summary>
        public bool IsKnocking => knocking != null;

        private Door knockDoor;
        private Coroutine knocking;
        private float knockReach;   // 0 = fist held a hand's length off the glass, 1 = on it
        private Vector3 stepOffset;

        private System.Collections.IEnumerator KnockRoutine(Door door)
        {
            Perform("knock");
            knockReach = 0f;
            // Close enough that a bent arm reaches: the chest about 45 cm from the glass.
            var agent = GetComponent<NavMeshAgent>();
            Vector3 onDoor = door.OutsidePoint(transform.position, 0f);
            Vector3 flat = onDoor - transform.position;
            flat.y = 0f;
            float gap = flat.magnitude;
            Vector3 step = gap > 0.5f ? flat.normalized * Mathf.Min(gap - 0.42f, 1.2f) : Vector3.zero;
            bool agentWas = agent != null && agent.enabled;
            // Square to the door, then the step in (a walk, not a glide).
            Quaternion fromRot = transform.rotation;
            Quaternion toRot = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat.normalized) : fromRot;
            if (agent != null) agent.enabled = false;
            Vector3 start = transform.position;
            float stepTime = 0.3f + step.magnitude * 0.9f;
            bool walking = step.magnitude > 0.25f && HasParam(SpeedParam);
            if (walking) animator.SetFloat(SpeedParam, 0.7f);
            for (float t = 0f; t < stepTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / stepTime);
                transform.SetPositionAndRotation(start + step * k, Quaternion.Slerp(fromRot, toRot, Mathf.Min(1f, t / 0.25f)));
                yield return null;
            }
            transform.SetPositionAndRotation(start + step, toRot);
            if (walking) animator.SetFloat(SpeedParam, 0f);
            // The arm comes up (UpdateArmGoals eases the weight in).
            yield return new WaitForSeconds(0.45f);
            int raps = Random.value < 0.3f ? 4 : 3;
            for (int i = 0; i < raps; i++)
            {
                bool last = i == raps - 1;
                // In to the glass fast, the sound at the touch, back a little slower.
                for (float t = 0f; t < 0.07f; t += Time.deltaTime)
                {
                    knockReach = t / 0.07f;
                    yield return null;
                }
                knockReach = 1f;
                door.PlayRap(last ? 1.1f : Random.Range(0.82f, 0.98f));
                for (float t = 0f; t < 0.13f; t += Time.deltaTime)
                {
                    knockReach = 1f - Mathf.SmoothStep(0f, 1f, t / 0.13f);
                    yield return null;
                }
                knockReach = 0f;
                yield return new WaitForSeconds(Random.Range(0.05f, 0.11f));
            }
            yield return new WaitForSeconds(0.35f);
            if (act == "knock") EndPerform();
            // The hand down first, then the half step back to where they stood.
            yield return new WaitForSeconds(0.4f);
            if (step.sqrMagnitude > 0.0001f)
            {
                Vector3 from = transform.position;
                for (float t = 0f; t < 0.4f; t += Time.deltaTime)
                {
                    transform.position = from - Vector3.ClampMagnitude(step, 0.35f) * Mathf.SmoothStep(0f, 1f, t / 0.4f);
                    yield return null;
                }
            }
            if (agent != null && agentWas && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 0.8f, NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(hit.position);
            }
            knocking = null;
        }

        private static readonly int SpeedParam = Animator.StringToHash("Speed");

        private bool HasParam(int hash)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return false;
            foreach (AnimatorControllerParameter p in animator.parameters) if (p.nameHash == hash) return true;
            return false;
        }

        /// <summary>Moves the gripped handle (the door knocking in its frame drags the hand with it).</summary>
        public void MoveHandle(Vector3 handleAt) => grabAt = handleAt;

        private Vector3 grabAt;

        public void EndPerform()
        {
            if (act == "lean_in") leanTarget = Vector3.zero;
            act = null;
            if (look != null)
            {
                look.ClearLook();
                look.FixedStare = idle == "stare";
            }
        }

        private Vector3 ShoulderPoint()
        {
            // Over the right shoulder, back down the slope towards the trees.
            return transform.position - transform.forward * 4f + transform.right * 3.2f + Vector3.up * 1.7f;
        }

        private void Update()
        {
            if (touchUntil > 0f && Time.time > touchUntil)
            {
                touchUntil = -1f;
                if (act == "grab_handle") EndPerform();
            }
            // Idle fidget at the door: a glance back at the trees every few seconds.
            if (idle == "glance_trees" && act == null && look != null)
            {
                idleTimer -= Time.deltaTime;
                if (idleTimer <= 0f)
                {
                    glancing = !glancing;
                    idleTimer = glancing ? Random.Range(1.4f, 2.4f) : Random.Range(4f, 8f);
                    if (glancing) look.LookAt(ShoulderPoint(), 0.45f);
                    else look.ClearLook();
                }
            }

            // Leaning in towards the glass (and back). The NavMesh agent is set aside while leaning.
            Vector3 before = leanOffset;
            leanOffset = Vector3.MoveTowards(leanOffset, leanTarget, Time.deltaTime * 0.45f);
            Vector3 delta = leanOffset - before;
            if (delta.sqrMagnitude > 1e-8f)
            {
                var agent = GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled) agent.enabled = false;
                transform.position += delta;
                if (leanOffset == Vector3.zero && agent != null && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 0.6f, NavMesh.AllAreas))
                {
                    agent.enabled = true;
                    agent.Warp(hit.position);
                }
            }

            UpdateArmGoals();
        }

        private bool ArmAct(out bool right, out bool left)
        {
            string a = act ?? (idle == "clutch_arm" ? "clutch_arm" : null);
            right = a == "show_hands" || a == "raise_axe" || a == "clutch_arm" || a == "lower_axe" || a == "swing" || a == "peek" || a == "grab_handle" || a == "knock";
            left = a == "show_hands" || a == "clutch_arm" || a == "peek" || (a == "grab_handle" && grabDoor != null);
            return a != null;
        }

        private void UpdateArmGoals()
        {
            ArmAct(out bool right, out bool left);
            string a = act ?? (idle == "clutch_arm" ? "clutch_arm" : null);
            Vector3 f = transform.forward, r = transform.right, up = Vector3.up, p = transform.position;
            float h = Height();
            switch (a)
            {
                case "show_hands":
                    // Both hands up in front of the chest, held out towards the glass.
                    rightGoal = p + up * h * 0.66f + f * 0.36f + r * 0.17f;
                    leftGoal = p + up * h * 0.66f + f * 0.36f - r * 0.17f;
                    break;
                case "raise_axe":
                    // The axe lifted across the chest so it can be seen.
                    rightGoal = p + up * h * 0.62f + f * 0.32f + r * 0.08f;
                    break;
                case "lower_axe":
                    rightGoal = p + up * h * 0.36f + f * 0.32f + r * 0.2f;
                    break;
                case "swing":
                {
                    // Raised high over the right shoulder, then brought down hard onto the target.
                    Vector3 raised = p + up * h * 1.16f - f * 0.08f + r * 0.2f;
                    Vector3 landed = Vector3.Lerp(p + up * h * 0.55f + f * 0.45f, StrikeTarget - f * 0.25f, 0.8f);
                    float k = SwingPhase * SwingPhase;
                    rightGoal = Vector3.Lerp(raised, landed, k);
                    break;
                }
                case "grab_handle":
                    rightGoal = grabAt;
                    // The other hand flat on the glass above it, bracing against the door.
                    if (grabDoor != null) leftGoal = grabDoor.OutsidePoint(p - r * 0.2f + up * h * 0.8f + f * 0.3f, 0.03f);
                    break;
                case "knock":
                    if (knockDoor != null)
                    {
                        // The fist at face height a little right of the middle of the body; the
                        // wrist stays a fist's length off the glass when the knuckles touch it.
                        Vector3 at = p + r * 0.1f + up * h * 0.86f;
                        Vector3 onGlass = knockDoor.OutsidePoint(at, 0.012f);
                        Vector3 outward = at - onGlass;
                        outward.y = 0f;
                        outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : -f;
                        rightGoal = onGlass + outward * (0.085f + 0.14f * (1f - knockReach));
                    }
                    break;
                case "peek":
                    rightGoal = peekRight;
                    leftGoal = peekLeft;
                    break;
                case "clutch_arm":
                    // Right forearm held against the belly, the left hand cupped over it.
                    rightGoal = p + up * h * 0.55f + f * 0.24f + r * 0.02f;
                    leftGoal = rightLowerArm != null && rightHand != null
                        ? Vector3.Lerp(rightLowerArm.position, rightHand.position, 0.45f) + f * 0.06f + up * 0.03f
                        : p + up * h * 0.56f + f * 0.25f;
                    break;
            }
            float speed = Time.deltaTime * (a == "knock" || (a == null && knocking != null) ? 3.2f : 2.4f);
            rightWeight = Mathf.MoveTowards(rightWeight, right ? 1f : 0f, speed);
            leftWeight = Mathf.MoveTowards(leftWeight, left ? 1f : 0f, speed);
        }

        private float Height()
        {
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            return head != null ? Mathf.Clamp(head.position.y - transform.position.y + 0.12f, 1.4f, 2f) : 1.75f;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null) return;
            if (rightWeight > 0.001f)
            {
                float w = Mathf.SmoothStep(0f, 1f, rightWeight);
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
                animator.SetIKPosition(AvatarIKGoal.RightHand, rightGoal);
                animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w * (act == "knock" ? 1f : 0.7f));
                // Knocking: the elbow bent, down and out to the side, under the fist.
                Vector3 elbow = act == "knock"
                    ? transform.position + Vector3.up * Height() * 0.66f + transform.right * 0.36f + transform.forward * 0.05f
                    : transform.position + Vector3.up * 1.0f + transform.right * 0.4f - transform.forward * 0.15f;
                animator.SetIKHintPosition(AvatarIKHint.RightElbow, elbow);
            }
            if (leftWeight > 0.001f)
            {
                float w = Mathf.SmoothStep(0f, 1f, leftWeight);
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
                animator.SetIKPosition(AvatarIKGoal.LeftHand, leftGoal);
                animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, w * 0.7f);
                animator.SetIKHintPosition(AvatarIKHint.LeftElbow, transform.position + Vector3.up * 1.0f - transform.right * 0.4f - transform.forward * 0.15f);
            }
        }

        private void LateUpdate()
        {
            if (act == "knock" && rightWeight > 0.2f) MakeKnockingFist(rightWeight);
            if (act == "grab_handle" && Mathf.Abs(Strain) > 0.001f) BendSpine(Strain);
            if (axe == null || !axe.activeSelf || rightHand == null) return;
            Transform middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Transform index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            Transform little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);

            // Carried: hangs head down beside the leg (held a little out so it clears the thigh),
            // edge forward. Raised: handle up across the chest, head by the left shoulder.
            bool raised = act == "raise_axe" || act == "swing";
            // From the butt end towards the head.
            Vector3 handle = raised
                ? (Vector3.up * 0.9f - transform.right * 0.45f + transform.forward * 0.1f).normalized
                : (Vector3.down + transform.right * 0.12f + transform.forward * 0.1f).normalized;
            Vector3 edge = transform.forward;
            if (act == "swing")
            {
                // Head back over the shoulder when raised; pointing at the target when it lands.
                float k = SwingPhase * SwingPhase;
                Vector3 back = (Vector3.up * 0.7f - transform.forward * 0.7f).normalized;
                Vector3 at = StrikeTarget - rightHand.position;
                handle = Vector3.Slerp(back, at.sqrMagnitude > 0.01f ? at.normalized : transform.forward, k).normalized;
                edge = Vector3.Slerp(transform.forward, Vector3.down, k);
            }

            // A real grip: the wrist turned so the handle runs across the palm (knuckle line along
            // the handle, whichever way round needs the smaller turn), the fingers closed round it.
            Vector3 fist = rightHand.position;
            if (middle != null && index != null && little != null)
            {
                Vector3 across = (index.position - little.position).normalized;
                Vector3 target = Vector3.Dot(across, handle) >= 0f ? handle : -handle;
                rightHand.rotation = Quaternion.FromToRotation(across, target) * rightHand.rotation;
                across = (index.position - little.position).normalized;
                Vector3 fingers = (middle.position - rightHand.position).normalized;
                // The palm side of a right hand.
                Vector3 palm = Vector3.Cross(fingers, across).normalized;
                CloseFingers(across, palm);
                fist = Vector3.Lerp(rightHand.position, middle.position, 0.72f) + palm * 0.032f;
            }

            Vector3 edgeOnPlane = Vector3.ProjectOnPlane(edge, handle);
            if (edgeOnPlane.sqrMagnitude < 1e-4f) edgeOnPlane = Vector3.ProjectOnPlane(transform.right, handle);
            Quaternion rot = Quaternion.LookRotation(edgeOnPlane.normalized, handle);
            Vector3 grip = raised ? RaisedGrip : CarryGrip;
            axe.transform.SetPositionAndRotation(fist - rot * grip, rot);
        }

        /// <summary>
        /// The knocking hand: the fingers pointing at the glass and a little up, the palm turned
        /// down and in, then closed into a fist so the knuckles are what meets the glass.
        /// </summary>
        private void MakeKnockingFist(float weight)
        {
            if (rightHand == null || knockDoor == null) return;
            Transform middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Transform index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            Transform little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            if (middle == null || index == null || little == null) return;
            Vector3 onGlass = knockDoor.OutsidePoint(rightHand.position, 0f);
            Vector3 toGlass = onGlass - rightHand.position;
            toGlass.y = 0f;
            toGlass = toGlass.sqrMagnitude > 1e-4f ? toGlass.normalized : transform.forward;
            Vector3 wantFingers = (toGlass + Vector3.up * 0.35f).normalized;
            Vector3 wantPalm = (Vector3.down * 0.7f - transform.right * 0.7f).normalized;

            Quaternion before = rightHand.rotation;
            Vector3 fingers = (middle.position - rightHand.position).normalized;
            rightHand.rotation = Quaternion.FromToRotation(fingers, wantFingers) * rightHand.rotation;
            Vector3 across = (index.position - little.position).normalized;
            fingers = (middle.position - rightHand.position).normalized;
            Vector3 palm = Vector3.Cross(fingers, across).normalized;
            float twist = Vector3.SignedAngle(Vector3.ProjectOnPlane(palm, fingers), Vector3.ProjectOnPlane(wantPalm, fingers), fingers);
            rightHand.rotation = Quaternion.AngleAxis(twist, fingers) * rightHand.rotation;
            rightHand.rotation = Quaternion.Slerp(before, rightHand.rotation, weight);
            across = (index.position - little.position).normalized;
            fingers = (middle.position - rightHand.position).normalized;
            CloseFingers(across, Vector3.Cross(fingers, across).normalized);
        }

        /// <summary>The back bent about the hips' sideways axis (pulling back / driving in) and the head kept on the glass.</summary>
        private void BendSpine(float strain)
        {
            if (animator == null || !animator.isHuman) return;
            Vector3 axis = transform.right;
            // Pulling: the shoulders go back. Driving in: they go forward and down.
            float degrees = strain > 0f ? -strain * 16f : -strain * 12f;
            Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            Transform upper = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(degrees * 0.4f, axis) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(degrees * 0.35f, axis) * chest.rotation;
            if (upper != null) upper.rotation = Quaternion.AngleAxis(degrees * 0.25f, axis) * upper.rotation;
            // The head does not follow the back: the eyes stay on the glass.
            if (head != null) head.rotation = Quaternion.AngleAxis(-degrees * 0.8f, axis) * head.rotation;
        }

        private static readonly HumanBodyBones[][] RightFingers =
        {
            new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
            new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
            new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
        };
        private static readonly float[] CurlDegrees = { 72f, 85f, 50f };

        /// <summary>
        /// Curls the four fingers into the palm round the knuckle line (the bend direction is
        /// whichever way takes the fingertip towards the palm), and folds the thumb over them.
        /// </summary>
        private void CloseFingers(Vector3 across, Vector3 palm)
        {
            foreach (HumanBodyBones[] finger in RightFingers)
            {
                for (int i = 0; i < finger.Length; i++)
                {
                    Transform bone = animator.GetBoneTransform(finger[i]);
                    if (bone == null) continue;
                    Transform next = i + 1 < finger.Length ? animator.GetBoneTransform(finger[i + 1]) : null;
                    Vector3 along = next != null ? next.position - bone.position : bone.position - bone.parent.position;
                    bone.rotation = Quaternion.AngleAxis(TowardPalm(CurlDegrees[i], across, along, palm), across) * bone.rotation;
                }
            }
            Transform thumb = animator.GetBoneTransform(HumanBodyBones.RightThumbIntermediate);
            Transform thumbTip = animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);
            if (thumb != null && thumbTip != null)
            {
                Vector3 along = thumbTip.position - thumb.position;
                Vector3 axis = Vector3.Cross(along, palm).normalized;
                if (axis.sqrMagnitude > 0.5f)
                {
                    thumb.rotation = Quaternion.AngleAxis(TowardPalm(35f, axis, along, palm), axis) * thumb.rotation;
                    thumbTip.rotation = Quaternion.AngleAxis(TowardPalm(30f, axis, along, palm), axis) * thumbTip.rotation;
                }
            }
        }

        /// <summary>The signed angle about <paramref name="axis"/> that bends <paramref name="along"/> towards the palm.</summary>
        private static float TowardPalm(float degrees, Vector3 axis, Vector3 along, Vector3 palm)
        {
            Vector3 bent = Quaternion.AngleAxis(degrees, axis) * along;
            return Vector3.Dot(bent - along, palm) >= 0f ? degrees : -degrees;
        }
    }
}
