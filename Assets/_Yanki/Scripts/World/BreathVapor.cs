using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// A person's breath in the cold: a small puff from the mouth every few seconds, thicker
    /// outdoors and in the open doorway. The Echo has none (the old rule: its breath does not
    /// steam). Stays a clue only if the player gets close enough to look.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class BreathVapor : MonoBehaviour
    {
        [SerializeField] private Vector2 interval = new Vector2(3.2f, 4.6f);
        [SerializeField] private int puffIndoors = 4;
        [SerializeField] private int puffOutdoors = 9;

        private ParticleSystem puff;
        private float next;

        /// <summary>The Echo wears this person: no breath at all.</summary>
        public bool Suppressed { get; set; }

        private void Awake()
        {
            puff = GetComponent<ParticleSystem>();
            next = Time.time + Random.Range(0.5f, interval.y);
        }

        private void Update()
        {
            if (Suppressed || Time.time < next) return;
            next = Time.time + Random.Range(interval.x, interval.y);
            Vector3 p = transform.position;
            bool outdoors = !(p.x > -8.4f && p.x < 8.4f && p.z > -6.4f && p.z < 11.9f) || p.z < -5.6f;
            puff.Emit(outdoors ? puffOutdoors : puffIndoors);
        }
    }
}
