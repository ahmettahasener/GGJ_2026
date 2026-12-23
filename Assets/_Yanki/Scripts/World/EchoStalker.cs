using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Yanki.Core;
using Yanki.Player;

namespace Yanki.World
{
    /// <summary>
    /// The Echo's true shape (a flayed, eyeless creature with a split jaw). Hidden until a
    /// chase: it appears in the storm behind the player and runs them down; if it reaches them it
    /// takes the camera: the view snaps to it, it lunges into the lens with the head twitching and
    /// the arms raised, the scream plays, then the story ends the run.
    /// </summary>
    public class EchoStalker : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        [SerializeField] private Animator animator;
        [SerializeField] private AudioSource voice;
        [SerializeField] private AudioClip scream;
        [SerializeField] private AudioClip growl;
        [SerializeField] private float runSpeed = 5.4f;
        [SerializeField] private float catchDistance = 1.4f;
        [SerializeField] private float spawnDistance = 24f;
        [SerializeField] private float lungeSeconds = 1.5f;
        [Tooltip("How far in front of the lens its head ends up.")]
        [SerializeField] private float lungeNearDistance = 0.62f;
        [Tooltip("How far the jaw drops in the lunge, in degrees.")]
        [SerializeField] private float jawOpenDegrees = 58f;
        [Tooltip("Scales the torch-like light on its face in the lunge (lower for pale skin).")]
        [SerializeField] private float faceLightScale = 1f;
        [Tooltip("How far apart its hands reach either side of the lens (wide keeps them off the face).")]
        [SerializeField] private float armSpread = 0.45f;
        [Header("Rig (non-humanoid bodies)")]
        [SerializeField] private Transform rigHead;
        [SerializeField] private Transform rigNeck;
        [SerializeField] private Transform rigSpine;
        [SerializeField] private Transform rigLeftArm;
        [SerializeField] private Transform rigLeftFore;
        [SerializeField] private Transform rigRightArm;
        [SerializeField] private Transform rigRightFore;
        [SerializeField] private Transform rigJaw;
        [Tooltip("A bone at the front of the face: the lunge turns the head so it points into the lens.")]
        [SerializeField] private Transform rigFaceTip;
        [Tooltip("Local axis the jaw turns round to open (positive angle opens).")]
        [SerializeField] private Vector3 jawOpenAxis = Vector3.back;
        [Tooltip("Bend the spine forward while hunting (for bodies whose run is upright).")]
        [SerializeField] private bool hunchWhileHunting = true;

        public static EchoStalker Instance { get; private set; }

        public bool IsHunting { get; private set; }
        public bool HasCaught { get; private set; }

        private Coroutine hunt;
        private bool lunging;
        private float lungeTime;
        private Transform head, neck, spine, leftArm, rightArm, leftFore, rightFore, jaw;
        private Quaternion jawRest;
        private Vector3 jawScaleRest;

        private void Awake()
        {
            Instance = this;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                spine = animator.GetBoneTransform(HumanBodyBones.Chest);
                leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                leftFore = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                rightFore = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                jaw = animator.GetBoneTransform(HumanBodyBones.Jaw);
            }
            // Bones the avatar does not map (a creature with no neck) come from the rig fields.
            if (head == null) head = rigHead;
            if (neck == null) neck = rigNeck;
            if (spine == null) spine = rigSpine;
            if (leftArm == null) leftArm = rigLeftArm;
            if (leftFore == null) leftFore = rigLeftFore;
            if (rightArm == null) rightArm = rigRightArm;
            if (rightFore == null) rightFore = rigRightFore;
            if (jaw == null) jaw = rigJaw;
            if (jaw != null)
            {
                jawRest = jaw.localRotation;
                jawScaleRest = jaw.localScale;
            }
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Appears behind the player, out of sight, and hunts them.</summary>
        public void BeginChase(float seconds)
        {
            PlayerMotor player = Game.Player;
            if (player == null) return;
            Vector3 spawn = UnseenPointNear(player.transform.position, spawnDistance * 0.7f, spawnDistance * 1.2f, -player.transform.forward);
            BeginHunt(spawn);
        }

        /// <summary>
        /// Starts at a point and hunts the player over the NavMesh: through the yard, up the porch,
        /// through every door in the way (it tears them open), up and down the stairs. It is a
        /// little faster than a running player and gains the longer it runs: it always catches them.
        /// </summary>
        public void BeginHunt(Vector3 from)
        {
            PlayerMotor player = Game.Player;
            if (player == null) return;
            // Onto the NavMesh before it wakes up: an agent switched on off the mesh fails to be created.
            bool onMesh = NavMesh.SamplePosition(from, out NavMeshHit hit, 6f, NavMesh.AllAreas)
                          || NavMesh.SamplePosition(from, out hit, 25f, NavMesh.AllAreas);
            if (onMesh) from = hit.position;
            Vector3 face = player.transform.position - from;
            face.y = 0f;
            transform.SetPositionAndRotation(from, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : Vector3.forward));
            gameObject.SetActive(true);
            EnsureAgent();
            if (onMesh)
            {
                agent.enabled = true;
                agent.Warp(hit.position);
            }
            HasCaught = false;
            IsHunting = true;
            if (hunt != null) StopCoroutine(hunt);
            hunt = StartCoroutine(Hunt());
            if (voice != null && growl != null)
            {
                voice.clip = growl;
                voice.loop = true;
                Atmosphere.AudioOcclusion.Attach(voice, 4f, 70f);
                voice.Play();
            }
        }

        /// <summary>A NavMesh point at a distance from a spot that the player cannot see right now.</summary>
        public static Vector3 UnseenPointNear(Vector3 centre, float minDistance, float maxDistance, Vector3 preferred)
        {
            Vector3 best = centre - Vector3.forward * maxDistance;
            float bestScore = float.NegativeInfinity;
            var director = Scenario.Scares.ScareDirector.Instance;
            preferred.y = 0f;
            for (int i = 0; i < 32; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 p = centre + dir * Random.Range(minDistance, maxDistance);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
                bool seen = director != null && (director.IsSeen(hit.position + Vector3.up * 1.6f) || director.IsSeen(hit.position + Vector3.up * 0.4f));
                float score = (seen ? -100f : 0f) + (preferred.sqrMagnitude > 0.01f ? Vector3.Dot(dir, preferred.normalized) * 5f : 0f) + Random.value;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = hit.position;
                }
            }
            return best;
        }

        /// <summary>True once it has reached the player (the story then calls Catch).</summary>
        public bool HasReached => HasCaught || (!IsHunting && reached);

        private Vector3 leashCentre;
        private float leashRadius;

        /// <summary>
        /// Keeps the hunt within a circle (the yard): a player who gets beyond it is not followed;
        /// it stops at the edge and stands there, watching them go.
        /// </summary>
        public void SetLeash(Vector3 centre, float radius)
        {
            leashCentre = centre;
            leashRadius = radius;
        }

        public void ClearLeash() => leashRadius = 0f;

        /// <summary>True while it is held at the edge of its leash (the player is beyond it).</summary>
        public bool AtLeash { get; private set; }

        private NavMeshAgent agent;
        private bool reached;

        private void EnsureAgent()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (agent == null)
            {
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.radius = 0.3f;
                agent.height = 2f;
                agent.baseOffset = 0f;
                agent.acceleration = 30f;
                agent.angularSpeed = 720f;
                agent.autoBraking = false;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                agent.autoTraverseOffMeshLink = true;
            }
        }

        /// <summary>The player got away (or the scene moves on).</summary>
        public void Vanish()
        {
            IsHunting = false;
            AtLeash = false;
            leashRadius = 0f;
            if (hunt != null) StopCoroutine(hunt);
            hunt = null;
            if (voice != null) voice.Stop();
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
            CalmDown();
            lunging = false;
            RestFace();
            gameObject.SetActive(false);
        }

        /// <summary>Puts the face back the way the builder left it (after a lunge).</summary>
        private void RestFace()
        {
            if (jaw != null)
            {
                jaw.localRotation = jawRest;
                jaw.localScale = jawScaleRest;
            }
        }

        /// <summary>Takes the player: call right before the story's death. Returns when the scare is over.</summary>
        public IEnumerator Catch()
        {
            PlayerMotor player = Game.Player;
            Camera cam = Camera.main;
            if (player == null || cam == null) yield break;
            if (!gameObject.activeSelf)
            {
                // Out of nowhere: from behind, just out of view.
                Vector3 behind = player.transform.position - player.transform.forward * 2.5f;
                behind.y = GroundAt(behind, player.transform.position.y);
                transform.SetPositionAndRotation(behind, Quaternion.LookRotation(player.transform.forward));
                gameObject.SetActive(true);
            }
            IsHunting = false;
            if (hunt != null) StopCoroutine(hunt);
            if (agent != null) agent.enabled = false;
            HasCaught = true;
            player.AddLock(this, PlayerLock.All);
            var scares = Scenario.Scares.ScareDirector.Instance;
            if (scares != null)
            {
                scares.Cam.Shake(0.6f, 0.9f);
                scares.Cam.Dread = 1f;
                if (scares.Audio != null)
                {
                    // The biggest hit there is, its shriek right in the ear, and the player's own scream.
                    scares.Audio.Stinger(Scenario.Scares.StingerKind.Big, 1f);
                    scares.Audio.Play2D(scares.Audio.LibraryClip(l => l.creatureScream), 1f, 0.9f);
                    StartCoroutine(PainScream(scares.Audio, 0.3f));
                }
            }
            // A cold light on its face so the face is what is seen, not a dark shape.
            faceLight = new GameObject("EchoFaceLight").AddComponent<Light>();
            faceLight.type = LightType.Point;
            faceLight.color = new Color(0.75f, 0.85f, 1f);
            faceLight.range = 2.2f;
            faceLight.intensity = 2.6f * faceLightScale;
            faceLight.shadows = LightShadows.None;
            if (Atmosphere.TensionMusic.Instance != null) Atmosphere.TensionMusic.Instance.Panic = 1f;

            // The view is wrenched round to face it.
            Vector3 toEcho = transform.position - player.transform.position;
            toEcho.y = 0f;
            Quaternion startBody = player.transform.rotation;
            Quaternion endBody = Quaternion.LookRotation(toEcho.sqrMagnitude > 0.01f ? toEcho.normalized : player.transform.forward);
            for (float t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                player.transform.rotation = Quaternion.Slerp(startBody, endBody, t / 0.22f);
                player.SetPitch(Mathf.Lerp(0f, -8f, t / 0.22f));
                yield return null;
            }
            player.transform.rotation = endBody;

            if (voice != null)
            {
                voice.Stop();
                voice.loop = false;
                voice.spatialBlend = 0f;
                if (scream != null) voice.PlayOneShot(scream, 1f);
            }

            lunging = true;
            lungeTime = 0f;
            float baseFov = cam.fieldOfView;
            Transform pivot = player.CameraPivot != null ? player.CameraPivot : cam.transform;
            Quaternion pivotRest = pivot.localRotation;
            while (lungeTime < lungeSeconds)
            {
                lungeTime += Time.deltaTime;
                float k = Mathf.Clamp01(lungeTime / 0.35f);
                // Its face fills the lens: placed so the head sits just in front of the camera.
                Vector3 camPos = cam.transform.position;
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                fwd.Normalize();
                float headHeight = head != null ? head.position.y - transform.position.y : 1.9f;
                Vector3 target = camPos + fwd * Mathf.Lerp(1.6f, lungeNearDistance, k * k) - Vector3.up * (headHeight - 0.08f);
                transform.SetPositionAndRotation(target, Quaternion.LookRotation(-fwd));
                cam.fieldOfView = Mathf.Lerp(baseFov, baseFov - 14f, k);
                if (faceLight != null)
                {
                    faceLight.transform.position = camPos + fwd * 0.25f + Vector3.up * 0.15f;
                    // Flickering, like a torch shaking in a hand.
                    faceLight.intensity = (2.2f + Mathf.PerlinNoise(lungeTime * 25f, 0.7f) * 1.4f) * faceLightScale;
                }
                // A smooth tremor (not a per-frame jitter, which made its arms look broken).
                float shake = (1f - Mathf.Clamp01((lungeTime - 0.9f) / 0.6f)) * 1.1f;
                float n = lungeTime * 9f;
                pivot.localRotation = pivotRest * Quaternion.Euler((Mathf.PerlinNoise(n, 0.1f) - 0.5f) * 2f * shake,
                    (Mathf.PerlinNoise(0.4f, n) - 0.5f) * 2f * shake, (Mathf.PerlinNoise(n, 3.3f) - 0.5f) * shake);
                yield return null;
            }
            // Black, instantly, on the scream's peak; the death screen fades in from there.
            if (Game.Fader != null) yield return Game.Fader.FadeOut(0.06f);
            if (faceLight != null) Destroy(faceLight.gameObject);
            pivot.localRotation = pivotRest;
            cam.fieldOfView = baseFov;
            lunging = false;
            CalmDown();
        }

        private IEnumerator Hunt()
        {
            reached = false;
            float started = Time.time;
            float repath = 0f, stuck = 0f;
            Vector3 lastPos = transform.position;
            while (IsHunting)
            {
                PlayerMotor player = Game.Player;
                if (player == null) yield break;
                Vector3 target = player.transform.position;
                AtLeash = false;
                if (leashRadius > 0f)
                {
                    Vector3 off = target - leashCentre;
                    off.y = 0f;
                    if (off.magnitude > leashRadius)
                    {
                        target = leashCentre + off.normalized * leashRadius;
                        target.y = player.transform.position.y;
                        Vector3 mine = transform.position - leashCentre;
                        mine.y = 0f;
                        AtLeash = mine.magnitude > leashRadius - 2.5f;
                    }
                }
                Vector3 to = target - transform.position;
                float flat = new Vector2(to.x, to.z).magnitude;
                float distance = to.magnitude;
                Panic(1f - Mathf.InverseLerp(2f, 26f, distance));
                if (AtLeash)
                {
                    // Held at the edge: it stands dead still and watches the player go.
                    if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
                    Vector3 look = player.transform.position - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 4f);
                    if (animator != null) animator.SetFloat(SpeedHash, 0f);
                    Panic(1f - Mathf.InverseLerp(2f, 26f, Vector3.Distance(player.transform.position, transform.position)));
                    yield return null;
                    continue;
                }
                if (flat < catchDistance && Mathf.Abs(to.y) < 1.6f)
                {
                    reached = true;
                    IsHunting = false;
                    break;
                }
                // A little faster than the player can run, and faster still every second.
                float speed = runSpeed + Mathf.Min(3f, (Time.time - started) * 0.08f);
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.speed = speed;
                    repath -= Time.deltaTime;
                    if (repath <= 0f)
                    {
                        repath = 0.2f;
                        if (NavMesh.SamplePosition(target, out NavMeshHit onMesh, 2.5f, NavMesh.AllAreas)) agent.SetDestination(onMesh.position);
                    }
                    BreakDoorsAhead();
                    // Stuck (a door frame, a corner): when nobody is looking, it is simply closer.
                    stuck = (transform.position - lastPos).sqrMagnitude < 0.0004f ? stuck + Time.deltaTime : 0f;
                    lastPos = transform.position;
                    bool seen = Scenario.Scares.ScareDirector.Instance != null && Scenario.Scares.ScareDirector.Instance.IsSeen(HeadPoint());
                    if ((stuck > 1.5f || (agent.pathStatus != NavMeshPathStatus.PathComplete && !agent.pathPending)) && !seen)
                    {
                        Vector3 closer = UnseenPointNear(target, 4f, 9f, transform.position - target);
                        agent.Warp(closer);
                        stuck = 0f;
                    }
                    if (agent.velocity.sqrMagnitude > 0.05f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Flat(agent.velocity)), Time.deltaTime * 10f);
                }
                else
                {
                    // Off the mesh (should not happen): a straight run, feet on the ground.
                    Vector3 step = Flat(to) * speed * Time.deltaTime;
                    Vector3 next = transform.position + step;
                    next.y = GroundAt(next, transform.position.y);
                    transform.SetPositionAndRotation(next, Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Flat(to)), Time.deltaTime * 8f));
                    if (agent != null && NavMesh.SamplePosition(next, out NavMeshHit back, 1f, NavMesh.AllAreas))
                    {
                        agent.enabled = true;
                        agent.Warp(back.position);
                    }
                }
                if (animator != null) animator.SetFloat(SpeedHash, speed);
                yield return null;
            }
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
            if (animator != null) animator.SetFloat(SpeedHash, 0f);
        }

        private Vector3 HeadPoint() => head != null ? head.position : transform.position + Vector3.up * 1.9f;

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-5f ? v.normalized : Vector3.forward;
        }

        /// <summary>Doors in its way burst open (the entrance too: locks mean nothing to it).</summary>
        private void BreakDoorsAhead()
        {
            Vector3 ahead = transform.position + transform.forward * 1f + Vector3.up;
            foreach (Collider c in Physics.OverlapSphere(ahead, 0.9f, ~0, QueryTriggerInteraction.Collide))
            {
                Door door = c.GetComponentInParent<Door>();
                if (door != null && !door.IsOpen) door.SetOpen(true);
            }
        }

        /// <summary>Music, shake, dread and heartbeat all follow how close it is (0 far .. 1 on you).</summary>
        private static void Panic(float closeness)
        {
            closeness = Mathf.Clamp01(closeness);
            if (Atmosphere.TensionMusic.Instance != null) Atmosphere.TensionMusic.Instance.Panic = 0.35f + closeness * 0.65f;
            var director = Scenario.Scares.ScareDirector.Instance;
            if (director == null) return;
            director.Cam.ShakeFloor = 0.03f + closeness * closeness * 0.17f;
            director.Cam.Dread = 0.25f + closeness * 0.6f;
            if (director.Audio != null) director.Audio.Heart = 0.5f + closeness * 0.5f;
        }

        private static void CalmDown()
        {
            if (Atmosphere.TensionMusic.Instance != null) Atmosphere.TensionMusic.Instance.Panic = 0f;
            var director = Scenario.Scares.ScareDirector.Instance;
            if (director == null) return;
            director.Cam.ShakeFloor = 0f;
            director.Cam.Dread = 0f;
            if (director.Audio != null) director.Audio.Heart = 0f;
        }

        private Light faceLight;

        private static IEnumerator PainScream(Scenario.Scares.ScareAudio audio, float delay)
        {
            yield return new WaitForSeconds(delay);
            audio.Play2D(audio.LibraryClip(l => l.painShort), 0.9f, Random.Range(0.92f, 1.02f));
        }

        private void LateUpdate()
        {
            // Running hunched, head low (it ducks under the door frames instead of through them).
            if (IsHunting && hunchWhileHunting && spine != null) spine.rotation = Quaternion.AngleAxis(24f, transform.right) * spine.rotation;
            if (IsHunting && hunchWhileHunting && neck != null) neck.rotation = Quaternion.AngleAxis(-14f, transform.right) * neck.rotation;
            if (!lunging) return;
            // On top of the run cycle: arms thrown up at the camera, head jerking, body hunched in.
            float t = lungeTime;
            Transform cam = Camera.main != null ? Camera.main.transform : null;
            if (cam == null) return;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(22f, transform.right) * spine.rotation;
            // Arms thrown wide and forward: elbows out to the sides, the hands clawing in at the
            // edges of the view, never across its own face (which must stay what is seen).
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.3f));
            float claw = Mathf.Sin(t * 14f) * 0.03f;
            ReachFor(leftArm, leftFore, -1f, cam, reach, claw);
            ReachFor(rightArm, rightFore, 1f, cam, reach, -claw);
            if (neck != null) neck.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 41f) * 9f, transform.forward) * neck.rotation;
            // The jaw drops far past where a jaw should go and the chin draws out: the mouth fills
            // the view.
            float gape = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.1f) / 0.3f));
            if (jaw != null)
            {
                float tremble = Mathf.Sin(t * 47f) * 3f * gape;
                jaw.localRotation = jawRest * Quaternion.AngleAxis(jawOpenDegrees * gape + tremble, jawOpenAxis);
                jaw.localScale = new Vector3(jawScaleRest.x * (1f + 0.55f * gape), jawScaleRest.y * (1f + 0.25f * gape), jawScaleRest.z * (1f + 0.2f * gape));
            }
            if (head != null && rigFaceTip != null)
            {
                // Face into the lens, tipped back a little so the open mouth is what it shows.
                Vector3 facing = rigFaceTip.position - head.position;
                head.rotation = Quaternion.FromToRotation(facing, cam.position + Vector3.up * 0.15f - head.position) * head.rotation;
            }
            if (head != null)
            {
                float jerk = Mathf.PerlinNoise(t * 22f, 0.3f) - 0.5f;
                head.rotation = Quaternion.AngleAxis(jerk * 30f, transform.forward)
                                * Quaternion.AngleAxis(Mathf.Sin(t * 33f) * 12f, transform.up)
                                * Quaternion.AngleAxis(-15f, transform.right) * head.rotation;
            }
        }

        /// <summary>
        /// One arm of the lunge. side: -1 its left, +1 its right. Its left is the camera's right
        /// (it faces the lens), so the hand comes in from that edge of the frame.
        /// </summary>
        private void ReachFor(Transform upper, Transform fore, float side, Transform cam, float reach, float claw)
        {
            if (upper == null || fore == null) return;
            Transform hand = fore.childCount > 0 ? fore.GetChild(0) : null;
            Vector3 outward = transform.right * side;
            float spread = Mathf.Clamp(armSpread * 0.8f, 0.3f, 0.4f);
            // Elbow: out to the side, level with the shoulder, a little towards the camera.
            Vector3 elbow = upper.position + outward * 0.26f + transform.forward * 0.3f - Vector3.up * 0.1f;
            // Hand: beside the lens at the edge of the view, fingers reaching in.
            Vector3 handAt = cam.position + cam.forward * 0.5f - cam.right * side * spread + cam.up * (0.1f + claw);
            Vector3 elbowNow = Vector3.Lerp(fore.position, elbow, reach);
            AimAt(upper, fore, elbowNow);
            if (hand != null) AimAt(fore, hand, Vector3.Lerp(hand.position, handAt, reach));
        }

        private static void AimAt(Transform bone, Transform child, Vector3 point)
        {
            if (bone == null || child == null) return;
            Vector3 current = child.position - bone.position;
            bone.rotation = Quaternion.FromToRotation(current, point - bone.position) * bone.rotation;
        }

        private static float GroundAt(Vector3 p, float fallback)
        {
            return GroundProbe.Height(p, fallback, 1.2f);
        }

#if UNITY_EDITOR
        public void Configure(Animator echoAnimator, AudioSource source, AudioClip screamClip, AudioClip growlClip)
        {
            animator = echoAnimator;
            voice = source;
            scream = screamClip;
            growl = growlClip;
        }

        /// <summary>Bones for a body without a humanoid avatar; the hunt hunch is left to its own run.</summary>
        public void ConfigureRig(Transform headBone, Transform neckBone, Transform spineBone, Transform leftUpperArm, Transform leftLowerArm,
            Transform rightUpperArm, Transform rightLowerArm, Transform jawBone, Vector3 jawAxis, Transform faceTip)
        {
            rigFaceTip = faceTip;
            rigHead = headBone;
            rigNeck = neckBone;
            rigSpine = spineBone;
            rigLeftArm = leftUpperArm;
            rigLeftFore = leftLowerArm;
            rigRightArm = rightUpperArm;
            rigRightFore = rightLowerArm;
            rigJaw = jawBone;
            jawOpenAxis = jawAxis;
            hunchWhileHunting = false;
        }

        public void ConfigureLunge(float nearDistance, float jawDegrees, float lightScale, float handSpread)
        {
            armSpread = handSpread;
            lungeNearDistance = nearDistance;
            jawOpenDegrees = jawDegrees;
            faceLightScale = lightScale;
        }
#endif
    }
}
