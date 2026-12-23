using UnityEngine;
using Yanki.Core;

namespace Yanki.World
{
    /// <summary>
    /// Head and eyes follow the player's face (humanoid look-at IK) while the player is near and
    /// within a believable angle of the body. Turning away is eased, so heads never snap.
    /// A "fixed stare" character (the technician) keeps looking far past the usual limit and turns
    /// the head a little further than is comfortable.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class LookAtPlayer : MonoBehaviour
    {
        [SerializeField] private float range = 7f;
        [SerializeField] private float maxAngle = 95f;
        [SerializeField] private float bodyWeight = 0.15f;
        [SerializeField] private float headWeight = 0.85f;
        [SerializeField] private float eyesWeight = 1f;
        [SerializeField] private float blendSpeed = 2.5f;
        [SerializeField] private bool fixedStare;

        private Animator animator;
        private float weight;
        private Vector3 lookPoint;
        private bool hasOverride;
        private Vector3 overridePoint;
        private float overrideBody;
        private float overrideBlend;

        /// <summary>
        /// Look somewhere else for a while (back at the trees, down at the snow, a fixed stare).
        /// bodyTurn lets the shoulders follow for a look over the shoulder.
        /// </summary>
        public void LookAt(Vector3 point, float bodyTurn = 0.15f)
        {
            hasOverride = true;
            overridePoint = point;
            overrideBody = bodyTurn;
        }

        public void ClearLook() => hasOverride = false;

        /// <summary>
        /// Straight onto the player, with no turn from where the eyes were (after a cut, when the
        /// player has just been put somewhere else).
        /// </summary>
        public void Snap()
        {
            Camera cam = Camera.main;
            if (cam != null) lookPoint = cam.transform.position;
            weight = 1f;
        }

        /// <summary>True while a LookAt point is set.</summary>
        public bool HasLook => hasOverride;

        /// <summary>
        /// Optional: whether the owner actually knows the player is there (eyes, closeness). With
        /// it set they only look at a player they have noticed; a fixed stare ignores it.
        /// </summary>
        public System.Func<bool> SightGate { get; set; }

        /// <summary>How far and how far round they will look at the player.</summary>
        public void SetReach(float metres, float degrees)
        {
            range = metres;
            maxAngle = degrees;
        }

        public bool FixedStare
        {
            get => fixedStare;
            set => fixedStare = value;
        }

        private void Awake()
        {
            animator = GetComponent<Animator>();
        }

        private void Update()
        {
            Camera cam = Camera.main;
            float wanted = 0f;
            if (cam != null && Game.Player != null)
            {
                Vector3 eye = cam.transform.position;
                Vector3 to = eye - transform.position;
                float distance = to.magnitude;
                to.y = 0f;
                float angle = to.sqrMagnitude > 0.001f ? Vector3.Angle(transform.forward, to) : 0f;
                float limit = fixedStare ? 140f : maxAngle;
                float reach = fixedStare ? range * 1.6f : range;
                bool allowed = fixedStare || SightGate == null || SightGate();
                if (allowed && distance < reach && angle < limit) wanted = 1f - Mathf.InverseLerp(limit * 0.7f, limit, angle) * 0.6f;
                lookPoint = Vector3.Lerp(lookPoint == Vector3.zero ? eye : lookPoint, eye, Time.deltaTime * 6f);
            }
            weight = Mathf.MoveTowards(weight, wanted, Time.deltaTime * blendSpeed);
            overrideBlend = Mathf.MoveTowards(overrideBlend, hasOverride ? 1f : 0f, Time.deltaTime * 2.2f);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null) return;
            if (overrideBlend > 0.001f)
            {
                // Eased from wherever they were looking to the new point and back.
                float k = Mathf.SmoothStep(0f, 1f, overrideBlend);
                Vector3 from = weight > 0.001f ? lookPoint : transform.position + transform.forward * 3f + Vector3.up * 1.6f;
                animator.SetLookAtWeight(Mathf.Max(weight, k), Mathf.Lerp(bodyWeight, overrideBody, k), 1f, 1f, 0.35f);
                animator.SetLookAtPosition(Vector3.Lerp(from, overridePoint, k));
                return;
            }
            if (weight <= 0.001f) return;
            float head = fixedStare ? 1f : headWeight;
            animator.SetLookAtWeight(weight, bodyWeight, head, eyesWeight, fixedStare ? 0.2f : 0.5f);
            animator.SetLookAtPosition(lookPoint);
        }

#if UNITY_EDITOR
        public void Configure(bool stare) => fixedStare = stare;
#endif
    }
}
