using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Yanki.Atmosphere;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The modelled tower (Blender/*.py -> Models/*.fbx). The ProBuilder boxes of Tower.cs stay as
    /// the skeleton: collision, NavMesh and the watertight shadow caster; what you see is modelled.
    /// Also here: the annex north of the stair hall (sitting room and bathroom).
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        // Annex: outer wall centre lines and the wall between its two rooms.
        private const float AnnexX0 = -4.6f, AnnexX1 = -0.7f, AnnexZ1 = 11.5f, BathZ = 9.66f;
        private const float AnnexDoorX = -1.75f, BathDoorX = -3.7f;

        // ------------------------------------------------------------------ placing models

        /// <summary>
        /// Places model <paramref name="id"/> (pivot at its base, front +z). collider: one box round
        /// it all; snow: weathered materials take snow; shadows off for what the skeleton covers.
        /// </summary>
        private static GameObject Model(string id, Transform parent, Vector3 position, float yaw = 0f, bool collider = false,
                                        float snow = 0f, bool shadows = true)
        {
            GameObject source = TowerModels.Load(id);
            GameObject go;
            if (source != null)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(source);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            else go = new GameObject();
            go.name = id;
            // Unity turns every node of these files half round; the placing below undoes it for the
            // root, the parts of a model with several need it done here.
            foreach (Transform part in go.transform)
            {
                Vector3 at = part.localPosition;
                part.localPosition = new Vector3(-at.x, at.y, -at.z);
                part.localRotation = Quaternion.identity;
            }
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = ModelMaterial(mats[i] != null ? mats[i].name : "", snow);
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            if (collider && source != null)
            {
                Bounds b = PolyHavenImport.BoundsOf(go);
                var box = go.AddComponent<BoxCollider>();
                box.center = b.center - position;
                box.size = b.size;
            }
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static Material ModelMaterial(string name, float snow)
        {
            switch (name)
            {
                case "Glass": return matGlassClear;
                case "Bulb": return matBulb;
                case "Coals": return Emissive("M_StoveCoals", new Color(0.18f, 0.05f, 0.02f), new Color(1.6f, 0.32f, 0.06f));
                case "Mica":
                    // Smoked amber: frost and rim match the tint, so the pane never reads as frozen.
                    return SaveMaterial("M_StoveMica", Shader.Find("Yanki/Glass"), m =>
                    {
                        var smoked = new Color(0.22f, 0.1f, 0.04f, 0.3f);
                        m.SetColor("_Tint", smoked);
                        m.SetColor("_FrostColor", smoked);
                        m.SetColor("_RimColor", new Color(0.12f, 0.06f, 0.03f, 0.5f));
                        m.SetFloat("_FrostHeight", 0f);
                        m.SetFloat("_Frosted", 0f);
                    });
                default: return TowerModels.MaterialFor(name, snow);
            }
        }

        private static Transform Part(GameObject model, string name)
        {
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.StartsWith(name + ".")) return t; // Blender numbers repeated names
            Debug.LogWarning($"[Yanki] Model '{model.name}' has no part '{name}'");
            return new GameObject(name).transform;
        }

        /// <summary>Keeps the object's collider, drops its look.</summary>
        private static GameObject Unseen(GameObject go)
        {
            if (go == null) return null;
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
            return go;
        }

        /// <summary>
        /// Everything built so far under the group becomes skeleton: walls, slabs and roofs stay as a
        /// black backing (they cast the shadows, and no gap between modelled boards shows the next
        /// room), the rest is not drawn at all.
        /// Lights, glass and the lamps keep their look.
        /// </summary>
        private static void MakeSkeleton(Transform group, params string[] keep)
        {
            Material backing = SaveMaterial("M_Backing", Shader.Find("Yanki/Backing"), m => { });
            foreach (MeshRenderer r in group.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool kept = false, casts = false;
                for (Transform t = r.transform; t != null && t != group; t = t.parent)
                {
                    if (System.Array.IndexOf(keep, t.name) >= 0) kept = true;
                    if (t.name == "Walls" || t.name == "Slab" || t.name == "Foundation" || t.name == "Floor" || t.name == "RoofSlab" || t.name == "Parapet" || t.name == "Chimney") casts = true;
                }
                if (kept) continue;
                if (casts)
                {
                    var all = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < all.Length; i++) all[i] = backing;
                    r.sharedMaterials = all;
                }
                else r.enabled = false;
            }
        }

        // ------------------------------------------------------------------ shell

        /// <summary>The visible tower, in world coordinates like the skeleton.</summary>
        private static void BuildShell(Transform root)
        {
            foreach (string id in new[] { "shell_guest", "shell_small", "shell_hall", "shell_corridor", "shell_radio", "shell_annex", "shell_basement" })
                Model(id, root, Vector3.zero, 0f, false, 0f, false);
            Model("joinery", root, Vector3.zero, 0f, false, 0f, false);
            Model("stairs_basement", root, Vector3.zero);
            Model("railing_hall", root, Vector3.zero);
            Model("facade", root, Vector3.zero, 0f, false, 0.7f, false);
            Model("roof", root, Vector3.zero, 0f, false, 1f, false);
            Model("entrance", root, Vector3.zero, 0f, false, 0.75f);
            Model("lookout", root, Vector3.zero, 0f, false, 0.85f);
        }

        // ------------------------------------------------------------------ annex

        /// <summary>Skeleton, door, windows, lamps and furniture of the sitting room and the bathroom.</summary>
        private static void BuildAnnex(Transform root)
        {
            const float x0 = AnnexX0 - 0.125f, x1 = AnnexX1 + 0.125f, z0 = BZ + 0.125f, z1 = AnnexZ1 + 0.125f, gf = GroundFloor;
            Vector3 centre = new Vector3((x0 + x1) * 0.5f, 0f, 8.8f);
            Transform bones = Group("AnnexSkeleton", root);
            BoxFaces("Slab", bones, new Vector3(x0, -1.2f, z0), new Vector3(x1, gf, z1), matFloor, matConcrete, matFoundation, null, centre);
            Transform walls = Group("Walls", bones);
            Opening westWin = Window(7.9f), bathWin = Window(-3.0f, 0.6f, 1.3f, 1.95f), bathDoor = Door(BathDoorX, 0.9f);
            Wall("West", walls, false, AnnexX0, z0, AnnexZ1 - 0.125f, gf, WallHeight, ExtWall, matPaintWarm, matSiding, centre, westWin);
            Wall("East", walls, false, AnnexX1, z0, AnnexZ1 - 0.125f, gf, WallHeight, ExtWall, matPaintWarm, matSiding, centre);
            Wall("North", walls, true, AnnexZ1, x0, x1, gf, WallHeight, ExtWall, matPaint, matSiding, centre, bathWin);
            Wall("BathWall", walls, true, BathZ, x0 + 0.25f, x1 - 0.25f, gf, WallHeight, IntWall, matPaint, null, centre, bathDoor);
            Transform slab = Group("RoofSlab", bones);
            Box("RoofAnnex", slab, new Vector3(x0 - 0.175f, Ceiling, BZ + 0.3f), new Vector3(x1 + 0.175f, RoofTop, z1 + 0.175f), matRoof);
            MakeSkeleton(bones);

            Transform windows = Group("Windows", root);
            WindowPane("AnnexWest", windows, false, AnnexX0, westWin, gf);
            WindowPane("BathNorth", windows, true, AnnexZ1, bathWin, gf);
            Transform doors = Group("Doors", root);
            MakeDoor("annex", doors, true, BZ, Door(AnnexDoorX, 0.9f), gf, -95f, matDoorWood, Vector3.forward);
            MakeDoor("bathroom", doors, true, BathZ, bathDoor, gf, -95f, matDoorWood, Vector3.forward);

            Transform lights = Group("Lights", root);
            CeilingLamp("SittingLamp", lights, new Vector3(-2.6f, Ceiling, 7.7f), 0.9f, 5.5f, true);
            CeilingLamp("BathLamp", lights, new Vector3(-2.7f, Ceiling, 10.5f), 0.8f, 4f, true);

            // Sitting room: settee under the west window looking across at the television.
            Transform s = Group("SittingRoom", root);
            Model("loveseat", s, new Vector3(-4.02f, gf, 7.9f), 90f, true).name = "Sofa";
            Model("television", s, new Vector3(-1.06f, gf, 8.1f), -90f, true);
            Model("coffee_table", s, new Vector3(-2.95f, gf, 7.9f), 90f, true);
            Model("rug_small", s, new Vector3(-2.75f, gf, 7.95f), 90f);
            Model("armchair", s, new Vector3(-1.5f, gf, 9.0f), 225f, true).name = "Armchair";
            Model("table_small", s, new Vector3(-3.3f, gf, 6.44f), 0f, true);
            Model("record_player", s, new Vector3(-3.5f, gf + 0.75f, 6.42f));
            Model("floor_lamp", s, new Vector3(-4.2f, gf, 9.2f), 0f, true);
            PointLight("FloorLampLight", s, new Vector3(-4.2f, gf + 1.36f, 9.2f), WarmLight, 0.55f, 3.6f);
            Model("antlers", s, new Vector3(-0.85f, gf + 1.75f, 8.1f), -90f);
            Model("picture_cabin", s, new Vector3(-3.3f, gf + 1.6f, 6.14f));
            Model("curtains", s, new Vector3(-4.45f, gf + 2.1f, 7.9f), 90f);
            Model("mug", s, new Vector3(-2.9f, gf + 0.42f, 8.15f), 40f);
            Model("mug_red", s, new Vector3(-3.0f, gf + 0.42f, 7.6f), 200f);

            // Bathroom: tub along the north wall, basin and mirror on the west one.
            Transform b = Group("Bathroom", root);
            Model("bathtub", b, new Vector3(-1.7f, gf, 11.0f), 0f, true);
            Model("toilet", b, new Vector3(-3.25f, gf, 11.05f), 180f, true);
            Model("toilet_paper", b, new Vector3(-3.9f, gf + 0.72f, 11.375f), 180f);
            Model("basin", b, new Vector3(-4.21f, gf, 10.45f), 90f, true);
            Model("mirror_cabinet", b, new Vector3(-4.45f, gf + 1.32f, 10.45f), 90f);
            Model("towel_rail", b, new Vector3(-2.1f, gf + 1.12f, 9.73f));
        }
    }
}
