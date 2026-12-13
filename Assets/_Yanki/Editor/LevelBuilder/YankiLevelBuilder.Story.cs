using UnityEditor;
using UnityEngine;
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
            BuildDeer(Group("Deer", story));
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
            Upsert(library, "answer_door", "Kapıya bak", TaskCompletion.Interact, "entrance", 1, 5f, false);
            Upsert(library, "fix_generator", "Bodrumdaki jeneratörü onar", TaskCompletion.Interact, "generator", 1, 30f, false);
            Upsert(library, "check_fuseroom", "Sigorta odasını kontrol et", TaskCompletion.Interact, "fusebox", 1, 10f, false);
            Upsert(library, "fix_fuses", "Sigortaları değiştir", TaskCompletion.Interact, "fusebox", 1, 20f, false);
            Upsert(library, "find_deer", "Nöbet kulesinden dürbünle geyiği bul", TaskCompletion.Interact, "deer", 1, 15f, false);
            Upsert(library, "collect_wood", "Odunluktan odun getir", TaskCompletion.Interact, "woodpile", 3, 30f, true);
            Upsert(library, "light_stove", "Misafirhanedeki sobayı yak", TaskCompletion.Interact, "stove", 1, 10f, false);
            Upsert(library, "go_yard", "Avluya çık", TaskCompletion.EnterZone, "yard", 1, 5f, true);
            Upsert(library, "follow_blood", "Kan izini takip et", TaskCompletion.EnterZone, "forest_body", 1, 10f, true);
            Upsert(library, "run_to_tower", "Kuleye koş!", TaskCompletion.EnterZone, "tower_inside", 1, 0f, true);
            Upsert(library, "call_help", "Telsizle yardım çağır", TaskCompletion.Interact, "radio", 1, 10f, false);
            Upsert(library, "search_tower", "Kuleyi ara", TaskCompletion.EnterZone, "corridor", 1, 10f, false);
            Upsert(library, "meet_relief", "Gelenleri avluda karşıla", TaskCompletion.EnterZone, "yard_car", 1, 5f, true);
            Upsert(library, "get_in_car", "Arabaya bin", TaskCompletion.Interact, "car", 1, 0f, true);
            Upsert(library, "inspect_yard", "Avluyu incele", TaskCompletion.Interact, "yard_clue", 3, 20f, true);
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
                { "inspect_yard", "Avluda üç iz var: odunluğun yanındaki eldiven, kardaki ayak izleri, tuvaletin yanındaki tırmalanmış tahta." },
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

            (string id, string prefab)[] members =
            {
                ("june", "June"), ("danny", "Danny"), ("walt", "Walt"), ("claire", "Claire"), ("benny", "Benny"),
                ("agnes", "Agnes"), ("technician", "Lyle"), ("sheriff", "Sheriff_Ray"), ("officerA", "Officer_A"),
                ("officerB", "Officer_B"), ("eddie", "Eddie"),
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
            cast.AddSpot("guest0", Spot(spots, "guest0", new Vector3(-5.8f, gf, -1.0f), -110f), true);
            cast.AddSpot("guest1", Spot(spots, "guest1", new Vector3(-6.3f, gf, -2.5f), -60f), true);
            cast.AddSpot("guest2", Spot(spots, "guest2", new Vector3(-6.8f, gf, -5.25f), 0f), true);
            cast.AddSpot("guest3", Spot(spots, "guest3", new Vector3(-5.9f, gf, -5.25f), 0f), true);
            cast.AddSpot("guest4", Spot(spots, "guest4", new Vector3(-2.1f, gf, -3.85f), 0f), true);
            cast.AddSpot("guest5", Spot(spots, "guest5", new Vector3(3.6f, gf, -4.8f), 200f), true);
            cast.AddSpot("radio_work", Spot(spots, "radio_work", new Vector3(4.2f, gf, 10.0f), 0f));
            cast.AddSpot("corridor_body", Spot(spots, "corridor_body", new Vector3(EntranceX, gf + 0.05f, 0.5f), 0f), false, true);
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

        private static void BuildYardClues(Transform root)
        {
            // A torn work glove by the woodshed.
            Vector3 g = OnGround(WoodshedPos + new Vector3(-1.9f, 0f, -1.6f));
            GameObject glove = Box("Glove", root, g + new Vector3(-0.12f, 0f, -0.07f), g + new Vector3(0.12f, 0.05f, 0.07f), matJacket, false);
            glove.transform.RotateAround(g, Vector3.up, 25f);
            Clue(glove, "Eldiveni incele", "day1.clue.glove", new Vector3(0.9f, 0.6f, 0.9f));

            // Bare footprints going from the yard into the trees.
            Transform tracks = Group("Tracks", root);
            Vector3 a = new Vector3(-6f, 0f, -16f), b = new Vector3(-14f, 0f, -24f);
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = OnGround(Vector3.Lerp(a, b, i / 13f) + new Vector3((i % 2 == 0 ? 0.14f : -0.14f), 0f, 0f));
                GameObject print = Box("Print", tracks, p + new Vector3(-0.06f, 0.003f, -0.13f), p + new Vector3(0.06f, 0.012f, 0.13f), matRubber, false);
                print.transform.RotateAround(p, Vector3.up, -45f);
            }
            GameObject trackUse = new GameObject("TrackUse");
            trackUse.transform.SetParent(tracks, false);
            trackUse.transform.position = OnGround(Vector3.Lerp(a, b, 0.25f)) + Vector3.up * 0.3f;
            Clue(trackUse, "İzleri incele", "day1.clue.tracks", new Vector3(2.2f, 0.8f, 2.2f));

            // Scratches on a plank leaning by the outhouse.
            Vector3 o = OnGround(OuthousePos + new Vector3(1.6f, 0f, -1.4f));
            GameObject plank = Box("ScratchedPlank", root, o + new Vector3(-0.15f, 0f, -0.03f), o + new Vector3(0.15f, 1.4f, 0.03f), matWoodOutdoor, false);
            plank.transform.RotateAround(o, Vector3.right, -12f);
            for (int i = 0; i < 4; i++)
                Box("Scratch", plank.transform, o + new Vector3(-0.1f + i * 0.05f, 0.6f, -0.04f), o + new Vector3(-0.09f + i * 0.05f, 1.1f, -0.03f), matRubber, false);
            Clue(plank, "Tahtayı incele", "day1.clue.outhouse", new Vector3(0.8f, 1.6f, 0.6f));
        }

        private static void Clue(GameObject go, string prompt, string remark, Vector3 size)
        {
            foreach (Collider c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x / Mathf.Max(0.01f, go.transform.lossyScale.x), size.y, size.z);
            box.center = Vector3.zero;
            go.AddComponent<TaskTarget>().Configure("yard_clue", prompt, true, remark);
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
                view.Configure(group);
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
