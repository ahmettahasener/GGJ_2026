using UnityEngine;
using Yanki.Player;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Leaves left/right boot prints on each footstep of a PlayerMotor (or calls from NPCs).
    /// Only prints when standing on a SnowSurface.
    /// </summary>
    public class FootprintEmitter : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private float stepOffset = 0.13f;
        [SerializeField] private float printHalfWidth = 0.075f;
        [SerializeField] private float printAspect = 2.3f;
        [SerializeField] private float depth = 0.9f;
        [SerializeField] private LayerMask groundMask = ~0;

        private bool leftFoot;

        private void OnEnable()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (motor != null) motor.Footstep += OnFootstep;
        }

        private void OnDisable()
        {
            if (motor != null) motor.Footstep -= OnFootstep;
        }

        private void OnFootstep()
        {
            bool running = motor != null && motor.IsRunning;
            PrintStep(running ? 1.35f : 1f);
        }

        /// <summary>Stamps the next foot. lengthScale stretches the print (running slides).</summary>
        public void PrintStep(float lengthScale = 1f)
        {
            leftFoot = !leftFoot;
            Vector3 side = transform.right * (leftFoot ? -stepOffset : stepOffset);
            Vector3 origin = transform.position + side + Vector3.up * 0.6f;

            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 2.5f, groundMask, QueryTriggerInteraction.Ignore)) return;
            if (hit.collider.GetComponentInParent<SnowSurface>() == null) return;

            // The boot print itself (sole, lugs, rim), plus a soft shallow dent in the snow depth map
            // so a walked path still reads from a distance.
            float yaw = transform.eulerAngles.y + (leftFoot ? -6f : 6f);
            FootprintDecals.Add(hit.point, hit.normal, yaw, leftFoot, printHalfWidth * 1.55f, 0.29f * lengthScale, depth);
            SnowTrailSystem.Stamp(hit.point, printHalfWidth * 1.3f, printAspect * lengthScale, transform.eulerAngles.y, depth * 0.35f, 0.8f);
        }
    }
}
