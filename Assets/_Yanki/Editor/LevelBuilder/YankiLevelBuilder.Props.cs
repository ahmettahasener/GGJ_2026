using UnityEditor;
using UnityEngine;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Scanned props (Poly Haven, CC0) placed by the level builder. Prefabs have their pivot at the
    /// bottom centre and face +z; Prop() puts one on a floor or table top, optionally scaled, with a
    /// fitted box collider and snow-covered materials for outdoor use.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        /// <summary>Places Poly Haven prop <paramref name="id"/>; falls back to an empty object if missing.</summary>
        private static GameObject Prop(string id, Transform parent, Vector3 position, float yaw, float scale = 1f,
                                       bool collider = true, float snow = 0f)
        {
            GameObject prefab = PolyHavenImport.Prefab(id);
            GameObject go;
            if (prefab != null)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = new GameObject(id);
                go.transform.SetParent(parent, false);
            }
            go.transform.position = position;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * scale;

            if (collider && prefab != null)
            {
                Bounds b = PolyHavenImport.BoundsOf(go);
                var box = go.AddComponent<BoxCollider>();
                box.center = (b.center - position) / scale;
                box.size = b.size / scale;
            }
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (snow > 0f && prefab != null) PolyHavenImport.SnowCover(go, snow);
            return go;
        }

        /// <summary>Old iron bed frame with a thin mattress, a pillow and a rough blanket.</summary>
        private static GameObject IronBed(Transform parent, Vector3 centreBottom, bool alongZ)
        {
            float yaw = alongZ ? 0f : 90f;
            GameObject bed = Model("bed", parent, centreBottom, yaw, true);
            // Solid, so someone sitting on the edge is set on the mattress, not on the springs.
            GameObject mattress = LocalBox("Mattress", bed.transform, new Vector3(-0.41f, 0.4f, -0.9f), new Vector3(0.41f, 0.64f, 0.9f), matFabricBeige);
            mattress.AddComponent<BoxCollider>();
            mattress.GetComponent<MeshRenderer>().enabled = false;
            return bed;
        }

        /// <summary>A box child in the parent's local space (keeps the parent's yaw).</summary>
        private static GameObject LocalBox(string name, Transform parent, Vector3 min, Vector3 max, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (min + max) * 0.5f;
            go.transform.localScale = max - min;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
