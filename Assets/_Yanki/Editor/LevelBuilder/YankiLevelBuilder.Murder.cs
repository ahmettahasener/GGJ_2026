using UnityEngine;
using UnityEngine.Rendering;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Where a body can be found: the tall wardrobe in the small room (blood creeping out under
    /// its door), the basement corridor, or the roof. The blood is built hidden and shown by the
    /// story (StoryProps), and stays after the body is gone.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        // The wardrobe against the small room's south wall, its door facing into the room.
        private const float WardrobeX0 = -6.65f, WardrobeX1 = -5.35f, WardrobeZ0 = 0.68f, WardrobeZ1 = 1.3f, WardrobeH = 2.05f;

        /// <summary>A tall old wardrobe with a real door (doorId "wardrobe").</summary>
        private static void Wardrobe(Transform parent)
        {
            Transform root = Group("Wardrobe", parent);
            Material wood = Lit("M_WardrobeWood", new Color(0.36f, 0.24f, 0.16f), texDoorWood != null ? texDoorWood : texFloor, 1.1f, 0f);
            Material trim = Lit("M_WardrobeTrim", new Color(0.2f, 0.13f, 0.09f), texDoorWood != null ? texDoorWood : texFloor, 1.6f, 0f);
            float gf = GroundFloor;
            float x0 = WardrobeX0, x1 = WardrobeX1, z0 = WardrobeZ0, z1 = WardrobeZ1, y0 = gf + 0.1f, y1 = gf + WardrobeH;
            const float t = 0.025f;
            // Carcass on four squat feet.
            foreach (float fx in new[] { x0 + 0.06f, x1 - 0.06f })
                foreach (float fz in new[] { z0 + 0.06f, z1 - 0.06f })
                    Box("Foot", root, new Vector3(fx - 0.045f, gf, fz - 0.045f), new Vector3(fx + 0.045f, y0, fz + 0.045f), trim, false);
            Box("Bottom", root, new Vector3(x0, y0, z0), new Vector3(x1, y0 + t, z1), wood);
            Box("Back", root, new Vector3(x0, y0, z0), new Vector3(x1, y1, z0 + t), wood);
            Box("SideW", root, new Vector3(x0, y0, z0), new Vector3(x0 + t, y1, z1), wood);
            Box("SideE", root, new Vector3(x1 - t, y0, z0), new Vector3(x1, y1, z1), wood);
            Box("Top", root, new Vector3(x0, y1 - t, z0), new Vector3(x1, y1, z1), wood);
            // A cornice and a skirting band, so it reads as furniture and not a box.
            Box("Cornice", root, new Vector3(x0 - 0.04f, y1, z0), new Vector3(x1 + 0.04f, y1 + 0.07f, z1 + 0.045f), trim);
            Box("CorniceLip", root, new Vector3(x0 - 0.02f, y1 - 0.03f, z1), new Vector3(x1 + 0.02f, y1, z1 + 0.03f), trim, false);
            Box("Skirt", root, new Vector3(x0 - 0.015f, y0, z1), new Vector3(x1 + 0.015f, y0 + 0.09f, z1 + 0.03f), trim, false);
            // Inside: a rail, a coat or two, a hat box up top.
            Cylinder("Rail", root, new Vector3(x0 + t, y1 - 0.28f, (z0 + z1) * 0.5f), 0.012f, x1 - x0 - 2f * t, 6, matIron, Quaternion.Euler(0f, 0f, -90f));
            Box("Coat", root, new Vector3(x1 - 0.42f, y1 - 1.25f, z0 + 0.12f), new Vector3(x1 - 0.12f, y1 - 0.3f, z1 - 0.12f), matFabricGreen, false);
            Box("HatBox", root, new Vector3(x0 + 0.1f, y1 - 0.25f, z0 + 0.08f), new Vector3(x0 + 0.45f, y1 - 0.05f, z0 + 0.4f), matRug, false);

            // The door: hinged on the west edge, swinging out into the room.
            var group = new GameObject("WardrobeDoor");
            group.transform.SetParent(root, false);
            Transform hinge = new GameObject("Hinge").transform;
            hinge.SetParent(group.transform, false);
            hinge.position = new Vector3(x0, y0 + 0.005f, z1);
            hinge.rotation = Quaternion.identity;
            float w = x1 - x0, h = y1 - y0 - 0.012f;
            GameObject leaf = LBox("Leaf", hinge, new Vector3(0.004f, 0f, 0f), new Vector3(w - 0.004f, h, 0.025f), wood);
            leaf.AddComponent<BoxCollider>();
            // Two raised panels and a mirror-less frame, an iron key escutcheon.
            LBox("PanelTop", hinge, new Vector3(0.12f, h * 0.52f, 0.025f), new Vector3(w - 0.12f, h - 0.14f, 0.04f), trim);
            LBox("PanelLow", hinge, new Vector3(0.12f, 0.14f, 0.025f), new Vector3(w - 0.12f, h * 0.46f, 0.04f), trim);
            LBox("Handle", hinge, new Vector3(w - 0.1f, h * 0.48f, 0.04f), new Vector3(w - 0.07f, h * 0.56f, 0.07f), matIron);
            LBox("Keyhole", hinge, new Vector3(w - 0.11f, h * 0.44f, 0.04f), new Vector3(w - 0.06f, h * 0.465f, 0.05f), matBrass);
            var door = group.AddComponent<Door>();
            door.Configure("wardrobe", hinge, -105f, false, false, Vector3.back);
            var source = leaf.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 16f;
            source.dopplerLevel = 0f;
            door.ConfigureAudio(source, Clip("kapi sesi.ogg"), WoodClip("wood_close_02.ogg"), Clip("Lock door.wav"), null);
        }

        /// <summary>The blood for each place a body can turn up. Hidden; the story shows it.</summary>
        private static void BuildMurderSites(Transform story, StoryProps props)
        {
            Transform root = Group("MurderSites", story);
            float gf = GroundFloor + 0.004f;
            float cx = (WardrobeX0 + WardrobeX1) * 0.5f;

            // Creeping out from under the wardrobe door: a dark tongue on the boards.
            GameObject under = Group("Blood_Wardrobe", root).gameObject;
            FloorDecal(under.transform, new Vector3(cx + 0.1f, gf, WardrobeZ1 + 0.16f), 0.75f, 4f, matBloodDried, texBloodSmear, 0.55f);
            FloorDecal(under.transform, new Vector3(cx - 0.25f, gf + 0.001f, WardrobeZ1 + 0.08f), 0.4f, -20f, matBloodWetDecal(), texBloodSplat, 0.6f);
            props.Register(under, false);

            // Where the body came down when the door opened.
            GameObject pool = Group("Blood_WardrobePool", root).gameObject;
            FloorDecal(pool.transform, new Vector3(cx, gf + 0.002f, WardrobeZ1 + 0.95f), 1.3f, 70f, matBloodDried, texBloodSplat, 1.2f);
            FloorDecal(pool.transform, new Vector3(cx + 0.3f, gf + 0.003f, WardrobeZ1 + 1.45f), 0.6f, 10f, matBloodWetDecal(), texBloodDrops, 1f);
            props.Register(pool, false);

            // The basement corridor, between the generator room door and the stairs.
            GameObject basement = Group("Blood_Basement", root).gameObject;
            float bf = BasementFloor + 0.004f;
            FloorDecal(basement.transform, new Vector3(-3.2f, bf, 3.75f), 1.4f, 15f, matBloodDried, texBloodSplat, 1.1f);
            FloorDecal(basement.transform, new Vector3(-2.2f, bf + 0.001f, 3.8f), 1.6f, 90f, matBloodDried, texBloodSmear, 0.35f);
            props.Register(basement, false);

            // The roof, out by the generator vent: a spray across the felt and a long drag to the parapet.
            GameObject roof = Group("Blood_Roof", root).gameObject;
            float rf = RoofTop + 0.006f;
            FloorDecal(roof.transform, new Vector3(-5.6f, rf, 3.6f), 1.6f, 35f, matBloodDried, texBloodSplat, 1f);
            FloorDecal(roof.transform, new Vector3(-6.9f, rf + 0.001f, 2.6f), 2.2f, -60f, matBloodDried, texBloodSmear, 0.3f);
            FloorDecal(roof.transform, new Vector3(-4.8f, rf + 0.002f, 4.3f), 0.7f, 0f, matBloodWetDecal(), texBloodDrops, 1f);
            props.Register(roof, false);

            // After a death: a hatchet that was not there before, pushed under the storage
            // workbench, dried dark on the blade, a few drops on the concrete beside it.
            GameObject axe = Group("Clue_BloodyAxe", root).gameObject;
            float sf = BasementFloor + 0.004f;
            GameObject hatchet = Prop("hatchet", axe.transform, new Vector3(1.55f, BasementFloor + 0.03f, 1.15f), 200f, 1.35f, false);
            hatchet.transform.Rotate(0f, 0f, 90f);
            FloorDecal(axe.transform, new Vector3(1.6f, sf, 1.05f), 0.5f, 40f, matBloodDried, texBloodSplat, 0.8f);
            FloorDecal(axe.transform, new Vector3(1.1f, sf + 0.001f, 1.35f), 0.45f, -10f, matBloodWetDecal(), texBloodDrops, 1f);
            FloorDecal(axe.transform, new Vector3(0.4f, sf + 0.002f, 1.7f), 0.35f, 70f, matBloodWetDecal(), texBloodDrops, 1f);
            var focus = new GameObject("ClueFocus").transform;
            focus.SetParent(axe.transform, false);
            focus.position = new Vector3(1.55f, BasementFloor + 0.1f, 1.15f);
            props.Register(axe, false);
        }

        private static Material matBloodWetFloor;

        /// <summary>Fresh, still-wet blood on a floor (darker, glossier than the snow decals).</summary>
        private static Material matBloodWetDecal()
        {
            if (matBloodWetFloor == null)
                matBloodWetFloor = Decal("M_BloodFloorWet", texBloodSplat, new Color(0.26f, 0.01f, 0.012f), 0.12f);
            return matBloodWetFloor;
        }

        /// <summary>A flat blood decal on a floor at a known height.</summary>
        private static GameObject FloorDecal(Transform parent, Vector3 at, float size, float yaw, Material material, Texture2D texture, float stretch)
        {
            var go = new GameObject("Blood");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(size, 1f, size * stretch);
            go.AddComponent<MeshFilter>().sharedMesh = FlatQuad();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (texture != null && texture != texBloodSplat)
            {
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
    }
}
