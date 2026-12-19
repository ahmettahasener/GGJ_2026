using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// Ground height for things walking outdoors. A ray from high above lands on tree crowns and
    /// roofs (a figure walking between the trees would climb onto them and seem to fly); this
    /// takes the highest surface that is still within a step of where the walker's feet are now,
    /// and falls back to the terrain.
    /// </summary>
    public static class GroundProbe
    {
        private static readonly RaycastHit[] hits = new RaycastHit[32];

        /// <param name="point">Where to sample (x/z used).</param>
        /// <param name="feetY">Current height of the feet: surfaces far above it are ignored.</param>
        /// <param name="step">How far up a single step can climb.</param>
        public static float Height(Vector3 point, float feetY, float step = 0.9f, Transform ignore = null)
        {
            Vector3 origin = new Vector3(point.x, feetY + 25f, point.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 60f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            float limit = feetY + step;
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i].collider;
                if (c == null) continue;
                if (ignore != null && c.transform.IsChildOf(ignore)) continue;
                if (c is CharacterController) continue;
                float y = hits[i].point.y;
                if (y > limit) continue;
                if (y > best) best = y;
            }
            if (!float.IsNegativeInfinity(best)) return best;
            Terrain terrain = Terrain.activeTerrain;
            return terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : feetY;
        }
    }
}
