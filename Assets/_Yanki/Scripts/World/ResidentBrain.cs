using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Yanki.Core;
using Yanki.Scenario.Scares;

namespace Yanki.World
{
    /// <summary>
    /// A guest living in the tower: walks (never teleports) between the seat, the stove and the
    /// windows, and now and then does the odd thing that makes them look like the Echo (whispering
    /// at the window, guarding a bag, fiddling with the radio...). If the player sees it, it is
    /// remembered and can be brought up in the next interrogation. From day 6, met at a distance in
    /// a corridor, they are only a black shape until they come close.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class ResidentBrain : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int SeatedHash = Animator.StringToHash("Seated");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private string residentId;
        [Tooltip("window, bag, radio, basement, axe or bite (see npc_karakterleri.md).")]
        [SerializeField] private string habit;
        [SerializeField] private Vector2 routinePause = new Vector2(35f, 80f);

        private NavMeshAgent agent;
        private Animator animator;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private Transform head;
        private Coroutine routine, walk;
        private Transform home;
        private Transform following;
        private bool homeSeated;
        private float seenFor;
        private bool shadowed;
        private int shadowDay = -1;

        public string Id => residentId;

        /// <summary>True while a story script owns this person (talking at the door, a scripted scene).</summary>
        public bool Scripted
        {
            get => scripted;
            set
            {
                if (value && !scripted) scriptedAt = Time.time;
                scripted = value;
            }
        }

        private bool scripted;
        private float scriptedAt;

        /// <summary>
        /// Set by the story: true while it still needs this person where a scene left them (a door
        /// visit, someone gone missing and not yet found, the evening). Anyone else a scene forgot
        /// about goes back to the guest room on their own after a while.
        /// </summary>
        public static System.Func<ResidentBrain, bool> HeldByStory;

        private const float ForgottenAfter = 30f;

        public bool CanWalk => agent != null && agent.enabled && agent.isOnNavMesh;

        /// <summary>
        /// Someone outside who has not been let in: the entrance stays shut in front of them
        /// (they never push it open on their own). Cleared when the player lets them in.
        /// </summary>
        public bool KeepEntranceShut { get; set; }

        /// <summary>A door they must not open themselves (they knock on it and wait instead).</summary>
        public Door KeepShut { get; set; }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponent<Animator>();
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            if (animator != null && animator.isHuman) head = animator.GetBoneTransform(HumanBodyBones.Head);
            look = GetComponent<LookAtPlayer>();
            if (look != null)
            {
                // They look at the player only once they know the player is there, and only near.
                look.SightGate = () => Scripted || noticed;
                look.SetReach(SightRange, 100f);
            }
            agent.updateRotation = true;
            agent.speed = WalkSpeed;
            agent.angularSpeed = 240f;
            agent.acceleration = 6f;
            agent.stoppingDistance = 0.12f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.avoidancePriority = Random.Range(35, 65);
            // The player walks through people instead of getting pinned in a doorway by them.
            int npcLayer = LayerMask.NameToLayer("NPC");
            if (npcLayer >= 0)
            {
                foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.gameObject.layer = npcLayer;
                Physics.IgnoreLayerCollision(0, npcLayer, true);
            }
        }

        private const float WalkSpeed = 1.15f;

        private void OnEnable()
        {
            routine = StartCoroutine(Routine());
            Yanki.Dialogue.DialogueRunner.FaceLineStarted += OnFaceLine;
        }

        private void OnDisable()
        {
            routine = null;
            walk = null;
            SetShadow(false);
            Yanki.Dialogue.DialogueRunner.FaceLineStarted -= OnFaceLine;
            talkFacing = false;
            if (chatPartner != null) EndChat(chatPartner);
            openedByMe.Clear();
            var mine = new System.Collections.Generic.List<Transform>();
            foreach (var pair in reserved) if (pair.Value == this || pair.Key == null) mine.Add(pair.Key);
            foreach (Transform seat in mine) reserved.Remove(seat);
        }

        /// <summary>Puts the person at a spot instantly (they come in from outside, a new day).</summary>
        public void Warp(Transform spot, bool seated)
        {
            StopMoving();
            if (seated)
            {
                // Straight into the seat.
                if (agent.enabled) agent.enabled = false;
                transform.SetPositionAndRotation(spot.position, spot.rotation);
                FitSeat(spot);
                home = spot;
                homeSeated = true;
                SetSpeed(0f);
                Settle(true);
                return;
            }
            sittingNow = false;
            Vector3 at = StandPoint(spot, seated);
            // Off the tower's NavMesh (the porch, the yard) the agent stays off instead of complaining.
            bool onMesh = NavMesh.SamplePosition(at, out NavMeshHit hit, 0.6f, NavMesh.AllAreas);
            agent.enabled = onMesh;
            if (onMesh) agent.Warp(hit.position);
            transform.SetPositionAndRotation(onMesh ? hit.position : at, spot.rotation);
            home = spot;
            homeSeated = seated;
            Settle();
        }

        /// <summary>
        /// Where to stand before sitting down (and after getting up): half a metre in front of the
        /// seat, facing the same way. The seat spot itself is where the body goes when seated.
        /// </summary>
        private static Vector3 StandPoint(Transform spot, bool seated)
        {
            if (!seated) return spot.position;
            Vector3 p = spot.position + spot.forward * 0.6f;
            return NavMesh.SamplePosition(p, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) ? hit.position : p;
        }

        private void StopMoving()
        {
            if (walk != null) StopCoroutine(walk);
            walk = null;
            following = null;
        }

        /// <summary>Straight back into their own seat, no walk (when a scene took them out of it unseen).</summary>
        public void BackInSeat()
        {
            if (home != null && homeSeated) Warp(home, true);
        }

        /// <summary>Back to wherever they were staying (after a scripted moment).</summary>
        public void WalkHome()
        {
            if (home != null) WalkTo(home, homeSeated, false);
        }

        /// <summary>Walks to a spot and settles there (sits if it is a seat).</summary>
        public void WalkTo(Transform spot, bool seated, bool makeHome = true)
        {
            if (makeHome)
            {
                home = spot;
                homeSeated = seated;
            }
            StopMoving();
            walk = StartCoroutine(Walk(spot, seated));
        }

        private IEnumerator Walk(Transform spot, bool seated)
        {
            Vector3 goal = StandPoint(spot, seated);
            yield return Go(goal, WalkSpeed, 0.12f, 60f);
            // A scene can take its temporary spot away while they are on the way.
            if (spot == null)
            {
                Settle();
                walk = null;
                yield break;
            }
            for (float t = 0f; t < 0.4f && spot != null; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, spot.rotation, t / 0.4f);
                yield return null;
            }
            if (spot == null)
            {
                Settle();
                walk = null;
                yield break;
            }
            transform.rotation = spot.rotation;
            if (seated) yield return SitDown(spot);
            else Settle();
            walk = null;
        }

        private bool sittingNow;
        private Vector3 seatStand;

        // The sitting clips are made for a tall kitchen chair (the men's most of all): on a sofa the
        // hips would hover over the cushion. While seated the body is let down onto it and moved
        // back a little, the feet held where the clip puts them, so the knees just bend more.
        private const float SeatedHipHeight = 0.56f;
        private const float SeatedPushBack = 0.05f;
        private float seatDrop, seatDropTarget, seatBlend;

        // The pelvis bone sits about this far above whatever it rests on.
        private const float HipsAboveSeat = 0.11f;
        private float seatSurface = float.NaN;
        private bool seatMeasured;

        /// <summary>
        /// The top of whatever is under the seat spot (chair seat, sofa cushion, mattress), as a
        /// height above the feet; NaN when there is nothing believable there.
        /// </summary>
        private float MeasureSeat()
        {
            Vector3 from = transform.position + Vector3.up * 1.0f - transform.forward * 0.05f;
            float best = float.NaN;
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 1.1f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<ResidentBrain>() != null) continue;
                float h = hit.point.y - transform.position.y;
                if (h < 0.25f || h > 0.8f) continue;
                if (float.IsNaN(best) || h > best) best = h;
            }
            return best;
        }

        // ------------------------------------------------------------------ fitting the seat

        private bool seatFit;
        private Vector3 seatHips;
        private float seatHipY;
        private Vector3 seatShift;
        private Vector3 lastSeatOffset;

        /// <summary>
        /// Reads the piece of furniture at a seat spot (its box: where its back is, how high its
        /// seat is) and works out where the hips go: back against the backrest, in the middle of
        /// the seat (or of the nearest place on a sofa), facing straight out of it, so the thighs
        /// lie along the seat and the back is against the back. A bed: on the edge of the mattress.
        /// </summary>
        private void FitSeat(Transform spot)
        {
            seatFit = false;
            seatShift = Vector3.zero;
            if (spot == null) return;
            BoxCollider best = null;
            float bestDistance = 1.2f;
            foreach (Collider c in Physics.OverlapSphere(spot.position + Vector3.up * 0.45f, 0.9f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!(c is BoxCollider box) || c.GetComponentInParent<ResidentBrain>() != null || c.GetComponentInParent<Animator>() != null) continue;
                Vector3 s = Vector3.Scale(box.size, c.transform.lossyScale);
                // Furniture-sized, standing on this floor.
                if (s.y < 0.35f || s.y > 1.45f || s.x < 0.3f || s.z < 0.3f || s.x > 2.6f || s.z > 2.6f) continue;
                if (Mathf.Abs(c.bounds.min.y - spot.position.y) > 0.25f) continue;
                Vector3 d = c.bounds.center - spot.position;
                d.y = 0f;
                if (d.magnitude < bestDistance)
                {
                    bestDistance = d.magnitude;
                    best = box;
                }
            }
            if (best == null) return;
            Transform t = best.transform;
            Vector3 size = Vector3.Scale(best.size, t.lossyScale);
            Vector3 centre = t.TransformPoint(best.center);
            Vector3 fwd = t.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : spot.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float floor = spot.position.y;
            // A bed has a mattress (a sofa is long too, but you sit on it from its front).
            bool bed = t.name.ToLowerInvariant().Contains("bed");
            foreach (Transform child in t) if (child.name.Contains("Mattress")) bed = true;
            if (bed)
            {
                // On the side of the mattress, facing out of the bed the way the spot faces.
                float top = floor + 0.5f;
                foreach (Collider c in t.GetComponentsInChildren<Collider>())
                    if (c != best && c.name.Contains("Mattress")) top = c.bounds.max.y;
                Vector3 outward = spot.forward;
                outward.y = 0f;
                outward.Normalize();
                // The edge of the bed on that side, then the hips a hand inside it.
                float half = Mathf.Abs(Vector3.Dot(outward, right)) * size.x * 0.5f + Mathf.Abs(Vector3.Dot(outward, fwd)) * size.z * 0.5f;
                Vector3 along = spot.position - centre;
                along -= outward * Vector3.Dot(along, outward);
                along.y = 0f;
                seatHips = centre + along + outward * (half - 0.2f);
                seatHipY = top + HipsAboveSeat - 0.04f;
                transform.rotation = Quaternion.LookRotation(outward);
            }
            else
            {
                float room = Mathf.Max(0f, size.x * 0.5f - 0.32f);
                float along = Mathf.Clamp(Vector3.Dot(spot.position - centre, right), -room, room);
                seatHips = centre + right * along - fwd * Mathf.Max(0f, size.z * 0.5f - 0.27f);
                // A plain chair's box is just its seat; an armchair's or a sofa's runs up the back.
                seatHipY = floor + (size.y < 0.6f ? size.y : Mathf.Clamp(size.y * 0.45f, 0.38f, 0.48f)) + HipsAboveSeat;
                transform.rotation = Quaternion.LookRotation(fwd);
            }
            seatHips.y = 0f;
            seatFit = true;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null || !animator.isHuman) return;
            seatBlend = Mathf.MoveTowards(seatBlend, sittingNow ? 1f : 0f, Time.deltaTime * 2.5f);
            if (!sittingNow)
            {
                seatMeasured = false;
                if (seatBlend <= 0.001f) seatFit = false;
            }
            if (seatBlend <= 0.001f)
            {
                lastSeatOffset = Vector3.zero;
                PlantFeet();
                return;
            }
            // The clip's own hip height (the bones here are this frame's pose before the IK pass).
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (sittingNow && !seatMeasured && seatBlend > 0.95f)
            {
                seatMeasured = true;
                seatSurface = MeasureSeat();
            }
            if (hips != null)
            {
                // The bones here are this frame's clip pose, before anything below moves the body.
                Vector3 clipHipsAt = hips.position;
                float clipHips = clipHipsAt.y - transform.position.y;
                // On the seat itself (not hovering over a low cushion, not sunk into a high
                // mattress); without a seat to measure, the old kitchen-chair height.
                // Rigs differ in how far the pelvis bone sits above the hip joints: what rests on
                // the seat is the thighs, so the joints (plus a thigh's thickness) set the height.
                Transform thigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                float rig = thigh != null ? Mathf.Clamp(hips.position.y - thigh.position.y, 0f, 0.12f) - 0.013f : 0f;
                float wanted = seatFit ? seatHipY + rig * 1.6f - transform.position.y
                    : !float.IsNaN(seatSurface) && seatMeasured ? seatSurface + HipsAboveSeat : SeatedHipHeight;
                seatDropTarget = Mathf.Clamp(clipHips - wanted, -0.2f, 0.35f);
                // Across the floor: the hips to where the seat wants them (back against the back).
                Vector3 want = -transform.forward * SeatedPushBack;
                if (seatFit)
                {
                    want = new Vector3(seatHips.x - clipHipsAt.x, 0f, seatHips.z - clipHipsAt.z);
                    want = Vector3.ClampMagnitude(want, 0.6f);
                }
                seatShift = Vector3.MoveTowards(seatShift, want, Time.deltaTime * 1.2f);
            }
            seatDrop = Mathf.MoveTowards(seatDrop, seatDropTarget, Time.deltaTime * 0.5f);
            float w = Mathf.SmoothStep(0f, 1f, seatBlend);
            Vector3 leftFoot = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
            Vector3 rightFoot = animator.GetIKPosition(AvatarIKGoal.RightFoot);
            Quaternion leftRot = animator.GetIKRotation(AvatarIKGoal.LeftFoot);
            Quaternion rightRot = animator.GetIKRotation(AvatarIKGoal.RightFoot);
            lastSeatOffset = (Vector3.down * seatDrop + seatShift) * w;
            animator.bodyPosition += lastSeatOffset;
            leftFoot += seatShift * w;
            rightFoot += seatShift * w;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, w);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, w);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, w);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, w);
            animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftFoot);
            animator.SetIKPosition(AvatarIKGoal.RightFoot, rightFoot);
            animator.SetIKRotation(AvatarIKGoal.LeftFoot, leftRot);
            animator.SetIKRotation(AvatarIKGoal.RightFoot, rightRot);
        }

        // ------------------------------------------------------------------ feet on the steps

        private float plantWeight;
        private float bodyDrop;

        /// <summary>
        /// On stairs (or any uneven floor) the NavMesh carries the body up a smooth ramp while the
        /// clip puts the feet on a flat floor: one sinks into the step above, one hangs over the
        /// one below. Each sole is put on the step under it, and the hips let down as far as the
        /// lower foot needs.
        /// </summary>
        private void PlantFeet()
        {
            Vector3 left = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
            Vector3 right = animator.GetIKPosition(AvatarIKGoal.RightFoot);
            float root = transform.position.y;
            bool leftHit = StepBelow(left, out float leftGround);
            bool rightHit = StepBelow(right, out float rightGround);
            float leftOff = leftHit ? leftGround - root : 0f;
            float rightOff = rightHit ? rightGround - root : 0f;
            // Only where the floor under the two feet is not level with the body (steps).
            bool uneven = (leftHit || rightHit) && (Mathf.Abs(leftOff) > 0.04f || Mathf.Abs(rightOff) > 0.04f);
            plantWeight = Mathf.MoveTowards(plantWeight, uneven ? 1f : 0f, Time.deltaTime * 4f);
            if (plantWeight <= 0.001f) return;
            float drop = Mathf.Clamp(Mathf.Min(leftOff, rightOff, 0f), -0.25f, 0f);
            bodyDrop = Mathf.Lerp(bodyDrop, drop, Time.deltaTime * 10f);
            animator.bodyPosition += Vector3.up * bodyDrop * plantWeight;
            float w = plantWeight;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, w);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, w);
            animator.SetIKPosition(AvatarIKGoal.LeftFoot, left + Vector3.up * leftOff);
            animator.SetIKPosition(AvatarIKGoal.RightFoot, right + Vector3.up * rightOff);
        }

        private bool StepBelow(Vector3 foot, out float ground)
        {
            ground = 0f;
            Vector3 from = new Vector3(foot.x, transform.position.y + 0.55f, foot.z);
            float best = float.MinValue;
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 1.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<ResidentBrain>() != null) continue;
                if (Game.Player != null && hit.transform.IsChildOf(Game.Player.transform)) continue;
                if (hit.point.y > best) best = hit.point.y;
            }
            if (best == float.MinValue) return false;
            ground = best;
            return true;
        }

        /// <summary>True while sitting in a chair (the agent is off; Go stands up first).</summary>
        public bool IsSitting => sittingNow;

        /// <summary>Out of the seat at once, no walk (for a scene that moves the body somewhere else).</summary>
        public void ForceStand()
        {
            StopMoving();
            Settle(false);
        }

        /// <summary>Lowers into the seat: off the NavMesh, slid back onto the seat as the pose bends.</summary>
        private IEnumerator SitDown(Transform seat)
        {
            seatStand = transform.position;
            if (agent.enabled) agent.enabled = false;
            Settle(true);
            Quaternion keep = transform.rotation;
            FitSeat(seat);
            Quaternion seatRot = transform.rotation;
            transform.rotation = keep;
            Vector3 from = transform.position;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(from, seat.position, Mathf.SmoothStep(0f, 1f, t / 0.7f));
                yield return null;
            }
            transform.SetPositionAndRotation(seat.position, seatFit ? seatRot : seat.rotation);
        }

        /// <summary>Gets up and steps forward out of the seat, back onto the NavMesh.</summary>
        private IEnumerator StandUp()
        {
            if (!sittingNow) yield break;
            sittingNow = false;
            SetAnim(SeatedHash, false);
            Vector3 from = transform.position;
            Vector3 to = seatStand != Vector3.zero && (seatStand - from).sqrMagnitude < 1.5f ? seatStand : from + transform.forward * 0.6f;
            if (NavMesh.SamplePosition(to, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)) to = hit.position;
            yield return new WaitForSeconds(0.25f);
            for (float t = 0f; t < 0.55f; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / 0.55f));
                yield return null;
            }
            transform.position = to;
            seatStand = Vector3.zero;
            EnsureOnMesh();
        }

        /// <summary>Puts the agent back on the NavMesh if it is near it (came in from a scripted spot).</summary>
        private bool EnsureOnMesh(float search = 2.5f)
        {
            if (CanWalk) return true;
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, search, NavMesh.AllAreas)) return false;
            agent.enabled = true;
            agent.Warp(hit.position);
            return agent.isOnNavMesh;
        }

        /// <summary>
        /// Walks to a point on the NavMesh: tower, porch steps, yard, forest edge. Feet stay on the
        /// ground the whole way. If two people meet in a doorway and stall, the one that is stuck
        /// stops avoiding for a moment and slips past. Off the NavMesh (should not happen) it falls
        /// back to a straight, ground-following walk.
        /// </summary>
        public IEnumerator Go(Vector3 goal, float speed, float stopAt, float timeout, System.Func<bool> abort = null)
        {
            if (sittingNow) yield return StandUp();
            bool goalOnMesh = NavMesh.SamplePosition(goal, out NavMeshHit target, 4f, NavMesh.AllAreas);
            if (!goalOnMesh || !EnsureOnMesh())
            {
                yield return Stroll(goal, speed, stopAt, timeout);
                yield break;
            }
            agent.speed = speed;
            agent.stoppingDistance = stopAt;
            agent.isStopped = false;
            agent.SetDestination(target.position);
            // Inside to inside never goes out: the shortest NavMesh route between two rooms can run
            // out of the entrance and round the yard. Then they are moved there unseen instead.
            // Someone on the porch coming in is outside the tower even under the porch roof: their
            // way in through the entrance is the walk itself, never a jump past the player.
            if (Indoors(transform.position) && Indoors(target.position) && !OnPorch(transform.position))
            {
                for (float w = 0f; agent.pathPending && w < 1f; w += Time.deltaTime) yield return null;
                if (RouteLeavesTower())
                {
                    agent.ResetPath();
                    yield return MoveUnseen(target.position, timeout);
                    yield break;
                }
            }
            float stuck = 0f, ghostUntil = 0f, askAgain = 0f;
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                if (abort != null && abort()) break;
                if (!agent.isOnNavMesh) break;
                if (!agent.pathPending && agent.remainingDistance <= stopAt + 0.05f)
                {
                    // At the end of the route. If the route was only partial (a door on the way
                    // still shut, its carving not yet lifted) this is not the goal: ask again in
                    // a moment instead of standing there as if arrived.
                    Vector3 left = target.position - transform.position;
                    left.y = 0f;
                    if (agent.pathStatus == NavMeshPathStatus.PathComplete || left.magnitude <= stopAt + 0.35f) break;
                    askAgain -= Time.deltaTime;
                    if (askAgain <= 0f)
                    {
                        askAgain = 0.4f;
                        agent.SetDestination(target.position);
                    }
                    yield return null;
                    continue;
                }
                OpenDoorsAhead();
                bool stalled = !agent.pathPending && agent.velocity.sqrMagnitude < 0.01f && agent.remainingDistance > stopAt + 0.3f;
                stuck = stalled ? stuck + Time.deltaTime : 0f;
                if (stuck > 1.2f)
                {
                    agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                    ghostUntil = Time.time + 3f;
                    stuck = 0f;
                    agent.SetDestination(target.position);
                }
                if (ghostUntil > 0f && Time.time > ghostUntil)
                {
                    agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
                    ghostUntil = 0f;
                }
                yield return null;
            }
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            agent.speed = WalkSpeed;
            agent.stoppingDistance = 0.12f;
            SetSpeed(0f);
        }

        /// <summary>Outside the entrance door, near it (the porch, the steps): not in the tower.</summary>
        private static bool OnPorch(Vector3 feet)
        {
            Door entrance = Door.Find("entrance");
            if (entrance == null) return false;
            Vector3 frame = entrance.FramePosition;
            Vector2 flat = new Vector2(feet.x - frame.x, feet.z - frame.z);
            return entrance.SideOf(feet) < 0.15f && flat.magnitude < 7f && Mathf.Abs(feet.y - frame.y) < 2.5f;
        }

        private static bool Indoors(Vector3 feet) => Yanki.Atmosphere.InteriorVolume.InsulationAt(feet + Vector3.up) > 0.3f;

        private bool RouteLeavesTower()
        {
            if (!agent.hasPath) return false;
            Vector3[] corners = agent.path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                // Corners and the midpoints between them: a doorway out and back in is two corners.
                if (!Indoors(corners[i]) || !Indoors((corners[i] + corners[i - 1]) * 0.5f)) return true;
            }
            return false;
        }

        /// <summary>Goes to a point the moment neither where they stand nor where they go is in view.</summary>
        private IEnumerator MoveUnseen(Vector3 point, float timeout)
        {
            SetSpeed(0f);
            for (float t = 0f; t < Mathf.Max(timeout, 20f); t += Time.deltaTime)
            {
                ScareDirector scares = ScareDirector.Instance;
                bool seen = scares != null && (scares.BodyInView(gameObject) || scares.InView(point + Vector3.up * 1.6f)
                                               || scares.InView(point + Vector3.up * 0.3f));
                if (!seen)
                {
                    if (agent.enabled && agent.isOnNavMesh) agent.Warp(point);
                    else transform.position = point;
                    break;
                }
                yield return null;
            }
            SetSpeed(0f);
        }

        private void Settle(bool seated = false)
        {
            sittingNow = seated;
            SetAnim(SeatedHash, seated);
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat(SpeedHash, 0f);
        }

        // ------------------------------------------------------------------ outdoors and following

        /// <summary>Walks off the NavMesh (snow, porch, steps): straight line, feet kept on the ground.</summary>
        public IEnumerator Stroll(Vector3 goal, float speed, float stopAt = 0.15f, float timeout = 45f)
        {
            if (sittingNow) yield return StandUp();
            if (agent.enabled) agent.enabled = false;
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                Vector3 flat = goal - transform.position;
                flat.y = 0f;
                if (flat.magnitude <= stopAt) break;
                Vector3 step = flat.normalized * Mathf.Min(flat.magnitude, speed * Time.deltaTime);
                Vector3 next = transform.position + step;
                if (GroundBelow(next, out float groundY))
                    next.y = Mathf.MoveTowards(transform.position.y, groundY, 4f * Time.deltaTime);
                transform.position = next;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized), Time.deltaTime * 6f);
                SetSpeed(speed);
                OpenDoorsAhead();
                yield return null;
            }
            SetSpeed(0f);
        }

        /// <summary>Walks off on foot to a point and then disappears (turned away at the door).</summary>
        public void WalkAwayAndVanish(Vector3 goal)
        {
            StopMoving();
            Scripted = true;
            KeepEntranceShut = true;
            walk = StartCoroutine(WalkAway(goal));
        }

        private IEnumerator WalkAway(Vector3 goal)
        {
            // Out through the yard (the NavMesh routes them down the steps and through a gap in the
            // fence) and into the trees. They are gone only once nobody can see them any more.
            Vector3 exit = ForestExit(goal);
            float unseen = 0f;
            System.Func<bool> gone = () =>
            {
                if (Game.Player == null) return true;
                float distance = Vector3.Distance(Game.Player.transform.position, transform.position);
                bool seen = ScareDirector.Instance != null && ScareDirector.Instance.BodyInView(gameObject);
                // Only among the trees, past the yard: never out of nothing on the porch.
                Vector3 fromCentre = transform.position - new Vector3(0f, transform.position.y, -2f);
                bool inTrees = fromCentre.magnitude > 38f;
                unseen = !seen && inTrees && distance > 20f ? unseen + Time.deltaTime : 0f;
                return unseen > 1.5f || (inTrees && distance > 75f);
            };
            yield return Go(exit, 1.25f, 1f, 180f, gone);
            // Reached the far side of the trees and still in sight: keep walking until out of it.
            for (float t = 0f; t < 30f && !gone(); t += Time.deltaTime)
            {
                transform.position += transform.forward * 1.2f * Time.deltaTime;
                if (GroundBelow(transform.position, out float y)) transform.position = new Vector3(transform.position.x, y, transform.position.z);
                SetSpeed(1.2f);
                yield return null;
            }
            walk = null;
            gameObject.SetActive(false);
        }

        /// <summary>A point among the trees beyond the yard, roughly in the direction of the goal.</summary>
        private static Vector3 ForestExit(Vector3 goal)
        {
            Vector3 centre = new Vector3(0f, 0f, -2f);
            Vector3 dir = goal - centre;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1f) dir = Vector3.back;
            dir.Normalize();
            foreach (float radius in new[] { 60f, 55f, 50f, 46f })
            {
                for (int k = 0; k < 7; k++)
                {
                    float turn = (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2) * 12f;
                    Vector3 p = centre + Quaternion.Euler(0f, turn, 0f) * dir * radius;
                    if (NavMesh.SamplePosition(p, out NavMeshHit hit, 5f, NavMesh.AllAreas)) return hit.position;
                }
            }
            return goal;
        }

        /// <summary>Ground height under a point, ignoring this body's own colliders.</summary>
        private bool GroundBelow(Vector3 point, out float y)
        {
            y = point.y;
            float best = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 1.2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance < best) { best = hit.distance; y = hit.point.y; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Walks along with the player (a chore, the fuse room) instead of vanishing and reappearing.</summary>
        public void Follow(Transform target)
        {
            StopMoving();
            Scripted = true;
            following = target;
            walk = StartCoroutine(FollowRoutine(target));
        }

        public void StopFollowing()
        {
            if (following == null) return;
            StopMoving();
            SetSpeed(0f);
            if (CanWalk) { agent.isStopped = true; agent.ResetPath(); }
        }

        public bool IsFollowing => following != null;

        private IEnumerator FollowRoutine(Transform target)
        {
            const float keep = 1.8f;
            while (following == target && target != null)
            {
                float distance = Vector3.Distance(transform.position, target.position);
                bool targetOnMesh = NavMesh.SamplePosition(target.position, out NavMeshHit there, 1.5f, NavMesh.AllAreas);
                if (targetOnMesh) EnsureOnMesh();

                if (CanWalk && targetOnMesh)
                {
                    agent.isStopped = distance < keep;
                    if (!agent.isStopped) agent.SetDestination(there.position);
                    agent.speed = distance > 5f ? 2.4f : 1.3f;
                    OpenDoorsAhead();
                    yield return null;
                }
                else if (distance > keep)
                {
                    // Out in the snow: walk straight towards the player, a little behind.
                    yield return Stroll(target.position, distance > 6f ? 2.6f : 1.3f, keep, 0.25f);
                }
                else
                {
                    SetSpeed(0f);
                    Vector3 look = target.position - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 4f);
                    yield return null;
                }
            }
        }

        private void SetSpeed(float speed)
        {
            if (animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled) animator.SetFloat(SpeedHash, speed);
        }

        private void Update()
        {
            if (animator != null && animator.runtimeAnimatorController != null && CanWalk)
                animator.SetFloat(SpeedHash, agent.velocity.magnitude);
            WatchForSighting();
            UpdateShadow();
            CloseDoorsBehind();
            MakeWay();
            FaceWhileTalking();
            ScanForPlayer();
            UpdateGaze();
            MaybeMutter();
        }

        private bool talkFacing;
        private float lastTalkLine;

        private void OnFaceLine(string speakerId)
        {
            if (speakerId != residentId || Game.Player == null) return;
            if (Vector3.Distance(Game.Player.transform.position, transform.position) > 7f) return;
            talkFacing = true;
            lastTalkLine = Time.time;
        }

        /// <summary>
        /// Someone speaking to the player turns to face them (the whole body, not just the head),
        /// and stays turned until a moment after the conversation ends. Not while walking, and not
        /// a body on the floor.
        /// </summary>
        private void FaceWhileTalking()
        {
            if (!talkFacing || Game.Player == null) return;
            bool talking = Game.Dialogue != null && Game.Dialogue.IsBusy;
            if (!talking && Time.time - lastTalkLine > 2.5f)
            {
                talkFacing = false;
                return;
            }
            if (walk != null || following != null || sittingNow) return;
            if (CanWalk && agent.velocity.sqrMagnitude > 0.04f) return;
            var corpse = GetComponent<CorpsePose>();
            if (corpse != null && corpse.IsApplied) return;
            Vector3 to = Game.Player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            Quaternion goal = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 200f * Time.deltaTime);
        }

        private Vector3 lastPlayerPosition;
        private float makeWayCooldown;

        /// <summary>
        /// Standing in the player's way: step aside, to the side the player is not heading for,
        /// the way people do in a narrow corridor.
        /// </summary>
        private void MakeWay()
        {
            if (Game.Player == null) return;
            Vector3 playerPos = Game.Player.transform.position;
            Vector3 playerMove = (playerPos - lastPlayerPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
            lastPlayerPosition = playerPos;
            makeWayCooldown -= Time.deltaTime;
            if (makeWayCooldown > 0f || Scripted || walk != null || following != null || !CanWalk) return;
            if (Game.Dialogue != null && Game.Dialogue.IsBusy) return;
            Vector3 toMe = transform.position - playerPos;
            toMe.y = 0f;
            playerMove.y = 0f;
            if (toMe.magnitude > 1.3f || playerMove.magnitude < 0.6f) return;
            if (Vector3.Dot(playerMove.normalized, toMe.normalized) < 0.55f) return;
            Vector3 side = Vector3.Cross(Vector3.up, playerMove.normalized);
            if (Vector3.Dot(side, toMe) < 0f) side = -side;
            Vector3 aside = transform.position + side * 0.9f + playerMove.normalized * 0.2f;
            if (!NavMesh.SamplePosition(aside, out NavMeshHit hit, 0.6f, NavMesh.AllAreas))
            {
                aside = transform.position - side * 0.9f;
                if (!NavMesh.SamplePosition(aside, out hit, 0.6f, NavMesh.AllAreas)) return;
            }
            makeWayCooldown = 2.5f;
            walk = StartCoroutine(StepAside(hit.position));
        }

        private IEnumerator StepAside(Vector3 point)
        {
            yield return Go(point, 1.6f, 0.08f, 3f);
            walk = null;
        }

        // ------------------------------------------------------------------ the day-to-day

        private IEnumerator Routine()
        {
            yield return new WaitForSeconds(Random.Range(10f, 25f));
            while (true)
            {
                // Left somewhere by a scene (found in the basement, back from a look round, out of
                // the radio room): after a while they make their own way back to where they stay.
                for (float t = 0f, wait = Random.Range(routinePause.x, routinePause.y); t < wait; t += 1f)
                {
                    yield return new WaitForSeconds(1f);
                    // A scene that took them somewhere and never let go: after half a minute with
                    // nothing happening they are free again (and walk back below).
                    if (Scripted && Time.time - scriptedAt > ForgottenAfter && walk == null && following == null && chatPartner == null
                        && HeldByStory != null && !HeldByStory(this) && CanGoHomeNow() && !IsRoomHome(home))
                    {
                        Debug.Log($"[ResidentBrain] {residentId}: left behind by a scene, going back to the guest room.", this);
                        Scripted = false;
                    }
                    // A home a scene left them with out in a corridor (by a door, at the stairs) is
                    // no place to stay: they go back to the guest room and take a free seat there.
                    if (!Scripted && walk == null && following == null && !IsRoomHome(home) && CanGoHomeNow())
                    {
                        string seat = FreeSeat();
                        Transform s = seat != null ? GuestCast.Instance.SpotPoint(seat) : null;
                        if (s != null)
                        {
                            WalkTo(s, true);
                            while (walk != null) yield return null;
                            continue;
                        }
                    }
                    if (!Scripted && walk == null && following == null && home != null && AwayFromHome())
                    {
                        strayedFor += 1f;
                        if (strayedFor > 18f && CanGoHomeNow())
                        {
                            strayedFor = 0f;
                            WalkTo(home, homeSeated);
                            while (walk != null) yield return null;
                        }
                    }
                    else strayedFor = 0f;
                }
                if (Scripted || chatPartner != null || walk != null || GuestCast.Instance == null || home == null) continue;
                if (Game.Dialogue != null && Game.Dialogue.IsBusy) continue;
                if (Game.Player != null && Vector3.Distance(Game.Player.transform.position, transform.position) < 2.5f) continue;

                // Change seats (a table chair, the rocking chair, a free armchair), look out of a
                // window, wander into the radio room if its door was left open, or go do the thing
                // they do. Never stand about in the middle of the room.
                float roll = Random.value;
                // Worn down (late days, some of them): now and then something not right.
                if (Unravel > 0 && Random.value < 0.18f + 0.12f * Unravel)
                {
                    yield return OddBehaviour();
                    if (Scripted || home == null) continue;
                    WalkTo(home, homeSeated);
                    while (walk != null) yield return null;
                    continue;
                }
                if (roll > 0.82f && CanChat())
                {
                    // Have a word with someone: walk over, stand facing them, talk with the hands.
                    yield return ChatWithSomeone();
                    if (Scripted || home == null) continue;
                    WalkTo(home, homeSeated);
                    while (walk != null) yield return null;
                    continue;
                }
                bool sit = roll < 0.4f;
                string errand = sit ? FreeSeat() : roll < 0.62f ? WindowSpot() : roll < 0.74f ? RadioRoomSpot() : roll < 0.9f ? HabitSpot() : null;
                if (errand == null) continue;
                Transform spot = GuestCast.Instance.SpotPoint(errand);
                if (spot == null) continue;

                Reserve(spot);
                WalkTo(spot, sit, false);
                while (walk != null) yield return null;
                yield return new WaitForSeconds(sit ? Random.Range(30f, 70f) : Random.Range(12f, 28f));
                Release(spot);
                if (Scripted || home == null) continue;
                WalkTo(home, homeSeated);
                while (walk != null) yield return null;
            }
        }

        private float strayedFor;

        /// <summary>Seats and windows of the guest room (and the small room's window): where they live by day.</summary>
        private static bool IsRoomHome(Transform spot)
        {
            if (GuestCast.Instance == null) return true;
            // A spot a scene made for the moment and threw away: nowhere to stay.
            if (spot == null) return false;
            foreach (string n in DaySeats) if (GuestCast.Instance.SpotPoint(n) == spot) return true;
            foreach (string n in WindowSpots) if (GuestCast.Instance.SpotPoint(n) == spot) return true;
            for (int i = 0; i < 8; i++) if (GuestCast.Instance.SpotPoint("guest" + i) == spot) return true;
            return false;
        }

        // ------------------------------------------------------------------ talking to each other

        private ResidentBrain chatPartner;
        private float lastChat = -999f;

        /// <summary>True while standing with someone else, talking.</summary>
        public bool InChat => chatPartner != null;

        private bool CanChat() => Time.time - lastChat > 90f && GuestCast.Instance != null;

        private IEnumerator ChatWithSomeone()
        {
            lastChat = Time.time;
            ResidentBrain partner = null;
            float best = 12f;
            foreach (ResidentBrain other in FindObjectsByType<ResidentBrain>(FindObjectsSortMode.None))
            {
                if (other == this || other.Scripted || other.walk != null || other.following != null || other.chatPartner != null) continue;
                if (Time.time - other.lastChat < 40f) continue;
                float d = Vector3.Distance(other.transform.position, transform.position);
                if (d < best) { best = d; partner = other; }
            }
            if (partner == null) yield break;
            partner.lastChat = Time.time;
            chatPartner = partner;
            partner.chatPartner = this;

            // Seated partner: stand in front of their seat. Standing partner: both meet half way,
            // a little over a metre apart, facing each other.
            Vector3 them = partner.transform.position;
            Vector3 meet;
            if (partner.sittingNow) meet = them + partner.transform.forward * 1.05f;
            else
            {
                Vector3 dir = transform.position - them;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
                meet = them + dir.normalized * 1.1f;
            }
            if (NavMesh.SamplePosition(meet, out NavMeshHit hit, 0.8f, NavMesh.AllAreas)) meet = hit.position;
            yield return Go(meet, WalkSpeed, 0.1f, 25f, () => Scripted || partner == null || partner.Scripted || partner.walk != null);
            if (Scripted || partner == null || partner.Scripted || (partner.transform.position - transform.position).sqrMagnitude > 2.6f)
            {
                EndChat(partner);
                yield break;
            }

            // Turn to each other.
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                FaceTowards(partner.transform.position, 300f);
                if (!partner.sittingNow) partner.FaceTowards(transform.position, 300f);
                yield return null;
            }

            // Within earshot of the player, they actually say something (about the player, or
            // between themselves); otherwise it is just two people talking with their hands.
            ChatScript script = Game.Player != null && Vector3.Distance(Game.Player.transform.position, transform.position) < 12f && ChatWriter != null
                ? ChatWriter(residentId, partner.residentId) : null;
            if (script != null && script.lines != null && script.lines.Length > 0)
            {
                yield return SpeakChat(partner, script);
                EndChat(partner);
                yield break;
            }

            // Take turns talking (one gestures while the other listens).
            float length = Random.Range(14f, 26f);
            bool mine = Random.value < 0.5f;
            float turn = 0f;
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                if (Scripted || partner == null || partner.Scripted || partner.walk != null || partner.chatPartner != this) break;
                if (Game.Dialogue != null && Game.Dialogue.IsBusy && Game.Player != null && Vector3.Distance(Game.Player.transform.position, transform.position) < 4f) break;
                FaceTowards(partner.transform.position, 220f);
                if (!partner.sittingNow) partner.FaceTowards(transform.position, 220f);
                turn -= Time.deltaTime;
                if (turn <= 0f)
                {
                    mine = !mine;
                    turn = Random.Range(2.5f, 5.5f);
                    GuestCast.Instance.SetTalking(residentId, mine);
                    GuestCast.Instance.SetTalking(partner.residentId, !mine);
                }
                yield return null;
            }
            EndChat(partner);
        }

        /// <summary>What two residents say to each other (written by the day's story).</summary>
        public class ChatScript
        {
            public string[] lines;
            /// <summary>Per line: true when the second of the two says it.</summary>
            public bool[] bySecond;
            /// <summary>Talk about the player: it stops once the player is noticed.</summary>
            public bool aboutPlayer;
            public string firstName, secondName;
        }

        /// <summary>Set by the story: lines for a chat between two residents (ids), or null for none.</summary>
        public static System.Func<string, string, ChatScript> ChatWriter;

        /// <summary>
        /// Line by line, taking turns. Talk about the player stops as soon as either of them notices
        /// the player (the line being said is finished, nothing after it); then they look round at
        /// the player. Anything else goes on, with a glance at the player now and then.
        /// </summary>
        private IEnumerator SpeakChat(ResidentBrain partner, ChatScript script)
        {
            bool caught = false;
            for (int i = 0; i < script.lines.Length; i++)
            {
                if (Scripted || partner == null || partner.Scripted || partner.chatPartner != this) break;
                if (script.aboutPlayer && (noticed || partner.noticed))
                {
                    caught = true;
#if UNITY_EDITOR
                    Debug.Log("[Chat] " + residentId + "/" + partner.residentId + " fell silent after line " + i + " of " + script.lines.Length);
#endif
                    break;
                }
                ResidentBrain speaker = script.bySecond != null && i < script.bySecond.Length && script.bySecond[i] ? partner : this;
                ResidentBrain listener = speaker == this ? partner : this;
                if (GuestCast.Instance != null)
                {
                    GuestCast.Instance.SetTalking(speaker.residentId, true);
                    GuestCast.Instance.SetTalking(listener.residentId, false);
                }
                if (Game.Dialogue != null)
                    yield return Game.Dialogue.Gossip(speaker.residentId, new[] { script.lines[i] }, speaker == this ? script.secondName : script.firstName, null);
                yield return new WaitForSeconds(Random.Range(0.4f, 1.1f));
            }
            if (caught || (script.aboutPlayer && (noticed || partner.noticed)))
            {
                // Caught at it: silence, and both look at the player for a long moment.
                if (GuestCast.Instance != null)
                {
                    GuestCast.Instance.SetTalking(residentId, false);
                    GuestCast.Instance.SetTalking(partner.residentId, false);
                }
                if (look != null) look.ClearLook();
                if (partner.look != null) partner.look.ClearLook();
                chatPartner = null;
                partner.chatPartner = null;
                for (float t = 0f; t < 2.5f && Game.Player != null; t += Time.deltaTime)
                {
                    FaceTowards(Game.Player.transform.position, 120f);
                    if (!partner.sittingNow) partner.FaceTowards(Game.Player.transform.position, 120f);
                    yield return null;
                }
            }
        }

        private void EndChat(ResidentBrain partner)
        {
            if (GuestCast.Instance != null)
            {
                GuestCast.Instance.SetTalking(residentId, false);
                if (partner != null) GuestCast.Instance.SetTalking(partner.residentId, false);
            }
            if (partner != null && partner.chatPartner == this) partner.chatPartner = null;
            chatPartner = null;
            if (look != null && !Scripted) look.ClearLook();
            if (partner != null && partner.look != null && !partner.Scripted) partner.look.ClearLook();
        }

        // ------------------------------------------------------------------ eyes and glances

        private const float SightRange = 7f;
        private const float SightHalfAngle = 62f;
        // Within this they notice the player even behind them, and turn round to face them.
        private const float NoticeRange = 4f;
        private const float GlanceRange = 3f;

        private LookAtPlayer look;
        private float scanRadius;
        private bool seesPlayer, noticed;
        private float glanceTimer = 5f, glanceEnd, chatGlanceTimer = 3f;
        private bool glancing;

        /// <summary>The eyes have the player: in front, within 4 m, nothing (wall, glass) in the way.</summary>
        public bool SeesPlayer => seesPlayer;

        /// <summary>Knows the player is there: sees them, or the player is within 2 m in the same space.</summary>
        public bool NoticesPlayer => noticed;

        private Vector3 Eyes => head != null ? head.position : transform.position + Vector3.up * 1.6f;

        /// <summary>
        /// The eyes sweep outwards from the face to 4 m and start again (a few times a second):
        /// the player is seen when the sweep reaches them inside the field of view and a ray from
        /// the eyes reaches their head, chest or waist without hitting anything. Walls, doors and
        /// window glass stop it. Once seen, they stay seen while the line stays clear.
        /// </summary>
        private void ScanForPlayer()
        {
            bool was = seesPlayer;
            seesPlayer = false;
            noticed = false;
            if (Game.Player == null || !isActiveAndEnabled) return;
            scanRadius += Time.deltaTime * 9f;
            if (scanRadius > SightRange) scanRadius = 0.25f;
            Vector3 eye = Eyes;
            Vector3 pivot = Game.Player.transform.position;
            Vector3 forward = head != null ? Vector3.Slerp(transform.forward, head.forward, 0.5f) : transform.forward;
            forward.y = 0f;
            Vector3[] points = { pivot + Vector3.up * 0.7f, pivot + Vector3.up * 0.2f, pivot - Vector3.up * 0.35f };
            foreach (Vector3 point in points)
            {
                Vector3 to = point - eye;
                float d = to.magnitude;
                if (d > SightRange) continue;
                Vector3 flat = new Vector3(to.x, 0f, to.z);
                if (flat.sqrMagnitude > 0.01f && Vector3.Angle(forward, flat) > SightHalfAngle) continue;
                if (!was && d > scanRadius) continue;
                if (!LineClear(eye, point)) continue;
                seesPlayer = true;
                break;
            }
            Vector3 feet = pivot - Vector3.up * 0.95f;
            float near = Vector3.Distance(new Vector3(feet.x, 0f, feet.z), new Vector3(transform.position.x, 0f, transform.position.z));
            noticed = seesPlayer || (near < NoticeRange && Mathf.Abs(feet.y - transform.position.y) < 1.2f && LineClear(eye, pivot + Vector3.up * 0.2f));
        }

        /// <summary>Nothing but the player (or this body, or another resident) between the two points.</summary>
        private bool LineClear(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float length = dir.magnitude;
            if (length < 0.01f) return true;
            RaycastHit[] hits = Physics.RaycastAll(from, dir / length, length, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                Transform t = hit.collider.transform;
                if (t.IsChildOf(transform)) continue;
                if (Game.Player != null && t.IsChildOf(Game.Player.transform)) continue;
                if (hit.collider.GetComponentInParent<ResidentBrain>() != null) continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Where the eyes go when nothing scripted owns them. The player, if noticed within 4 m
        /// (LookAtPlayer does that); within 2 m a turn of the body if the player is behind (just
        /// the head if to the side). Talking with someone: at them, with a look round at a
        /// noticed player now and then. Otherwise, now and then, a glance at anyone within 3 m.
        /// </summary>
        private void UpdateGaze()
        {
            if (look == null || Scripted || Game.Player == null)
            {
                if (glancing && look != null) look.ClearLook();
                glancing = false;
                return;
            }
            Vector3 player = Game.Player.transform.position;
            Vector3 toPlayer = player - transform.position;
            toPlayer.y = 0f;
            float playerDistance = toPlayer.magnitude;

            // Behind them and close: they turn round. To the side: the head alone (LookAtPlayer).
            if (noticed && playerDistance < NoticeRange && walk == null && !sittingNow && following == null && chatPartner == null)
            {
                float angle = Vector3.Angle(transform.forward, toPlayer);
                if (angle > 105f || turningToPlayer)
                {
                    turningToPlayer = angle > 25f;
                    FaceTowards(player, 170f);
                }
            }
            else turningToPlayer = false;

            if (chatPartner != null)
            {
                // At the one they are talking to; a noticed player draws a look now and then.
                chatGlanceTimer -= Time.deltaTime;
                bool atPlayer = noticed && playerDistance < SightRange && chatGlanceTimer < 1.6f;
                if (chatGlanceTimer <= 0f) chatGlanceTimer = Random.Range(3.5f, 7f);
                if (atPlayer) look.ClearLook();
                else look.LookAt(chatPartner.Eyes, 0.1f);
                glancing = false;
                return;
            }

            if (glancing && Time.time > glanceEnd)
            {
                glancing = false;
                look.ClearLook();
            }
            if (noticed && playerDistance < SightRange)
            {
                if (glancing)
                {
                    glancing = false;
                    look.ClearLook();
                }
                return;
            }
            glanceTimer -= Time.deltaTime;
            if (glanceTimer > 0f || glancing) return;
            glanceTimer = Random.Range(6f, 15f);
            ResidentBrain nearest = null;
            float best = GlanceRange;
            foreach (ResidentBrain other in FindObjectsByType<ResidentBrain>(FindObjectsSortMode.None))
            {
                if (other == this || !other.isActiveAndEnabled) continue;
                float d = Vector3.Distance(other.transform.position, transform.position);
                if (d < best && LineClear(Eyes, other.Eyes)) { best = d; nearest = other; }
            }
            if (nearest == null) return;
            look.LookAt(nearest.Eyes, 0.05f);
            glancing = true;
            glanceEnd = Time.time + Random.Range(1.4f, 3f);
        }

        private bool turningToPlayer;

        // ------------------------------------------------------------------ alone, and worn down

        /// <summary>Set by the story: a line said to nobody (id, worn-down level), or null.</summary>
        public static System.Func<string, int, string> MutterWriter;

        /// <summary>0 = fine; 1-2 = fraying (late days): odd things in the routine, darker muttering.</summary>
        public int Unravel { get; set; }

        private float mutterTimer = 30f;

        /// <summary>
        /// Alone (nobody within 4 m) and unaware of the player, who is close enough to hear (6 m,
        /// even through a wall): now and then a line to themselves. Never when noticed.
        /// </summary>
        private void MaybeMutter()
        {
            if (MutterWriter == null || Scripted || chatPartner != null || Game.Player == null || Game.Dialogue == null) return;
            mutterTimer -= Time.deltaTime;
            if (mutterTimer > 0f) return;
            mutterTimer = Random.Range(40f, 90f) / (1f + Unravel * 0.5f);
            if (noticed || Game.Dialogue.IsBusy) return;
            if (Vector3.Distance(Game.Player.transform.position, transform.position) > 6f) return;
            foreach (ResidentBrain other in FindObjectsByType<ResidentBrain>(FindObjectsSortMode.None))
                if (other != this && Vector3.Distance(other.transform.position, transform.position) < 4f) return;
            string line = MutterWriter(residentId, Unravel);
            if (!string.IsNullOrEmpty(line)) StartCoroutine(Game.Dialogue.Gossip(residentId, new[] { line }, null, () => noticed));
        }

        /// <summary>One of the things a fraying mind does: face a wall, stare, pace, or freeze.</summary>
        private IEnumerator OddBehaviour()
        {
            int kind = Random.Range(0, 4);
            StartCoroutine(NoteOddIfSeen(kind));
            if (sittingNow) { walk = StartCoroutine(StandAndStay()); while (walk != null) yield return null; }
            if (!CanWalk && !EnsureOnMesh()) yield break;
            switch (kind)
            {
                case 0:
                {
                    // Into a corner of the room, face to the wall, a long while.
                    Vector3 from = transform.position + Vector3.up * 1.4f;
                    Vector3 best = Vector3.zero, normal = Vector3.zero;
                    float bestD = 4f;
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 dir = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                        if (Physics.Raycast(from, dir, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore) && hit.distance < bestD
                            && hit.collider.GetComponentInParent<ResidentBrain>() == null && Mathf.Abs(hit.normal.y) < 0.3f)
                        { bestD = hit.distance; best = hit.point; normal = hit.normal; }
                    }
                    if (normal == Vector3.zero) yield break;
                    Vector3 stand = best + normal * 0.4f;
                    stand.y = transform.position.y;
                    if (UnityEngine.AI.NavMesh.SamplePosition(stand, out UnityEngine.AI.NavMeshHit nh, 0.5f, UnityEngine.AI.NavMesh.AllAreas)) stand = nh.position;
                    yield return Go(stand, WalkSpeed * 0.8f, 0.08f, 20f, () => Scripted);
                    for (float t = 0f, hold = Random.Range(15f, 28f); t < hold && !Scripted; t += Time.deltaTime)
                    {
                        FaceTowards(transform.position - normal, 90f);
                        yield return null;
                    }
                    break;
                }
                case 1:
                {
                    // A long, unblinking stare at the player, wherever they are in the room.
                    if (Game.Player == null || Vector3.Distance(Game.Player.transform.position, transform.position) > 10f) yield break;
                    if (look != null) look.FixedStare = true;
                    for (float t = 0f; t < 10f && !Scripted && Game.Player != null; t += Time.deltaTime)
                    {
                        FaceTowards(Game.Player.transform.position, 60f);
                        yield return null;
                    }
                    if (look != null) look.FixedStare = false;
                    break;
                }
                case 2:
                {
                    // Pacing: back and forth along a short line, too fast, several times.
                    Vector3 a = transform.position;
                    Vector3 b = a + transform.forward * 2.2f;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(b, out UnityEngine.AI.NavMeshHit bh, 0.6f, UnityEngine.AI.NavMesh.AllAreas)) yield break;
                    b = bh.position;
                    for (int i = 0; i < 6 && !Scripted; i++) yield return Go(i % 2 == 0 ? b : a, 1.7f, 0.1f, 6f, () => Scripted);
                    break;
                }
                default:
                {
                    // Stopped dead, head down, utterly still.
                    if (look != null) look.LookAt(transform.position + transform.forward * 0.6f, 0.25f);
                    for (float t = 0f, hold = Random.Range(8f, 14f); t < hold && !Scripted; t += Time.deltaTime) yield return null;
                    if (look != null) look.ClearLook();
                    break;
                }
            }
        }

        /// <summary>If the player sees it within a few seconds, it goes in the notebook.</summary>
        private IEnumerator NoteOddIfSeen(int kind)
        {
            for (float t = 0f; t < 12f; t += 0.5f)
            {
                yield return new WaitForSeconds(0.5f);
                Vector3 eyes = head != null ? head.position : transform.position + Vector3.up * 1.6f;
                if (ScareDirector.Instance == null || Game.Player == null) yield break;
                if (Vector3.Distance(Game.Player.transform.position, transform.position) > 12f || !ScareDirector.Instance.IsSeen(eyes)) continue;
                string[] notes =
                {
                    "Bir köşede yüzü duvara dönük, kıpırdamadan duruyordu.",
                    "Uzun süre gözünü kırpmadan bana baktı.",
                    "Aynı iki adımı bir ileri bir geri, hızlı hızlı yürüyordu.",
                    "Odanın ortasında başı önünde, donmuş gibi duruyordu."
                };
                Yanki.UI.Journal.Add(residentId, "odd", notes[Mathf.Clamp(kind, 0, 3)]);
                yield break;
            }
        }

        private IEnumerator StandAndStay()
        {
            yield return StandUp();
            walk = null;
        }

        private void FaceTowards(Vector3 point, float degreesPerSecond)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), degreesPerSecond * Time.deltaTime);
        }
        private static readonly string[] WindowSpots = { "guest_window", "guest_window_west", "small_window" };
        private static readonly string[] RadioSpots = { "radio_window_west", "radio_window_east", "radio_watch" };

        private bool AwayFromHome() => home != null && (transform.position - home.position).sqrMagnitude > 2.25f && !sittingNow;

        /// <summary>Not while the player is right beside them or something is being said to them.</summary>
        private bool CanGoHomeNow()
        {
            if (Game.Dialogue != null && Game.Dialogue.IsBusy) return false;
            return Game.Player == null || Vector3.Distance(Game.Player.transform.position, transform.position) > 2f;
        }

        private string WindowSpot()
        {
            var cast = GuestCast.Instance;
            int start = Random.Range(0, WindowSpots.Length);
            for (int i = 0; i < WindowSpots.Length; i++)
            {
                string name = WindowSpots[(start + i) % WindowSpots.Length];
                Transform spot = cast.SpotPoint(name);
                if (spot != null && !SpotTaken(spot)) return name;
            }
            return null;
        }

        /// <summary>The operator's room is off limits, unless the door was left standing open.</summary>
        private string RadioRoomSpot()
        {
            Door door = Door.Find("radio");
            if (door == null || door.OpenAmount < 0.5f) return null;
            string name = RadioSpots[Random.Range(0, RadioSpots.Length)];
            Transform spot = GuestCast.Instance.SpotPoint(name);
            return spot != null && !SpotTaken(spot) ? name : null;
        }

        private bool SpotTaken(Transform spot)
        {
            if (reserved.TryGetValue(spot, out ResidentBrain owner) && owner != null && owner != this) return true;
            foreach (ResidentBrain other in FindObjectsByType<ResidentBrain>(FindObjectsSortMode.None))
                if (other != this && (other.transform.position - spot.position).sqrMagnitude < 0.5f) return true;
            return false;
        }

        private static readonly System.Collections.Generic.Dictionary<Transform, ResidentBrain> reserved =
            new System.Collections.Generic.Dictionary<Transform, ResidentBrain>();
        private static readonly string[] DaySeats = { "seat_sofa0", "seat_sofa1", "seat_sofa2", "seat_rocking", "guest0", "guest1", "guest5" };

        private void Reserve(Transform spot) => reserved[spot] = this;

        private void Release(Transform spot)
        {
            if (spot != null && reserved.TryGetValue(spot, out ResidentBrain owner) && owner == this) reserved.Remove(spot);
        }

        /// <summary>A seat nobody sits in, is walking to, or calls home.</summary>
        private string FreeSeat()
        {
            var cast = GuestCast.Instance;
            int start = Random.Range(0, DaySeats.Length);
            for (int i = 0; i < DaySeats.Length; i++)
            {
                string name = DaySeats[(start + i) % DaySeats.Length];
                Transform seat = cast.SpotPoint(name);
                if (seat == null || seat == home) continue;
                if (reserved.TryGetValue(seat, out ResidentBrain owner) && owner != null && owner != this) continue;
                bool taken = false;
                foreach (ResidentBrain other in FindObjectsByType<ResidentBrain>(FindObjectsSortMode.None))
                {
                    if (other == this) continue;
                    if (other.home == seat || (other.transform.position - seat.position).sqrMagnitude < 0.5f) taken = true;
                }
                if (!taken) return name;
            }
            return null;
        }

        private string HabitSpot()
        {
            switch (habit)
            {
                case "window": return "guest_window";
                case "bag": return "entrance_inside";
                case "radio": return "radio_desk_stand";
                case "basement": return "basement_stair";
                default: return null;
            }
        }

        /// <summary>The player has to see it happen (and be near enough to make it out).</summary>
        private void WatchForSighting()
        {
            if (string.IsNullOrEmpty(habit) || Game.World == null || ScareDirector.Instance == null || Game.Player == null) return;
            if (Game.World.HasSighting(residentId, habit)) return;
            bool doingIt;
            if (habit == "axe" || habit == "bite") doingIt = Vector3.Distance(Game.Player.transform.position, transform.position) < 3.2f;
            else
            {
                string spotName = HabitSpot();
                Transform spot = spotName != null && GuestCast.Instance != null ? GuestCast.Instance.SpotPoint(spotName) : null;
                doingIt = walk == null && spot != null && Vector3.Distance(spot.position, transform.position) < 0.6f
                          && Vector3.Distance(Game.Player.transform.position, transform.position) < 14f;
            }
            Vector3 eyes = head != null ? head.position : transform.position + Vector3.up * 1.6f;
            seenFor = doingIt && ScareDirector.Instance.IsSeen(eyes) ? seenFor + Time.deltaTime : 0f;
            if (seenFor < 1.2f) return;
            Game.World.AddSighting(residentId, habit);
            if (Game.Dialogue != null && !Game.Dialogue.IsBusy) StartCoroutine(Game.Dialogue.Think("sighting." + habit));
        }

        // ------------------------------------------------------------------ the black shape

        private void UpdateShadow()
        {
            if (Game.World == null || Game.World.day < 6 || Game.Player == null || ScareDirector.Instance == null) return;
            float distance = Vector3.Distance(Game.Player.transform.position, transform.position);
            Vector3 eyes = head != null ? head.position : transform.position + Vector3.up * 1.6f;
            if (!shadowed && shadowDay != Game.World.day && walk != null && distance > 6.5f && distance < 14f && ScareDirector.Instance.IsSeen(eyes))
            {
                // Once a day: walking toward the player from the far end, it is only a silhouette.
                shadowDay = Game.World.day;
                SetShadow(true);
                if (ScareDirector.Instance.Audio != null) ScareDirector.Instance.Audio.PlayAt(ScareSound.Footsteps, transform.position, 0.6f, 20f);
            }
            if (shadowed && distance < 3.2f) SetShadow(false);
        }

        private void SetShadow(bool on)
        {
            shadowed = on;
            if (renderers == null) return;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                if (on)
                {
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, new Color(0.01f, 0.01f, 0.012f));
                    r.SetPropertyBlock(block);
                }
                else r.SetPropertyBlock(null);
            }
        }

        // ------------------------------------------------------------------ helpers

        private void OpenDoorsAhead()
        {
            Vector3 ahead = transform.position + transform.forward * 0.9f + Vector3.up;
            foreach (Collider c in Physics.OverlapSphere(ahead, 0.7f, ~0, QueryTriggerInteraction.Collide))
            {
                Door door = c.GetComponentInParent<Door>();
                if (door == null || door.IsOpen || door == KeepShut) continue;
                // Residents never go out on their own: only a scene (or following the player out) opens the entrance.
                if (door.DoorId == "entrance" && (KeepEntranceShut || (!Scripted && following == null))) continue;
                // A hand on the handle as it swings open (never a door opening by itself).
                var hand = GetComponent<GuestActing>();
                if (hand == null && GetComponent<Animator>() != null && GetComponent<Animator>().isHuman) hand = gameObject.AddComponent<GuestActing>();
                if (hand != null) hand.TouchHandle(door, 0.8f);
                door.SetOpen(true);
                // Room doors they open on their own they close again behind them (not the
                // entrance, and not while following the player or in a scene).
                if (door.DoorId != "entrance" && !Scripted && following == null && !openedByMe.Contains(door)) openedByMe.Add(door);
            }
        }

        private readonly System.Collections.Generic.List<Door> openedByMe = new System.Collections.Generic.List<Door>();

        /// <summary>Once through and a couple of steps on, the door they opened is pulled shut, if nobody is in it.</summary>
        private void CloseDoorsBehind()
        {
            for (int i = openedByMe.Count - 1; i >= 0; i--)
            {
                Door door = openedByMe[i];
                if (door == null || !door.IsOpen || Scripted) { openedByMe.RemoveAt(i); continue; }
                Vector3 frame = door.FramePosition;
                Vector3 me = transform.position;
                if (Mathf.Abs(me.y - frame.y) > 1.5f || new Vector2(me.x - frame.x, me.z - frame.z).magnitude < 1.7f) continue;
                if (new Vector2(me.x - frame.x, me.z - frame.z).magnitude > 6f) { openedByMe.RemoveAt(i); continue; }
                bool blocked = Game.Player != null && Vector3.Distance(Game.Player.transform.position, frame) < 1.8f;
                foreach (ResidentBrain other in FindObjectsByType<ResidentBrain>(FindObjectsSortMode.None))
                    if (other != this && Vector3.Distance(other.transform.position, frame) < 1.5f) blocked = true;
                if (blocked) continue;
                door.SetOpen(false);
                openedByMe.RemoveAt(i);
            }
        }

        private void SetAnim(int hash, bool value)
        {
            if (animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled) animator.SetBool(hash, value);
        }

#if UNITY_EDITOR
        public void Configure(string id, string habitName)
        {
            residentId = id;
            habit = habitName;
        }
#endif
    }
}
