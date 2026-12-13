using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Yanki.Player;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Blood on snow (procedural splat and drop decals, fresh and dried), the torn-apart deer, the
    /// sheriff's body (slack pose, blood-soaked clothes, eyes gouged out) and the drop trail that
    /// bends into the trees so the body cannot be seen from where the trail starts.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private static Texture2D texBloodSplat, texBloodDrops, texBloodSmear;
        private static Material matBloodFresh, matBloodDried, matBloodWet, matFlesh, matBone, matEyeSocket;
        private static Vector3 forestTrailBend;
        private static readonly Vector3 TrailStart = new Vector3(0.5f, 0f, -15f);

        private static void GoreMaterials()
        {
            texBloodSplat = SaveTexture("T_BloodSplat", 256, SplatPixel, true);
            texBloodDrops = SaveTexture("T_BloodDrops", 256, DropsPixel, true);
            texBloodSmear = SaveTexture("T_BloodSmear", 256, SmearPixel, true);
            Shader prop = Shader.Find("Yanki/PropLit");
            matBloodFresh = Decal("M_BloodSnowFresh", texBloodSplat, new Color(0.42f, 0.02f, 0.025f), 0.3f);
            matBloodDried = Decal("M_BloodSnowDried", texBloodSplat, new Color(0.2f, 0.035f, 0.03f), 0.8f);
            matBloodWet = SaveMaterial("M_BloodWet", prop, m =>
            {
                m.SetColor("_BaseColor", new Color(0.3f, 0.01f, 0.015f));
                m.SetFloat("_Roughness", 0.18f);
                m.SetFloat("_SnowAmount", 0f);
            });
            matFlesh = SaveMaterial("M_Flesh", prop, m =>
            {
                m.SetColor("_BaseColor", new Color(0.36f, 0.06f, 0.06f));
                m.SetFloat("_Roughness", 0.45f);
                m.SetFloat("_SnowAmount", 0f);
                m.SetFloat("_BloodAmount", 0.6f);
                m.SetColor("_BloodColor", new Color(0.22f, 0.015f, 0.015f));
                m.SetFloat("_BloodScale", 9f);
            });
            matBone = SaveMaterial("M_Bone", prop, m =>
            {
                m.SetColor("_BaseColor", new Color(0.82f, 0.76f, 0.66f));
                m.SetFloat("_Roughness", 0.55f);
                m.SetFloat("_BloodAmount", 0.75f);
                m.SetColor("_BloodColor", new Color(0.3f, 0.02f, 0.02f));
                m.SetFloat("_BloodScale", 14f);
            });
            matEyeSocket = SaveMaterial("M_EyeSocket", prop, m =>
            {
                m.SetColor("_BaseColor", new Color(0.09f, 0.008f, 0.008f));
                m.SetFloat("_Roughness", 0.4f);
            });
        }

        private static Material Decal(string name, Texture2D texture, Color color, float roughness)
        {
            return SaveMaterial(name, Shader.Find("Yanki/PropLit"), m =>
            {
                m.SetTexture("_BaseMap", texture);
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Roughness", roughness);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0f);
                m.SetFloat("_SnowAmount", 0f);
                m.renderQueue = (int)RenderQueue.AlphaTest;
                m.enableInstancing = true;
            });
        }

        // ------------------------------------------------------------------ textures

        private static Color SplatPixel(int x, int y)
        {
            const int size = 256;
            float u = x / (float)size - 0.5f, v = y / (float)size - 0.5f;
            float r = Mathf.Sqrt(u * u + v * v) * 2f;
            float angle = Mathf.Atan2(v, u);
            float edge = 0.52f + 0.22f * Mathf.PerlinNoise(Mathf.Cos(angle) * 2.2f + 7f, Mathf.Sin(angle) * 2.2f + 3f)
                               + 0.08f * Mathf.PerlinNoise(x * 0.09f, y * 0.09f);
            float a = Mathf.Clamp01((edge - r) * 14f);
            // Satellite drops thrown out from the centre.
            var random = new System.Random(17);
            for (int i = 0; i < 22; i++)
            {
                float da = (float)random.NextDouble() * Mathf.PI * 2f;
                float dr = 0.55f + (float)random.NextDouble() * 0.4f;
                float rad = 0.015f + (float)random.NextDouble() * 0.035f;
                float dx = u * 2f - Mathf.Cos(da) * dr, dy = v * 2f - Mathf.Sin(da) * dr;
                // Stretched away from the centre like a real splash.
                float along = dx * Mathf.Cos(da) + dy * Mathf.Sin(da), across = -dx * Mathf.Sin(da) + dy * Mathf.Cos(da);
                float d = Mathf.Sqrt(along * along * 0.35f + across * across);
                a = Mathf.Max(a, Mathf.Clamp01((rad - d) * 60f));
            }
            float shade = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.05f + 11f, y * 0.05f);
            return new Color(shade, shade, shade, a);
        }

        private static Color DropsPixel(int x, int y)
        {
            const int size = 256;
            float u = x / (float)size, v = y / (float)size;
            float a = 0f;
            var random = new System.Random(5);
            for (int i = 0; i < 14; i++)
            {
                float cx = 0.15f + (float)random.NextDouble() * 0.7f, cy = 0.15f + (float)random.NextDouble() * 0.7f;
                float rad = 0.02f + (float)random.NextDouble() * 0.05f;
                float dx = u - cx, dy = (v - cy) * 0.8f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) + (Mathf.PerlinNoise(x * 0.2f, y * 0.2f) - 0.5f) * 0.012f;
                a = Mathf.Max(a, Mathf.Clamp01((rad - d) * 90f));
            }
            return new Color(1f, 1f, 1f, a);
        }

        private static Color SmearPixel(int x, int y)
        {
            const int size = 256;
            float u = x / (float)size, v = y / (float)size;
            // A drag mark along v: wide and dense at the start, streaky and thin at the end.
            float width = Mathf.Lerp(0.38f, 0.12f, v);
            float streaks = Mathf.PerlinNoise(u * 40f, v * 3f);
            float a = Mathf.Clamp01((width - Mathf.Abs(u - 0.5f)) * 10f) * Mathf.Clamp01(streaks * 1.6f - 0.25f + (1f - v) * 0.4f);
            a = a > 0.45f ? 1f : a * 0.5f;
            return new Color(0.85f, 0.85f, 0.85f, a);
        }

        // ------------------------------------------------------------------ decals

        /// <summary>A flat blood decal lying on the ground (follows the slope).</summary>
        private static GameObject BloodDecal(Transform parent, Vector3 at, float size, float yaw, Material material, Texture2D texture = null, float stretch = 1f)
        {
            float h = GroundHeight(at.x, at.z);
            Vector3 normal = GroundNormal(at.x, at.z);
            var go = new GameObject("Blood");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(new Vector3(at.x, h, at.z) + normal * 0.025f,
                Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(size, 1f, size * stretch);
            go.AddComponent<MeshFilter>().sharedMesh = FlatQuad();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (texture != null && texture != texBloodSplat)
            {
                // Same colours, other shape.
                string name = material.name + "_" + texture.name;
                Material variant = SaveMaterial(name, material.shader, m =>
                {
                    m.CopyPropertiesFromMaterial(material);
                    m.SetTexture("_BaseMap", texture);
                });
                renderer.sharedMaterial = variant;
            }
            else renderer.sharedMaterial = material;
            return go;
        }

        /// <summary>A drag mark: overlapping stretched splats along a line, thinning towards the end.</summary>
        private static void DragMark(Transform parent, Vector3 from, Vector3 to, Material material, float width)
        {
            Vector3 d = to - from;
            d.y = 0f;
            float length = d.magnitude;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            var random = new System.Random(Mathf.RoundToInt(from.x * 13f + from.z * 7f));
            for (float s = 0f; s < length; s += width * 0.55f)
            {
                float t = s / length;
                Vector3 side = Vector3.Cross(Vector3.up, d / length) * (((float)random.NextDouble() - 0.5f) * width * 0.4f);
                float size = width * Mathf.Lerp(1f, 0.45f, t) * (0.8f + (float)random.NextDouble() * 0.4f);
                if (t > 0.6f && random.NextDouble() < t - 0.5f) continue;   // breaks up near the end
                BloodDecal(parent, from + d * t + side, size, yaw + ((float)random.NextDouble() - 0.5f) * 20f, material, null, 1.7f);
            }
        }

        private static Vector3 GroundNormal(float x, float z)
        {
            const float e = 0.4f;
            float hx = GroundHeight(x + e, z) - GroundHeight(x - e, z);
            float hz = GroundHeight(x, z + e) - GroundHeight(x, z - e);
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        // ------------------------------------------------------------------ the body in the woods

        /// <summary>
        /// The trail heads for the tree line, then turns sideways behind it: from the trail start
        /// the body is ~58 m off and hidden behind trunks; it is only seen near the end.
        /// </summary>
        private static Vector3 FindForestBodySpot()
        {
            for (float angle = 236f; angle < 320f; angle += 6f)
            {
                float a = angle * Mathf.Deg2Rad;
                var bend = new Vector3(Mathf.Cos(a) * 34f, 0f, Mathf.Sin(a) * 34f - 2f);
                float a2 = (angle - 30f) * Mathf.Deg2Rad;
                var body = new Vector3(Mathf.Cos(a2) * 58f, 0f, Mathf.Sin(a2) * 58f - 2f);
                if (IsNearRoad(bend.x, bend.z, 8f) || IsNearRoad(body.x, body.z, 14f)) continue;
                if (Vector3.Distance(bend, OuthousePos) < 8f || Vector3.Distance(body, OuthousePos) < 10f) continue;
                if (IsInDeerSightLine(body.x, body.z) || Vector3.Distance(body, DeerPos) < 25f) continue;
                forestTrailBend = OnGround(bend);
                return OnGround(body);
            }
            forestTrailBend = OnGround(new Vector3(-20f, 0f, -30f));
            return OnGround(new Vector3(-48f, 0f, -36f));
        }

        private static Vector3 TrailPoint(float t)
        {
            // Quadratic curve start -> bend -> body.
            Vector3 a = Vector3.Lerp(TrailStart, forestTrailBend, t), b = Vector3.Lerp(forestTrailBend, forestBodyPos, t);
            return Vector3.Lerp(a, b, t);
        }

        /// <summary>Drops from the parking spot into the trees, thickening towards the body.</summary>
        private static GameObject BuildBloodTrail(Transform root)
        {
            var random = new System.Random(31);
            float R() => (float)random.NextDouble();
            float length = 0f;
            Vector3 last = TrailStart;
            for (int i = 1; i <= 50; i++) { Vector3 p = TrailPoint(i / 50f); length += Vector3.Distance(last, p); last = p; }

            float s = 0f;
            while (s < length)
            {
                float t = s / length;
                Vector3 p = TrailPoint(t);
                Vector3 side = Vector3.Cross(Vector3.up, (TrailPoint(Mathf.Min(1f, t + 0.01f)) - p).normalized);
                p += side * ((R() - 0.5f) * 0.7f);
                float size = Mathf.Lerp(0.22f, 0.5f, t) * (0.7f + R() * 0.6f);
                bool big = R() < 0.12f + t * 0.2f;
                BloodDecal(root, p, big ? size * 1.8f : size, R() * 360f, matBloodFresh, big ? texBloodSplat : texBloodDrops);
                s += Mathf.Lerp(1.6f, 0.9f, t) * (0.7f + R() * 0.6f);
            }
            // Where the body was dragged the last metres.
            Vector3 end = forestBodyPos;
            Vector3 dir = (end - TrailPoint(0.93f)).normalized;
            DragMark(root, end - dir * 4.5f, end - dir * 0.6f, matBloodFresh, 0.55f);
            for (int i = 0; i <= 20; i++) ClearUndergrowthNear(TrailPoint(0.3f + 0.7f * i / 20f), 1.6f);
            ClearUndergrowthNear(forestBodyPos, 3.5f);
            ClearTreesAlongTrail();
            AddTrailOccluders();
            return root.gameObject;
        }

        /// <summary>No trunk through the body or the last stretch of the trail.</summary>
        private static void ClearTreesAlongTrail()
        {
            var keep = new List<Vector3>();
            for (int i = 0; i <= 30; i++) keep.Add(TrailPoint(0.45f + 0.55f * i / 30f));
            keep.Add(forestBodyPos);
            RemoveTreesNear(keep, 2.6f);
        }

        /// <summary>
        /// A firebreak cut north-east from the tower: the trees round the yard are taller than the
        /// lookout, so without it the ranges (and the far ridges through the binoculars) never show.
        /// </summary>
        private static void CutFireBreak()
        {
            const float bearing = 18f;    // through the north window (the NE corner is a post)
            Vector3 from = new Vector3(-6.5f, 0f, -3.9f);
            var dir = new Vector3(Mathf.Sin(bearing * Mathf.Deg2Rad), 0f, Mathf.Cos(bearing * Mathf.Deg2Rad));
            var points = new List<Vector3>();
            for (float d = 14f; d < 420f; d += 3f) points.Add(from + dir * d);
            // A ragged edge, not a ruler line: widen it in steps with the distance.
            RemoveTreesNear(points.GetRange(0, Mathf.Min(points.Count, 40)), 9f);
            if (points.Count > 40) RemoveTreesNear(points.GetRange(40, points.Count - 40), 14f);
        }

        /// <summary>Removes terrain trees (and their colliders) within <paramref name="radius"/> of any point.</summary>
        private static void RemoveTreesNear(List<Vector3> points, float radius)
        {
            float r2 = radius * radius;
            bool Near(Vector3 p)
            {
                foreach (Vector3 k in points) if (new Vector2(p.x - k.x, p.z - k.z).sqrMagnitude < r2) return true;
                return false;
            }
            if (unityTerrain != null)
            {
                TerrainData data = unityTerrain.terrainData;
                Vector3 origin = unityTerrain.transform.position, size = data.size;
                var trees = new List<TreeInstance>(data.treeInstances);
                int removed = trees.RemoveAll(tree => Near(new Vector3(origin.x + tree.position.x * size.x, 0f, origin.z + tree.position.z * size.z)));
                if (removed > 0) data.treeInstances = trees.ToArray();
            }
            // Trees over the yard hole are objects, not terrain trees; colliders are separate too.
            foreach (string group in new[] { "TreeColliders", "YardTrees" })
            {
                GameObject holder = GameObject.Find(group);
                if (holder == null) continue;
                for (int i = holder.transform.childCount - 1; i >= 0; i--)
                {
                    Transform c = holder.transform.GetChild(i);
                    if (Near(c.position)) Object.DestroyImmediate(c.gameObject);
                }
            }
        }

        /// <summary>A few extra conifers on the straight line from the trail start to the body.</summary>
        private static void AddTrailOccluders()
        {
            if (unityTerrain == null) return;
            TerrainData data = unityTerrain.terrainData;
            if (data.treePrototypes.Length == 0) return;
            Vector3 origin = unityTerrain.transform.position, size = data.size;
            Transform colliders = GameObject.Find("TreeColliders")?.transform;
            for (int i = 0; i < 5; i++)
            {
                float t = 0.5f + i * 0.08f;
                Vector3 p = Vector3.Lerp(TrailStart, forestBodyPos, t);
                p += Vector3.Cross(Vector3.up, (forestBodyPos - TrailStart).normalized) * ((i % 2 == 0 ? 1f : -1f) * 0.8f);
                bool nearTrail = false;
                for (int k = 0; k <= 20; k++)
                    if ((new Vector2(p.x, p.z) - new Vector2(TrailPoint(k / 20f).x, TrailPoint(k / 20f).z)).sqrMagnitude < 9f) nearTrail = true;
                if (nearTrail || IsNearRoad(p.x, p.z, 6f)) continue;
                var tree = new TreeInstance
                {
                    position = new Vector3((p.x - origin.x) / size.x, (GroundHeight(p.x, p.z) - origin.y) / size.y, (p.z - origin.z) / size.z),
                    prototypeIndex = i % data.treePrototypes.Length,
                    widthScale = 1.1f,
                    heightScale = 1.1f + i * 0.05f,
                    rotation = i * 1.3f,
                    color = Color.white,
                    lightmapColor = Color.white,
                };
                unityTerrain.AddTreeInstance(tree);
                if (colliders != null)
                {
                    var c = new GameObject("TreeCollider");
                    c.transform.SetParent(colliders, false);
                    c.transform.position = OnGround(p) + Vector3.up * 1.5f;
                    var capsule = c.AddComponent<CapsuleCollider>();
                    capsule.radius = 0.35f;
                    capsule.height = 3f;
                }
            }
        }

        // ------------------------------------------------------------------ the sheriff

        /// <summary>The sheriff's body, baked: slack pose, blood through the coat, eyes gouged out.</summary>
        private static GameObject BuildSheriffCorpse(Transform parent, Vector3 position, float yaw)
        {
            var root = new GameObject("Corpse_sheriff").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            GameObject body = PlaceCharacter("Sheriff_Ray", root, Vector3.zero, 0f, null, "m_idle_neutral_01");
            if (body == null) return root.gameObject;
            var animator = body.GetComponent<Animator>();
            Transform head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform chest = animator != null ? animator.GetBoneTransform(HumanBodyBones.Chest) : null;

            // Blood soaks from the face down the coat: measured upright, which is the mesh's own space.
            foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Vector3 centre = head != null && chest != null ? Vector3.Lerp(chest.position, head.position, 0.45f) : Vector3.up * 1.4f;
                // Skinned vertices reach the shader in the root bone's space.
                Transform space = smr.rootBone != null ? smr.rootBone : smr.transform;
                Vector3 local = space.InverseTransformPoint(centre);
                smr.sharedMaterials = BloodyCopies(smr.sharedMaterials, local, 0.45f / space.lossyScale.x, 0.78f, 0.14f);
                smr.updateWhenOffscreen = true;
            }

            if (head != null)
            {
                Vector3 up = root.up, fwd = root.forward, right = root.right;
                FaceFrame(head, ref up, ref fwd, ref right);
                foreach (float side in new[] { -1f, 1f })
                {
                    Transform eyeBone = head.Find(side < 0f ? "Bip01 LEye" : "Bip01 REye");
                    // Over the eyeball (the bone sits at its back), so the pit hides it.
                    Vector3 eye = eyeBone != null ? eyeBone.position + fwd * 0.022f
                                                  : head.position + up * 0.085f + fwd * 0.085f + right * (0.032f * side);
                    var socket = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    socket.name = "EyeSocket";
                    Object.DestroyImmediate(socket.GetComponent<Collider>());
                    socket.transform.position = eye;
                    socket.transform.rotation = Quaternion.LookRotation(fwd, up);
                    socket.transform.localScale = new Vector3(0.03f, 0.024f, 0.024f);
                    socket.GetComponent<MeshRenderer>().sharedMaterial = matEyeSocket;
                    socket.transform.SetParent(head, true);
                    // Blood run from each socket down the cheek.
                    for (int k = 0; k < 4; k++)
                    {
                        var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        drop.name = "BloodRun";
                        Object.DestroyImmediate(drop.GetComponent<Collider>());
                        drop.transform.position = eye - up * (0.016f + k * 0.011f) - fwd * (0.007f + k * 0.002f) + right * (side * 0.002f * k);
                        drop.transform.rotation = Quaternion.LookRotation(fwd, up);
                        drop.transform.localScale = new Vector3(0.009f - k * 0.0012f, 0.024f, 0.005f);
                        drop.GetComponent<MeshRenderer>().sharedMaterial = matBloodWet;
                        drop.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        drop.transform.SetParent(head, true);
                    }
                }
            }

            var pose = body.AddComponent<CorpsePose>();
            pose.Configure(1);
            pose.Apply();
            body.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            body.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            foreach (Collider c in body.GetComponentsInChildren<Collider>()) c.enabled = false;

            // Blood under and around the head and chest; old drops further out.
            var random = new System.Random(77);
            BloodDecal(root, root.TransformPoint(new Vector3(0f, 0f, -1.55f)), 1.3f, 20f, matBloodFresh);
            BloodDecal(root, root.TransformPoint(new Vector3(0.2f, 0f, -1.05f)), 0.9f, 140f, matBloodFresh);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f, r = 0.9f + (float)random.NextDouble() * 1.8f;
                Vector3 p = root.TransformPoint(new Vector3(Mathf.Cos(a) * r, 0f, -1.2f + Mathf.Sin(a) * r));
                BloodDecal(root, p, 0.3f + (float)random.NextDouble() * 0.4f, (float)random.NextDouble() * 360f,
                    i % 3 == 0 ? matBloodDried : matBloodFresh, texBloodDrops);
            }
            return root.gameObject;
        }

        /// <summary>The face's own axes from the facial bones (the head bone's axes are arbitrary).</summary>
        private static void FaceFrame(Transform head, ref Vector3 up, ref Vector3 fwd, ref Vector3 right)
        {
            Transform l = head.Find("Bip01 LEye"), r = head.Find("Bip01 REye");
            // Brow to upper lip lies along the front of the face (the jaw bone is back at the ear).
            Transform brow = head.Find("Bip01 MMiddleEyebrow"), lip = head.Find("Bip01 MUpperLip"), nose = head.Find("Bip01 MNose");
            if (l == null || r == null || brow == null || lip == null || nose == null) return;
            Vector3 x = (r.position - l.position).normalized;
            Vector3 y = Vector3.ProjectOnPlane(brow.position - lip.position, x).normalized;
            Vector3 z = Vector3.Cross(x, y).normalized;
            if (Vector3.Dot(z, nose.position - (l.position + r.position) * 0.5f) < 0f) z = -z;
            up = Vector3.Cross(z, x).normalized;
            if (Vector3.Dot(up, y) < 0f) up = -up;
            fwd = z;
            right = x;
        }

        /// <summary>PropLit copies of a character's materials with blood (and a little settled snow).</summary>
        private static Material[] BloodyCopies(Material[] source, Vector3 woundCentre, float radius, float amount, float snow)
        {
            var result = new Material[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                Material src = source[i];
                if (src == null) continue;
                string name = "M_Corpse_" + src.name.Replace(" (Instance)", "");
                result[i] = SaveMaterial(name, Shader.Find("Yanki/PropLit"), m => CopyCharacterMaterial(src, m, snow, amount, woundCentre, radius));
            }
            return result;
        }

        private static void CopyCharacterMaterial(Material src, Material m, float snow, float blood, Vector3 woundCentre, float radius)
        {
            Texture baseMap = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
            if (baseMap == null && src.HasProperty("_MainTex")) baseMap = src.GetTexture("_MainTex");
            m.SetTexture("_BaseMap", baseMap);
            Color color = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            m.SetColor("_BaseColor", color);
            if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null) m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
            m.SetFloat("_Roughness", 0.85f);
            m.SetFloat("_Metallic", 0f);
            bool cutout = src.IsKeywordEnabled("_ALPHATEST_ON") || src.renderQueue >= 2450;
            m.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            if (cutout) { m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0f); }
            else m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_SnowAmount", snow);
            m.SetTexture("_SnowMap", texNoise);
            m.SetFloat("_SnowWorldScale", 3f);
            m.SetFloat("_BloodAmount", blood);
            m.SetColor("_BloodColor", new Color(0.26f, 0.015f, 0.015f));
            m.SetVector("_BloodCenter", woundCentre);
            m.SetFloat("_BloodRadius", radius);
            m.SetFloat("_BloodScale", 7f);
        }

        // ------------------------------------------------------------------ the Echo (temporary)

        /// <summary>
        /// Temporary Echo: a guest's body pulled out of shape: 2.25 m tall, neck and forearms
        /// stretched, long hands, skin and clothes gone near-black and wet, blood round the mouth.
        /// Kept active (it hides itself on Awake) far under the map.
        /// </summary>
        private static void BuildEcho(Transform story)
        {
            var root = new GameObject("Echo").transform;
            root.SetParent(story, false);
            root.position = new Vector3(0f, -120f, 0f);
            GameObject body = PlaceCharacter("Eddie", root, Vector3.zero, 0f, npcMale);
            if (body == null) return;
            body.name = "EchoBody";
            body.transform.localScale *= 1.28f;
            Object.DestroyImmediate(body.GetComponent<FootstepAudio>());
            Object.DestroyImmediate(body.GetComponent<AudioSource>());
            foreach (Collider c in body.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var animator = body.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.isHuman)
            {
                // Bone scales survive humanoid animation (the clips carry no scale).
                Scale(animator, HumanBodyBones.Neck, 1.45f);
                Scale(animator, HumanBodyBones.LeftLowerArm, 1.35f);
                Scale(animator, HumanBodyBones.RightLowerArm, 1.35f);
                Scale(animator, HumanBodyBones.LeftHand, 1.3f);
                Scale(animator, HumanBodyBones.RightHand, 1.3f);
                Scale(animator, HumanBodyBones.Head, 0.86f);
            }
            Transform head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Transform space = smr.rootBone != null ? smr.rootBone : smr.transform;
                Vector3 mouth = head != null ? space.InverseTransformPoint(head.position + root.forward * 0.08f) : Vector3.up * 1.6f;
                var copies = new Material[smr.sharedMaterials.Length];
                for (int i = 0; i < copies.Length; i++)
                {
                    Material src = smr.sharedMaterials[i];
                    if (src == null) continue;
                    copies[i] = SaveMaterial("M_Echo_" + src.name, Shader.Find("Yanki/PropLit"), m =>
                    {
                        CopyCharacterMaterial(src, m, 0.1f, 0.55f, mouth, 0.16f / space.lossyScale.x);
                        m.SetColor("_BaseColor", new Color(0.075f, 0.07f, 0.07f));
                        m.SetFloat("_Roughness", 0.7f);
                        m.SetColor("_BloodColor", new Color(0.12f, 0.005f, 0.005f));
                    });
                }
                smr.sharedMaterials = copies;
                smr.updateWhenOffscreen = true;
            }
            if (head != null)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    // No eyes: two black pits.
                    var pit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    pit.name = "EyePit";
                    Object.DestroyImmediate(pit.GetComponent<Collider>());
                    Vector3 up = root.up, fwd = root.forward, right = root.right;
                    FaceFrame(head, ref up, ref fwd, ref right);
                    Transform eyeBone = head.Find(side < 0f ? "Bip01 LEye" : "Bip01 REye");
                    pit.transform.position = eyeBone != null ? eyeBone.position + fwd * 0.022f
                        : head.position + up * 0.09f + fwd * 0.085f + right * (0.034f * side);
                    pit.transform.localScale = Vector3.one * 0.032f;
                    pit.GetComponent<MeshRenderer>().sharedMaterial = matEyeSocket;
                    pit.transform.SetParent(head, true);
                }
            }

            var voice = root.gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.minDistance = 3f;
            voice.maxDistance = 45f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            var stalker = root.gameObject.AddComponent<EchoStalker>();
            stalker.Configure(animator, voice,
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/My Audios/SFX/jumpscare sesi.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/My Audios/SFX/aralikli hirlama.wav"));
        }

        private static void Scale(Animator animator, HumanBodyBones bone, float factor)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t != null) t.localScale *= factor;
        }

        // ------------------------------------------------------------------ deer

        /// <summary>
        /// A deer torn open, lying on its side. Local frame: x towards the head, y up, -z the belly
        /// side (where the legs point). The up-facing flank is ripped open: ribs stand out of a red
        /// cavity, entrails spill out between the legs, a hind leg is torn off and thrown aside,
        /// the head is twisted back with the antlers in the snow; dried blood spreads around.
        /// </summary>
        private static void BuildDeer(Transform root)
        {
            Material hide = Fur("M_DeerHide", new Color(0.33f, 0.22f, 0.13f), 0.12f, 0.35f);
            Material belly = Fur("M_DeerBelly", new Color(0.62f, 0.55f, 0.46f), 0.08f, 0.5f);
            Material antler = Fur("M_Antler", new Color(0.36f, 0.3f, 0.23f), 0.05f, 0f);
            Vector3 p = OnGround(DeerPos);
            root.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, GroundNormal(p.x, p.z)) * Quaternion.Euler(0f, 35f, 0f));

            // Torso: rump, barrel and shoulder, lying on the flank.
            Ellipsoid("Barrel", root, new Vector3(0f, 0.22f, 0f), new Vector3(1.2f, 0.42f, 0.56f), Quaternion.identity, hide);
            Ellipsoid("Rump", root, new Vector3(-0.55f, 0.23f, 0.02f), new Vector3(0.55f, 0.44f, 0.56f), Quaternion.identity, hide);
            Ellipsoid("Shoulder", root, new Vector3(0.48f, 0.22f, 0.03f), new Vector3(0.5f, 0.42f, 0.52f), Quaternion.identity, hide);
            Ellipsoid("Belly", root, new Vector3(-0.05f, 0.16f, -0.2f), new Vector3(0.95f, 0.3f, 0.26f), Quaternion.identity, belly);
            Ellipsoid("Tail", root, new Vector3(-0.85f, 0.25f, 0.06f), new Vector3(0.1f, 0.07f, 0.14f), Quaternion.identity, belly);

            // The torn flank: a wet red hollow along the top with the ribs standing out of it.
            Ellipsoid("Wound", root, new Vector3(0.02f, 0.4f, -0.05f), new Vector3(0.82f, 0.1f, 0.4f), Quaternion.Euler(0f, 0f, 3f), matFlesh);
            Ellipsoid("Cavity", root, new Vector3(0.02f, 0.425f, -0.07f), new Vector3(0.62f, 0.05f, 0.28f), Quaternion.identity, matEyeSocket);
            for (int i = 0; i < 9; i++)
            {
                float x = -0.3f + i * 0.075f;
                float r = 0.27f - Mathf.Abs(i - 4) * 0.012f;
                var centre = new Vector3(x, 0.2f, -0.02f);
                Vector3 last = Vector3.zero;
                for (int k = 0; k <= 5; k++)
                {
                    // From the spine (+z) over the open flank towards the belly (-z).
                    float a = Mathf.Lerp(25f, 150f, k / 5f) * Mathf.Deg2Rad;
                    Vector3 q = centre + new Vector3(0f, Mathf.Sin(a) * r, Mathf.Cos(a) * r);
                    if (k > 0 && !(i % 3 == 1 && k == 5)) Limb("Rib", root, last, q, 0.011f, matBone, false);   // some broken short
                    last = q;
                }
            }
            Limb("Spine", root, new Vector3(-0.35f, 0.26f, 0.27f), new Vector3(0.35f, 0.26f, 0.27f), 0.025f, matBone, false);

            // Entrails out of the belly onto the snow, between the legs: a heap of coils, a few
            // strands still hanging from the opening.
            var random = new System.Random(9);
            float R() => (float)random.NextDouble();
            for (int i = 0; i < 16; i++)
            {
                float a = R() * Mathf.PI * 2f, r = R() * 0.28f;
                var c = new Vector3(0.05f + Mathf.Cos(a) * r * 1.3f, 0.05f + R() * 0.06f, -0.55f + Mathf.Sin(a) * r);
                Ellipsoid("Coil", root, c, new Vector3(0.16f + R() * 0.08f, 0.06f + R() * 0.03f, 0.08f + R() * 0.04f),
                    Quaternion.Euler(R() * 20f, R() * 180f, R() * 20f), matFlesh);
            }
            for (int i = 0; i < 3; i++)
            {
                var top = new Vector3(-0.15f + i * 0.15f, 0.36f, -0.2f);
                var mid = new Vector3(-0.1f + i * 0.13f, 0.18f, -0.36f);
                var end2 = new Vector3(-0.05f + i * 0.12f, 0.06f, -0.48f);
                Limb("Strand", root, top, mid, 0.035f, matFlesh, false);
                Limb("Strand", root, mid, end2, 0.035f, matFlesh, false);
            }
            Ellipsoid("Stomach", root, new Vector3(-0.2f, 0.09f, -0.62f), new Vector3(0.32f, 0.16f, 0.24f), Quaternion.Euler(0f, 25f, 0f), matFlesh);
            Ellipsoid("Liver", root, new Vector3(0.28f, 0.05f, -0.75f), new Vector3(0.22f, 0.07f, 0.15f), Quaternion.Euler(0f, -20f, 0f), matBloodWet);

            // Legs: long and thin, stiff, pointing away from the belly.
            Leg(root, new Vector3(0.5f, 0.1f, -0.18f), new Vector3(0.62f, 0.05f, -1.08f), hide);        // front, lower
            Leg(root, new Vector3(0.44f, 0.24f, -0.16f), new Vector3(0.72f, 0.14f, -0.98f), hide);      // front, upper, lying on it
            Leg(root, new Vector3(-0.6f, 0.1f, -0.18f), new Vector3(-0.5f, 0.05f, -1.1f), hide);        // hind, lower
            Limb("TornStump", root, new Vector3(-0.58f, 0.36f, -0.1f), new Vector3(-0.62f, 0.4f, -0.26f), 0.07f, matFlesh, false);

            // The other hind leg, ripped off and dropped two metres away.
            Transform torn = new GameObject("TornLeg").transform;
            torn.SetParent(root, false);
            torn.localPosition = new Vector3(-2.1f, 0f, 1.2f);
            torn.localRotation = Quaternion.Euler(0f, 70f, 0f);
            Leg(torn, new Vector3(0f, 0.08f, 0f), new Vector3(0.1f, 0.05f, -0.85f), hide);
            Ellipsoid("TornEnd", torn, new Vector3(0f, 0.08f, 0.04f), new Vector3(0.16f, 0.15f, 0.14f), Quaternion.identity, matFlesh);
            Limb("Femur", torn, new Vector3(0f, 0.08f, 0.04f), new Vector3(0f, 0.1f, 0.16f), 0.018f, matBone, false);

            // Neck twisted back over the shoulder, head on its side, antlers in the snow.
            Limb("Neck", root, new Vector3(0.62f, 0.25f, 0.04f), new Vector3(0.98f, 0.18f, 0.22f), 0.12f, hide, false);
            Limb("Throat", root, new Vector3(0.7f, 0.22f, -0.05f), new Vector3(0.95f, 0.15f, 0.12f), 0.08f, matFlesh, false);
            Transform head = new GameObject("Head").transform;
            head.SetParent(root, false);
            head.localPosition = new Vector3(1.08f, 0.13f, 0.3f);
            head.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 35f) * Quaternion.Euler(0f, -60f, 0f);
            Ellipsoid("Skull", head, Vector3.zero, new Vector3(0.24f, 0.19f, 0.17f), Quaternion.identity, hide);
            Limb("Snout", head, new Vector3(0.06f, -0.02f, 0f), new Vector3(0.3f, -0.07f, 0f), 0.06f, hide, false);
            Ellipsoid("Nose", head, new Vector3(0.32f, -0.07f, 0f), new Vector3(0.07f, 0.06f, 0.08f), Quaternion.identity, matIron);
            Ellipsoid("Eye", head, new Vector3(0.05f, 0.04f, 0.075f), new Vector3(0.035f, 0.03f, 0.02f), Quaternion.identity, matEyeSocket);
            Ellipsoid("EarL", head, new Vector3(-0.08f, 0.1f, 0.08f), new Vector3(0.05f, 0.17f, 0.04f), Quaternion.Euler(30f, 0f, 30f), hide);
            Ellipsoid("EarR", head, new Vector3(-0.08f, 0.1f, -0.08f), new Vector3(0.05f, 0.17f, 0.04f), Quaternion.Euler(-30f, 0f, 30f), hide);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 b0 = new Vector3(-0.02f, 0.09f, 0.05f * side);
                Vector3 b1 = new Vector3(-0.12f, 0.3f, 0.16f * side);
                Vector3 b2 = new Vector3(-0.06f, 0.52f, 0.2f * side);
                Limb("Antler", head, b0, b1, 0.017f, antler, false);
                Limb("Antler", head, b1, b2, 0.014f, antler, false);
                Limb("Tine", head, Vector3.Lerp(b0, b1, 0.35f), new Vector3(0.1f, 0.2f, 0.12f * side), 0.011f, antler, false);
                Limb("Tine", head, b1, new Vector3(0.02f, 0.4f, 0.13f * side), 0.01f, antler, false);
                Limb("Tine", head, b2, new Vector3(0.04f, 0.62f, 0.16f * side), 0.009f, antler, false);
                Limb("Tine", head, b2, new Vector3(-0.16f, 0.62f, 0.26f * side), 0.009f, antler, false);
            }

            // Blood: a wide dried stain, a fresher pool at the belly, sprays, and a drag mark to the trees.
            Transform stains = Group("Blood", root);
            BloodDecal(stains, root.TransformPoint(new Vector3(0f, 0f, -0.3f)), 3.8f, 10f, matBloodDried);
            BloodDecal(stains, root.TransformPoint(new Vector3(0.1f, 0f, -0.7f)), 1.7f, 80f, matBloodFresh);
            BloodDecal(stains, root.TransformPoint(new Vector3(-2.1f, 0f, 1.0f)), 1f, 200f, matBloodDried);
            for (int i = 0; i < 16; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f, r = 1.7f + (float)random.NextDouble() * 2.8f;
                BloodDecal(stains, root.TransformPoint(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)), 0.35f + (float)random.NextDouble() * 0.6f,
                    (float)random.NextDouble() * 360f, matBloodDried, random.NextDouble() < 0.5 ? texBloodDrops : texBloodSplat);
            }
            DragMark(stains, root.TransformPoint(new Vector3(-1.2f, 0f, -1.0f)), root.TransformPoint(new Vector3(-4.6f, 0f, -3.4f)), matBloodDried, 0.6f);
            ClearUndergrowthNear(p, 6f);

            root.gameObject.AddComponent<BinocularTarget>().Configure("deer", 400f, 1.5f);
        }

        private static Material Fur(string name, Color color, float snow, float blood)
        {
            return SaveMaterial(name, Shader.Find("Yanki/PropLit"), m =>
            {
                m.SetTexture("_BaseMap", texFabric);
                m.SetTextureScale("_BaseMap", Vector2.one * 3f);
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Roughness", 1f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_SnowAmount", snow);
                m.SetTexture("_SnowMap", texNoise);
                m.SetFloat("_BloodAmount", blood);
                m.SetColor("_BloodColor", new Color(0.24f, 0.02f, 0.02f));
                m.SetVector("_BloodCenter", new Vector4(0f, 0.4f, -0.1f, 0f));
                m.SetFloat("_BloodRadius", 0.6f);
                m.SetFloat("_BloodScale", 8f);
            });
        }

        private static void Leg(Transform parent, Vector3 hip, Vector3 hoof, Material hide)
        {
            Vector3 dir = hoof - hip;
            Vector3 knee = hip + dir * 0.42f + new Vector3(0.06f, 0.03f, 0f);
            Vector3 hock = hip + dir * 0.78f;
            Limb("Thigh", parent, hip, knee, 0.06f, hide, false);
            Limb("Shin", parent, knee, hock, 0.032f, hide, false);
            Limb("Cannon", parent, hock, hoof, 0.024f, hide, false);
            Ellipsoid("Hoof", parent, hoof, new Vector3(0.05f, 0.06f, 0.08f), Quaternion.LookRotation(dir), matIron);
        }

        /// <summary>A capsule between two local points (organic limbs, ribs, guts).</summary>
        private static GameObject Limb(string name, Transform parent, Vector3 from, Vector3 to, float radius, Material mat, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            Vector3 d = to - from;
            go.transform.localPosition = (from + to) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.sqrMagnitude > 1e-6f ? d : Vector3.up);
            go.transform.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f + radius, radius * 2f);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            if (!shadows || radius < 0.02f) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Takes scattered rocks and shrubs away from a story spot.</summary>
        private static void ClearUndergrowthNear(Vector3 centre, float radius)
        {
            GameObject undergrowth = GameObject.Find("Undergrowth");
            if (undergrowth == null) return;
            for (int i = undergrowth.transform.childCount - 1; i >= 0; i--)
            {
                Transform c = undergrowth.transform.GetChild(i);
                if (new Vector2(c.position.x - centre.x, c.position.z - centre.z).sqrMagnitude < radius * radius)
                    Object.DestroyImmediate(c.gameObject);
            }
        }

        private static GameObject Ellipsoid(string name, Transform parent, Vector3 localPosition, Vector3 size, Quaternion localRotation, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
