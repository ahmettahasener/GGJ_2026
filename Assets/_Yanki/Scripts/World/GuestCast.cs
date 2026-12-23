using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// The people the story puts in the world: guests, the technician, the sheriff, the officers.
    /// Every character exists once in the scene (inactive); scenario scripts place them on named
    /// spots (porch, guest room seats, yard...) and hide them again. Not a manager: it only owns
    /// these scene objects so day scripts can find them by dialogue id.
    /// </summary>
    public class GuestCast : MonoBehaviour
    {
        [Serializable]
        private class Member
        {
            public string id;
            public GameObject body;
        }

        [Serializable]
        private class Spot
        {
            public string name;
            public Transform point;
            public bool seated;
            public bool lying;
        }

        private static readonly int SeatedHash = Animator.StringToHash("Seated");
        private static readonly int TalkingHash = Animator.StringToHash("Talking");

        [SerializeField] private List<Member> members = new List<Member>();
        [SerializeField] private List<Spot> spots = new List<Spot>();
        [Tooltip("Hatchet a visitor carries in hand (props: axe in their dialogue file).")]
        [SerializeField] private GameObject axePrefab;

        private readonly Dictionary<string, string> placedAt = new Dictionary<string, string>();

        public static GuestCast Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            foreach (Member member in members)
            {
                if (member.body != null) member.body.SetActive(false);
            }
            // Barks and overheard talk are voiced from the speaker's body when it is in the scene.
            Yanki.Dialogue.DialogueRunner.SpeakerLocator = id =>
            {
                GameObject body = Body(id);
                return body != null && body.activeInHierarchy ? body.transform : null;
            };
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public GameObject Body(string id) => members.Find(m => m.id == id)?.body;

        public bool Has(string id) => Body(id) != null;

        public bool IsShown(string id)
        {
            GameObject body = Body(id);
            return body != null && body.activeSelf;
        }

        /// <summary>Puts a character on a named spot (and shows them).</summary>
        public void Show(string id, string spotName)
        {
            GameObject body = Body(id);
            Spot spot = spots.Find(s => s.name == spotName);
            if (body == null || spot == null || spot.point == null)
            {
                Debug.LogWarning($"[GuestCast] Cannot place '{id}' at '{spotName}'.", this);
                return;
            }

            // Residents walk between spots inside the tower; anyone else (or a body) is just placed.
            var brain = body.GetComponent<ResidentBrain>();
            // A body is a body: no routine, no walking about in the corpse pose.
            if (brain != null)
            {
                brain.enabled = !spot.lying;
                if (spot.lying) brain.Scripted = true;
            }
            // Anyone already standing in the scene walks there (inside on the NavMesh, outside on foot)
            // unless it is too far to be a believable walk. Never blinked away in front of the player.
            bool walk = brain != null && body.activeSelf && !spot.lying
                        && Vector3.Distance(body.transform.position, spot.point.position) < 90f;
            if (!walk) body.transform.SetPositionAndRotation(spot.point.position, spot.point.rotation);
            body.SetActive(true);
            placedAt[id] = spotName;
            if (brain != null && !spot.lying)
            {
                brain.Scripted = !spotName.StartsWith("guest");
                if (walk) brain.WalkTo(spot.point, spot.seated);
                else brain.Warp(spot.point, spot.seated);
            }

            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && spot.lying) agent.enabled = false;

            var corpse = body.GetComponent<CorpsePose>();
            if (spot.lying)
            {
                // Pose the limbs while still upright at the spot, then lay the body on its back.
                if (corpse == null) corpse = body.AddComponent<CorpsePose>();
                if (!corpse.IsApplied)
                {
                    corpse.Apply();
                    // A body on the floor here was killed: throat and chest dark with blood.
                    corpse.Bloody(0.9f);
                }
                body.transform.SetPositionAndRotation(spot.point.position + spot.point.up * 0.1f,
                    spot.point.rotation * Quaternion.Euler(-90f, 0f, 0f));
            }
            else if (corpse != null) corpse.Restore();

            var animator = body.GetComponent<Animator>();
            if (!walk && animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled)
            {
                animator.SetBool(SeatedHash, spot.seated && !spot.lying && brain != null);
                animator.SetBool(TalkingHash, false);
                animator.speed = 1f;
            }

            // Lying bodies and props are not people to talk to.
            foreach (Collider c in body.GetComponentsInChildren<Collider>()) c.enabled = !spot.lying;
        }

        /// <summary>The spot a resident was last placed at (their seat in the guest room), or null.</summary>
        public string SpotOf(string id) => placedAt.TryGetValue(id, out string spot) ? spot : null;

        /// <summary>Seats a resident on the first free guest-room spot.</summary>
        public void ShowInGuestRoom(string id)
        {
            for (int i = 0; i < 6; i++)
            {
                string name = "guest" + i;
                if (!spots.Exists(s => s.name == name)) break;
                if (placedAt.ContainsValue(name) && !(placedAt.TryGetValue(id, out string mine) && mine == name)) continue;
                Show(id, name);
                return;
            }

            Show(id, "guest0");
        }

        public void Hide(string id)
        {
            GameObject body = Body(id);
            if (body != null) body.SetActive(false);
            placedAt.Remove(id);
        }

        /// <summary>
        /// A new day: only the people who live in the tower are in it. Anyone else left in the
        /// scene from yesterday (a body, someone sent away, a visitor) is gone.
        /// </summary>
        public void HideAllExcept(ICollection<string> keep)
        {
            foreach (Member member in members)
            {
                if (member.body == null || keep.Contains(member.id)) continue;
                if (member.body.activeSelf) member.body.SetActive(false);
                placedAt.Remove(member.id);
            }
        }

        public void HideAll()
        {
            foreach (Member member in members)
            {
                if (member.body != null) member.body.SetActive(false);
            }
            placedAt.Clear();
        }

        /// <summary>Humans steam in the cold; the Echo does not.</summary>
        public void SetBreath(string id, bool breathes)
        {
            GameObject body = Body(id);
            if (body == null) return;
            foreach (BreathVapor breath in body.GetComponentsInChildren<BreathVapor>(true)) breath.Suppressed = !breathes;
        }

        public void SetTalking(string id, bool talking)
        {
            GameObject body = Body(id);
            if (body == null || !body.activeInHierarchy) return;
            // On the questioning stage (far below the world) they stand still: no talking gestures.
            if (body.transform.position.y < -300f) talking = false;
            var animator = body.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetBool(TalkingHash, talking);
        }

        /// <summary>
        /// Shows (or puts away) what this person carries, as listed in their dialogue file ("props").
        /// Also gives them the acting component used at the door.
        /// </summary>
        public void SetProps(string id, bool on)
        {
            GameObject body = Body(id);
            if (body == null || body.GetComponent<Animator>() == null) return;
            var acting = body.GetComponent<GuestActing>();
            if (acting == null)
            {
                if (!on) return;
                acting = body.AddComponent<GuestActing>();
            }
            bool axe = false;
            var db = Yanki.Core.Game.Dialogue != null ? Yanki.Core.Game.Dialogue.Database : null;
            if (db != null && db.TryGetSpeaker(id, out Yanki.Dialogue.DialogueSpeaker speaker)) axe = speaker.Props.Contains("axe");
            if (axe || !on) acting.HoldAxe(axePrefab, on && axe);
            if (!on) acting.EndDoorWait();
        }

        /// <summary>Puts an axe in anyone's hand (the technician on the wood-chopping day).</summary>
        public GuestActing GiveAxe(string id, bool on)
        {
            GameObject body = Body(id);
            if (body == null || body.GetComponent<Animator>() == null) return null;
            var acting = body.GetComponent<GuestActing>() ?? body.AddComponent<GuestActing>();
            acting.HoldAxe(axePrefab, on);
            return acting;
        }

        public GameObject AxePrefab => axePrefab;

        public Transform SpotPoint(string spotName)
        {
            Spot spot = spots.Find(s => s.name == spotName);
            return spot != null ? spot.point : null;
        }

        public Vector3 SpotPosition(string spotName)
        {
            Spot spot = spots.Find(s => s.name == spotName);
            return spot != null && spot.point != null ? spot.point.position : transform.position;
        }

#if UNITY_EDITOR
        public void ClearConfig()
        {
            members.Clear();
            spots.Clear();
        }

        public void AddMember(string id, GameObject body) => members.Add(new Member { id = id, body = body });

        public void SetAxePrefab(GameObject prefab) => axePrefab = prefab;

        public void AddSpot(string name, Transform point, bool seated = false, bool lying = false) =>
            spots.Add(new Spot { name = name, point = point, seated = seated, lying = lying });
#endif
    }
}
