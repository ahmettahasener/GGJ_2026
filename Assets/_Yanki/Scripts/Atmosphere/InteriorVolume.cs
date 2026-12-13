using System.Collections.Generic;
using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Marks an indoor space (box collider, trigger). Snow particles are hidden inside it
    /// and storm audio is muffled while the listener is inside.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(BoxCollider))]
    public class InteriorVolume : MonoBehaviour
    {
        public const int MaxVolumes = 8;

        private static readonly List<InteriorVolume> active = new List<InteriorVolume>();
        private BoxCollider box;

        [Tooltip("How much of the storm the walls keep out: 1 = thick tower walls, ~0.5 = a car's thin shell.")]
        [SerializeField, Range(0f, 1f)] private float insulation = 1f;

        [Tooltip("Doors to the outside: while one stands open, insulation drops towards openInsulation.")]
        [SerializeField] private World.Door[] leaks = new World.Door[0];
        [SerializeField, Range(0f, 1f)] private float openInsulation = 0.5f;

        public float Insulation
        {
            get => insulation;
            set => insulation = Mathf.Clamp01(value);
        }

        public static IReadOnlyList<InteriorVolume> Active => active;

        /// <summary>Insulation right now, lowered while one of the leak doors is open.</summary>
        public float CurrentInsulation
        {
            get
            {
                float open = 0f;
                if (leaks != null)
                {
                    foreach (World.Door door in leaks)
                    {
                        if (door != null) open = Mathf.Max(open, door.OpenAmount);
                    }
                }
                return Mathf.Lerp(insulation, Mathf.Min(insulation, openInsulation), open);
            }
        }

#if UNITY_EDITOR
        public void ConfigureLeaks(float closed, float opened, params World.Door[] doors)
        {
            insulation = closed;
            openInsulation = opened;
            leaks = doors;
        }
#endif
        public Bounds WorldBounds => box != null ? box.bounds : new Bounds(transform.position, Vector3.zero);

        private void Awake()
        {
            box = GetComponent<BoxCollider>();
            box.isTrigger = true;
        }

        private void OnEnable()
        {
            if (box == null) box = GetComponent<BoxCollider>();
            if (!active.Contains(this)) active.Add(this);
        }

        private void OnDisable() => active.Remove(this);

        /// <summary>Insulation of the most sheltered volume around the point (0 = outdoors).</summary>
        public static float InsulationAt(Vector3 worldPosition)
        {
            float best = 0f;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].WorldBounds.Contains(worldPosition)) best = Mathf.Max(best, active[i].CurrentInsulation);
            }
            return best;
        }

        public static bool Contains(Vector3 worldPosition)
        {
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].WorldBounds.Contains(worldPosition)) return true;
            }
            return false;
        }
    }
}
