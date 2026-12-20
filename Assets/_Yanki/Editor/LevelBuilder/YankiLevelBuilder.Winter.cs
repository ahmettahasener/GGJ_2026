using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Dresses the Rocketbox people for a blizzard: a padded coat made from their own skinned body
    /// (torso, arms and hips pushed out along the normals, skinned to the same bones so it moves
    /// with them), a knitted hat or a hood-like cap, a scarf, darker gloves.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private struct WinterLook
        {
            public Color coat;
            public Color hat;   // alpha 0: no hat
            public Color scarf; // alpha 0: no scarf
            public float puff;  // coat thickness (metres)
        }

        private static readonly Dictionary<string, WinterLook> WinterLooks = new Dictionary<string, WinterLook>
        {
            { "June", new WinterLook { coat = new Color(0.36f, 0.16f, 0.14f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0.55f, 0.5f, 0.42f), puff = 0.024f } },
            { "Danny", new WinterLook { coat = new Color(0.12f, 0.2f, 0.13f), hat = new Color(0.55f, 0.14f, 0.1f), scarf = new Color(0f, 0f, 0f, 0f), puff = 0.028f } },
            { "Walt", new WinterLook { coat = new Color(0.42f, 0.11f, 0.09f), hat = new Color(0.2f, 0.2f, 0.2f), scarf = new Color(0f, 0f, 0f, 0f), puff = 0.026f } },
            { "Claire", new WinterLook { coat = new Color(0.16f, 0.22f, 0.34f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0.68f, 0.52f, 0.2f), puff = 0.03f } },
            { "Benny", new WinterLook { coat = new Color(0.25f, 0.2f, 0.13f), hat = new Color(0.15f, 0.17f, 0.24f), scarf = new Color(0f, 0f, 0f, 0f), puff = 0.03f } },
            { "Agnes", new WinterLook { coat = new Color(0.26f, 0.24f, 0.22f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0.4f, 0.12f, 0.2f), puff = 0.026f } },
            // The big man at the door (day 3): a heavy, dull work parka, puffed out wide.
            { "BigMan", new WinterLook { coat = new Color(0.2f, 0.19f, 0.16f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0f, 0f, 0f, 0f), puff = 0.06f } },
            { "Lyle", new WinterLook { coat = new Color(0.5f, 0.33f, 0.08f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0f, 0f, 0f, 0f), puff = 0.026f } },
            { "Marta", new WinterLook { coat = new Color(0.55f, 0.12f, 0.12f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0.12f, 0.12f, 0.14f), puff = 0.028f } },
            { "Hank", new WinterLook { coat = new Color(0.3f, 0.26f, 0.16f), hat = new Color(0.45f, 0.3f, 0.18f), scarf = new Color(0f, 0f, 0f, 0f), puff = 0.032f } },
            { "Irene", new WinterLook { coat = new Color(0.2f, 0.17f, 0.26f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0.62f, 0.3f, 0.25f), puff = 0.026f } },
            { "Owen", new WinterLook { coat = new Color(0.1f, 0.3f, 0.36f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0.2f, 0.2f, 0.2f), puff = 0.028f } },
            { "Eddie", new WinterLook { coat = new Color(0.14f, 0.15f, 0.18f), hat = new Color(0f, 0f, 0f, 0f), scarf = new Color(0.45f, 0.1f, 0.08f), puff = 0.026f } },
        };

        private static readonly string[] CoatBones = { "Pelvis", "Spine", "Clavicle", "UpperArm", "Forearm", "Thigh" };
        private static readonly string[] BareBones = { "Head", "Neck", "Hand", "Finger", "Calf", "Foot", "Toe", "Eye", "Jaw" };

        private static void AddWinterClothes(GameObject character, string id)
        {
            if (!WinterLooks.TryGetValue(id, out WinterLook look)) return;
            var animator = character.GetComponent<Animator>();
            foreach (SkinnedMeshRenderer smr in character.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null || smr.name.Contains("Coat")) continue;
                Mesh coat = CoatShell(smr, look.puff, id);
                if (coat == null) continue;
                var go = new GameObject("Coat");
                go.transform.SetParent(smr.transform.parent, false);
                go.transform.localPosition = smr.transform.localPosition;
                go.transform.localRotation = smr.transform.localRotation;
                go.transform.localScale = smr.transform.localScale;
                var shell = go.AddComponent<SkinnedMeshRenderer>();
                shell.sharedMesh = coat;
                shell.bones = smr.bones;
                shell.rootBone = smr.rootBone;
                shell.localBounds = smr.localBounds;
                Material bodyMaterial = smr.sharedMaterial;
                shell.sharedMaterial = SaveMaterial("M_Coat_" + id, Shader.Find("Yanki/PropLit"), m =>
                {
                    m.SetColor("_BaseColor", look.coat);
                    // The clothes' own folds and seams (same UVs as the body), so sleeves and
                    // shoulders read as cloth rather than smooth plastic tubes.
                    Texture folds = bodyMaterial != null && bodyMaterial.HasProperty("_BumpMap") ? bodyMaterial.GetTexture("_BumpMap") : null;
                    if (folds != null)
                    {
                        m.SetTexture("_BumpMap", folds);
                        m.SetFloat("_BumpScale", 1.6f);
                    }
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                    if (m.HasProperty("_Roughness")) m.SetFloat("_Roughness", 0.85f);
                    if (m.HasProperty("_SnowAmount")) m.SetFloat("_SnowAmount", 0.5f);
                });
                break;
            }

            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform neck = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            // No knitted hats: on these heads they read as stuck-on domes. (Hat() is kept for reference.)
            if (neck != null && look.scarf.a > 0f) Scarf(neck, character.transform, look.scarf, id);
        }

        /// <summary>The body's coat-covered part, inflated: same skinning, so it bends with the arms.</summary>
        private static Mesh CoatShell(SkinnedMeshRenderer smr, float puff, string id)
        {
            Mesh source = smr.sharedMesh;
            Transform[] bones = smr.bones;
            if (bones == null || bones.Length == 0) return null;
            var covered = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                string n = bones[b] != null ? bones[b].name : "";
                bool bare = false;
                foreach (string s in BareBones) bare |= n.Contains(s);
                bool coatBone = false;
                foreach (string s in CoatBones) coatBone |= n.Contains(s);
                covered[b] = coatBone && !bare;
            }

            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            BoneWeight[] weights = source.boneWeights;
            if (weights.Length != vertices.Length || normals.Length != vertices.Length) return null;

            var thigh = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++) thigh[b] = bones[b] != null && bones[b].name.Contains("Thigh");
            Matrix4x4[] bindposes = source.bindposes;

            var inCoat = new bool[vertices.Length];
            var pushed = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                BoneWeight w = weights[i];
                float share = (covered[w.boneIndex0] ? w.weight0 : 0f) + (covered[w.boneIndex1] ? w.weight1 : 0f)
                            + (covered[w.boneIndex2] ? w.weight2 : 0f) + (covered[w.boneIndex3] ? w.weight3 : 0f);
                inCoat[i] = share > 0.8f;
                // A coat hem, not shorts: on the legs only the top of the thigh is covered.
                if (inCoat[i] && thigh[w.boneIndex0] && bindposes.Length > w.boneIndex0)
                    inCoat[i] = bindposes[w.boneIndex0].MultiplyPoint3x4(vertices[i]).magnitude < 0.17f;
                // Thicker on the torso, thinner toward the wrists and the hem.
                pushed[i] = vertices[i] + normals[i] * puff * Mathf.Lerp(0.6f, 1f, share);
            }

            var triangles = new List<int>();
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                int[] tris = source.GetTriangles(sub);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    if (inCoat[tris[t]] && inCoat[tris[t + 1]] && inCoat[tris[t + 2]])
                    {
                        triangles.Add(tris[t]);
                        triangles.Add(tris[t + 1]);
                        triangles.Add(tris[t + 2]);
                    }
                }
            }
            if (triangles.Count < 300) return null;

            var mesh = new Mesh { name = "Coat_" + id };
            if (vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = pushed;
            mesh.normals = normals;
            mesh.uv = source.uv;
            mesh.boneWeights = weights;
            mesh.bindposes = source.bindposes;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            string path = GeneratedFolder + "/Meshes/Coat_" + id + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>A knitted hat: a squashed dome over the crown with a folded brim.</summary>
        private static void Hat(Transform head, Transform root, Color color, string id)
        {
            Material wool = SaveMaterial("M_Hat_" + id, Shader.Find("Yanki/PropLit"), m =>
            {
                m.SetColor("_BaseColor", color);
                if (m.HasProperty("_Roughness")) m.SetFloat("_Roughness", 0.95f);
                if (m.HasProperty("_SnowAmount")) m.SetFloat("_SnowAmount", 0.15f);
            });
            Vector3 up = root.up, fwd = root.forward, right = root.right;
            // Fit the hat to this head's real shape: every vertex of the skull above the brow
            // line must end up inside the dome (fixed sizes clipped through bigger heads).
            List<Vector3> skull = HeadVertices(root, head);
            Transform eye = head.Find("Bip01 LEye");
            float brow = (eye != null ? Vector3.Dot(eye.position - head.position, up) : 0.07f) + 0.045f;
            float minR = 1f, maxR = -1f, minF = 1f, maxF = -1f, top = brow + 0.08f;
            foreach (Vector3 w in skull)
            {
                Vector3 d = w - head.position;
                float h = Vector3.Dot(d, up);
                if (h < brow) continue;
                float r = Vector3.Dot(d, right), f = Vector3.Dot(d, fwd);
                minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r);
                minF = Mathf.Min(minF, f); maxF = Mathf.Max(maxF, f);
                top = Mathf.Max(top, h);
            }
            if (maxR < minR) { minR = -0.08f; maxR = 0.08f; minF = -0.1f; maxF = 0.08f; }
            Vector3 centre = head.position + up * brow + right * ((minR + maxR) * 0.5f) + fwd * ((minF + maxF) * 0.5f - 0.004f);
            var radii = new Vector3((maxR - minR) * 0.5f, top - brow, (maxF - minF) * 0.5f);
            float k = 1f;
            foreach (Vector3 w in skull)
            {
                Vector3 d = w - centre;
                float h = Vector3.Dot(d, up);
                if (h < 0f) continue;
                float e = Mathf.Sqrt(Sq(Vector3.Dot(d, right) / radii.x) + Sq(h / radii.y) + Sq(Vector3.Dot(d, fwd) / radii.z));
                k = Mathf.Max(k, e);
            }
            radii = radii * k + Vector3.one * 0.012f;   // knit thickness

            // An open hemisphere sitting on the brow line: nothing hangs down over the eyes.
            GameObject dome = Primitive(PrimitiveType.Sphere, "Hat", head, wool);
            dome.GetComponent<MeshFilter>().sharedMesh = HatDomeMesh();
            dome.transform.position = centre;
            dome.transform.rotation = Quaternion.LookRotation(fwd, up);
            dome.transform.localScale = Vector3.Scale(radii * 2f, Inverse(head.lossyScale));
            // Folded cuff round the bottom edge.
            GameObject brim = Primitive(PrimitiveType.Cylinder, "HatBrim", head, wool);
            brim.transform.position = centre + up * 0.02f;
            brim.transform.rotation = Quaternion.LookRotation(fwd, up);
            brim.transform.localScale = Vector3.Scale(new Vector3(radii.x * 2f + 0.014f, 0.022f, radii.z * 2f + 0.014f), Inverse(head.lossyScale));
        }

        private static float Sq(float v) => v * v;

        private static Mesh hatDome;

        /// <summary>Upper half of a unit-diameter sphere, base ring at y = 0 (saved once as an asset).</summary>
        private static Mesh HatDomeMesh()
        {
            if (hatDome != null) return hatDome;
            string path = GeneratedFolder + "/Meshes/HatDome.asset";
            hatDome = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (hatDome != null) return hatDome;
            const int seg = 20, rings = 8;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float lat = r / (float)rings * Mathf.PI * 0.5f;
                for (int i = 0; i <= seg; i++)
                {
                    float lon = i / (float)seg * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)) * 0.5f);
                    uvs.Add(new Vector2(i / (float)seg, r / (float)rings));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < seg; i++)
                {
                    int a = r * (seg + 1) + i, b = a + seg + 1;
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            hatDome = new Mesh { name = "HatDome" };
            hatDome.SetVertices(vertices);
            hatDome.SetUVs(0, uvs);
            hatDome.SetTriangles(triangles, 0);
            hatDome.RecalculateNormals();
            hatDome.RecalculateBounds();
            if (!AssetDatabase.IsValidFolder(GeneratedFolder + "/Meshes")) AssetDatabase.CreateFolder(GeneratedFolder, "Meshes");
            AssetDatabase.CreateAsset(hatDome, path);
            return hatDome;
        }

        /// <summary>Bind-pose world positions of the vertices skinned mostly to the head or face bones.</summary>
        private static List<Vector3> HeadVertices(Transform root, Transform head)
        {
            var result = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = smr.sharedMesh;
                if (mesh == null || smr.name == "Coat") continue;
                Transform[] bones = smr.bones;
                Matrix4x4[] binds = mesh.bindposes;
                Vector3[] vertices = mesh.vertices;
                BoneWeight[] weights = mesh.boneWeights;
                if (weights.Length != vertices.Length) continue;
                for (int i = 0; i < vertices.Length; i++)
                {
                    int b = weights[i].boneIndex0;
                    if (weights[i].weight0 < 0.5f || b >= bones.Length || bones[b] == null) continue;
                    if (bones[b] != head && !bones[b].IsChildOf(head)) continue;
                    result.Add(bones[b].localToWorldMatrix.MultiplyPoint3x4(binds[b].MultiplyPoint3x4(vertices[i])));
                }
            }
            return result;
        }

        /// <summary>A thick scarf wrapped round the neck, one end hanging down the chest.</summary>
        private static void Scarf(Transform neck, Transform root, Color color, string id)
        {
            Material wool = SaveMaterial("M_Scarf_" + id, Shader.Find("Yanki/PropLit"), m =>
            {
                m.SetColor("_BaseColor", color);
                if (m.HasProperty("_Roughness")) m.SetFloat("_Roughness", 0.95f);
                if (m.HasProperty("_SnowAmount")) m.SetFloat("_SnowAmount", 0.45f);
            });
            Vector3 up = root.up, fwd = root.forward;
            float s = root.lossyScale.y;
            GameObject wrap = Primitive(PrimitiveType.Cylinder, "Scarf", neck, wool);
            wrap.transform.position = neck.position + up * 0.02f * s + fwd * 0.01f * s;
            wrap.transform.rotation = Quaternion.LookRotation(fwd, up);
            wrap.transform.localScale = Vector3.Scale(new Vector3(0.17f, 0.045f, 0.16f) * s, Inverse(neck.lossyScale));
            GameObject tail = Primitive(PrimitiveType.Cube, "ScarfEnd", neck, wool);
            tail.transform.position = neck.position - up * 0.15f * s + fwd * 0.085f * s + root.right * 0.05f * s;
            tail.transform.rotation = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(8f, 0f, 4f);
            tail.transform.localScale = Vector3.Scale(new Vector3(0.07f, 0.26f, 0.018f) * s, Inverse(neck.lossyScale));
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.transform.SetParent(parent, true);
            return go;
        }

        private static Vector3 Inverse(Vector3 v) => new Vector3(1f / Mathf.Max(1e-4f, v.x), 1f / Mathf.Max(1e-4f, v.y), 1f / Mathf.Max(1e-4f, v.z));
    }
}
