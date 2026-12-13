using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>Continuous tyre tracks for the sheriff's car (or any vehicle).</summary>
    public class WheelTrackEmitter : MonoBehaviour
    {
        [SerializeField] private Transform[] wheels;
        [SerializeField] private float tyreHalfWidth = 0.13f;
        [SerializeField] private float spacing = 0.12f;
        [SerializeField] private float depth = 1f;

        private Vector3[] lastPositions;

        public void SetWheels(Transform[] wheelTransforms)
        {
            wheels = wheelTransforms;
            lastPositions = null;
        }

        private void LateUpdate()
        {
            if (wheels == null || wheels.Length == 0) return;
            if (lastPositions == null || lastPositions.Length != wheels.Length)
            {
                lastPositions = new Vector3[wheels.Length];
                for (int i = 0; i < wheels.Length; i++) lastPositions[i] = wheels[i].position;
                return;
            }

            for (int i = 0; i < wheels.Length; i++)
            {
                Vector3 position = wheels[i].position;
                Vector3 delta = position - lastPositions[i];
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance < spacing) continue;

                float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                int steps = Mathf.Min(8, Mathf.CeilToInt(distance / spacing));
                for (int s = 1; s <= steps; s++)
                {
                    Vector3 point = Vector3.Lerp(lastPositions[i], position, s / (float)steps);
                    point.y -= 0.3f;
                    SnowTrailSystem.Stamp(point, tyreHalfWidth, 1.6f, yaw, depth, 0.3f);
                }
                lastPositions[i] = position;
            }
        }
    }
}
