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

        public float LastReported { get; private set; } = -99f;

        public void MarkSeen()
        {
            IsSeen = true;
            LastReported = Time.time;
        }

        /// <summary>The middle of what is drawn (a carcass lying flat has its pivot at one end).</summary>
        public Vector3 Centre
        {
            get
            {
                if (bounds == null) bounds = GetComponentsInChildren<Renderer>();
                if (bounds.Length == 0) return transform.position;
                Bounds b = bounds[0].bounds;
                for (int i = 1; i < bounds.Length; i++) if (bounds[i] != null) b.Encapsulate(bounds[i].bounds);
                return b.center;
            }
        }

        private Renderer[] bounds;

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
