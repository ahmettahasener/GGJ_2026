using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// A person's breath in the cold: a small puff from the mouth every few seconds outdoors,
    /// thinner in the open doorway, none inside the heated tower. The Echo has none (the old rule: its breath does not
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
            // Inside the heated tower (and the interrogation room) breath does not steam; in the
            // open doorway it thins out, outside it is thick.
            float insulation = Yanki.Atmosphere.InteriorVolume.InsulationAt(p);
            if (insulation > 0.45f) return;
            bool outdoors = insulation < 0.15f;
            puff.Emit(outdoors ? puffOutdoors : puffIndoors);
        }
    }
}
