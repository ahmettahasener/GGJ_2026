using System.Collections.Generic;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// A hinged door the player opens and closes (E / click). The entrance door follows the
    /// story rules: from inside it opens only on day 1 or while a task sends the player outside.
    /// When someone knocks, the player talks to them through the glass panel; the door then opens
    /// by script only if the player lets them in. From outside it always opens, so nobody gets stuck.
    /// Opening reports an Interact task event with the door id (e.g. "answer_door").
    /// </summary>
    public class Door : MonoBehaviour, IInteractable
    {
        private static readonly Dictionary<string, Door> registry = new Dictionary<string, Door>();
        private static readonly HashSet<object> entranceUnlocks = new HashSet<object>();
        private static bool visitorWaiting;

        [SerializeField] private string doorId;
        [SerializeField] private Transform hinge;
        [SerializeField] private float openAngle = 95f;
        [SerializeField] private bool startOpen;
        [SerializeField] private bool isEntrance;
        [Tooltip("Points from the door into the building (used to tell inside from outside).")]
        [SerializeField] private Vector3 insideDirection = Vector3.forward;
        [SerializeField] private float swingSeconds = 0.6f;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;
        [SerializeField] private AudioClip lockedClip;
        [SerializeField] private AudioClip knockClip;

        private Quaternion closedRotation;
        private float openAmount;
        private float target;

        public string DoorId => doorId;
        public bool IsOpen => target > 0.5f;
        /// <summary>0 closed .. 1 fully open (eased).</summary>
        public float OpenAmount => openAmount;

        public string Prompt
        {
            get
            {
                if (isEntrance && EntranceBarred && !IsOpen) return "Sürgülü";
                if (isEntrance && visitorWaiting && !IsOpen) return "Camdan bak";
                if (IsOpen) return "Kapat";
                return IsLockedForPlayer() ? "Kilitli" : "Aç";
            }
        }

        /// <summary>
        /// Not while someone is talking to the player (the key that moves the conversation on must
        /// not also rattle the door), and not the bolted entrance: someone is out there, the scene
        /// keeps it shut, and there is nothing to do with it.
        /// </summary>
        public bool CanInteract => hinge != null
                                   && !(isEntrance && EntranceBarred && !IsOpen)
                                   && (Game.Dialogue == null || !Game.Dialogue.IsBusy);

        /// <summary>Where the door hangs (the hinge, in the frame; the component itself may sit elsewhere).</summary>
        public Vector3 FramePosition => hinge != null ? hinge.position : transform.position;

        public static Door Find(string id) => id != null && registry.TryGetValue(id, out Door door) ? door : null;

        /// <summary>Lets the entrance open from inside while the key object holds it (a visit at the door).</summary>
        public static void UnlockEntrance(object key)
        {
            if (key != null) entranceUnlocks.Add(key);
        }

        public static void ReleaseEntrance(object key) => entranceUnlocks.Remove(key);

        private static readonly HashSet<object> entranceBars = new HashSet<object>();

        /// <summary>
        /// The entrance is bolted against the player from either side while the key object holds
        /// it (thrown out, or someone thrown out begging to be let back in).
        /// </summary>
        public static void BarEntrance(object key)
        {
            if (key != null) entranceBars.Add(key);
        }

        public static void UnbarEntrance(object key) => entranceBars.Remove(key);

        public static bool EntranceBarred => entranceBars.Count > 0;

        /// <summary>
        /// Someone is at the door: using the entrance from inside now means looking through the
        /// glass (reports the door's Interact event) instead of opening it.
        /// </summary>
        public static void SetVisitorWaiting(bool waiting) => visitorWaiting = waiting;

        /// <summary>Drops scripted unlocks (scene reload, new run).</summary>
        public static void ResetLocks()
        {
            entranceUnlocks.Clear();
            entranceBars.Clear();
            visitorWaiting = false;
        }

        private void Awake()
        {
            if (hinge == null) hinge = transform;
            closedRotation = hinge.localRotation;
            openAmount = target = startOpen ? 1f : 0f;
            if (isEntrance) MakeBlocker();
            Apply();
            if (!string.IsNullOrEmpty(doorId)) registry[doorId] = this;
        }

        private UnityEngine.AI.NavMeshObstacle blocker;

        /// <summary>
        /// The NavMesh runs through the doorway; while the entrance is shut a carving obstacle in the
        /// frame cuts it, so nobody outside can path (or be pushed by an agent) through a closed door.
        /// </summary>
        private void MakeBlocker()
        {
            Renderer leaf = hinge.GetComponentInChildren<Renderer>();
            if (leaf == null) return;
            Bounds b = leaf.bounds;
            var go = new GameObject("DoorwayBlocker");
            go.transform.SetParent(transform, true);
            go.transform.position = b.center;
            go.transform.rotation = Quaternion.identity;
            blocker = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            blocker.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            Vector3 size = b.size;
            // The thin axis of the leaf becomes a slab half a metre deep through the frame.
            if (size.x < size.z) size.x = 0.5f; else size.z = 0.5f;
            size.y = Mathf.Max(size.y, 2f);
            blocker.size = size;
            blocker.carving = true;
            blocker.carveOnlyStationary = false;
        }

        private void OnDestroy()
        {
            if (!string.IsNullOrEmpty(doorId) && registry.TryGetValue(doorId, out Door door) && door == this) registry.Remove(doorId);
        }

        public void Interact()
        {
            if (isEntrance && visitorWaiting && !IsOpen && !EntranceBarred)
            {
                if (Game.Tasks != null && !string.IsNullOrEmpty(doorId)) Game.Tasks.Report(TaskCompletion.Interact, doorId);
                return;
            }

            if (IsOpen)
            {
                SetOpen(false);
                return;
            }

            if (isEntrance && EntranceBarred && !IsOpen)
            {
                if (Game.Dialogue != null && !Game.Dialogue.IsBusy) Game.Dialogue.ThinkNow("door.barred");
                Play(lockedClip, 1f, 0.9f);
                return;
            }

            if (IsLockedForPlayer())
            {
                if (Game.Dialogue != null && !Game.Dialogue.IsBusy) Game.Dialogue.ThinkNow("door.locked");
                Play(lockedClip, 1f, 0.9f);
                return;
            }

            SetOpen(true);
            if (Game.Tasks != null && !string.IsNullOrEmpty(doorId)) Game.Tasks.Report(TaskCompletion.Interact, doorId);
        }

        public void SetOpen(bool open)
        {
            float next = open ? 1f : 0f;
            if (Mathf.Approximately(next, target)) return;
            target = next;
            if (open) Play(openClip, Random.Range(0.92f, 1.05f), 0.8f);
            else StartCoroutine(CloseThud());
        }

        /// <summary>
        /// Swings open on its own, slowly (a scare). No latch click: the caller plays the creak, so
        /// the sound can come from the scare mix rather than the door's own small source.
        /// </summary>
        public void OpenBySelf(float seconds)
        {
            if (target > 0.5f) return;
            slowSwing = Mathf.Max(0.1f, seconds);
            target = 1f;
        }

        private float slowSwing;

        /// <summary>Snaps without animation (day resets).</summary>
        public void SetOpenImmediate(bool open)
        {
            openAmount = target = open ? 1f : 0f;
            Apply();
        }

        /// <summary>
        /// Signed distance of a point from the door frame along the inside direction: positive
        /// inside the building, negative outside.
        /// </summary>
        public float SideOf(Vector3 point)
        {
            Vector3 inside = transform.TransformDirection(insideDirection).normalized;
            Vector3 frame = hinge != null ? hinge.position : transform.position;
            Vector3 d = point - frame;
            d.y = 0f;
            inside.y = 0f;
            return Vector3.Dot(d, inside.normalized);
        }

        /// <summary>A point straight out from the middle of the frame, <paramref name="distance"/> metres outside.</summary>
        public Vector3 OutsidePoint(Vector3 near, float distance)
        {
            Vector3 inside = transform.TransformDirection(insideDirection);
            inside.y = 0f;
            inside.Normalize();
            return near - inside * (SideOf(near) + distance);
        }

        private bool IsLockedForPlayer()
        {
            if (!isEntrance || Game.Tasks == null || Game.World == null) return false;
            if (entranceUnlocks.Count > 0 || Game.Tasks.HasOutdoorTask) return false;
            // Day 1 is for looking around; after that the door stays shut unless a chore needs the yard.
            if (Game.World.day <= 1) return false;
            if (Game.Flow != null && Game.Flow.Phase == GamePhase.Ending) return false;

            // Always let the player back in.
            Transform player = Game.Player != null ? Game.Player.transform : null;
            if (player == null) return false;
            Vector3 inside = transform.TransformDirection(insideDirection);
            // Measure from the hinge (in the door frame): the group itself sits at its parent's origin.
            Vector3 frame = hinge != null ? hinge.position : transform.position;
            return Vector3.Dot(player.position - frame, inside) > 0f;
        }

        /// <summary>
        /// Extra swing in degrees on top of the open amount: someone outside wrenching at a locked
        /// door makes it knock back and forth in its frame. Zero when left alone.
        /// </summary>
        public float Jiggle
        {
            get => jiggle;
            set
            {
                if (Mathf.Approximately(jiggle, value)) return;
                jiggle = value;
                Apply();
            }
        }

        private float jiggle;

        /// <summary>The handle tried against the lock (the latch rattling).</summary>
        public void PlayLockedRattle(float volume = 1f) => Play(lockedClip, Random.Range(0.85f, 1.1f), volume);

        /// <summary>The middle of the leaf's far edge from the hinge, at handle height (world space).</summary>
        public Vector3 HandlePoint(float height = 1.0f)
        {
            if (hinge == null) return transform.position + Vector3.up * height;
            Renderer leaf = hinge.GetComponentInChildren<Renderer>();
            Vector3 centre = leaf != null ? leaf.bounds.center : hinge.position;
            Vector3 across = centre - hinge.position;
            across.y = 0f;
            Vector3 p = hinge.position + across * 1.75f;
            p.y = (leaf != null ? leaf.bounds.min.y : hinge.position.y) + height;
            return p;
        }

        private void Update()
        {
            if (Mathf.Approximately(openAmount, target)) return;
            float swing = slowSwing > 0f ? slowSwing : swingSeconds;
            openAmount = Mathf.MoveTowards(openAmount, target, Time.deltaTime / Mathf.Max(0.05f, swing));
            if (Mathf.Approximately(openAmount, target)) slowSwing = 0f;
            Apply();
        }

        private void Apply()
        {
            if (hinge == null) return;
            float eased = openAmount * openAmount * (3f - 2f * openAmount);
            hinge.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * eased + jiggle, 0f);
            if (blocker != null) blocker.enabled = target < 0.5f || openAmount < 0.2f;
        }

        /// <summary>Someone knocking on this door (from outside). False if the door has no knock sound.</summary>
        public bool PlayKnock(float volume = 1f)
        {
            if (knockClip == null || audioSource == null) return false;
            // Knuckles on wood: three raps (sometimes four), a little uneven, the last one hardest.
            StartCoroutine(KnockPattern(Random.value < 0.3f ? 4 : 3, volume));
            return true;
        }

        private System.Collections.IEnumerator KnockPattern(int raps, float volume)
        {
            for (int i = 0; i < raps; i++)
            {
                bool last = i == raps - 1;
                Play(knockClip, Random.Range(0.94f, 1.06f), volume * (last ? 1.15f : Random.Range(0.85f, 1f)));
                yield return new WaitForSeconds(Random.Range(0.22f, 0.3f));
            }
        }

        private System.Collections.IEnumerator CloseThud()
        {
            // The latch catches when the leaf reaches the frame, not when it starts to swing.
            Play(openClip, 0.75f, 0.35f);
            yield return new WaitForSeconds(swingSeconds * 0.85f);
            Play(closeClip != null ? closeClip : lockedClip, Random.Range(0.95f, 1.05f), 0.9f);
        }

        private void Play(AudioClip clip, float pitch, float volume)
        {
            if (audioSource == null || clip == null) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
        }

#if UNITY_EDITOR
        public void Configure(string id, Transform hingeTransform, float angle, bool open, bool entrance, Vector3 insideLocal)
        {
            doorId = id;
            hinge = hingeTransform;
            openAngle = angle;
            startOpen = open;
            isEntrance = entrance;
            insideDirection = insideLocal;
        }

        public void ConfigureAudio(AudioSource source, AudioClip open, AudioClip close, AudioClip locked, AudioClip knock)
        {
            audioSource = source;
            openClip = open;
            closeClip = close;
            lockedClip = locked;
            knockClip = knock;
        }
#endif
    }
}
