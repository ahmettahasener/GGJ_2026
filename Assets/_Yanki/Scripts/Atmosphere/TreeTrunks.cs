using System.Collections.Generic;
using UnityEngine;

namespace Yanki.Atmosphere
{
    /// <summary>
    /// Where the tree trunks are, whichever way the forest is drawn: the instanced ForestRenderer
    /// if the level has one, otherwise the terrain's own trees. Scares use it to hide things
    /// behind trunks. World positions are cached once per terrain (the trees never move).
    /// </summary>
    public static class TreeTrunks
    {
        private static Terrain cachedTerrain;
        private static int cachedCount = -1;
        private static Vector3[] trunks = new Vector3[0];
        private static float[] widths = new float[0];

        /// <summary>The trunk nearest to a point, at least minDistance from it. False if there are no trees.</summary>
        public static bool Nearest(Vector3 point, float minDistance, out Vector3 trunk)
        {
            if (ForestRenderer.Instance != null && ForestRenderer.Instance.TreeCount > 0)
                return ForestRenderer.Instance.NearestTree(point, minDistance, out trunk);
            trunk = Vector3.zero;
            if (!Refresh()) return false;
            float best = float.MaxValue, min = minDistance * minDistance;
            for (int i = 0; i < trunks.Length; i++)
            {
                float d = (trunks[i] - point).sqrMagnitude;
                if (d < best && d >= min)
                {
                    best = d;
                    trunk = trunks[i];
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>
        /// Trunks seen from an eye in a horizontal cone: between minAngle and maxAngle degrees off the
        /// forward direction, minDistance to maxDistance away. Each comes with a rough trunk radius.
        /// </summary>
        public static void InCone(Vector3 eye, Vector3 forward, float minDistance, float maxDistance, float minAngle, float maxAngle,
                                  List<Vector3> found, List<float> radii)
        {
            found.Clear();
            radii.Clear();
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) return;
            forward.Normalize();
            if (ForestRenderer.Instance != null && ForestRenderer.Instance.TreeCount > 0)
            {
                // The instanced forest only answers nearest-tree questions: sample along the cone.
                for (float d = minDistance; d <= maxDistance; d += 3f)
                    for (float a = -maxAngle; a <= maxAngle; a += 6f)
                    {
                        if (Mathf.Abs(a) < minAngle) continue;
                        Vector3 guess = eye + Quaternion.Euler(0f, a, 0f) * forward * d;
                        if (ForestRenderer.Instance.NearestTree(guess, 0f, out Vector3 t) && !found.Contains(t) && Fits(t))
                        {
                            found.Add(t);
                            radii.Add(0.35f);
                        }
                    }
                return;
            }
            if (!Refresh()) return;
            for (int i = 0; i < trunks.Length; i++)
            {
                if (Fits(trunks[i]))
                {
                    found.Add(trunks[i]);
                    radii.Add(widths[i]);
                }
            }

            bool Fits(Vector3 t)
            {
                Vector3 to = t - eye;
                to.y = 0f;
                float d = to.magnitude;
                if (d < minDistance || d > maxDistance) return false;
                float angle = Vector3.Angle(forward, to);
                return angle >= minAngle && angle <= maxAngle;
            }
        }

        private static bool Refresh()
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null || terrain.terrainData == null) return false;
            TerrainData data = terrain.terrainData;
            int count = data.treeInstanceCount;
            if (terrain == cachedTerrain && count == cachedCount) return count > 0;
            cachedTerrain = terrain;
            cachedCount = count;
            TreeInstance[] instances = data.treeInstances;
            trunks = new Vector3[instances.Length];
            widths = new float[instances.Length];
            Vector3 size = data.size, origin = terrain.transform.position;
            for (int i = 0; i < instances.Length; i++)
            {
                trunks[i] = origin + Vector3.Scale(instances[i].position, size);
                widths[i] = 0.3f * Mathf.Max(0.5f, instances[i].widthScale);
            }
            return count > 0;
        }
    }
}
