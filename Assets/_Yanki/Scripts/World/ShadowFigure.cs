using System.Collections;
using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// The thing glimpsed between the trees, at the window, at the end of the corridor: a tall, pitch
    /// black figure (the Echo's body with a flat black material). It only acts while seen; the scare
    /// director decides when. Hidden by default.
    /// </summary>
    public class ShadowFigure : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        [SerializeField] private Animator animator;
        [Tooltip("Head and neck on a non-humanoid rig (the creature body).")]
        [SerializeField] private Transform rigHead;
        [SerializeField] private Transform rigNeck;

        private Transform head, neck;
        private float tilt, tiltTarget;

        public bool IsShown => gameObject.activeSelf;

        /// <summary>World height of the eyes above the root.</summary>
        public float EyeHeight => head != null ? head.position.y - transform.position.y : 2.1f;

        public Vector3 HeadPosition => head != null ? head.position : transform.position + Vector3.up * 2.1f;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            }
            if (head == null) head = rigHead;
            if (neck == null) neck = rigNeck;
            gameObject.SetActive(false);
        }

        /// <summary>Stands still at a point, facing a direction.</summary>
        public void Place(Vector3 position, Vector3 facing)
        {
            facing.y = 0f;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? facing.normalized : Vector3.forward));
            tilt = tiltTarget = 0f;
            gameObject.SetActive(true);
            SetSpeed(0f);
        }

        /// <summary>Places it so its head sits at a given height (a face at a window).</summary>
        public void PlaceHeadAt(Vector3 headPoint, Vector3 facing)
        {
            Place(headPoint, facing);
            float eyes = EyeHeight;
            transform.position = headPoint - Vector3.up * eyes;
        }

        public void Hide()
        {
            StopAllCoroutines();
            gameObject.SetActive(false);
        }

        /// <summary>The slow, wrong head tilt (degrees; positive tilts to its right).</summary>
        public void TiltHead(float degrees) => tiltTarget = degrees;

        /// <summary>Runs to a point (following the ground) and vanishes there.</summary>
        public IEnumerator RunAndVanish(Vector3 target, float speed)
        {
            SetSpeed(speed);
            while (gameObject.activeSelf)
            {
                Vector3 to = target - transform.position;
                to.y = 0f;
                if (to.magnitude < 0.4f) break;
                Vector3 step = to.normalized * speed * Time.deltaTime;
                Vector3 next = transform.position + step;
                next.y = GroundAt(next, transform.position.y);
                transform.SetPositionAndRotation(next, Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 10f));
                yield return null;
            }
            Hide();
        }

        /// <summary>Backs away slowly while facing the player, then is gone (the watcher in the trees).</summary>
        public IEnumerator BackAway(Vector3 from, float distance, float speed)
        {
            SetSpeed(0.6f);
            float moved = 0f;
            while (moved < distance && gameObject.activeSelf)
            {
                Vector3 away = transform.position - from;
                away.y = 0f;
                Vector3 step = away.normalized * speed * Time.deltaTime;
                Vector3 next = transform.position + step;
                next.y = GroundAt(next, transform.position.y);
                transform.position = next;
                moved += step.magnitude;
                yield return null;
            }
            Hide();
        }

        /// <summary>
        /// Backs off a few steps still facing <paramref name="from"/>, then turns and walks into the
        /// trees: behind the nearest trunk on its way, and on until <paramref name="visible"/> has
        /// said no for a moment. Only then is it gone, so it never vanishes in plain sight.
        /// </summary>
        public IEnumerator RetreatIntoTrees(Vector3 from, float speed, System.Func<bool> visible, float maxDistance = 70f)
        {
            Vector3 away = transform.position - from;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            // Backwards first, eyes on the player (a runner just turns and goes).
            SetSpeed(0.7f);
            for (float moved = speed > 2.5f ? 2.5f : 0f; moved < 2.5f && gameObject.activeSelf; )
            {
                Vector3 step = away * speed * 0.7f * Time.deltaTime;
                Vector3 next = transform.position + step;
                next.y = GroundAt(next, transform.position.y);
                transform.position = next;
                moved += step.magnitude;
                yield return null;
            }

            Vector3 goal = transform.position + away * 10f;
            if (Atmosphere.TreeTrunks.Nearest(transform.position + away * 5f, 0f, out Vector3 trunk))
                goal = trunk + away * 1.1f;
            // Walks off, or runs flat out (the Echo caught being watched).
            SetSpeed(speed > 2.5f ? speed : 1f);
            float travelled = 0f, hidden = 0f;
            bool pastTree = false;
            while (gameObject.activeSelf && travelled < maxDistance)
            {
                Vector3 to = goal - transform.position;
                to.y = 0f;
                if (!pastTree && to.magnitude < 0.4f)
                {
                    pastTree = true;
                    goal = transform.position + away * 30f;
                    continue;
                }
                Vector3 dir = to.normalized;
                // A runner wheels round at once; a walker turns slowly.
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * (speed > 2.5f ? 16f : 6f));
                Vector3 step = dir * speed * Time.deltaTime;
                Vector3 next = transform.position + step;
                next.y = GroundAt(next, transform.position.y);
                transform.position = next;
                travelled += step.magnitude;
                hidden = visible != null && visible() ? 0f : hidden + Time.deltaTime;
                // Gone only once it is truly lost among the trunks: well out of sight for a while,
                // or so far into the snow it cannot be made out any more.
                float fromPlayer = Core.Game.Player != null ? Vector3.Distance(Core.Game.Player.transform.position, transform.position) : 99f;
                if ((travelled > 6f && hidden > 1.2f) || (fromPlayer > 42f && hidden > 0.3f)) break;
                yield return null;
            }
            Hide();
        }

        private static readonly int CrouchHash = Animator.StringToHash("Crouch");

        /// <summary>Down on its haunches (eased), or slowly back up.</summary>
        public void SetCrouch(bool on)
        {
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetBool(CrouchHash, on);
        }

        /// <summary>Already crouched, this very frame (placed behind cover, never seen standing).</summary>
        public void CrouchNow()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.SetBool(CrouchHash, true);
            animator.Play("Crouch", 0, 0f);
            animator.Update(0f);
        }

        /// <summary>Sinks out of view (ducking below a window sill).</summary>
        public IEnumerator Duck(float depth, float seconds)
        {
            Vector3 start = transform.position;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                transform.position = start - Vector3.up * depth * k * k;
                yield return null;
            }
            Hide();
        }

        private void SetSpeed(float speed)
        {
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat(SpeedHash, speed);
        }

        private void LateUpdate()
        {
            tilt = Mathf.MoveTowards(tilt, tiltTarget, Time.deltaTime * 35f);
            if (Mathf.Abs(tilt) < 0.01f) return;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(tilt * 0.4f, transform.forward) * neck.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(tilt * 0.6f, transform.forward) * head.rotation;
        }

        private static float GroundAt(Vector3 p, float fallback)
        {
            return GroundProbe.Height(p, fallback, 0.9f);
        }

#if UNITY_EDITOR
        public void Configure(Animator figureAnimator, Transform headBone, Transform neckBone)
        {
            animator = figureAnimator;
            rigHead = headBone;
            rigNeck = neckBone;
        }
#endif
    }
}
