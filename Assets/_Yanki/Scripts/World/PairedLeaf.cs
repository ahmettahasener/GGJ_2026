using UnityEngine;

namespace Yanki.World
{
    /// <summary>The other leaf of a double door: swings as the mirror image of the one the Door turns.</summary>
    public class PairedLeaf : MonoBehaviour
    {
        [SerializeField] private Transform driver;
        private Quaternion last = Quaternion.identity;

        private void LateUpdate()
        {
            if (driver == null || driver.localRotation == last) return;
            last = driver.localRotation;
            transform.localRotation = Quaternion.Inverse(last);
        }

#if UNITY_EDITOR
        public void Configure(Transform drivenBy) => driver = drivenBy;
#endif
    }
}
