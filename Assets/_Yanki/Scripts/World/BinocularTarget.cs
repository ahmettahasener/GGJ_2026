using System.Collections.Generic;
using UnityEngine;

namespace Yanki.World
{
    /// <summary>Something far away that can be spotted through the binoculars (the deer, a campfire...).</summary>
    public class BinocularTarget : MonoBehaviour
    {
        private static readonly List<BinocularTarget> all = new List<BinocularTarget>();

        [SerializeField] private string targetId = "deer";
        [SerializeField] private float maxDistance = 400f;
        [Tooltip("Degrees added to the centre tolerance (bigger things are easier to spot).")]
        [SerializeField] private float extraAngle = 0.5f;

        public static IReadOnlyList<BinocularTarget> All => all;

        public string Id => targetId;
        public float MaxDistance => maxDistance;
        public float ExtraAngle => extraAngle;
        public bool IsSeen { get; private set; }
        public float WatchedSeconds { get; private set; }

        private void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
            IsSeen = false;
            WatchedSeconds = 0f;
        }

        private void OnDisable() => all.Remove(this);

        public void Watch(float delta) => WatchedSeconds = Mathf.Max(0f, WatchedSeconds + delta);

        public void MarkSeen() => IsSeen = true;

#if UNITY_EDITOR
        public void Configure(string id, float distance, float angle)
        {
            targetId = id;
            maxDistance = distance;
            extraAngle = angle;
        }
#endif
    }
}
