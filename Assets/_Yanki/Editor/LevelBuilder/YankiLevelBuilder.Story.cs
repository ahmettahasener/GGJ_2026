using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;
using Yanki.Tasks;
using Yanki.UI;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Everything the ten-day story needs in the scene: the task definitions, task zones, the guest
    /// cast with their spots, the deer for the binoculars, the yard clues, the car, the binocular
    /// overlay and the ending screen.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private const string TaskLibraryPath = "Assets/_Yanki/Data/TaskLibrary.asset";

        // The deer lies west of the tower, in plain view from the lookout's west window.
        private static readonly Vector3 DeerPos = new Vector3(-62f, 0f, -17.5f);
        private static readonly Vector3 DeerSightFrom = new Vector3(-6.5f, 0f, -3.9f);
        private static Vector3 forestBodyPos;

        /// <summary>Trees keep out of the lookout's line of sight to the deer, and the clearing around it.</summary>
        private static bool IsInDeerSightLine(float x, float z)
        {
            var p = new Vector2(x, z);
            var a = new Vector2(DeerSightFrom.x, DeerSightFrom.z);
            var b = new Vector2(DeerPos.x, DeerPos.z);
            return SegmentDistance(p, a, b) < 5f || Vector2.Distance(p, b) < 9f;
        }

        /// <summary>
        /// A boulder a few metres past the deer, inside the same binocular frame: the Echo crouches
        /// behind it and lifts its head over the top. "EchoRockPeek" marks where it crouches, on the
        /// far side from the lookout; its forward faces the lookout.
        /// </summary>
        private static void BuildEchoRock(Transform deer)
        {
            Vector3 toDeer = new Vector3(DeerPos.x - DeerSightFrom.x, 0f, DeerPos.z - DeerSightFrom.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toDeer);
            Vector3 at = DeerPos + toDeer * 3.2f + side * 3.4f;
            at = OnGround(at);
            GameObject rock = Prop("boulder_01", deer, at - Vector3.up * 0.15f, 20f, 1f, true, 1f);
            rock.name = "EchoRock";
            Bounds b = PolyHavenImport.BoundsOf(rock);
            // About chest height on a man: a crouch behind it hides everything.
            float scale = b.size.y > 0.01f ? 1.35f / b.size.y : 1f;
            rock.transform.localScale *= scale;
            b = PolyHavenImport.BoundsOf(rock);
            // Its real shape for the sight line over it (a box would put the edge at its top
            // corners, above the rounded stone, and show the shoulders behind it).
            MeshFilter shape = System.Array.Find(rock.GetComponentsInChildren<MeshFilter>(), f => f.name.EndsWith("LOD0")) ?? rock.GetComponentInChildren<MeshFilter>();
            if (shape != null && shape.sharedMesh != null)
            {
                foreach (Collider c in rock.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                shape.gameObject.AddComponent<MeshCollider>().sharedMesh = shape.sharedMesh;
            }
            var peek = new GameObject("EchoRockPeek").transform;
            peek.SetParent(deer, true);
            float behind = Mathf.Max(b.extents.x, b.extents.z) + 0.35f;
            peek.position = new Vector3(b.center.x, OnGround(b.center).y, b.center.z) + toDeer * behind;
            peek.rotation = Quaternion.LookRotation(-toDeer);
        }

        private static void BuildStory()
        {
            UpsertStoryTasks();
            GoreMaterials();
            Transform story = Group("Story");
            CutFireBreak();
            forestBodyPos = FindForestBodySpot();
            BuildStoryZones(Group("Zones", story));
            BuildGuestCast(Group("GuestCast", story));
            BuildEcho(story);
            BuildScares(story);
            // Story props are built hidden and revealed by the day scripts (StoryProps.Set).
            var storyProps = story.gameObject.AddComponent<StoryProps>();
            Transform deer = Group("Deer", story);
            BuildDeer(deer);
            BuildEchoRock(deer);
            storyProps.Register(deer.gameObject, false);
            BuildMurderSites(story, storyProps);
            // Not hidden: the fuse-room cupboard door, opened by day 3's script while nobody looks.
            if (fuseCabinetDoor != null) storyProps.Register(fuseCabinetDoor.gameObject, true);
            BuildYardClues(Group("YardClues", story));
            BuildCarTarget();
            BuildBinocularOverlay(story);
            BuildEndingScreen(story);
            BuildTaskPointer(story);
            BuildInspection(story);
        }

        // ------------------------------------------------------------------ tasks

        private static void UpsertStoryTasks()
        {
            var library = AssetDatabase.LoadAssetAtPath<TaskLibrary>(TaskLibraryPath);
            if (library == null)
            {
                Debug.LogError("[Yanki] TaskLibrary not found at " + TaskLibraryPath);
                return;
            }
            Upsert(library, "answer_door", "Kapıdakine camdan bak", TaskCompletion.Interact, "entrance", 1, 5f, false);
            Upsert(library, "fix_generator", "Bodrumdaki jeneratörü çalıştır", TaskCompletion.Interact, "generator", 1, 30f, false);
            Upsert(library, "check_fuseroom", "Sigorta odasını kontrol et", TaskCompletion.Interact, "fusebox", 1, 10f, false);
            Upsert(library, "fix_fuses", "Sigortaları değiştir", TaskCompletion.Interact, "fusebox", 1, 20f, false);
            Upsert(library, "find_deer", "Nöbet kulesinden dürbünle geyiği bul", TaskCompletion.Interact, "deer", 1, 15f, false);
            Upsert(library, "collect_wood", "Kütükte odun yar, 3 parça topla", TaskCompletion.Interact, "woodpile", 3, 30f, true);
            Upsert(library, "light_stove", "Misafirhanedeki sobayı yak", TaskCompletion.Interact, "stove", 1, 10f, false);
            Upsert(library, "go_yard", "Avluya çık", TaskCompletion.EnterZone, "yard", 1, 5f, true);
            Upsert(library, "follow_blood", "Kan izini takip et", TaskCompletion.EnterZone, "forest_body", 1, 10f, true);
            Upsert(library, "run_to_tower", "Kuleye koş!", TaskCompletion.EnterZone, "tower_inside", 1, 0f, true);
            Upsert(library, "call_help", "Telsizle yardım çağır", TaskCompletion.Interact, "radio", 1, 10f, false);
            Upsert(library, "search_tower", "Kuleyi ara", TaskCompletion.EnterZone, "corridor", 1, 10f, false);
            Upsert(library, "meet_relief", "Gelenleri avluda karşıla", TaskCompletion.EnterZone, "yard_car", 1, 5f, true);
            Upsert(library, "get_in_car", "Arabaya bin", TaskCompletion.Interact, "car", 1, 0f, true);
            Upsert(library, "inspect_woodshed", "Odunluğu incele", TaskCompletion.Interact, "yard_woodshed", 1, 7f, true);
            Upsert(library, "inspect_outhouse", "Dış tuvaleti incele", TaskCompletion.Interact, "yard_outhouse", 1, 7f, true);
            Upsert(library, "inspect_tracks", "Kardaki izleri incele", TaskCompletion.Interact, "yard_tracks", 1, 7f, true);
            Upsert(library, "inspect_basement", "Bodrumdaki sigorta ve jeneratör odalarına bak", TaskCompletion.EnterZone, "basement_rooms", 2, 8f, false);
            Upsert(library, "inspect_rooms", "Kulenin odalarını gez", TaskCompletion.EnterZone, "room_inspect", 3, 15f, false);
            ApplyHints(library);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
        }

        /// <summary>Clearer directions, shown when the player is stuck on a task for three minutes.</summary>
        private static void ApplyHints(TaskLibrary library)
        {
            var hints = new System.Collections.Generic.Dictionary<string, string>
            {
                { "go_to_bed", "Telsiz odası kulenin kuzeyindeki ek odada: giriş koridorunun en sonundaki kapı. Demir yatağa yaklaşıp E'ye bas." },
                { "inspect_rooms", "Farklı odalara gir: misafir salonu, giriş koridoru, merdiven holü, bodrum, telsiz odası." },
                { "check_radio", "Giriş koridorunun sonundaki kapıdan telsiz odasına gir; kuzey duvardaki masada telsiz var (E)." },
                { "read_notes", "Telsiz odasında doğu duvardaki küçük çalışma masasındaki notlara bak (E)." },
                { "answer_radio", "Telsiz odasındaki masada duran telsize git ve E'ye bas." },
                { "answer_door", "Giriş kapısı, koridorun güney ucunda. Kapıya yaklaşıp E'ye bas." },
                { "fix_generator", "Merdiven holündeki merdivenden bodruma in. Bodrum koridorunun batı ucundaki kapının ardında jeneratör var (E)." },
                { "check_fuseroom", "Bodrum koridorunun güney duvarındaki ilk kapı sigorta odası. Duvardaki gri kutuya bak (E)." },
                { "fix_fuses", "Bodrumdaki sigorta odasında, güney duvardaki gri sigorta kutusu (E)." },
                { "find_deer", "Merdiven holündeki demir merdivenden çatıya çık, basamaklardan gözetleme kulübesine gir. Masadaki dürbünü kullan, batıdaki açıklığa bak." },
                { "collect_wood", "Giriş kapısından çık, merdivenden in. Odunluk kulenin güneydoğusunda, sundurmanın altındaki odun yığını (3 kez E)." },
                { "light_stove", "Misafir salonunun kuzeybatı köşesindeki sobaya git ve E'ye bas." },
                { "go_yard", "Giriş kapısından çık ve merdivenden avluya in." },
                { "follow_blood", "Arabanın yanından başlayan kan damlalarını izle; iz ağaçların arasına giriyor." },
                { "run_to_tower", "Hemen giriş merdivenine koş ve kuleye gir!" },
                { "call_help", "Telsiz odasındaki masada duran telsize git ve E'ye bas." },
                { "search_tower", "Giriş kapısından içeri uzanan dar koridoru kontrol et." },
                { "meet_relief", "Avluya in ve arabanın yanına git." },
                { "get_in_car", "Avludaki şerif arabasına yaklaş ve E'ye bas." },
                { "inspect_basement", "Merdiven holündeki merdivenden bodruma in. Koridorun güneyindeki ilk kapı sigorta odası, batı ucundaki kapı jeneratör odası." },
                { "inspect_woodshed", "Odunluk kulenin güneydoğusunda, eğik çatılı sundurma. Arka duvara, odun yığınının üstüne bak (E)." },
                { "inspect_outhouse", "Dış tuvalet avlunun batısında, küçük ahşap kulübe. Aralık duran kapısına yaklaş (E)." },
                { "inspect_tracks", "Kuleden batıya, tuvaletin önünden geçen kardaki ayak izleri. İzlerin yanına git (E)." },
            };
            foreach (var pair in hints)
                if (library.TryGet(pair.Key, out TaskDefinition definition)) definition.hint = pair.Value;
        }

        private static void Upsert(TaskLibrary library, string id, string title, TaskCompletion completion, string target,
                                   int count, float minutes, bool outdoors)
        {
            library.Upsert(new TaskDefinition
            {
                id = id,
                title = title,
                completion = completion,
                targetId = target,
                requiredCount = count,
                timeCostMinutes = minutes,
                outdoors = outdoors
            });
        }

        // ------------------------------------------------------------------ zones

        private static void BuildStoryZones(Transform root)
        {
            const float gf = GroundFloor, c = Ceiling;
            Zone(root, "Zone_RadioRoom", new Vector3(RadioX0 + 0.1f, gf, BZ + 0.1f), new Vector3(BX - 0.1f, c, RadioZ1 - 0.1f), "room_inspect");
            // Day one's basement check: the fuse room and the generator room (two distinct zones).
            Zone(root, "Zone_FuseRoom", new Vector3(GeneratorWallX + 0.1f, BasementFloor, BaseZ0 + 0.1f), new Vector3(-2.4f, BasementCeiling, BaseCorrZ0 - 0.1f), "basement_rooms");
            // Day two: stepping into the fuse room itself (only that room).
            Zone(root, "Zone_FuseRoomOnly", new Vector3(GeneratorWallX + 0.1f, BasementFloor, BaseZ0 + 0.1f), new Vector3(-2.4f, BasementCeiling, BaseCorrZ0 - 0.1f), "fuse_room");
            Zone(root, "Zone_GeneratorRoom", new Vector3(BaseX0 + 0.1f, BasementFloor, BaseZ0 + 0.1f), new Vector3(GeneratorWallX - 0.1f, BasementCeiling, BaseZ1 - 0.1f), "basement_rooms");
            Zone(root, "Zone_Corridor", new Vector3(CorridorX + 0.1f, gf, -BZ + 0.1f), new Vector3(BX - 0.1f, c, BZ - 0.1f), "room_inspect");
            Zone(root, "Zone_GuestRoom", new Vector3(-BX + 0.1f, gf, -BZ + 0.1f), new Vector3(CorridorX - 0.1f, c, HallZ - 0.1f), "room_inspect");
            Zone(root, "Zone_Basement", new Vector3(BaseX0 + 0.1f, BasementFloor, BaseZ0 + 0.1f), new Vector3(BaseX1 - 0.1f, BasementCeiling, BaseZ1 - 0.1f), "room_inspect");
            Zone(root, "Zone_StairHall", new Vector3(SmallRoomX + 0.1f, gf, HallZ + 0.1f), new Vector3(CorridorX - 0.1f, c, BZ - 0.1f), "room_inspect");

            Zone(root, "Zone_TowerInside", new Vector3(-BX + 0.1f, gf - 0.3f, -BZ + 0.1f), new Vector3(BX - 0.1f, c, BZ - 0.1f), "tower_inside");
            Zone(root, "Zone_CorridorSearch", new Vector3(CorridorX + 0.1f, gf, -2f), new Vector3(BX - 0.1f, c, 3f), "corridor");
            Zone(root, "Zone_Yard", new Vector3(-2f, -2f, -20f), new Vector3(14f, 6f, -11.2f), "yard");
            Zone(root, "Zone_YardCar", new Vector3(-4.5f, -2f, -17.5f), new Vector3(3.5f, 6f, -10.5f), "yard_car");
            Zone(root, "Zone_ForestBody", forestBodyPos + new Vector3(-4f, -3f, -4f), forestBodyPos + new Vector3(4f, 5f, 4f), "forest_body");
        }

        // ------------------------------------------------------------------ guests

        private static void BuildGuestCast(Transform root)
        {
            var cast = root.gameObject.AddComponent<GuestCast>();
            cast.ClearConfig();
            cast.SetAxePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Yanki/ThirdParty/PolyHaven/_Prefabs/wooden_axe.prefab"));

            (string id, string prefab)[] members =
            {
                ("june", "June"), ("danny", "Danny"), ("walt", "Walt"), ("claire", "Claire"), ("benny", "Benny"),
                ("agnes", "Agnes"), ("technician", "Lyle"), ("sheriff", "Sheriff_Ray"), ("officerA", "Officer_A"),
                ("officerB", "Officer_B"), ("eddie", "Eddie"),
                ("bigman", "BigMan"),
                ("marta", "Marta"), ("hank", "Hank"), ("irene", "Irene"), ("owen", "Owen"),
            };
            Transform bodies = Group("Bodies", root);
            foreach ((string id, string prefab) in members)
            {
                GameObject body = PlaceCharacter(prefab, bodies, Vector3.zero, 0f);
                if (body == null)
                {
                    body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    body.transform.SetParent(bodies, false);
                    body.GetComponent<MeshRenderer>().sharedMaterial = matJacket;
                }
                body.name = "Guest_" + id;
                if (body.GetComponent<Collider>() == null)
                {
                    var capsule = body.AddComponent<CapsuleCollider>();
                    capsule.center = new Vector3(0f, 0.9f, 0f);
                    capsule.height = 1.8f;
                    capsule.radius = 0.3f;
                }
                var target = body.AddComponent<TaskTarget>();
                target.Configure("npc_" + id, "Konuş", true);
                AddResidentLife(body, id);
                cast.AddMember(id, body);
                body.SetActive(false);
            }

            GameObject trail = BuildBloodTrail(Group("BloodTrail", root));
            cast.AddMember("blood_trail", trail);
            trail.SetActive(false);

            float corpseYaw = YawTo(forestBodyPos, forestTrailBend) + 200f;
            GameObject corpse = BuildSheriffCorpse(root, forestBodyPos, corpseYaw);
            cast.AddMember("sheriff_corpse", corpse);
            corpse.SetActive(false);

            Transform spots = Group("Spots", root);
            const float gf = GroundFloor;
            cast.AddSpot("door", Spot(spots, "door", new Vector3(EntranceX, gf, -7.0f), 0f));
            cast.AddSpot("door2", Spot(spots, "door2", new Vector3(EntranceX + 0.75f, gf, -7.2f), -15f));
            cast.AddSpot("guest0", Spot(spots, "guest0", new Vector3(-5.8f, gf, -1.0f), -52f), true);
            cast.AddSpot("guest1", Spot(spots, "guest1", new Vector3(-6.3f, gf, -2.5f), -12f), true);
            cast.AddSpot("guest2", Spot(spots, "guest2", new Vector3(-6.8f, gf, -5.25f), 0f), true);
            cast.AddSpot("guest3", Spot(spots, "guest3", new Vector3(-5.9f, gf, -5.25f), 0f), true);
            cast.AddSpot("guest4", Spot(spots, "guest4", new Vector3(-3.4f, gf, -5.3f), 0f), true);
            cast.AddSpot("guest5", Spot(spots, "guest5", new Vector3(3.6f, gf, -4.8f), 200f), true);
            cast.AddSpot("radio_work", Spot(spots, "radio_work", new Vector3(3.85f, gf, 10.15f), 0f));
            // Just inside the radio-room door, turned to the bed: someone watching the player sleep.
            cast.AddSpot("night_watch", Spot(spots, "night_watch", new Vector3(6.4f, gf, 6.75f), -95f));
            AddResidentSpots(cast, spots, gf);
            cast.AddSpot("corridor_body", Spot(spots, "corridor_body", new Vector3(EntranceX, gf + 0.05f, 0.5f), 0f), false, true);
            cast.AddSpot("basement_body", Spot(spots, "basement_body", new Vector3(-3.0f, BasementFloor + 0.05f, 3.75f), 80f), false, true);
            // Leaning against the inside of the wardrobe door, back to it: it falls out into the room.
            cast.AddSpot("wardrobe_body", Spot(spots, "wardrobe_body", new Vector3((WardrobeX0 + WardrobeX1) * 0.5f, gf + 0.05f, WardrobeZ1 - 0.25f), 180f), false, true);
            // On the roof, at the south parapet, looking down at the yard.
            cast.AddSpot("roof_body", Spot(spots, "roof_body", new Vector3(-6.3f, RoofTop + 0.02f, 3.1f), 65f), false, true);
            cast.AddSpot("roof_edge", Spot(spots, "roof_edge", new Vector3(-3.0f, RoofTop, -5.75f), 180f));
            cast.AddSpot("forest_body", Spot(spots, "forest_body", forestBodyPos + Vector3.up * 0.1f, 40f), false, true);
            cast.AddSpot("forest_corpse", Spot(spots, "forest_corpse", forestBodyPos, YawTo(forestBodyPos, forestTrailBend) + 200f));

            Vector3 carEnd = OnGround(new Vector3(-0.5f, 0f, -13.5f));
            Vector3 doorFoot = OnGround(new Vector3(EntranceX, 0f, -11f));
            Vector3 sheriffPos = OnGround(carEnd + new Vector3(2.0f, 0f, 1.0f));
            Vector3 eddiePos = OnGround(carEnd + new Vector3(2.8f, 0f, -0.4f));
            cast.AddSpot("yard_sheriff", Spot(spots, "yard_sheriff", sheriffPos, YawTo(sheriffPos, doorFoot)));
            cast.AddSpot("yard_eddie", Spot(spots, "yard_eddie", eddiePos, YawTo(eddiePos, doorFoot)));
            cast.AddSpot("blood_trail", Spot(spots, "blood_trail", Vector3.zero, 0f));
            EditorUtility.SetDirty(cast);
        }

        private static Transform Spot(Transform parent, string name, Vector3 position, float yaw)
        {
            var t = new GameObject("Spot_" + name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return t;
        }

        private static float YawTo(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        // ------------------------------------------------------------------ deer

        // ------------------------------------------------------------------ yard clues

        /// <summary>
        /// Day one's yard: three places to check, each a task of its own with something you can
        /// actually see from a few metres away (and a thought that says what it means).
        ///  - woodshed: Thomas counted his days on the back boards, then stopped;
        ///  - outhouse: something clawed at the door from outside while he hid in it;
        ///  - tracks: long bare footprints from the outhouse to the gap in the west fence.
        /// </summary>
        private static void BuildYardClues(Transform root)
        {
            Material carved = Decal("M_Decal_Carved", SaveTexture("T_TallyMarks", 256, TallyPixel, true), Color.white, 0.85f);
            Material claws = Decal("M_Decal_Claws", SaveTexture("T_ClawMarks", 256, ClawPixel, true), Color.white, 0.8f);
            Material print = Decal("M_Decal_Footprint", SaveTexture("T_Footprint", 128, FootprintPixel, true), new Color(0.62f, 0.68f, 0.8f), 0.95f);

            // Woodshed: tally marks cut into the back wall, above the stacked logs.
            Transform shed = levelRoot.Find("Yard/WoodArea");
            Quaternion shedRot = Quaternion.Euler(0f, -20f, 0f);
            Vector3 shedPos = OnGround(WoodshedPos);
            Vector3 tallyAt = shedPos + shedRot * new Vector3(-0.55f, 1.32f, -1.012f);
            WallDecal("TallyMarks", shed != null ? shed : root, tallyAt, shedRot * Vector3.forward, 0.95f, 0.46f, carved);
            GameObject shedUse = new GameObject("WoodshedClue");
            shedUse.transform.SetParent(root, false);
            shedUse.transform.SetPositionAndRotation(shedPos + shedRot * new Vector3(-0.55f, 1.1f, -0.7f), shedRot);
            Clue(shedUse, "yard_woodshed", "Odunluğu incele", "day1.clue.woodshed", new Vector3(1.4f, 1.2f, 0.9f));

            // Outhouse: four deep gouges on the outside of the (ajar) door, at chest height.
            Transform hinge = levelRoot.Find("Yard/Outhouse/DoorHinge");
            if (hinge != null)
            {
                Vector3 n = hinge.TransformDirection(Vector3.forward);
                WallDecal("ClawMarks", hinge, hinge.TransformPoint(new Vector3(0.38f, 1.12f, 0.024f)), n, 0.42f, 0.62f, claws);
                WallDecal("ClawMarksLow", hinge, hinge.TransformPoint(new Vector3(0.3f, 0.62f, 0.024f)), n, 0.3f, 0.42f, claws);
                GameObject doorUse = new GameObject("OuthouseClue");
                doorUse.transform.SetParent(root, false);
                doorUse.transform.SetPositionAndRotation(hinge.TransformPoint(new Vector3(0.35f, 0.95f, 0.25f)), hinge.rotation);
                Clue(doorUse, "yard_outhouse", "Kapıyı incele", "day1.clue.outhouse", new Vector3(0.9f, 1.6f, 0.5f));
            }
            else Debug.LogWarning("[Yanki] Outhouse door not found: no claw marks.");

            // Tracks: from the tower's west corner past the outhouse door to the west fence gap.
            Transform tracks = Group("Tracks", root);
            var path = new[] { new Vector3(-9f, 0f, -8f), new Vector3(-12.4f, 0f, -2.8f), new Vector3(-18f, 0f, 4f), new Vector3(-22.2f, 0f, 5.2f), new Vector3(-31f, 0f, 7.5f) };
            int step = 0;
            for (int seg = 0; seg < path.Length - 1; seg++)
            {
                Vector3 a = path[seg], b = path[seg + 1];
                Vector3 dir = (b - a).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                float length = Vector3.Distance(a, b);
                for (float d = seg == 0 ? 0f : 0.4f; d < length; d += 0.82f, step++)
                {
                    float lr = step % 2 == 0 ? 1f : -1f;
                    Vector3 at = a + dir * d + side * (0.13f * lr);
                    float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + lr * 4f;
                    GameObject foot = BloodDecal(tracks, at, 0.23f, yaw, print, null, 1.8f);
                    foot.name = "Footprint";
                    if (lr < 0f) foot.transform.localScale = Vector3.Scale(foot.transform.localScale, new Vector3(-1f, 1f, 1f));
                }
            }
            GameObject trackUse = new GameObject("TrackClue");
            trackUse.transform.SetParent(tracks, false);
            trackUse.transform.position = OnGround(Vector3.Lerp(path[1], path[2], 0.45f)) + Vector3.up * 0.4f;
            Clue(trackUse, "yard_tracks", "İzleri incele", "day1.clue.tracks", new Vector3(2.4f, 0.9f, 2.4f));
        }

        /// <summary>A decal on a vertical surface facing <paramref name="normal"/>, texture up = world up.</summary>
        private static GameObject WallDecal(string name, Transform parent, Vector3 at, Vector3 normal, float width, float height, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at + normal * 0.004f, Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(-90f, 0f, 0f));
            go.transform.localScale = Vector3.one;
            Vector3 world = new Vector3(width, 1f, height);
            Vector3 lossy = parent.lossyScale;
            go.transform.localScale = new Vector3(world.x / Mathf.Max(0.001f, lossy.x), 1f, world.z / Mathf.Max(0.001f, lossy.y));
            go.AddComponent<MeshFilter>().sharedMesh = FlatQuad();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // ---- clue textures (RGB carries the colour; the materials tint with white) ----

        /// <summary>Knife-cut tally marks on weathered boards: four strokes and a slash, four and a half groups.</summary>
        private static Color TallyPixel(int x, int y)
        {
            const float size = 256f;
            float u = x / size, v = y / size;
            float a = 0f;
            int strokes = 23;
            for (int i = 0; i < strokes; i++)
            {
                int group = i / 5, k = i % 5;
                float gx = 0.06f + group * 0.19f;
                float jitter = (Mathf.PerlinNoise(i * 3.1f, 0.7f) - 0.5f) * 0.03f;
                float d;
                if (k < 4)
                {
                    float cx = gx + k * 0.035f + jitter + (v - 0.5f) * 0.04f;
                    float top = 0.82f + jitter, bottom = 0.18f - jitter;
                    // The last stroke stops half way down: he never finished it.
                    if (i == strokes - 1) bottom = 0.55f;
                    d = v > top || v < bottom ? 1f : Mathf.Abs(u - cx);
                }
                else
                {
                    // Diagonal slash across the group.
                    Vector2 p0 = new Vector2(gx - 0.02f, 0.25f), p1 = new Vector2(gx + 0.13f, 0.75f);
                    Vector2 q = new Vector2(u, v) - p0, s = p1 - p0;
                    float t = Mathf.Clamp01(Vector2.Dot(q, s) / s.sqrMagnitude);
                    d = Vector2.Distance(new Vector2(u, v), p0 + s * t);
                }
                float width = 0.0075f * (0.8f + 0.4f * Mathf.PerlinNoise(u * 30f, v * 30f + i));
                a = Mathf.Max(a, Mathf.Clamp01((width - d) * 260f));
            }
            // Fresh cuts show pale wood with a dark, dirty edge.
            float core = Mathf.Clamp01(a * 1.4f - 0.3f);
            Color pale = new Color(0.78f, 0.64f, 0.45f), dark = new Color(0.16f, 0.11f, 0.07f);
            return new Color(Mathf.Lerp(dark.r, pale.r, core), Mathf.Lerp(dark.g, pale.g, core), Mathf.Lerp(dark.b, pale.b, core), a);
        }

        /// <summary>Four long gouges dragged down and slightly sideways, splintered at the ends.</summary>
        private static Color ClawPixel(int x, int y)
        {
            const float size = 256f;
            float u = x / size, v = y / size;
            float a = 0f, depth = 0f;
            for (int i = 0; i < 4; i++)
            {
                float startX = 0.2f + i * 0.17f + (i == 3 ? 0.03f : 0f);
                float t = 1f - v;   // drawn from the top down
                float cx = startX + t * 0.14f + Mathf.Sin(t * 3f + i) * 0.015f;
                float start = 0.06f + i * 0.04f, stop = 0.9f - (i == 0 ? 0.12f : 0f) - (i == 3 ? 0.2f : 0f);
                if (t < start || t > stop) continue;
                float along = Mathf.InverseLerp(start, stop, t);
                // Deep and wide where the claw bit in, thinning as it drags.
                float width = Mathf.Lerp(0.034f, 0.008f, along * along) * (0.8f + 0.4f * Mathf.PerlinNoise(v * 40f, i * 5f));
                float d = Mathf.Abs(u - cx);
                float cover = Mathf.Clamp01((width - d) * 180f);
                if (cover > a)
                {
                    a = cover;
                    depth = 1f - d / Mathf.Max(0.001f, width);
                }
            }
            // Splinters along the rims.
            float splinter = Mathf.PerlinNoise(u * 90f, v * 12f);
            Color raw = new Color(0.82f, 0.68f, 0.5f), deep = new Color(0.22f, 0.14f, 0.09f), rim = new Color(0.36f, 0.26f, 0.18f);
            Color c = depth > 0.55f ? Color.Lerp(raw, deep, (depth - 0.55f) * 1.6f) : Color.Lerp(rim, raw, depth / 0.55f);
            c = Color.Lerp(c, rim, splinter * 0.25f);
            c.a = a;
            return c;
        }

        /// <summary>A long bare footprint pressed into snow: too narrow, toes ending in points.</summary>
        private static Color FootprintPixel(int x, int y)
        {
            const float size = 128f;
            float u = x / size - 0.5f, v = y / size;
            float a = 0f;
            // Heel and sole: a long narrow shape pinched at the arch.
            float width = Mathf.Lerp(0.15f, 0.21f, Mathf.InverseLerp(0.15f, 0.62f, v)) * (1f - 0.35f * Mathf.Exp(-Mathf.Pow((v - 0.4f) / 0.1f, 2f)));
            if (v > 0.06f && v < 0.72f)
            {
                float ends = Mathf.Min(Mathf.InverseLerp(0.06f, 0.16f, v), Mathf.InverseLerp(0.72f, 0.66f, v));
                a = Mathf.Clamp01((width * Mathf.Sqrt(Mathf.Clamp01(ends)) - Mathf.Abs(u + (v - 0.4f) * 0.06f)) * 60f);
            }
            // Five toes, the long ones ending in a claw point.
            for (int i = 0; i < 5; i++)
            {
                float tx = -0.15f + i * 0.075f, ty = 0.8f - Mathf.Abs(i - 1.2f) * 0.025f;
                float r = 0.042f - i * 0.004f;
                float dx = u - tx, dy = (v - ty) * 0.6f;
                a = Mathf.Max(a, Mathf.Clamp01((r - Mathf.Sqrt(dx * dx + dy * dy)) * 120f));
                float clawY = ty + 0.1f;
                if (v > ty && v < clawY)
                {
                    float w = Mathf.Lerp(0.012f, 0f, (v - ty) / (clawY - ty));
                    a = Mathf.Max(a, Mathf.Clamp01((w - Mathf.Abs(u - tx - (v - ty) * 0.1f)) * 200f));
                }
            }
            // Deeper (darker) in the middle of the print.
            float shade = 0.55f + 0.35f * Mathf.Clamp01(Mathf.Abs(u) * 4f) + 0.1f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f);
            return new Color(shade, shade, shade, a);
        }

        private static void Clue(GameObject go, string targetId, string prompt, string remark, Vector3 size)
        {
            foreach (Collider c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x / Mathf.Max(0.01f, go.transform.lossyScale.x), size.y, size.z);
            box.center = Vector3.zero;
            // Only for the reticle (the interaction ray hits triggers): never in the player's way.
            box.isTrigger = true;
            go.AddComponent<TaskTarget>().Configure(targetId, prompt, true, remark);
        }

        // ------------------------------------------------------------------ car

        private static void BuildCarTarget()
        {
            if (carRoot == null) return;
            var use = new GameObject("CarUse");
            use.transform.SetParent(carRoot, false);
            use.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            var box = use.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.size = new Vector3(2.0f, 1.6f, 4.6f);
            use.AddComponent<TaskTarget>().Configure("car", "Arabaya bin", true);
        }

        // ------------------------------------------------------------------ UI

        private static void BuildBinocularOverlay(Transform story)
        {
            Canvas canvas = OverlayCanvas("BinocularCanvas", story, 40);
            var overlay = new GameObject("Overlay", typeof(RectTransform), typeof(CanvasGroup), typeof(RawImage));
            Stretch((RectTransform)overlay.transform, canvas.transform);
            var image = overlay.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.material = SaveMaterial("M_BinocularOverlay", Shader.Find("Yanki/UI/Binoculars"), m => { });
            var group = overlay.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            overlay.SetActive(false);

            if (binocularUseBox != null)
            {
                var view = binocularUseBox.AddComponent<BinocularView>();
                view.Configure(group, binocularProp);
                EditorUtility.SetDirty(view);
            }
        }

        private static void BuildEndingScreen(Transform story)
        {
            Canvas canvas = OverlayCanvas("EndingCanvas", story, 90);
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            Stretch((RectTransform)panel.transform, canvas.transform);
            panel.GetComponent<Image>().color = Color.black;
            var group = panel.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            TMP_Text title = Label("Title", panel.transform, "SemiBold", 76f, new Vector2(0.5f, 0.78f), new Vector2(1200f, 120f));
            TMP_Text body = Label("Body", panel.transform, "Italic", 30f, new Vector2(0.5f, 0.47f), new Vector2(1300f, 460f));
            TMP_Text hint = Label("Hint", panel.transform, "Regular", 22f, new Vector2(0.5f, 0.08f), new Vector2(800f, 50f));
            title.characterSpacing = 18f;
            hint.color = new Color(0.7f, 0.68f, 0.64f);

            var screen = canvas.gameObject.AddComponent<EndingScreen>();
            screen.Configure(group, title, body, hint);
            EditorUtility.SetDirty(screen);
        }

        /// <summary>Beacons for ids without a target of their own, and the stuck-player pointer UI.</summary>
        private static void BuildTaskPointer(Transform story)
        {
            if (entranceDoor != null) Beacon(story, "entrance", entranceDoor.transform.Find("Hinge") != null
                ? entranceDoor.transform.Find("Hinge").position + Vector3.up * 1.1f : entranceDoor.transform.position);
            if (binocularUseBox != null) Beacon(story, "deer", binocularUseBox.transform.position);

            Canvas canvas = OverlayCanvas("TaskPointerCanvas", story, 30);
            var marker = new GameObject("Marker", typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)marker.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(40f, 40f);
            var group = marker.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var diamond = new GameObject("Diamond", typeof(RectTransform), typeof(Image));
            var dRect = (RectTransform)diamond.transform;
            dRect.SetParent(rect, false);
            dRect.sizeDelta = new Vector2(16f, 16f);
            dRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            diamond.GetComponent<Image>().color = new Color(0.92f, 0.9f, 0.82f, 0.85f);
            diamond.GetComponent<Image>().raycastTarget = false;

            var arrow = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            var aRect = (RectTransform)arrow.transform;
            aRect.SetParent(rect, false);
            aRect.sizeDelta = new Vector2(6f, 26f);
            aRect.pivot = new Vector2(0.5f, -0.6f);
            arrow.GetComponent<Image>().color = new Color(0.92f, 0.9f, 0.82f, 0.85f);
            arrow.GetComponent<Image>().raycastTarget = false;
            arrow.SetActive(false);

            TMP_Text label = Label("Distance", rect, "Regular", 22f, new Vector2(0.5f, 0.5f), new Vector2(160f, 30f));
            ((RectTransform)label.transform).anchoredPosition = new Vector2(0f, -30f);
            label.color = new Color(0.9f, 0.88f, 0.84f, 0.9f);

            var pointer = canvas.gameObject.AddComponent<TaskPointer>();
            pointer.Configure(rect, aRect, label, group);
            EditorUtility.SetDirty(pointer);
        }

        private static void Beacon(Transform parent, string id, Vector3 position)
        {
            var go = new GameObject("Beacon_" + id);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.AddComponent<TaskBeacon>().Configure(id);
        }

        private static Canvas OverlayCanvas(string name, Transform parent, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static void Stretch(RectTransform rect, Transform parent)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static TMP_Text Label(string name, Transform parent, string weight, float size, Vector2 anchor, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = box;
            var text = go.GetComponent<TextMeshProUGUI>();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GeneratedFolder + "/Fonts/Spectral-" + weight + " SDF.asset");
            if (font != null) text.font = font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.9f, 0.88f, 0.84f);
            text.raycastTarget = false;
            text.text = string.Empty;
            return text;
        }
    }
}
