using System.Collections.Generic;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// A hinged door the player opens and closes (E / click). The entrance door follows the
    /// story rules: from inside it only opens while a task sends the player outside or a
    /// scripted visit is at the door. From outside it always opens, so nobody gets stuck.
    /// Opening reports an Interact task event with the door id (e.g. "answer_door").
    /// </summary>
    public class Door : MonoBehaviour, IInteractable
    {
        private static readonly Dictionary<string, Door> registry = new Dictionary<string, Door>();
        private static readonly HashSet<object> entranceUnlocks = new HashSet<object>();

        [SerializeField] private string doorId;
        [SerializeField] private Transform hinge;
        [SerializeField] private float openAngle = 95f;
        [SerializeField] private bool startOpen;
        [SerializeField] private bool isEntrance;
        [Tooltip("Points from the door into the building (used to tell inside from outside).")]
        [SerializeField] private Vector3 insideDirection = Vector3.forward;
        [SerializeField] private float swingSeconds = 0.6f;
        [SerializeField] private AudioSource audioSource;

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
                if (IsOpen) return "Kapat";
                return IsLockedForPlayer() ? "Kilitli" : "Aç";
            }
        }

        public bool CanInteract => hinge != null;

        public static Door Find(string id) => id != null && registry.TryGetValue(id, out Door door) ? door : null;

        /// <summary>Lets the entrance open from inside while the key object holds it (a visit at the door).</summary>
        public static void UnlockEntrance(object key)
        {
            if (key != null) entranceUnlocks.Add(key);
        }

        public static void ReleaseEntrance(object key) => entranceUnlocks.Remove(key);

        /// <summary>Drops scripted unlocks (scene reload, new run).</summary>
        public static void ResetLocks() => entranceUnlocks.Clear();

        private void Awake()
        {
            if (hinge == null) hinge = transform;
            closedRotation = hinge.localRotation;
            openAmount = target = startOpen ? 1f : 0f;
            Apply();
            if (!string.IsNullOrEmpty(doorId)) registry[doorId] = this;
        }

        private void OnDestroy()
        {
            if (!string.IsNullOrEmpty(doorId) && registry.TryGetValue(doorId, out Door door) && door == this) registry.Remove(doorId);
        }

        public void Interact()
        {
            if (IsOpen)
            {
                SetOpen(false);
                return;
            }

            if (IsLockedForPlayer())
            {
                if (Game.Dialogue != null && !Game.Dialogue.IsBusy) Game.Dialogue.ThinkNow("door.locked");
                Knock(0.5f);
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
            Knock(open ? 0.8f : 1f);
        }

        /// <summary>Snaps without animation (day resets).</summary>
        public void SetOpenImmediate(bool open)
        {
            openAmount = target = open ? 1f : 0f;
            Apply();
        }

        private bool IsLockedForPlayer()
        {
            if (!isEntrance || Game.Tasks == null || Game.World == null) return false;
            if (entranceUnlocks.Count > 0 || Game.Tasks.HasOutdoorTask) return false;
            if (Game.Flow != null && Game.Flow.Phase == GamePhase.Ending) return false;

            // Always let the player back in.
            Transform player = Game.Player != null ? Game.Player.transform : null;
            if (player == null) return false;
            Vector3 inside = transform.TransformDirection(insideDirection);
            // Measure from the hinge (in the door frame): the group itself sits at its parent's origin.
            Vector3 frame = hinge != null ? hinge.position : transform.position;
            return Vector3.Dot(player.position - frame, inside) > 0f;
        }

        private void Update()
        {
            if (Mathf.Approximately(openAmount, target)) return;
            openAmount = Mathf.MoveTowards(openAmount, target, Time.deltaTime / Mathf.Max(0.05f, swingSeconds));
            Apply();
        }

        private void Apply()
        {
            if (hinge == null) return;
            float eased = openAmount * openAmount * (3f - 2f * openAmount);
            hinge.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * eased, 0f);
        }

        private void Knock(float pitch)
        {
            if (audioSource == null || audioSource.clip == null) return;
            audioSource.pitch = pitch;
            audioSource.Play();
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
#endif
    }
}
