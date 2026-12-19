using UnityEditor;
using UnityEngine;

namespace Yanki.EditorTools
{
    public static partial class YankiLevelBuilder
    {
        /// <summary>
        /// Framed topographic map of the valley on the radio room's east wall: contour lines, a lake,
        /// the road in and the tower ringed in red pencil.
        /// </summary>
        private static void WallMap(Transform parent, Vector3 centre)
        {
            const float width = 0.95f, height = 0.72f;
            Texture2D texture = SaveTexture("T_ValleyMap", 512, ValleyMapPixel, false);
            Material paper = SaveMaterial("M_ValleyMap", Shader.Find("Yanki/PropLit"), m =>
            {
                m.SetTexture("_BaseMap", texture);
                m.SetFloat("_SnowAmount", 0f);
                m.SetFloat("_Roughness", 0.85f);
            });

            Transform group = Group("WallMap", parent);
            // The map hangs on the east wall facing west (-x).
            GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sheet.name = "Map";
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.transform.SetParent(group, false);
            sheet.transform.position = centre + new Vector3(-0.012f, 0f, 0f);
            sheet.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            sheet.transform.localScale = new Vector3(width, height, 1f);
            sheet.GetComponent<MeshRenderer>().sharedMaterial = paper;

            const float bar = 0.035f, depth = 0.025f;
            float x0 = centre.x - depth, x1 = centre.x;
            float y0 = centre.y - height * 0.5f, y1 = centre.y + height * 0.5f;
            float z0 = centre.z - width * 0.5f, z1 = centre.z + width * 0.5f;
            Box("FrameTop", group, new Vector3(x0, y1, z0 - bar), new Vector3(x1, y1 + bar, z1 + bar), matWoodDark, false);
            Box("FrameBottom", group, new Vector3(x0, y0 - bar, z0 - bar), new Vector3(x1, y0, z1 + bar), matWoodDark, false);
            Box("FrameLeft", group, new Vector3(x0, y0, z0 - bar), new Vector3(x1, y1, z0), matWoodDark, false);
            Box("FrameRight", group, new Vector3(x0, y0, z1), new Vector3(x1, y1, z1 + bar), matWoodDark, false);
        }

        /// <summary>Paper tone, contour lines from a height field, water, the road and the ringed tower.</summary>
        private static Color ValleyMapPixel(int x, int y)
        {
            float u = x / 512f, v = y / 512f;
            Color paperTone = new Color(0.86f, 0.82f, 0.7f);
            float stain = (Fbm(x, y, 512, 6, 4) - 0.5f) * 0.12f;
            Color c = paperTone * (1f + stain);

            // Height: a ridge across the top, the valley floor below, the lake in the lowest part.
            float h = Fbm(x * 0.9f, y * 0.9f, 512, 4, 4) * 0.6f + v * 0.55f;
            float lake = Mathf.Sqrt((u - 0.66f) * (u - 0.66f) * 1.6f + (v - 0.28f) * (v - 0.28f) * 3f);
            if (lake < 0.12f + (Fbm(x, y, 512, 16, 2) - 0.5f) * 0.05f)
                c = Color.Lerp(c, new Color(0.45f, 0.6f, 0.68f), 0.75f);
            else
            {
                // Forest tint on the lower slopes.
                if (h < 0.62f) c = Color.Lerp(c, new Color(0.62f, 0.72f, 0.52f), 0.35f);
                float bands = h * 18f;
                float line = Mathf.Abs(bands - Mathf.Round(bands));
                bool major = Mathf.RoundToInt(bands) % 5 == 0;
                if (line < (major ? 0.06f : 0.035f))
                    c = Color.Lerp(c, new Color(0.55f, 0.36f, 0.2f), major ? 0.85f : 0.55f);
            }

            // Road: a winding line from the bottom edge up to the tower.
            float roadU = 0.35f + Mathf.Sin(v * 9f) * 0.06f + v * 0.12f;
            if (v < 0.58f && Mathf.Abs(u - roadU) < 0.006f)
                c = Color.Lerp(c, new Color(0.15f, 0.12f, 0.1f), 0.85f);

            // The tower, ringed in red pencil.
            float d = Mathf.Sqrt((u - 0.47f) * (u - 0.47f) + (v - 0.6f) * (v - 0.6f));
            if (d < 0.012f) c = new Color(0.12f, 0.1f, 0.08f);
            if (Mathf.Abs(d - 0.06f) < 0.004f + Fbm(x, y, 512, 32, 1) * 0.003f) c = Color.Lerp(c, new Color(0.7f, 0.1f, 0.08f), 0.9f);

            // Grid lines and a worn border.
            if (x % 64 < 1 || y % 64 < 1) c = Color.Lerp(c, new Color(0.4f, 0.45f, 0.5f), 0.25f);
            float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            if (edge < 0.02f) c *= 0.82f;
            c.a = 1f;
            return c;
        }
    }
}
