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
        public bool Scripted { get; set; }

        public bool CanWalk => agent != null && agent.enabled && agent.isOnNavMesh;

        /// <summary>
        /// Someone outside who has not been let in: the entrance stays shut in front of them
        /// (they never push it open on their own). Cleared when the player lets them in.
        /// </summary>
        public bool KeepEntranceShut { get; set; }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponent<Animator>();
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            if (animator != null && animator.isHuman) head = animator.GetBoneTransform(HumanBodyBones.Head);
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
        }

        /// <summary>Puts the person at a spot instantly (they come in from outside, a new day).</summary>
        public void Warp(Transform spot, bool seated)
        {
            StopMoving();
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
        /// Nobody sits: the seated clips never matched the props. A seat spot means "stand beside
        /// it", half a metre in front, facing the same way.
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
            SetAnim(SeatedHash, false);
            yield return Go(goal, WalkSpeed, 0.12f, 60f);
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, spot.rotation, t / 0.4f);
                yield return null;
            }
            transform.rotation = spot.rotation;
            Settle();
            walk = null;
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
            float stuck = 0f, ghostUntil = 0f;
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                if (abort != null && abort()) break;
                if (!agent.isOnNavMesh) break;
                if (!agent.pathPending && agent.remainingDistance <= stopAt + 0.05f) break;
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

        private void Settle()
        {
            SetAnim(SeatedHash, false);
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat(SpeedHash, 0f);
        }

        // ------------------------------------------------------------------ outdoors and following

        /// <summary>Walks off the NavMesh (snow, porch, steps): straight line, feet kept on the ground.</summary>
        public IEnumerator Stroll(Vector3 goal, float speed, float stopAt = 0.15f, float timeout = 45f)
        {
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
                Vector3 eyes = head != null ? head.position : transform.position + Vector3.up * 1.6f;
                bool seen = ScareDirector.Instance != null && ScareDirector.Instance.IsSeen(eyes);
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
            MakeWay();
            FaceWhileTalking();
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
            if (walk != null || following != null) return;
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
                yield return new WaitForSeconds(Random.Range(routinePause.x, routinePause.y));
                if (Scripted || walk != null || GuestCast.Instance == null || home == null) continue;
                if (Game.Dialogue != null && Game.Dialogue.IsBusy) continue;
                if (Game.Player != null && Vector3.Distance(Game.Player.transform.position, transform.position) < 2.5f) continue;

                float roll = Random.value;
                string errand = roll < 0.3f ? "stove_stand" : roll < 0.5f ? "guest_window" : roll < 0.75f ? HabitSpot() : null;
                if (errand == null) continue;
                Transform spot = GuestCast.Instance.SpotPoint(errand);
                if (spot == null) continue;

                WalkTo(spot, false, false);
                while (walk != null) yield return null;
                yield return new WaitForSeconds(Random.Range(12f, 28f));
                if (Scripted || home == null) continue;
                if (Scripted || home == null) continue;
                WalkTo(home, homeSeated);
                while (walk != null) yield return null;
            }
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
                if (door == null || door.IsOpen) continue;
                if (KeepEntranceShut && door.DoorId == "entrance") continue;
                door.SetOpen(true);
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
