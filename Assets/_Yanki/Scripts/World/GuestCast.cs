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

        private readonly Dictionary<string, string> placedAt = new Dictionary<string, string>();

        public static GuestCast Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            foreach (Member member in members)
            {
                if (member.body != null) member.body.SetActive(false);
            }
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

            body.transform.SetPositionAndRotation(spot.point.position, spot.point.rotation);
            body.SetActive(true);
            placedAt[id] = spotName;

            var corpse = body.GetComponent<CorpsePose>();
            if (spot.lying)
            {
                // Pose the limbs while still upright at the spot, then lay the body on its back.
                if (corpse == null) corpse = body.AddComponent<CorpsePose>();
                if (!corpse.IsApplied) corpse.Apply();
                body.transform.SetPositionAndRotation(spot.point.position + spot.point.up * 0.1f,
                    spot.point.rotation * Quaternion.Euler(-90f, 0f, 0f));
            }
            else if (corpse != null) corpse.Restore();

            var animator = body.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled)
            {
                animator.SetBool(SeatedHash, spot.seated);
                animator.SetBool(TalkingHash, false);
                animator.speed = 1f;
            }

            // Lying bodies and props are not people to talk to.
            foreach (Collider c in body.GetComponentsInChildren<Collider>()) c.enabled = !spot.lying;
        }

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

        public void HideAll()
        {
            foreach (Member member in members)
            {
                if (member.body != null) member.body.SetActive(false);
            }
            placedAt.Clear();
        }

        public void SetTalking(string id, bool talking)
        {
            GameObject body = Body(id);
            if (body == null || !body.activeInHierarchy) return;
            var animator = body.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetBool(TalkingHash, talking);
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

        public void AddSpot(string name, Transform point, bool seated = false, bool lying = false) =>
            spots.Add(new Spot { name = name, point = point, seated = seated, lying = lying });
#endif
    }
}
