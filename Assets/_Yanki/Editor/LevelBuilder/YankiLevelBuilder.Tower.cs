using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using Yanki.Atmosphere;
using Yanki.Player;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The relay tower, all ProBuilder. Plan (x east, z north; the road arrives from the south):
    ///  Ground floor (floor y 2.2, 16 x 12 m): the entrance on the south-east opens into a wide,
    ///  windowless corridor (x 5.2..8) that runs north to the radio room annex (windows on 3 sides,
    ///  bed left of the door). West of the corridor: the big guest room (south half) and, in the
    ///  north half, the stair hall (two-turn stairs down, ladder to the roof) with the small room
    ///  behind it.
    ///  Basement (floor y -0.6): the stairs end facing west into a corridor that leads straight to
    ///  the generator room door; fuse room and storage open off its south side.
    ///  Roof (y 5.3): parapet, hatch over the ladder, the lookout cabin on the south-west up 11 steps.
    ///  Outside: 12 entrance steps with railings on both sides.
    /// Doors are real (Yanki.World.Door): closed by default, the entrance follows the story rules.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        // Wall centre lines of the main block and the radio annex.
        private const float BX = 8f, BZ = 6f;
        private const float RadioX0 = 2f, RadioZ1 = 11.5f;
        private const float CorridorX = 5.2f;      // corridor wall; corridor is x 5.26..7.875
        private const float EntranceX = 6.55f;
        private const float HallZ = 0.6f;          // wall between the guest room and the north half
        private const float SmallRoomX = -2.5f;    // wall between the stair hall and the small room
        private const float HallDoorZ = 1.9f;

        // Stair well (ground slab opening) and the two flights.
        private const float WellX0 = -1.0f, WellX1 = 2.44f, WellZ0 = 3.3f;
        private const float FlightRun = 2.24f;

        // Basement rooms.
        private const float BaseX0 = -7.875f, BaseX1 = 2.6f, BaseZ0 = 0f, BaseZ1 = 5.875f;
        private const float BaseCorrZ0 = 2.9f, BaseCorrZ1 = 4.6f, GeneratorWallX = -5f;

        private static readonly Vector3 MainCenter = new Vector3(0f, 0f, 0f);
        private static readonly Vector3 RadioCenter = new Vector3(5f, 0f, 8.75f);
        private static readonly Vector3 LookoutOffset = new Vector3(-2.0f, 0f, -1.9f);
        private static readonly Vector3 LookoutCenter = new Vector3(-4.7f, 0f, -2.05f) + LookoutOffset;

        private static Transform towerRoot;
        private static Transform radioTarget, notesTarget, bedTarget;
        private static Transform wakeSpot, roofArrival, hallArrival;
        private static LadderTeleporter climbUp;
        private static Door entranceDoor, lookoutDoor;
        private static GameObject binocularUseBox, binocularProp;
        private static Transform fuseCabinetDoor;

        private static void BuildTower()
        {
            towerRoot = Group("Tower");
            BuildBasement(Group("Basement", towerRoot));
            BuildGroundFloor(Group("GroundFloor", towerRoot));
            BuildRadioRoom(Group("RadioRoom", towerRoot));
            BuildRoof(Group("Roof", towerRoot));
            BuildLookout(Group("Lookout", towerRoot));
            BuildEntrance(Group("Entrance", towerRoot));
            BuildInteriorVolumes(Group("InteriorVolumes", towerRoot));
        }

        /// <summary>Door frame opening with a working leaf (closed at start).</summary>
        private static Door MakeDoor(string id, Transform parent, bool alongX, float fixedCoord, Opening opening, float baseY,
                                     float openAngle, Material leafMaterial, Vector3 insideDirection, bool entrance = false)
        {
            GameObject group = DoorLeaf(id, parent, alongX, fixedCoord, opening, baseY, 0f, leafMaterial, entrance);
            var door = group.AddComponent<Door>();
            door.Configure(id, group.transform.Find("Hinge"), openAngle, false, entrance, insideDirection);
            // Sound from the leaf, so it is heard from the side of the door the player is on.
            Transform leaf = group.transform.Find("Hinge/Leaf");
            var source = (leaf != null ? leaf.gameObject : group).AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = entrance ? 40f : 22f;
            source.dopplerLevel = 0f;
            // Shutting: one wooden knock of leaf into frame (CC0, OpenGameArt), not the lock rattle.
            door.ConfigureAudio(source, Clip("kapi sesi.ogg"), WoodClip("wood_close_01.ogg"), Clip("Lock door.wav"),
                entrance ? Clip("kapi tiktik2.wav") : null);
            return door;
        }

        // ------------------------------------------------------------------ basement

        private static void BuildBasement(Transform root)
        {
            Box("Floor", root, new Vector3(BaseX0, -0.8f, BaseZ0 - 0.1f), new Vector3(BaseX1 + 0.1f, BasementFloor, BaseZ1), matConcrete);

            // Foundation ring under the whole block (what you see from outside below the siding).
            Transform walls = Group("Foundation", root);
            const float ex = BX + 0.125f, ez = BZ + 0.125f, t = 0.425f;
            BoxFaces("South", walls, new Vector3(-ex, -1.2f, -ez), new Vector3(ex, BasementCeiling, -ez + t), matConcrete, matConcrete, matConcrete, matFoundation, MainCenter);
            BoxFaces("North", walls, new Vector3(-ex, -1.2f, ez - t), new Vector3(ex, BasementCeiling, ez), matConcrete, matConcrete, matConcrete, matFoundation, MainCenter);
            BoxFaces("West", walls, new Vector3(-ex, -1.2f, -ez + t), new Vector3(-ex + t, BasementCeiling, ez - t), matConcrete, matConcrete, matConcrete, matFoundation, MainCenter);
            BoxFaces("East", walls, new Vector3(ex - t, -1.2f, -ez + t), new Vector3(ex, BasementCeiling, ez - t), matConcrete, matConcrete, matConcrete, matFoundation, MainCenter);

            const float h = BasementCeiling - BasementFloor;
            Transform inner = Group("Walls", root);
            Wall("SouthBound", inner, true, BaseZ0, BaseX0, BaseX1 + 0.1f, BasementFloor, h, 0.2f, matConcrete, null, MainCenter);
            Wall("EastBound", inner, false, BaseX1, BaseZ0 + 0.1f, BaseZ1, BasementFloor, h, 0.2f, matConcrete, null, MainCenter);
            Wall("CorridorSouth", inner, true, BaseCorrZ0, GeneratorWallX, BaseX1 - 0.1f, BasementFloor, h, 0.2f, matConcrete, null, MainCenter, Door(-3.7f), Door(-1.6f));
            Wall("CorridorNorth", inner, true, BaseCorrZ1, GeneratorWallX, WellX0, BasementFloor, h, 0.2f, matConcrete, null, MainCenter);
            Wall("GeneratorWall", inner, false, GeneratorWallX, BaseZ0 + 0.1f, BaseZ1, BasementFloor, h, 0.2f, matConcrete, null, MainCenter, Door(3.75f));
            Wall("FusePartition", inner, false, -2.3f, BaseZ0 + 0.1f, BaseCorrZ0 - 0.1f, BasementFloor, h, 0.2f, matConcrete, null, MainCenter);

            Transform doors = Group("Doors", root);
            MakeDoor("fuse", doors, true, BaseCorrZ0, Door(-3.7f), BasementFloor, 95f, matDoorWood, Vector3.back);
            MakeDoor("storage", doors, true, BaseCorrZ0, Door(-1.6f), BasementFloor, 95f, matDoorWood, Vector3.back);
            MakeDoor("generator", doors, false, GeneratorWallX, Door(3.75f), BasementFloor, -95f, matMetal, Vector3.left);

            // Two-turn stairs. Flight 1 (north lane) goes down eastwards from the hall to a landing,
            // flight 2 (south lane) comes back westwards and ends facing the corridor and, at its far
            // end, the generator room door.
            Transform stairs = Group("Stairs", root);
            float mid = WellX0 + FlightRun * 0.5f;
            Stairs("Flight1", stairs, new Vector3(mid, (GroundFloor + 0.8f) * 0.5f, 5.25f), new Vector3(1.2f, GroundFloor - 0.8f, FlightRun), 8, -90f, matWoodDark);
            Stairs("Flight2", stairs, new Vector3(mid, (0.8f + BasementFloor) * 0.5f, 3.95f), new Vector3(1.2f, 0.8f - BasementFloor, FlightRun), 8, 90f, matWoodDark);
            Box("Landing", stairs, new Vector3(WellX0 + FlightRun, BasementFloor, 3.35f), new Vector3(WellX1 + 0.15f, 0.8f, BaseZ1), matWoodDark);
            Box("UnderFlight1", stairs, new Vector3(WellX0, BasementFloor, 4.6f), new Vector3(WellX0 + FlightRun, 0.8f, BaseZ1), matConcrete);
            Beam("Rail1", stairs, new Vector3(WellX0, GroundFloor + 0.9f, 4.62f), new Vector3(WellX0 + FlightRun, 0.8f + 0.9f, 4.62f), 0.05f, 0.05f, matWoodDark, true);
            Beam("Rail2", stairs, new Vector3(WellX0 + FlightRun, 0.8f + 0.9f, 3.37f), new Vector3(WellX0, BasementFloor + 0.9f, 3.37f), 0.05f, 0.05f, matWoodDark, true);

            // Generator room at the end of the corridor
            Transform gen = Group("Generator", root);
            // Generator on a concrete plinth, exhaust hose up to the roof vent, switch cabinet on the wall.
            Box("Plinth", gen, new Vector3(-7.75f, BasementFloor, 2.75f), new Vector3(-6.25f, BasementFloor + 0.12f, 4.45f), matConcrete);
            GameObject genBody = Prop("portable_generator", gen, new Vector3(-7.0f, BasementFloor + 0.12f, 3.6f), 90f, 1.75f);
            genBody.name = "Generator";
            Cylinder("Exhaust", gen, new Vector3(-7.35f, BasementFloor + 0.7f, 4.6f), 0.06f, BasementCeiling - BasementFloor - 0.7f, 8, matIron, Quaternion.identity);
            Beam("ExhaustHose", gen, new Vector3(-7.35f, BasementFloor + 0.75f, 4.15f), new Vector3(-7.35f, BasementFloor + 0.75f, 4.6f), 0.07f, 0.07f, matIron);
            Prop("utility_box_01", gen, new Vector3(-7.65f, BasementFloor, 1.6f), 90f);
            Box("PanelLamp", gen, new Vector3(-7.43f, BasementFloor + 1.0f, 1.25f), new Vector3(-7.41f, BasementFloor + 1.08f, 1.33f), matRedLight, false);
            Prop("metal_jerrycan", gen, new Vector3(-6.0f, BasementFloor, 1.05f), 75f);
            Prop("metal_jerrycan", gen, new Vector3(-5.75f, BasementFloor, 1.55f), 95f);
            Prop("metal_toolbox", gen, new Vector3(-5.9f, BasementFloor, 4.9f), 160f);
            AddTaskTarget(genBody, "generator", "Jeneratör");
            GeneratorChore(genBody, gen);
            for (int i = 0; i < 4; i++)
                Cylinder("FuelBarrel", gen, new Vector3(-7.4f + (i % 2) * 0.65f, BasementFloor, 0.5f + (i / 2) * 0.7f), 0.29f, 0.88f, 10, i == 2 ? matRedMetal : matCarGreen, Quaternion.identity, true);

            // Fuse room: an old armchair, a chair, a cabinet and the fuse box.
            Transform fuse = Group("FuseRoom", root);
            GameObject fuseBox = Prop("power_box_01", fuse, new Vector3(-3.75f, 0.75f, BaseZ0 + 0.1f + 0.1f), 0f, 1.9f);
            fuseBox.name = "FuseBox";
            AddTaskTarget(fuseBox, "fusebox", "Sigorta kutusu");
            FuseBoxChore(fuseBox, fuse);
            Beam("Conduit", fuse, new Vector3(-3.75f, 1.69f, BaseZ0 + 0.2f), new Vector3(-3.75f, BasementCeiling - 0.02f, BaseZ0 + 0.2f), 0.06f, 0.06f, matMetal);
            Armchair(fuse, new Vector3(-4.4f, BasementFloor, 1.9f), 120f, matFabricRed);
            Chair(fuse, new Vector3(-2.9f, BasementFloor, 1.2f), -90f).name = "FuseChair";
            fuseCabinetDoor = Cabinet(fuse, new Vector3(-2.9f, BasementFloor, 0.15f), new Vector3(-2.45f, BasementFloor + 1.7f, 0.75f));

            // Storage: shelves with crates and jars
            Transform storage = Group("Storage", root);
            Shelf(storage, new Vector3(-1.9f, BasementFloor, 0.15f), new Vector3(0.6f, BasementFloor + 1.9f, 0.6f));
            Box("Workbench", storage, new Vector3(1.9f, BasementFloor, 0.2f), new Vector3(2.45f, BasementFloor + 0.85f, 1.7f), matWoodDark);
            Prop("wooden_crate_01", storage, new Vector3(1.0f, BasementFloor, 2.2f), 15f);
            Prop("wooden_crate_01", storage, new Vector3(1.05f, BasementFloor + 0.35f, 2.2f), -8f);
            Prop("propane_tank", storage, new Vector3(-0.4f, BasementFloor, 2.4f), 0f);
            Prop("old_tyre", storage, new Vector3(2.35f, BasementFloor, 2.35f), -90f);
            Prop("metal_toolbox", storage, new Vector3(2.15f, BasementFloor + 0.85f, 0.9f), -90f);
            Prop("rubber_boots", storage, new Vector3(-1.2f, BasementFloor, 1.3f), 30f, 0.9f);

            Transform lights = Group("Lights", root);
            Light l1 = CeilingLamp("CorridorLamp", lights, new Vector3(-3f, BasementCeiling, 3.75f), 1.1f, 6f, true);
            l1.gameObject.AddComponent<LightFlicker>();
            SetFlicker(l1, LightFlicker.Style.Bulb, 0.6f, 3f);
            CeilingLamp("GeneratorLamp", lights, new Vector3(-6.4f, BasementCeiling, 2.2f), 1.4f, 6f, true);
            CeilingLamp("FuseLamp", lights, new Vector3(-3.6f, BasementCeiling, 1.4f), 0.8f, 4f);
            CeilingLamp("StorageLamp", lights, new Vector3(0.3f, BasementCeiling, 1.4f), 0.7f, 4f);
            PointLight("StairLight", lights, new Vector3(1.8f, 1.6f, 4.2f), WarmLight, 0.6f, 4.5f);
        }

        // ------------------------------------------------------------------ ground floor

        private static void BuildGroundFloor(Transform root)
        {
            const float ex = BX + 0.125f, ez = BZ + 0.125f;
            Transform slab = Group("Slab", root);
            Vector3 b0 = new Vector3(0f, 2f, 0f);
            BoxFaces("SlabSouth", slab, new Vector3(-ex, 2f, -ez), new Vector3(ex, GroundFloor, WellZ0), matFloor, matConcrete, matFoundation, null, b0);
            BoxFaces("SlabWest", slab, new Vector3(-ex, 2f, WellZ0), new Vector3(WellX0, GroundFloor, ez), matFloor, matConcrete, matFoundation, null, b0);
            BoxFaces("SlabEast", slab, new Vector3(WellX1, 2f, WellZ0), new Vector3(ex, GroundFloor, ez), matFloor, matConcrete, matFoundation, null, b0);
            BoxFaces("SlabNorth", slab, new Vector3(WellX0, 2f, BZ - 0.125f), new Vector3(WellX1, GroundFloor, ez), matFloor, matConcrete, matFoundation, null, b0);

            Transform walls = Group("Walls", root);
            Opening guestA = Window(-5.5f), guestB = Window(-1.5f), guestC = Window(2.5f);
            Opening guestWest = Window(-2.6f), smallWest = Window(3.3f), smallNorth = Window(-5.2f, 0.9f);
            const float inner = BZ - 0.125f, innerX = BX - 0.125f;
            Wall("South", walls, true, -BZ, -ex, ex, GroundFloor, WallHeight, ExtWall, matPaintWarm, matSiding, MainCenter, guestA, guestB, guestC, Door(EntranceX));
            Wall("NorthWest", walls, true, BZ, -ex, RadioX0 - 0.125f, GroundFloor, WallHeight, ExtWall, matPaint, matSiding, MainCenter, smallNorth);
            Wall("NorthEast", walls, true, BZ, RadioX0 - 0.125f, ex, GroundFloor, WallHeight, ExtWall, matPaint, matPaintBlue, MainCenter, Door(EntranceX));
            Wall("West", walls, false, -BX, -inner, inner, GroundFloor, WallHeight, ExtWall, matPaintWarm, matSiding, MainCenter, guestWest, smallWest);
            Wall("East", walls, false, BX, -inner, inner, GroundFloor, WallHeight, ExtWall, matPaint, matSiding, MainCenter);

            // Interior partitions
            Wall("CorridorWall", walls, false, CorridorX, -inner, inner, GroundFloor, WallHeight, IntWall, matPaint, matPaintWarm, new Vector3(6.5f, 0f, 0f), Door(-2.6f), Door(HallDoorZ));
            Wall("HallWall", walls, true, HallZ, -innerX, CorridorX - 0.06f, GroundFloor, WallHeight, IntWall, matPaintWarm, null, MainCenter);
            Wall("SmallRoomWall", walls, false, SmallRoomX, HallZ + 0.06f, inner, GroundFloor, WallHeight, IntWall, matPaint, null, MainCenter, Door(HallDoorZ));

            Transform windows = Group("Windows", root);
            WindowPane("GuestSouthA", windows, true, -BZ, guestA, GroundFloor);
            WindowPane("GuestSouthB", windows, true, -BZ, guestB, GroundFloor);
            WindowPane("GuestSouthC", windows, true, -BZ, guestC, GroundFloor);
            WindowPane("GuestWest", windows, false, -BX, guestWest, GroundFloor);
            WindowPane("SmallWest", windows, false, -BX, smallWest, GroundFloor);
            WindowPane("SmallNorth", windows, true, BZ, smallNorth, GroundFloor);

            Transform doors = Group("Doors", root);
            entranceDoor = MakeDoor("entrance", doors, true, -BZ, Door(EntranceX), GroundFloor, -95f, matDoorWood, Vector3.forward, true);
            MakeDoor("guest", doors, false, CorridorX, Door(-2.6f), GroundFloor, -95f, matDoorWood, Vector3.left);
            MakeDoor("hall", doors, false, CorridorX, Door(HallDoorZ), GroundFloor, -95f, matDoorWood, Vector3.left);
            MakeDoor("smallroom", doors, false, SmallRoomX, Door(HallDoorZ), GroundFloor, -95f, matDoorWood, Vector3.left);

            // Railing around the stair well; the way down is open only at the top of flight 1.
            Transform rail = Group("StairRailing", root);
            float ry = GroundFloor + 0.95f;
            Beam("RailSouth", rail, new Vector3(WellX0, ry, WellZ0), new Vector3(WellX1, ry, WellZ0), 0.06f, 0.06f, matWoodDark, true);
            Beam("RailEast", rail, new Vector3(WellX1, ry, WellZ0), new Vector3(WellX1, ry, inner), 0.06f, 0.06f, matWoodDark, true);
            Beam("RailWest", rail, new Vector3(WellX0, ry, WellZ0), new Vector3(WellX0, ry, 4.6f), 0.06f, 0.06f, matWoodDark, true);
            foreach (Vector3 p in new[] { new Vector3(WellX0, 0f, WellZ0), new Vector3(WellX1, 0f, WellZ0), new Vector3(WellX1, 0f, 4.6f), new Vector3(WellX0, 0f, 4.6f), new Vector3(0.7f, 0f, WellZ0) })
                Beam("Post", rail, new Vector3(p.x, GroundFloor, p.z), new Vector3(p.x, GroundFloor + 0.98f, p.z), 0.07f, 0.07f, matWoodDark, true);

            BuildGuestRoom(Group("GuestRoom", root));
            BuildSmallRoom(Group("SmallRoom", root));
            BuildStairHall(Group("StairHall", root));
            BuildCorridorProps(Group("Corridor", root));

            Transform lights = Group("Lights", root);
            CeilingLamp("GuestLampWest", lights, new Vector3(-5f, Ceiling, -2.6f), 1.5f, 7f, true);
            CeilingLamp("GuestLampEast", lights, new Vector3(1.5f, Ceiling, -2.6f), 1.2f, 6.5f, true);
            CeilingLamp("SmallLamp", lights, new Vector3(-5.2f, Ceiling, 3.3f), 1.1f, 5.5f, true);
            CeilingLamp("HallLamp", lights, new Vector3(0.7f, Ceiling, 1.9f), 1.0f, 6f, true);
            Light corridorA = CeilingLamp("CorridorLampA", lights, new Vector3(EntranceX, Ceiling, -3.0f), 0.8f, 5f, true);
            corridorA.gameObject.AddComponent<LightFlicker>();
            SetFlicker(corridorA, LightFlicker.Style.Bulb, 0.5f, 2f);
            CeilingLamp("CorridorLampB", lights, new Vector3(EntranceX, Ceiling, 2.8f), 0.8f, 5f);
        }

        private static void BuildGuestRoom(Transform root)
        {
            // Wood stove in the north-west corner on a hearth pad, pipe to the ceiling.
            Transform stove = Group("Stove", root);
            Box("Hearth", stove, new Vector3(-7.85f, GroundFloor, -1.0f), new Vector3(-6.2f, GroundFloor + 0.03f, 0.5f), matConcrete, false);
            Box("HeatShield", stove, new Vector3(-7.87f, GroundFloor, -1.0f), new Vector3(-7.84f, GroundFloor + 1.6f, 0.5f), matMetal, false);
            GameObject body = Prop("barrel_stove", stove, new Vector3(-7.05f, GroundFloor + 0.03f, -0.25f), 90f, 1.2f);
            body.name = "Body";
            GameObject glow = Box("Glow", stove, new Vector3(-6.66f, GroundFloor + 0.3f, -0.4f), new Vector3(-6.65f, GroundFloor + 0.55f, -0.1f), matStoveGlow, false);
            Cylinder("Pipe", stove, new Vector3(-7.05f, GroundFloor + 1.04f, -0.25f), 0.08f, Ceiling - GroundFloor - 1.04f, 8, matIron, Quaternion.identity);
            Light fire = PointLight("FireGlow", stove, new Vector3(-6.4f, GroundFloor + 0.5f, -0.25f), new Color(1f, 0.45f, 0.15f), 1.6f, 6f);
            fire.gameObject.AddComponent<LightFlicker>();
            AddTaskTarget(body, "stove", "Soba");
            StoveChore(body, stove, fire, glow);
            Box("WoodBox", stove, new Vector3(-7.85f, GroundFloor, -1.9f), new Vector3(-7.2f, GroundFloor + 0.3f, -1.2f), matWoodDark);
            Prop("hatchet", stove, new Vector3(-7.05f, GroundFloor + 0.3f, -1.55f), 80f, 1f, false).transform.Rotate(0f, 0f, 90f);
            for (int i = 0; i < 5; i++)
                Cylinder("Log", stove, new Vector3(-7.8f, GroundFloor + 0.37f + (i % 2) * 0.11f, -1.8f + i * 0.13f), 0.06f, 0.55f, 6, matLog, Quaternion.Euler(0f, 0f, -90f));

            // Both turned in towards the stove (and a little towards each other).
            Armchair(root, new Vector3(-5.8f, GroundFloor, -1.0f), -52f, matFabricGreen);
            Armchair(root, new Vector3(-6.3f, GroundFloor, -2.5f), -12f, matFabricRed);
            Box("Rug", root, new Vector3(-6.6f, GroundFloor, -2.9f), new Vector3(-4.4f, GroundFloor + 0.01f, -0.5f), matRug, false);

            Table(root, new Vector3(-2.6f, GroundFloor, -3.4f), new Vector3(-0.6f, GroundFloor + 0.76f, -2.1f));
            Chair(root, new Vector3(-2.1f, GroundFloor, -3.56f), 0f);
            Chair(root, new Vector3(-1.1f, GroundFloor, -3.56f), 0f);
            Chair(root, new Vector3(-2.1f, GroundFloor, -1.94f), 180f);
            Chair(root, new Vector3(-1.1f, GroundFloor, -1.94f), 180f);
            Chair(root, new Vector3(-0.44f, GroundFloor, -2.75f), -90f);
            Prop("vintage_oil_lamp", root, new Vector3(-1.6f, GroundFloor + 0.76f, -2.7f), 20f, 0.45f, false);
            Prop("russian_food_cans_01", root, new Vector3(-2.2f, GroundFloor + 0.76f, -3.0f), 40f, 1f, false);

            // Sofa under the south-west window (guests sleep here later), an armchair by the east window.
            Prop("Sofa_01", root, new Vector3(-6.35f, GroundFloor, -5.35f), 0f, 1.25f).name = "Sofa";
            Prop("Rockingchair_01", root, new Vector3(-4.3f, GroundFloor, -4.5f), 25f);
            // Two more sofas against the south wall, in the plain stretches between the windows.
            Prop("Sofa_01", root, new Vector3(-3.0f, GroundFloor, -5.4f), 0f, 1.1f).name = "SofaMiddle";
            Prop("Sofa_01", root, new Vector3(0.5f, GroundFloor, -5.4f), 0f, 1.1f).name = "SofaEast";
            Armchair(root, new Vector3(3.6f, GroundFloor, -4.8f), 200f, matFabricGreen);

            // Bookshelf and the wall clock on the hall wall, well away from every door.
            Prop("wooden_bookshelf_worn", root, new Vector3(2.35f, GroundFloor, 0.21f), 180f);
            Prop("wall_clock", root, new Vector3(0.2f, GroundFloor + 1.84f, 0.48f), 180f, 1.2f, false);
        }

        private static void BuildSmallRoom(Transform root)
        {
            IronBed(root, new Vector3(-7.3f, GroundFloor, 4.85f), true);
            Prop("Rockingchair_01", root, new Vector3(-3.5f, GroundFloor, 5.0f), 210f);
            Box("Nightstand", root, new Vector3(-6.75f, GroundFloor, 5.35f), new Vector3(-6.3f, GroundFloor + 0.55f, 5.8f), matWoodDark);
            Prop("vintage_oil_lamp", root, new Vector3(-6.42f, GroundFloor + 0.55f, 5.7f), 0f, 0.4f, false);
            Prop("drawer_cabinet", root, new Vector3(-7.55f, GroundFloor, 1.35f), 90f);
            Prop("rubber_boots", root, new Vector3(-6.4f, GroundFloor, 3.3f), -70f, 0.9f);
            Box("Rug", root, new Vector3(-6.2f, GroundFloor, 2.4f), new Vector3(-4.3f, GroundFloor + 0.01f, 4.4f), matRug, false);
            Wardrobe(root);
        }

        private static void BuildStairHall(Transform root)
        {
            // Ladder up through the roof hatch (teleport interaction), against the north wall.
            Transform ladder = Group("Ladder", root);
            const float lz = BZ - 0.2f;
            Beam("RailL", ladder, new Vector3(3.5f, GroundFloor, lz), new Vector3(3.5f, RoofTop + 0.6f, lz), 0.06f, 0.06f, matMetal);
            Beam("RailR", ladder, new Vector3(4.3f, GroundFloor, lz), new Vector3(4.3f, RoofTop + 0.6f, lz), 0.06f, 0.06f, matMetal);
            for (float y = GroundFloor + 0.3f; y < RoofTop + 0.5f; y += 0.3f)
                Beam("Rung", ladder, new Vector3(3.5f, y, lz), new Vector3(4.3f, y, lz), 0.035f, 0.035f, matMetal);
            GameObject ladderUse = Box("LadderUse", ladder, new Vector3(3.45f, GroundFloor, lz - 0.3f), new Vector3(4.35f, GroundFloor + 2.2f, lz + 0.1f), matMetal, false);
            ladderUse.GetComponent<MeshRenderer>().enabled = false;
            ladderUse.AddComponent<BoxCollider>();

            roofArrival = new GameObject("RoofArrival").transform;
            roofArrival.SetParent(ladder, false);
            roofArrival.SetPositionAndRotation(new Vector3(3.9f, RoofTop + 1.05f, 4.1f), Quaternion.Euler(0f, 180f, 0f));
            hallArrival = new GameObject("HallArrival").transform;
            hallArrival.SetParent(ladder, false);
            hallArrival.SetPositionAndRotation(new Vector3(3.9f, GroundFloor + 1.05f, 4.8f), Quaternion.Euler(0f, 180f, 0f));
            climbUp = ladderUse.AddComponent<LadderTeleporter>();
            climbUp.Configure("Çatıya tırman", roofArrival, true);

            // The luggage sits in the small room beside the bed (not in the doorway).
            Prop("old_military_crate", root, new Vector3(-6.2f, GroundFloor, 4.35f), 2f, 0.8f);
            Prop("wooden_crate_01", root, new Vector3(-6.22f, GroundFloor + 0.24f, 4.3f), -6f);
            Box("CoatShelf", root, new Vector3(4.6f, GroundFloor + 1.6f, 0.68f), new Vector3(5.1f, GroundFloor + 1.65f, 0.75f), matWoodDark, false);
        }

        private static void BuildCorridorProps(Transform root)
        {
            // Coat hooks, coats and boots by the entrance; a snow shovel; a long runner rug.
            float wx = BX - 0.13f;
            Box("HookBoard", root, new Vector3(wx - 0.05f, GroundFloor + 1.55f, -4.4f), new Vector3(wx, GroundFloor + 1.65f, -3.4f), matWoodDark, false);
            Box("CoatA", root, new Vector3(wx - 0.25f, GroundFloor + 0.75f, -4.3f), new Vector3(wx - 0.02f, GroundFloor + 1.6f, -3.9f), matJacket, false);
            Box("CoatB", root, new Vector3(wx - 0.22f, GroundFloor + 0.85f, -3.8f), new Vector3(wx - 0.02f, GroundFloor + 1.6f, -3.45f), matFabricRed, false);
            Box("Boots", root, new Vector3(wx - 0.35f, GroundFloor, -3.2f), new Vector3(wx - 0.02f, GroundFloor + 0.3f, -2.85f), matRubber, false);
            Beam("ShovelHandle", root, new Vector3(5.45f, GroundFloor + 0.05f, -5.7f), new Vector3(5.4f, GroundFloor + 1.3f, -5.78f), 0.04f, 0.04f, matWoodOutdoor);
            Box("ShovelBlade", root, new Vector3(5.3f, GroundFloor, -5.84f), new Vector3(5.7f, GroundFloor + 0.35f, -5.8f), matRedMetal, false);
            Box("Runner", root, new Vector3(5.9f, GroundFloor, -4.8f), new Vector3(7.2f, GroundFloor + 0.01f, 4.8f), matRug, false);
        }

        // ------------------------------------------------------------------ radio room

        private static void BuildRadioRoom(Transform root)
        {
            const float x0 = RadioX0 - 0.125f, x1 = BX + 0.125f, z0 = BZ + 0.125f, z1 = RadioZ1 + 0.125f;
            BoxFaces("Foundation", root, new Vector3(x0, -1.2f, z0), new Vector3(x1, GroundFloor, z1), matFloor, matConcrete, matFoundation, null, RadioCenter);

            Transform walls = Group("Walls", root);
            Opening westWin = Window(8.75f, 1.6f, 0.85f, 2.2f), eastWin = Window(8.75f, 1.6f, 0.85f, 2.2f);
            Opening northA = Window(3.7f, 1.3f, 0.85f, 2.2f), northB = Window(6.3f, 1.3f, 0.85f, 2.2f);
            Wall("West", walls, false, RadioX0, z0, RadioZ1 - 0.125f, GroundFloor, WallHeight, ExtWall, matPaintBlue, matSiding, RadioCenter, westWin);
            Wall("East", walls, false, BX, z0, RadioZ1 - 0.125f, GroundFloor, WallHeight, ExtWall, matPaintBlue, matSiding, RadioCenter, eastWin);
            Wall("North", walls, true, RadioZ1, x0, x1, GroundFloor, WallHeight, ExtWall, matPaintBlue, matSiding, RadioCenter, northA, northB);

            Transform windows = Group("Windows", root);
            WindowPane("West", windows, false, RadioX0, westWin, GroundFloor);
            WindowPane("East", windows, false, BX, eastWin, GroundFloor);
            WindowPane("NorthA", windows, true, RadioZ1, northA, GroundFloor);
            WindowPane("NorthB", windows, true, RadioZ1, northB, GroundFloor);
            MakeDoor("radio", Group("Doors", root), true, BZ, Door(EntranceX), GroundFloor, -95f, matDoorWood, Vector3.forward);

            // Bed to the left of the door
            GameObject bed = IronBed(root, new Vector3(3.2f, GroundFloor, 6.68f), false);
            bedTarget = bed.transform;
            AddTaskTarget(bed, "bed", "Uyu");

            // Radio desk under the north windows
            Transform radio = Group("RadioDesk", root);
            const float dx = 0.8f, dz = 2.5f;
            GameObject deskModel = Prop("metal_office_desk", radio, new Vector3(4.6f, GroundFloor, RadioZ1 - 0.08f - 0.475f), 180f);
            deskModel.name = "Desk";
            float top = GroundFloor + 0.79f;
            GameObject desk = Prop("vintage_radio_transceiver", radio, new Vector3(3.85f, top, 11.12f), 180f);
            desk.name = "Radio";
            Prop("vintage_radio_transceiver", radio, new Vector3(4.55f, top, 11.15f), 175f, 0.8f, false).name = "Receiver2";
            Cylinder("MicBase", radio, new Vector3(5.05f, top, 10.75f), 0.06f, 0.03f, 8, matIron, Quaternion.identity);
            Beam("MicStem", radio, new Vector3(5.05f, top + 0.03f, 10.75f), new Vector3(5.02f, top + 0.25f, 10.67f), 0.015f, 0.015f, matChrome);
            Cylinder("Mic", radio, new Vector3(5.02f, top + 0.24f, 10.67f), 0.03f, 0.08f, 8, matIron, Quaternion.Euler(-60f, 0f, 0f));
            // Antenna lead: up the wall behind the receiver into a wall plate (no cable through anything).
            Beam("AntennaCable", radio, new Vector3(3.85f, top + 0.3f, RadioZ1 - 0.14f), new Vector3(3.85f, Ceiling - 0.25f, RadioZ1 - 0.14f), 0.025f, 0.025f, matIron);
            Box("WallPlate", radio, new Vector3(3.77f, Ceiling - 0.32f, RadioZ1 - 0.14f), new Vector3(3.93f, Ceiling - 0.16f, RadioZ1 - 0.125f), matMetal, false);
            // Pushed in under the desk, facing the sets (the seat faces local +z).
            Chair(radio, new Vector3(4.45f, GroundFloor, 10.32f), 0f);
            AddTaskTarget(desk, "radio", "Telsiz");
            radioTarget = desk.transform;
            PointLight("DeskLamp", radio, new Vector3(5.35f, top + 0.45f, 11.05f), new Color(1f, 0.82f, 0.6f), 0.8f, 3.5f);
            Prop("vintage_oil_lamp", radio, new Vector3(5.35f, top, 11.05f), 0f, 0.42f, false);
            // On the north wall between the two windows, over the desk (not across a window).
            Prop("wall_clock", radio, new Vector3(5.0f, GroundFloor + 1.95f, RadioZ1 - 0.1f), 180f, 1f, false);

            // The flashlight, lying on the desk to the left of the receiver.
            var torch = new GameObject("Flashlight");
            torch.transform.SetParent(radio, false);
            torch.transform.position = new Vector3(4.25f, top + 0.025f, 10.62f);
            torch.transform.rotation = Quaternion.Euler(0f, -28f, 0f);
            // Old metal torch (Poly Haven "vintage_flashlight", CC0); its length runs along local z.
            GameObject model = Prop("vintage_flashlight", torch.transform, torch.transform.position - Vector3.up * 0.025f, 0f, 0.85f, false);
            model.transform.localRotation = Quaternion.identity;
            foreach (Collider c in torch.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var torchBox = torch.AddComponent<BoxCollider>();
            torchBox.center = new Vector3(0f, 0.04f, 0f);
            torchBox.size = new Vector3(0.12f, 0.14f, 0.3f);
            torch.AddComponent<FlashlightPickup>();

            // Work desk on the east wall with the previous operator's notes
            Transform work = Group("WorkDesk", root);
            const float wx = 2.0f, wz = 1.45f;
            GameObject workDesk = Table(work, new Vector3(5.1f + wx, GroundFloor, 5.95f + wz), new Vector3(5.86f + wx, GroundFloor + 0.76f, 7.55f + wz));
            Box("Logbook", work, new Vector3(5.3f + wx, GroundFloor + 0.76f, 6.5f + wz), new Vector3(5.6f + wx, GroundFloor + 0.81f, 6.9f + wz), matFabricRed, false);
            Chair(work, new Vector3(6.97f, GroundFloor, 6.75f + wz), 90f);
            AddTaskTarget(workDesk, "notes", "Notları oku");
            notesTarget = workDesk.transform;

            // Filing cabinets on the west wall, the map by the work desk
            Box("Cabinet", root, new Vector3(2.16f, GroundFloor, 9.9f), new Vector3(2.65f, GroundFloor + 1.35f, 11.3f), matMetal);
            Box("CabinetTop", root, new Vector3(2.16f, GroundFloor + 1.35f, 9.9f), new Vector3(2.65f, GroundFloor + 1.95f, 10.55f), matWoodDark);
            WallMap(root, new Vector3(7.86f, GroundFloor + 1.45f, 10.175f));
            Box("Rug", root, new Vector3(3.3f, GroundFloor, 7.6f), new Vector3(5.6f, GroundFloor + 0.01f, 9.6f), matRug, false);

            CeilingLamp("Lamp", Group("Lights", root), new Vector3(5f, Ceiling, 8.9f), 1.4f, 7f, true);
            BuildKitchenCorner(root);
            BuildNightstand(root);
            BuildKitchenRadio(root);
            BuildRoomDressing(root);

            wakeSpot = new GameObject("WakeSpot").transform;
            wakeSpot.SetParent(root, false);
            wakeSpot.SetPositionAndRotation(new Vector3(5.2f, GroundFloor + 1.05f, 7.9f), Quaternion.Euler(0f, 20f, 0f));
        }

        // ------------------------------------------------------------------ roof and lookout

        private static void RoofGuard(Transform parent, string name, Vector3 min, Vector3 max)
        {
            var go = new GameObject("Guard_" + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (min + max) * 0.5f;
            go.layer = 2; // Ignore Raycast
            var box = go.AddComponent<BoxCollider>();
            box.size = max - min;
        }

        private static void BuildRoof(Transform root)
        {
            const float ox = BX + 0.3f, oz = BZ + 0.3f;
            const float hx0 = 3.4f, hx1 = 4.4f, hz0 = 4.95f, hz1 = BZ - 0.125f;
            Transform slab = Group("Slab", root);
            BoxFaces("RoofA", slab, new Vector3(-ox, Ceiling, -oz), new Vector3(ox, RoofTop, hz0), matRoof, matCeiling, matSiding, null, MainCenter);
            BoxFaces("RoofB", slab, new Vector3(-ox, Ceiling, hz0), new Vector3(hx0, RoofTop, oz), matRoof, matCeiling, matSiding, null, MainCenter);
            BoxFaces("RoofC", slab, new Vector3(hx1, Ceiling, hz0), new Vector3(ox, RoofTop, oz), matRoof, matCeiling, matSiding, null, MainCenter);
            BoxFaces("RoofD", slab, new Vector3(hx0, Ceiling, hz1), new Vector3(hx1, RoofTop, oz), matRoof, matCeiling, matSiding, null, MainCenter);
            BoxFaces("RadioRoof", slab, new Vector3(RadioX0 - 0.3f, Ceiling, oz), new Vector3(ox, RoofTop, RadioZ1 + 0.3f), matRoof, matCeiling, matSiding, null, RadioCenter);

            Transform parapet = Group("Parapet", root);
            float p0 = RoofTop, p1 = RoofTop + 0.55f;
            float rx0 = RadioX0 - 0.3f, rz1 = RadioZ1 + 0.3f;
            BoxFaces("S", parapet, new Vector3(-ox, p0, -oz), new Vector3(ox, p1, -oz + 0.2f), matTrim, matSiding, matSiding, null, MainCenter);
            BoxFaces("W", parapet, new Vector3(-ox, p0, -oz + 0.2f), new Vector3(-ox + 0.2f, p1, oz), matTrim, matSiding, matSiding, null, MainCenter);
            BoxFaces("E", parapet, new Vector3(ox - 0.2f, p0, -oz + 0.2f), new Vector3(ox, p1, rz1), matTrim, matSiding, matSiding, null, MainCenter);
            BoxFaces("N", parapet, new Vector3(-ox, p0, oz - 0.2f), new Vector3(rx0, p1, oz), matTrim, matSiding, matSiding, null, MainCenter);
            BoxFaces("RN", parapet, new Vector3(rx0, p0, rz1 - 0.2f), new Vector3(ox - 0.2f, p1, rz1), matTrim, matSiding, matSiding, null, RadioCenter);
            BoxFaces("RW", parapet, new Vector3(rx0, p0, oz), new Vector3(rx0 + 0.2f, p1, rz1 - 0.2f), matTrim, matSiding, matSiding, null, RadioCenter);

            // The parapet is knee high: an invisible wall over it keeps the player from jumping off
            // the roof. On Ignore Raycast, so sight lines (and the scares' line-of-sight checks)
            // pass straight through it.
            Transform guard = Group("RoofGuard", parapet);
            float g1 = p1 + 2.2f;
            RoofGuard(guard, "S", new Vector3(-ox, p1, -oz), new Vector3(ox, g1, -oz + 0.2f));
            RoofGuard(guard, "W", new Vector3(-ox, p1, -oz), new Vector3(-ox + 0.2f, g1, oz));
            RoofGuard(guard, "E", new Vector3(ox - 0.2f, p1, -oz), new Vector3(ox, g1, rz1));
            RoofGuard(guard, "N", new Vector3(-ox, p1, oz - 0.2f), new Vector3(rx0 + 0.2f, g1, oz));
            RoofGuard(guard, "RN", new Vector3(rx0, p1, rz1 - 0.2f), new Vector3(ox, g1, rz1));
            RoofGuard(guard, "RW", new Vector3(rx0, p1, oz - 0.2f), new Vector3(rx0 + 0.2f, g1, rz1));

            // Hatch frame and lid over the ladder
            Transform hatch = Group("Hatch", root);
            Box("FrameS", hatch, new Vector3(hx0 - 0.05f, RoofTop, hz0 - 0.1f), new Vector3(hx1 + 0.05f, RoofTop + 0.25f, hz0), matMetal);
            Box("FrameW", hatch, new Vector3(hx0 - 0.05f, RoofTop, hz0), new Vector3(hx0 + 0.05f, RoofTop + 0.25f, hz1), matMetal);
            Box("FrameE", hatch, new Vector3(hx1 - 0.05f, RoofTop, hz0), new Vector3(hx1 + 0.05f, RoofTop + 0.25f, hz1), matMetal);
            // The lid lies shut on the frame, hinged on its north edge; it swings up while someone
            // climbs through and drops shut behind them (both ladder ends drive it).
            var lidHinge = new GameObject("LidHinge").transform;
            lidHinge.SetParent(hatch, false);
            lidHinge.position = new Vector3((hx0 + hx1) * 0.5f, RoofTop + 0.25f, hz1);
            GameObject lid = Box("Lid", hatch, new Vector3(hx0 - 0.02f, RoofTop + 0.2f, hz0 - 0.08f), new Vector3(hx1 + 0.02f, RoofTop + 0.26f, hz1), matMetal, false);
            lid.transform.SetParent(lidHinge, true);
            Box("Handle", lidHinge, new Vector3((hx0 + hx1) * 0.5f - 0.12f, RoofTop + 0.26f, hz0 + 0.04f), new Vector3((hx0 + hx1) * 0.5f + 0.12f, RoofTop + 0.3f, hz0 + 0.08f), matIron, false);
            var lidAudio = lidHinge.gameObject.AddComponent<AudioSource>();
            lidAudio.playOnAwake = false;
            lidAudio.spatialBlend = 1f;
            lidAudio.rolloffMode = AudioRolloffMode.Linear;
            lidAudio.minDistance = 1.5f;
            lidAudio.maxDistance = 18f;
            lidAudio.dopplerLevel = 0f;
            AudioClip lidOpen = WoodClip("wood_squeak_01.ogg"), lidShut = WoodClip("wood_slam_02.ogg");
            GameObject down = Box("HatchUse", hatch, new Vector3(hx0 + 0.05f, RoofTop, hz0), new Vector3(hx1 - 0.05f, RoofTop + 0.3f, hz1), matMetal, false);
            down.GetComponent<MeshRenderer>().enabled = false;
            down.AddComponent<BoxCollider>();
            var climbDown = down.AddComponent<LadderTeleporter>();
            climbDown.Configure("Aşağı in", hallArrival);
            climbDown.ConfigureHatch(lidHinge, new Vector3(105f, 0f, 0f), lidAudio, lidOpen, lidShut);
            if (climbUp != null) climbUp.ConfigureHatch(lidHinge, new Vector3(105f, 0f, 0f), lidAudio, lidOpen, lidShut);

            // Chimney for the stove and vent pipe for the generator
            Box("Chimney", root, new Vector3(-7.55f, RoofTop, -0.5f), new Vector3(-7.05f, RoofTop + 1.3f, 0.0f), matFoundation);
            Cylinder("GeneratorVent", root, new Vector3(-6.9f, RoofTop, 4.4f), 0.08f, 0.9f, 8, matIron, Quaternion.identity);
            // Antenna feed: from a stand-off on the radio-room roof over to the mast (stays in the air).
            Beam("FeedStandoff", root, new Vector3(7.6f, RoofTop, 10.6f), new Vector3(7.6f, RoofTop + 1.2f, 10.6f), 0.06f, 0.06f, matMetal);
            Beam("FeedLine", root, new Vector3(7.6f, RoofTop + 1.15f, 10.6f), MastPos + new Vector3(-0.3f, 9f, -0.3f), 0.035f, 0.035f, matIron);
        }

        private static Vector3 L(float x, float y, float z) => new Vector3(x, y, z) + LookoutOffset;

        private static void BuildLookout(Transform root)
        {
            const float floorTop = RoofTop + 11 * 0.19f; // 7.39
            const float cabinTop = floorTop + 2.2f;
            // Cabin footprint (local, before LookoutOffset): x -6.0..-3.4, z -3.5..-0.6. The east
            // wall (door onto the steps) stays put; it grew west and to both sides.
            const float x0 = -6.0f, x1 = -3.4f, z0 = -3.5f, z1 = -0.6f;
            const float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            Vector3 o = LookoutOffset;
            foreach (Vector2 p in new[] { new Vector2(x0 + 0.15f, z0 + 0.15f), new Vector2(x1 - 0.15f, z0 + 0.15f), new Vector2(x0 + 0.15f, z1 - 0.15f), new Vector2(x1 - 0.15f, z1 - 0.15f) })
                Box("Post", root, L(p.x - 0.07f, RoofTop, p.y - 0.07f), L(p.x + 0.07f, floorTop - 0.2f, p.y + 0.07f), matWoodOutdoor);
            Beam("BraceA", root, L(x0 + 0.15f, RoofTop + 0.2f, z0 + 0.15f), L(x1 - 0.15f, floorTop - 0.3f, z0 + 0.15f), 0.06f, 0.06f, matWoodOutdoor);
            Beam("BraceB", root, L(x0 + 0.15f, RoofTop + 0.2f, z1 - 0.15f), L(x1 - 0.15f, floorTop - 0.3f, z1 - 0.15f), 0.06f, 0.06f, matWoodOutdoor);
            BoxFaces("Floor", root, L(x0, floorTop - 0.2f, z0), L(x1, floorTop, z1), matFloor, matWoodOutdoor, matSiding, null, LookoutCenter);

            Transform walls = Group("Walls", root);
            Opening s = Window(cx + o.x, 1.5f, 0.9f, 2.0f), n = Window(cx + o.x, 1.5f, 0.9f, 2.0f), w = Window(cz + o.z, 1.5f, 0.9f, 2.0f);
            Opening eDoor = Door(-2.35f + o.z, 0.8f), eWin = Window(-1.25f + o.z, 0.6f, 0.9f, 2.0f);
            Wall("South", walls, true, z0 + 0.05f + o.z, x0 + o.x, x1 + o.x, floorTop, 2.2f, 0.1f, matPaint, matSiding, LookoutCenter, s);
            Wall("North", walls, true, z1 - 0.05f + o.z, x0 + o.x, x1 + o.x, floorTop, 2.2f, 0.1f, matPaint, matSiding, LookoutCenter, n);
            Wall("West", walls, false, x0 + 0.05f + o.x, z0 + 0.1f + o.z, z1 - 0.1f + o.z, floorTop, 2.2f, 0.1f, matPaint, matSiding, LookoutCenter, w);
            Wall("East", walls, false, x1 - 0.05f + o.x, z0 + 0.1f + o.z, z1 - 0.1f + o.z, floorTop, 2.2f, 0.1f, matPaint, matSiding, LookoutCenter, eDoor, eWin);
            Transform windows = Group("Windows", root);
            WindowPane("S", windows, true, z0 + 0.05f + o.z, s, floorTop, false);
            WindowPane("N", windows, true, z1 - 0.05f + o.z, n, floorTop, false);
            WindowPane("W", windows, false, x0 + 0.05f + o.x, w, floorTop, false);
            WindowPane("E", windows, false, x1 - 0.05f + o.x, eWin, floorTop, false);
            lookoutDoor = MakeDoor("lookout", root, false, x1 - 0.05f + o.x, eDoor, floorTop, -95f, matWoodOutdoor, Vector3.left);

            BoxFaces("RoofSlab", root, L(x0 - 0.2f, cabinTop, z0 - 0.2f), L(x1 + 0.2f, cabinTop + 0.1f, z1 + 0.2f), matRoof, matCeiling, matSiding, null, LookoutCenter);
            Cone("RoofPeak", root, L(cx, cabinTop + 0.1f, cz), 2.2f, 0.9f, 4, matRoof, 45f);

            // 11 steps from the roof up to the cabin door, rising westwards
            Stairs("Steps", root, L(-1.98f, RoofTop + 1.045f, -2.35f), new Vector3(0.8f, 2.09f, 2.86f), 11, -90f, matWoodOutdoor);
            Beam("RailN", root, L(-0.55f, RoofTop + 0.95f, -1.92f), L(-3.4f, floorTop + 0.95f, -1.92f), 0.05f, 0.05f, matWoodOutdoor, true);
            Beam("RailS", root, L(-0.55f, RoofTop + 0.95f, -2.78f), L(-3.4f, floorTop + 0.95f, -2.78f), 0.05f, 0.05f, matWoodOutdoor, true);
            Beam("PostN", root, L(-0.55f, RoofTop, -1.92f), L(-0.55f, RoofTop + 0.97f, -1.92f), 0.06f, 0.06f, matWoodOutdoor);
            Beam("PostS", root, L(-0.55f, RoofTop, -2.78f), L(-0.55f, RoofTop + 0.97f, -2.78f), 0.06f, 0.06f, matWoodOutdoor);

            BuildLookoutFurniture(root, floorTop);
        }

        /// <summary>
        /// Inside the lookout. Under the west window the watch desk: binoculars, the logbook, a note
        /// left mid-thought, a plate of food gone green and a glass with a dried ring. Beside it a
        /// nightstand whose drawer slides out (a folded note inside). Along the north wall a
        /// separate work desk with its own chair, papers and a mug. No lamp: the cabin gets the
        /// sky and whatever torch you bring.
        /// </summary>
        private static void BuildLookoutFurniture(Transform root, float floorTop)
        {
            Transform inside = Group("Furniture", root);
            float top = floorTop + 0.75f;
            Material mold = Lit("M_Mold", new Color(0.32f, 0.38f, 0.2f), texNoise, 3f, 0f);
            Material plate = Lit("M_Enamel", Enamel, texGrime, 1f, 0f);

            // Watch desk under the west window, its chair facing the glass.
            Table(inside, L(-5.92f, floorTop, -2.6f), L(-5.27f, top, -1.5f));
            Chair(inside, L(-4.85f, floorTop, -2.2f), -90f);
            binocularProp = Prop("vintage_binocular", inside, L(-5.6f, top, -2.35f), 70f, 1f, false);
            binocularProp.name = "Binoculars";
            Box("Logbook", inside, L(-5.88f, top, -2.02f), L(-5.62f, top + 0.04f, -1.84f), matFabricGreen, false);
            Cylinder("Plate", inside, L(-5.72f, top, -1.68f), 0.1f, 0.016f, 14, plate, Quaternion.identity);
            Cylinder("MoldyFood", inside, L(-5.73f, top + 0.014f, -1.67f), 0.065f, 0.022f, 9, mold, Quaternion.identity);
            Cylinder("MoldSpot", inside, L(-5.68f, top + 0.03f, -1.71f), 0.03f, 0.012f, 7, mold, Quaternion.identity);
            Cylinder("Glass", inside, L(-5.42f, top + 0.001f, -1.62f), 0.032f, 0.1f, 12, matGlassClear, Quaternion.identity);
            Cylinder("GlassDregs", inside, L(-5.42f, top + 0.004f, -1.62f), 0.028f, 0.008f, 12, mold, Quaternion.identity);
            Note(inside, "Note_Lookout_Desk", L(-5.45f, top + 0.001f, -1.98f), -90f, new Vector2(0.15f, 0.21f),
                "Gözetleme masasındaki not",
                "Dürbünün yanında, yarım kalmış. Kalem izi kâğıdı yırtmış.",
                "Gözcü kaydı — 21 Kasım\n\n06:10  Kuzey sırtı açık. Duman yok.\n06:40  Batı sınırında bir şey. Geyik sandım.\n          İki ayak üstünde duruyordu.\n07:05  Hâlâ orada. Aynı ağacın arkasında.\n          Ben baktıkça o da\n\n(devamı yok)",
                null, "lookout.note.desk");
            binocularUseBox = Box("BinocularUse", inside, L(-5.78f, top, -2.6f), L(-5.38f, top + 0.2f, -2.15f), matIron, false);
            binocularUseBox.GetComponent<MeshRenderer>().enabled = false;
            binocularUseBox.AddComponent<BoxCollider>();

            // Nightstand beside the desk; its drawer faces the room (east) and slides out 28 cm.
            Transform stand = Group("LookoutNightstand", inside);
            const float sx0 = -5.92f, sx1 = -5.47f, sz0 = -3.36f, sz1 = -2.92f, sh = 0.55f;
            Box("Top", stand, L(sx0, floorTop + sh - 0.03f, sz0), L(sx1, floorTop + sh, sz1), matWoodDark);
            Box("Bottom", stand, L(sx0, floorTop, sz0), L(sx1, floorTop + sh - 0.2f, sz1), matWoodDark);
            Box("SideS", stand, L(sx0, floorTop + sh - 0.2f, sz0), L(sx1, floorTop + sh - 0.03f, sz0 + 0.03f), matWoodDark);
            Box("SideN", stand, L(sx0, floorTop + sh - 0.2f, sz1 - 0.03f), L(sx1, floorTop + sh - 0.03f, sz1), matWoodDark);
            Box("Back", stand, L(sx0, floorTop + sh - 0.2f, sz0), L(sx0 + 0.03f, floorTop + sh - 0.03f, sz1), matWoodDark);
            Transform drawer = Group("Drawer", stand);
            drawer.position = L(sx1, floorTop + sh - 0.19f, (sz0 + sz1) * 0.5f);
            GameObject front = Box("Front", drawer, L(sx1 - 0.015f, floorTop + sh - 0.19f, sz0 + 0.035f), L(sx1 + 0.005f, floorTop + sh - 0.04f, sz1 - 0.035f), matWoodDark);
            Box("Knob", drawer, L(sx1 + 0.005f, floorTop + sh - 0.13f, (sz0 + sz1) * 0.5f - 0.015f), L(sx1 + 0.025f, floorTop + sh - 0.1f, (sz0 + sz1) * 0.5f + 0.015f), matBrass, false);
            Box("Tray", drawer, L(sx0 + 0.04f, floorTop + sh - 0.19f, sz0 + 0.035f), L(sx1 - 0.015f, floorTop + sh - 0.18f, sz1 - 0.035f), matWoodDark, false);
            Box("TraySideS", drawer, L(sx0 + 0.04f, floorTop + sh - 0.18f, sz0 + 0.035f), L(sx1 - 0.015f, floorTop + sh - 0.1f, sz0 + 0.045f), matWoodDark, false);
            Box("TraySideN", drawer, L(sx0 + 0.04f, floorTop + sh - 0.18f, sz1 - 0.045f), L(sx1 - 0.015f, floorTop + sh - 0.1f, sz1 - 0.035f), matWoodDark, false);
            Note(drawer, "Note_Lookout_Drawer", L(sx1 - 0.1f, floorTop + sh - 0.178f, (sz0 + sz1) * 0.5f), -90f, new Vector2(0.11f, 0.15f),
                "Çekmecedeki not",
                "Dörde katlanmış. Kenarları çok kez açılıp kapanmaktan yumuşamış.",
                "Kendime not:\n\nPencereden bakarken arkanı dönme.\nDürbünü indirdiğinde o hâlâ oradaysa\nmerdivenden yavaş in. Koşma.\n\nKoşarsan peşinden gelir.\n\nKapak kapanmadan aşağı bakma.",
                null, "lookout.note.drawer");
            var drawerAudio = front.AddComponent<AudioSource>();
            drawerAudio.playOnAwake = false;
            drawerAudio.spatialBlend = 1f;
            drawerAudio.maxDistance = 8f;
            drawerAudio.rolloffMode = AudioRolloffMode.Linear;
            var slide = drawer.gameObject.AddComponent<SwitchableProp>();
            slide.Configure("Çekmeceyi aç", "Çekmeceyi kapat", null, null, null, Vector3.zero, drawerAudio, SwitchableProp.Hum.None);
            slide.ConfigureSlide(drawer, new Vector3(0.28f, 0f, 0f));

            // Work desk along the north wall, under the window, with its own chair.
            Table(inside, L(-5.25f, floorTop, -1.18f), L(-4.15f, top, -0.72f));
            Chair(inside, L(-4.7f, floorTop, -1.45f), 0f);
            Box("Papers", inside, L(-4.95f, top, -1.05f), L(-4.74f, top + 0.012f, -0.82f), matPaper, false);
            Box("PapersB", inside, L(-4.62f, top, -1.02f), L(-4.44f, top + 0.006f, -0.8f), matPaper, false);
            Beam("Pencil", inside, L(-4.7f, top + 0.006f, -1.1f), L(-4.56f, top + 0.006f, -1.04f), 0.007f, 0.007f, matWoodOutdoor);
            Cylinder("Mug", inside, L(-4.3f, top, -0.86f), 0.04f, 0.09f, 12, plate, Quaternion.identity);
        }

        // ------------------------------------------------------------------ entrance

        /// <summary>Old entrance coordinates moved to the new door (x 6.55, wall z -6).</summary>
        private static Vector3 E(float x, float y, float z) => new Vector3(x + 1.45f, y, z - 1.375f);

        private static void BuildEntrance(Transform root)
        {
            const float deckBottom = GroundFloor - 0.2f;
            BoxFaces("Porch", root, E(4f, deckBottom, -6f), E(6.2f, GroundFloor, -4.625f), matWoodOutdoor, matWoodOutdoor, matWoodOutdoor, null, MainCenter);
            foreach (Vector2 p in new[] { new Vector2(4.1f, -5.9f), new Vector2(6.1f, -5.9f) })
                Box("PorchPost", root, E(p.x - 0.08f, 0f, p.y - 0.08f), E(p.x + 0.08f, deckBottom, p.y + 0.08f), matWoodOutdoor);

            // 12 steps down to the yard
            Stairs("Steps", root, E(5.1f, GroundFloor * 0.5f, -7.68f), new Vector3(1.4f, GroundFloor, 3.36f), 12, 0f, matWoodOutdoor);
            foreach (float x in new[] { 4.35f, 5.85f })
            {
                Beam("Handrail", root, E(x, 0.95f, -9.3f), E(x, GroundFloor + 0.95f, -6f), 0.06f, 0.06f, matWoodOutdoor, true);
                Beam("MidRail", root, E(x, 0.5f, -9.3f), E(x, GroundFloor + 0.5f, -6f), 0.04f, 0.04f, matWoodOutdoor, true);
                Beam("PostBottom", root, E(x, 0f, -9.3f), E(x, 0.98f, -9.3f), 0.08f, 0.08f, matWoodOutdoor);
                Beam("PostMid", root, E(x, 1.1f - 0.1f, -7.65f), E(x, 1.1f + 0.95f, -7.65f), 0.08f, 0.08f, matWoodOutdoor);
                Beam("PostTop", root, E(x, GroundFloor, -6f), E(x, GroundFloor + 0.98f, -6f), 0.08f, 0.08f, matWoodOutdoor);
            }
            Beam("PorchRailW", root, E(4.02f, GroundFloor + 0.95f, -6f), E(4.02f, GroundFloor + 0.95f, -4.65f), 0.06f, 0.06f, matWoodOutdoor, true);
            Beam("PorchRailSW", root, E(4.02f, GroundFloor + 0.95f, -5.98f), E(4.35f, GroundFloor + 0.95f, -5.98f), 0.06f, 0.06f, matWoodOutdoor, true);
            Beam("PorchRailSE", root, E(5.85f, GroundFloor + 0.95f, -5.98f), E(6.18f, GroundFloor + 0.95f, -5.98f), 0.06f, 0.06f, matWoodOutdoor, true);
            Beam("PorchRailE", root, E(6.18f, GroundFloor + 0.95f, -6f), E(6.18f, GroundFloor + 0.95f, -4.65f), 0.06f, 0.06f, matWoodOutdoor, true);
            Beam("PorchPostW", root, E(4.02f, GroundFloor, -5.98f), E(4.02f, GroundFloor + 0.98f, -5.98f), 0.08f, 0.08f, matWoodOutdoor);
            Beam("PorchPostE", root, E(6.18f, GroundFloor, -5.98f), E(6.18f, GroundFloor + 0.98f, -5.98f), 0.08f, 0.08f, matWoodOutdoor);

            // Small canopy and the lamp above the door: the one warm light you see from the road at night.
            BoxFaces("Canopy", root, E(4.2f, Ceiling - 0.25f, -5.6f), E(5.9f, Ceiling - 0.15f, -4.62f), matRoof, matWoodOutdoor, matWoodOutdoor, null, MainCenter);
            Box("LampBox", root, E(4.92f, GroundFloor + 2.35f, -4.76f), E(5.08f, GroundFloor + 2.55f, -4.63f), matMetalDark, false);
            Box("LampBulb", root, E(4.95f, GroundFloor + 2.28f, -4.73f), E(5.05f, GroundFloor + 2.36f, -4.66f), matBulb, false);
            Light porch = PointLight("PorchLight", root, E(5f, GroundFloor + 2.2f, -5.0f), WarmLight, 2.2f, 11f, true);
            porch.gameObject.AddComponent<LightFlicker>();
            SetFlicker(porch, LightFlicker.Style.Bulb, 0.45f, 1.5f);
        }

        /// <summary>
        /// How much storm each space keeps out (1 = silent). Basement most, then the tower with its
        /// doors shut, the tower with the entrance open, the lookout cabin; outside hears it all.
        /// </summary>
        private static void BuildInteriorVolumes(Transform root)
        {
            Interior(root, "GroundFloor", new Vector3(-BX, GroundFloor, -BZ), new Vector3(BX, Ceiling, BZ), 0.82f, 0.45f, entranceDoor);
            Interior(root, "RadioRoom", new Vector3(RadioX0, GroundFloor, BZ), new Vector3(BX, Ceiling, RadioZ1), 0.85f, 0.55f, entranceDoor);
            Interior(root, "Basement", new Vector3(BaseX0, BasementFloor, BaseZ0), new Vector3(BaseX1, BasementCeiling, BaseZ1), 0.96f, 0.88f, entranceDoor);
            Interior(root, "Lookout", L(-5.9f, RoofTop + 2.09f, -3.4f), L(-3.5f, RoofTop + 4.3f, -0.7f), 0.45f, 0.18f, lookoutDoor);
        }

        private static void Interior(Transform parent, string name, Vector3 min, Vector3 max, float closed, float opened, Door leak)
        {
            var go = new GameObject("Interior_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            go.layer = 2;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = max - min;
            go.AddComponent<InteriorVolume>().ConfigureLeaks(closed, opened, leak);
        }

        // ------------------------------------------------------------------ furniture

        /// <summary>
        /// A table filling the box from min (floor, one corner) to topMax (top surface, the other):
        /// the scanned rustic dining table (cloth on it), turned so its long side runs along the
        /// box's and fitted to it. Plain boards if the model is missing.
        /// </summary>
        private static GameObject Table(Transform parent, Vector3 min, Vector3 topMax)
        {
            Transform t = Group("Table", parent);
            float top = topMax.y;
            Vector3 size = new Vector3(topMax.x - min.x, top - min.y, topMax.z - min.z);
            Vector3 centre = new Vector3((min.x + topMax.x) * 0.5f, min.y, (min.z + topMax.z) * 0.5f);
            GameObject model = Prop("dining_table", t, centre, 0f, 1f, false);
            if (model.GetComponentInChildren<Renderer>() != null)
            {
                Bounds b = PolyHavenImport.BoundsOf(model);
                bool turn = (b.size.x >= b.size.z) != (size.x >= size.z);
                model.transform.rotation = Quaternion.Euler(0f, turn ? 90f : 0f, 0f);
                // Local x ends up along world z when turned.
                model.transform.localScale = turn
                    ? new Vector3(size.z / b.size.x, size.y / b.size.y, size.x / b.size.z)
                    : new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
                // Centred on the box, standing on its floor.
                Bounds fitted = PolyHavenImport.BoundsOf(model);
                model.transform.position += new Vector3(centre.x - fitted.center.x, min.y - fitted.min.y, centre.z - fitted.center.z);
                model.name = "DiningTable";
                var whole = t.gameObject.AddComponent<BoxCollider>();
                whole.center = t.InverseTransformPoint(new Vector3(centre.x, (min.y + top) * 0.5f, centre.z));
                whole.size = size;
                return t.gameObject;
            }
            Object.DestroyImmediate(model);
            GameObject board = Box("Top", t, new Vector3(min.x, top - 0.05f, min.z), new Vector3(topMax.x, top, topMax.z), matWoodDark);
            foreach (Vector2 c in new[] { new Vector2(min.x + 0.05f, min.z + 0.05f), new Vector2(topMax.x - 0.05f, min.z + 0.05f), new Vector2(min.x + 0.05f, topMax.z - 0.05f), new Vector2(topMax.x - 0.05f, topMax.z - 0.05f) })
                Box("Leg", t, new Vector3(c.x - 0.03f, min.y, c.y - 0.03f), new Vector3(c.x + 0.03f, top - 0.05f, c.y + 0.03f), matWoodDark, false);
            // One collider for the whole table so interaction rays hit it anywhere.
            Object.DestroyImmediate(board.GetComponent<MeshCollider>());
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = t.InverseTransformPoint(new Vector3((min.x + topMax.x) * 0.5f, (min.y + top) * 0.5f, (min.z + topMax.z) * 0.5f));
            col.size = new Vector3(topMax.x - min.x, top - min.y, topMax.z - min.z);
            return t.gameObject;
        }

        private static Transform Chair(Transform parent, Vector3 floorPoint, float yaw)
        {
            Transform c = Group("Chair", parent);
            c.SetPositionAndRotation(floorPoint, Quaternion.Euler(0f, yaw, 0f));
            // Scanned painted farmhouse chair, real size; its front is +z like the plain one below.
            GameObject model = Prop("painted_wooden_chair_01", c, floorPoint, yaw, 1f, false);
            if (model.GetComponentInChildren<Renderer>() != null)
            {
                Bounds b = PolyHavenImport.BoundsOf(model);
                model.name = "PaintedChair";
                var seat = c.gameObject.AddComponent<BoxCollider>();
                // Just the seat's footprint: a chair should not fence off half a room.
                seat.center = c.InverseTransformPoint(new Vector3(b.center.x, b.min.y + b.size.y * 0.25f, b.center.z));
                seat.size = new Vector3(Mathf.Min(b.size.x, b.size.z) * 0.85f, b.size.y * 0.5f, Mathf.Min(b.size.x, b.size.z) * 0.85f);
                return c;
            }
            Object.DestroyImmediate(model);
            LBox("Seat", c, new Vector3(-0.22f, 0.43f, -0.22f), new Vector3(0.22f, 0.47f, 0.22f), matWoodDark);
            LBox("Back", c, new Vector3(-0.22f, 0.47f, -0.24f), new Vector3(0.22f, 0.95f, -0.2f), matWoodDark);
            foreach (Vector2 l in new[] { new Vector2(-0.19f, -0.19f), new Vector2(0.19f, -0.19f), new Vector2(-0.19f, 0.19f), new Vector2(0.19f, 0.19f) })
                LBox("Leg", c, new Vector3(l.x - 0.02f, 0f, l.y - 0.02f), new Vector3(l.x + 0.02f, 0.43f, l.y + 0.02f), matWoodDark);
            var col = c.gameObject.AddComponent<BoxCollider>();
            // Just the seat's footprint: a chair should not fence off half a room.
            col.center = new Vector3(0f, 0.45f, -0.02f);
            col.size = new Vector3(0.38f, 0.9f, 0.36f);
            return c;
        }

        private static void Armchair(Transform parent, Vector3 floorPoint, float yaw, Material fabric)
        {
            // Scanned worn armchair; the fabric argument is kept for the old call sites.
            Prop("ArmChair_01", parent, floorPoint, yaw).name = "Armchair";
        }

        private static GameObject Bed(Transform parent, Vector3 min, Vector3 max, bool alongZ)
        {
            Transform b = Group("Bed", parent);
            float y = min.y;
            Box("Frame", b, new Vector3(min.x, y + 0.15f, min.z), new Vector3(max.x, y + 0.4f, max.z), matWoodDark, false);
            Box("Mattress", b, new Vector3(min.x + 0.04f, y + 0.4f, min.z + 0.04f), new Vector3(max.x - 0.04f, y + 0.58f, max.z - 0.04f), matFabricBeige, false);
            if (alongZ)
            {
                Box("Pillow", b, new Vector3(min.x + 0.1f, y + 0.58f, max.z - 0.45f), new Vector3(max.x - 0.1f, y + 0.68f, max.z - 0.1f), matPaper, false);
                Box("Blanket", b, new Vector3(min.x + 0.02f, y + 0.58f, min.z + 0.02f), new Vector3(max.x - 0.02f, y + 0.64f, max.z - 0.5f), matBlanket, false);
                Box("Headboard", b, new Vector3(min.x, y, max.z - 0.06f), new Vector3(max.x, y + 0.95f, max.z), matWoodDark, false);
            }
            else
            {
                Box("Pillow", b, new Vector3(min.x + 0.1f, y + 0.58f, min.z + 0.1f), new Vector3(min.x + 0.5f, y + 0.68f, max.z - 0.1f), matPaper, false);
                Box("Blanket", b, new Vector3(min.x + 0.55f, y + 0.58f, min.z + 0.02f), new Vector3(max.x - 0.02f, y + 0.64f, max.z - 0.02f), matBlanket, false);
                Box("Headboard", b, new Vector3(min.x, y, min.z), new Vector3(min.x + 0.06f, y + 0.95f, max.z), matWoodDark, false);
            }
            foreach (Vector2 l in new[] { new Vector2(min.x + 0.05f, min.z + 0.05f), new Vector2(max.x - 0.05f, min.z + 0.05f), new Vector2(min.x + 0.05f, max.z - 0.05f), new Vector2(max.x - 0.05f, max.z - 0.05f) })
                Box("Leg", b, new Vector3(l.x - 0.04f, y, l.y - 0.04f), new Vector3(l.x + 0.04f, y + 0.15f, l.y + 0.04f), matWoodDark, false);
            var col = b.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3((min.x + max.x) * 0.5f, y + 0.34f, (min.z + max.z) * 0.5f);
            col.size = new Vector3(max.x - min.x, 0.68f, max.z - min.z);
            return b.gameObject;
        }

        private static void Shelf(Transform parent, Vector3 min, Vector3 max)
        {
            Transform s = Group("Shelf", parent);
            Box("SideA", s, min, new Vector3(min.x + 0.04f, max.y, max.z), matWoodDark);
            Box("SideB", s, new Vector3(max.x - 0.04f, min.y, min.z), max, matWoodDark);
            for (int i = 0; i < 4; i++)
            {
                float y = min.y + 0.1f + i * (max.y - min.y - 0.1f) / 3.5f;
                Box("Board", s, new Vector3(min.x, y, min.z), new Vector3(max.x, y + 0.03f, max.z), matWoodDark, false);
                float x = min.x + 0.08f;
                while (x < max.x - 0.2f)
                {
                    float w = Random.Range(0.08f, 0.3f);
                    float h = Random.Range(0.15f, 0.3f);
                    Material m = Random.value < 0.33f ? matFabricRed : (Random.value < 0.5f ? matFabricGreen : matPaper);
                    Box("Item", s, new Vector3(x, y + 0.03f, min.z + 0.04f), new Vector3(Mathf.Min(x + w, max.x - 0.05f), y + 0.03f + h, max.z - 0.04f), m, false);
                    x += w + Random.Range(0.02f, 0.15f);
                }
            }
        }

        private static void Crate(Transform parent, Vector3 floorCenter, float size, float yaw)
        {
            Transform c = Group("Crate", parent);
            c.SetPositionAndRotation(floorCenter, Quaternion.Euler(0f, yaw, 0f));
            LBox("Body", c, new Vector3(-size * 0.5f, 0f, -size * 0.5f), new Vector3(size * 0.5f, size, size * 0.5f), matWoodOutdoor);
            c.gameObject.AddComponent<BoxCollider>().center = new Vector3(0f, size * 0.5f, 0f);
            c.GetComponent<BoxCollider>().size = Vector3.one * size;
        }

        /// <summary>Box in the parent's local space (for rotated furniture).</summary>
        private static GameObject LBox(string name, Transform parent, Vector3 localMin, Vector3 localMax, Material material)
        {
            Vector3 size = localMax - localMin;
            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.localPosition = (localMin + localMax) * 0.5f;
            pb.transform.localRotation = Quaternion.identity;
            WorldUV(pb);
            pb.SetMaterial(pb.faces, material);
            pb.ToMesh();
            pb.Refresh();
            return pb.gameObject;
        }

        // ------------------------------------------------------------------ components

        /// <summary>
        /// A tall wooden cupboard in a corner, its front facing west (-x): carcass, two shelves with
        /// a few things on them and a door hung on the south edge. Returns the door's hinge
        /// (closed = identity, open = negative yaw, swinging out into the room).
        /// </summary>
        private static Transform Cabinet(Transform parent, Vector3 min, Vector3 max)
        {
            Transform root = Group("Cabinet", parent);
            const float t = 0.02f;
            // Old brown paint over boards: plain, not the floor planks (those read as brickwork here).
            Material matWoodDark = Lit("M_CupboardPaint", new Color(0.23f, 0.15f, 0.1f), texGrime, 1.2f, 0f);
            float x0 = min.x, x1 = max.x, y0 = min.y, y1 = max.y, z0 = min.z, z1 = max.z;
            Box("Back", root, new Vector3(x1 - t, y0, z0), new Vector3(x1, y1, z1), matWoodDark);
            Box("SideS", root, new Vector3(x0, y0, z0), new Vector3(x1, y1, z0 + t), matWoodDark);
            Box("SideN", root, new Vector3(x0, y0, z1 - t), new Vector3(x1, y1, z1), matWoodDark);
            Box("Top", root, new Vector3(x0 - 0.015f, y1 - t, z0 - 0.015f), new Vector3(x1, y1 + 0.01f, z1 + 0.015f), matWoodDark);
            Box("Plinth", root, new Vector3(x0, y0, z0 + t), new Vector3(x1 - t, y0 + 0.08f, z1 - t), matWoodDark);
            Box("Bottom", root, new Vector3(x0, y0 + 0.08f, z0 + t), new Vector3(x1 - t, y0 + 0.1f, z1 - t), matWoodDark, false);
            foreach (float h in new[] { 0.62f, 1.18f })
                Box("Shelf", root, new Vector3(x0 + 0.03f, y0 + h, z0 + t), new Vector3(x1 - t, y0 + h + 0.018f, z1 - t), matWoodDark, false);
            // Inside: an old coat hanging low, jars, a tin box.
            float zc = (z0 + z1) * 0.5f;
            Box("CoatHang", root, new Vector3(x0 + 0.12f, y0 + 1.22f, zc - 0.17f), new Vector3(x1 - 0.06f, y0 + 1.55f, zc + 0.16f), matFabricGreen, false);
            Cylinder("Tin", root, new Vector3(x0 + 0.18f, y0 + 0.64f, z0 + 0.16f), 0.05f, 0.16f, 8, matMetalDark, Quaternion.identity);
            Cylinder("Tin", root, new Vector3(x0 + 0.2f, y0 + 0.64f, z0 + 0.3f), 0.045f, 0.13f, 8, matBrass, Quaternion.identity);
            Box("TinBox", root, new Vector3(x0 + 0.1f, y0 + 0.1f, zc - 0.05f), new Vector3(x0 + 0.34f, y0 + 0.24f, zc + 0.2f), matRedMetal, false);

            Transform hinge = new GameObject("FuseCupboardDoor").transform;
            hinge.SetParent(root, false);
            hinge.position = new Vector3(x0, y0 + 0.01f, z0);
            hinge.rotation = Quaternion.identity;
            GameObject door = LBox("Door", hinge, new Vector3(-0.022f, 0f, 0.002f), new Vector3(0f, y1 - y0 - 0.03f, z1 - z0 - 0.004f), matWoodDark);
            door.AddComponent<BoxCollider>();
            LBox("PanelTop", hinge, new Vector3(-0.03f, 0.95f, 0.08f), new Vector3(-0.022f, 1.55f, z1 - z0 - 0.08f), matWoodDark);
            LBox("PanelLow", hinge, new Vector3(-0.03f, 0.15f, 0.08f), new Vector3(-0.022f, 0.85f, z1 - z0 - 0.08f), matWoodDark);
            LBox("Knob", hinge, new Vector3(-0.06f, 0.88f, z1 - z0 - 0.07f), new Vector3(-0.03f, 0.92f, z1 - z0 - 0.04f), matIron);
            return hinge;
        }

        private static void AddTaskTarget(GameObject go, string id, string prompt, bool onlyWhenActive = true)
        {
            if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>();
            var target = go.AddComponent<TaskTarget>();
            var so = new SerializedObject(target);
            so.FindProperty("targetId").stringValue = id;
            so.FindProperty("prompt").stringValue = prompt;
            so.FindProperty("onlyWhenTaskActive").boolValue = onlyWhenActive;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFlicker(Light light, LightFlicker.Style style, float amount, float speed)
        {
            var flicker = light.GetComponent<LightFlicker>();
            var so = new SerializedObject(flicker);
            so.FindProperty("style").enumValueIndex = (int)style;
            so.FindProperty("amount").floatValue = amount;
            so.FindProperty("speed").floatValue = speed;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
