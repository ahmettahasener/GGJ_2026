using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Radio-room dressing: a kitchen corner by the door (counter, sink with a working tap, a
    /// two-ring cooktop with a pot, dirty plates, a fridge that opens on a light and some clues, a
    /// microwave), the kitchen radio, the nightstand with its alarm clock, books, a candle, a
    /// newspaper and a large painting over the bed.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private static readonly Color Enamel = new Color(0.86f, 0.84f, 0.78f);

        private static void BuildKitchenCorner(Transform root)
        {
            Transform k = Group("Kitchen", root);
            float gf = GroundFloor;
            Material enamel = Lit("M_Enamel", Enamel, texGrime, 1f, 0f);
            Material mold = Lit("M_Mold", new Color(0.32f, 0.38f, 0.2f), texNoise, 3f, 0f);
            Material steel = matChrome;

            // Counter along the south wall, between the nightstand and the door (x 4.85..5.95).
            const float cx0 = 4.85f, cx1 = 5.95f, cz0 = 6.12f, cz1 = 6.72f, top = 0.9f;
            Unseen(Box("CounterBase", k, new Vector3(cx0, gf, cz0), new Vector3(cx1, gf + top, cz1), matWoodDark));
            Model("kitchen", k, new Vector3((cx0 + cx1) * 0.5f, gf, (cz0 + cz1) * 0.5f));

            // Sink (sunk into the top) with a tap that runs.
            const float sx0 = 4.95f, sx1 = 5.35f;
            Vector3 tapBase = new Vector3((sx0 + sx1) * 0.5f, gf + top, cz0 + 0.06f);
            GameObject tapKnob = Model("tapknob", k, tapBase + new Vector3(-0.07f, 0.052f, 0f), 0f, true);
            GameObject stream = Cylinder("WaterStream", k, tapBase + new Vector3(0f, -0.16f, 0.14f), 0.006f, 0.36f, 6, matGlassClear, Quaternion.identity);
            stream.SetActive(false);
            tapKnob.AddComponent<SwitchableProp>().Configure("Musluğu aç", "Musluğu kapat", new[] { stream }, null, null, Vector3.zero,
                ChoreSource(tapKnob, 8f), SwitchableProp.Hum.Water);
            // Dirty plates and a mug in the sink.
            for (int i = 0; i < 3; i++)
                Model("plate", k, new Vector3(5.12f + i * 0.015f, gf + top - 0.165f + i * 0.014f, 6.43f), i * 40f).transform.Rotate(5f * i, 0f, 3f);
            Model("mug_red", k, new Vector3(5.27f, gf + top - 0.165f, 6.31f), 120f);

            // Two-ring cooktop, a knob for each ring, an empty pot.
            for (int i = 0; i < 2; i++)
            {
                float rx = 5.56f + i * 0.23f;
                GameObject ringGlow = Cylinder("RingGlow", k, new Vector3(rx, gf + top + 0.04f, 6.42f), 0.075f, 0.004f, 12, matStoveGlow, Quaternion.identity);
                ringGlow.SetActive(false);
                Light ringLight = PointLight("RingLight", k, new Vector3(rx, gf + top + 0.1f, 6.42f), new Color(1f, 0.35f, 0.1f), 0.25f, 0.8f);
                ringLight.enabled = false;
                GameObject knob = Model("hobknob", k, new Vector3(rx, gf + top - 0.09f, cz1), 0f, true);
                knob.AddComponent<SwitchableProp>().Configure("Ocağı yak", "Ocağı kapat", new[] { ringGlow }, new[] { ringLight }, null, Vector3.zero,
                    ChoreSource(knob, 6f), SwitchableProp.Hum.Burner);
            }
            Model("pot", k, new Vector3(5.56f, gf + top + 0.05f, 6.42f), 150f);
            Model("kettle", k, new Vector3(5.79f, gf + top + 0.05f, 6.42f), 215f);
            Model("cans", k, new Vector3(4.9f, gf + 2.075f, 6.27f), 20f);

            BuildFridge(k, enamel, mold);
        }

        private static void BuildFridge(Transform k, Material enamel, Material mold)
        {
            float gf = GroundFloor;
            const float fx0 = 7.15f, fx1 = 7.85f, fz0 = 6.15f, fz1 = 6.82f, h = 1.55f, wall = 0.04f;
            // Collision walls, open at the front: the clues inside can be aimed at. The look is modelled.
            Transform carcass = Group("FridgeCarcass", k);
            Box("FridgeBack", carcass, new Vector3(fx1 - wall, gf, fz0), new Vector3(fx1, gf + h, fz1), enamel);
            Box("FridgeSideS", carcass, new Vector3(fx0, gf, fz0), new Vector3(fx1, gf + h, fz0 + wall), enamel);
            Box("FridgeSideN", carcass, new Vector3(fx0, gf, fz1 - wall), new Vector3(fx1, gf + h, fz1), enamel);
            Box("FridgeTop", carcass, new Vector3(fx0, gf + h - wall, fz0), new Vector3(fx1, gf + h, fz1), enamel);
            Box("FridgeBottom", carcass, new Vector3(fx0, gf, fz0), new Vector3(fx1, gf + 0.12f, fz1), enamel);
            Unseen(carcass.gameObject);
            GameObject model = Model("fridge", k, new Vector3((fx0 + fx1) * 0.5f, gf, (fz0 + fz1) * 0.5f), -90f);
            // Door hinged on the north edge, swinging out into the room (clear of the room door).
            Transform hinge = Part(model, "FridgeDoor");

            Light inner = PointLight("FridgeLight", k, new Vector3(fx0 + 0.3f, gf + h - 0.15f, (fz0 + fz1) * 0.5f), new Color(0.85f, 0.95f, 1f), 0.6f, 1.6f);
            inner.enabled = false;

            // Contents: beer bottles, milk gone off, a moldy dish, and the clues.
            for (int i = 0; i < 4; i++)
                Model("bottle", k, new Vector3(fx0 + 0.16f + i * 0.085f, gf + 0.455f, fz0 + 0.13f), 250f + i * 25f);
            Model("jug", k, new Vector3(fx0 + 0.2f, gf + 0.785f, (fz0 + fz1) * 0.5f), 200f);
            Box("MilkCarton", k, new Vector3(fx0 + 0.1f, gf + 0.79f, fz1 - 0.2f), new Vector3(fx0 + 0.18f, gf + 1.0f, fz1 - 0.12f), matPaper);
            Cylinder("MoldyDish", k, new Vector3(fx0 + 0.35f, gf + 0.79f, fz0 + 0.25f), 0.11f, 0.05f, 10, enamel, Quaternion.identity);
            Cylinder("Mold", k, new Vector3(fx0 + 0.35f, gf + 0.84f, fz0 + 0.25f), 0.095f, 0.012f, 10, mold, Quaternion.identity);
            Box("Cheese", k, new Vector3(fx0 + 0.15f, gf + 1.12f, fz0 + 0.2f), new Vector3(fx0 + 0.27f, gf + 1.18f, fz0 + 0.3f), mold);

            // Clue: Thomas's label on a jar, and a folded note hidden behind the milk.
            Note(k, "Note_Fridge", new Vector3(fx0 + 0.32f, gf + 1.125f, (fz0 + fz1) * 0.5f + 0.08f), 90f, new Vector2(0.12f, 0.16f),
                "Buzdolabındaki not",
                "Sütün arkasına katlanıp sıkıştırılmış. Kâğıt buz gibi.",
                "Buraya kimse bakmaz diye yazıyorum.\n\nDün gece buzdolabını açık bulduk. Işığı yanıyordu. İçindeki her şey yenmişti — ama kapları kimse açmamıştı.\n\nMargaret'in sesi yine telsizde. Ona hiç bu kanalı söylemedim.\n\n— T.");
            Note(k, "Note_Groceries", new Vector3(fx0 + 0.35f, gf + 0.465f, fz1 - 0.15f), 90f, new Vector2(0.09f, 0.12f),
                "Alışveriş listesi",
                "Kenarında kurumuş kahverengi bir leke var.",
                "Kahve\nFasulye konservesi x6\nPil (büyük)\nKibrit\nTUZ — çok\n\n(Tuz neden? Hatırlamıyorum yazdığımı.)");

            AudioSource hum = ChoreSource(hinge.gameObject, 6f);
            var fridgeDoor = hinge.gameObject;
            fridgeDoor.AddComponent<BoxCollider>();
            fridgeDoor.AddComponent<SwitchableProp>().Configure("Buzdolabını aç", "Buzdolabını kapat", null, new[] { inner }, hinge,
                new Vector3(0f, 100f, 0f), hum, SwitchableProp.Hum.Fridge);

            // Microwave on top of the fridge: runs, lights up, dings, stops.
            float mt = gf + h;
            GameObject micro = Model("microwave", k, new Vector3((fx0 + fx1) * 0.5f, mt, (fz0 + fz1) * 0.5f), -90f, true);
            micro.name = "Microwave";
            Light microLight = PointLight("MicroLight", k, new Vector3(fx0 + 0.25f, mt + 0.15f, (fz0 + fz1) * 0.5f), new Color(1f, 0.9f, 0.6f), 0.3f, 0.8f);
            microLight.enabled = false;
            micro.AddComponent<SwitchableProp>().Configure("Mikrodalgayı çalıştır", "Mikrodalgayı durdur", null, new[] { microLight }, null, Vector3.zero,
                ChoreSource(micro, 8f), SwitchableProp.Hum.Microwave, 8f);
        }

        /// <summary>Nightstand by the head of the bed: alarm clock, notebook, a glass and a bottle of water.</summary>
        private static void BuildNightstand(Transform root)
        {
            Transform n = Group("Nightstand", root);
            float gf = GroundFloor;
            const float x0 = 4.25f, x1 = 4.7f, z0 = 6.15f, z1 = 6.58f, h = 0.55f;
            Model("nightstand", n, new Vector3((x0 + x1) * 0.5f, gf, (z0 + z1) * 0.5f), 0f, true);
            float top = gf + h;

            // Twin-bell alarm clock.
            var clock = new GameObject("AlarmClock");
            clock.transform.SetParent(n, false);
            clock.transform.SetPositionAndRotation(new Vector3(4.38f, top, 6.42f), Quaternion.Euler(0f, -30f, 0f));
            Model("alarm_clock", clock.transform, clock.transform.position, -30f);
            var alarmSource = clock.AddComponent<AudioSource>();
            alarmSource.playOnAwake = false;
            alarmSource.spatialBlend = 0.6f;
            alarmSource.minDistance = 2f;
            alarmSource.maxDistance = 14f;
            clock.AddComponent<AlarmClock>();

            Effectless(n, "Notebook", new Vector3(4.55f, top, 6.3f), new Vector3(0.14f, 0.02f, 0.2f), matFabricRed, 12f);
            Note(n, "Note_Nightstand", new Vector3(4.55f, top + 0.021f, 6.3f), 192f, new Vector2(0.12f, 0.17f),
                "Komodindeki defter",
                "Önceki operatörün uyku defteri. Her sayfada aynı saat.",
                "03:12 — uyandım\n03:12 — uyandım\n03:12 — kapı\n03:12 — uyandım\n03:12 — yatağın yanında biri\n\nArtık saati kurmuyorum. O kuruyor.");
            Model("glass", n, new Vector3(4.62f, top, 6.5f));
            Model("glass_jug", n, new Vector3(4.63f, top, 6.2f), 160f).transform.localScale = Vector3.one * 0.9f;
        }

        private static GameObject Effectless(Transform parent, string name, Vector3 floorCentre, Vector3 size, Material mat, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(floorCentre, Quaternion.Euler(0f, yaw, 0f));
            LBox("Body", go.transform, new Vector3(-size.x * 0.5f, 0f, -size.z * 0.5f), new Vector3(size.x * 0.5f, size.y, size.z * 0.5f), mat);
            return go;
        }

        /// <summary>The kitchen radio on the filing cabinet: wooden case, cloth grille, a dial that lights up.</summary>
        private static void BuildKitchenRadio(Transform root)
        {
            Transform r = Group("KitchenRadio", root);
            float y = GroundFloor + 1.35f;
            var set = new GameObject("RadioSet");
            set.transform.SetParent(r, false);
            set.transform.SetPositionAndRotation(new Vector3(2.4f, y, 10.95f), Quaternion.Euler(0f, 90f, 0f));
            Model("table_radio", set.transform, set.transform.position, 90f);
            LBox("Dial", set.transform, new Vector3(0.078f, 0.108f, 0.105f), new Vector3(0.138f, 0.112f, 0.107f), matBulb);
            var col = set.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.11f, 0f);
            col.size = new Vector3(0.4f, 0.22f, 0.2f);
            var source = set.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 16f;
            Light dial = PointLight("DialLight", set.transform, set.transform.TransformPoint(new Vector3(0.11f, 0.13f, 0.2f)), new Color(1f, 0.75f, 0.4f), 0.25f, 1f);
            dial.enabled = false;
            set.AddComponent<RadioSet>().Configure(dial);
        }

        /// <summary>Books with titled covers, a candle, the newspaper and a large painting.</summary>
        private static void BuildRoomDressing(Transform root)
        {
            Transform d = Group("Dressing", root);
            float gf = GroundFloor;
            // Books on the work desk and the cabinet: each one can be picked up and read.
            Book(d, "Book_Hunting", new Vector3(7.7f, gf + 0.76f, 7.55f), 80f, new Color(0.35f, 0.18f, 0.12f),
                "Kuzey Ormanlarında Av", "Yıpranmış bir av rehberi. Bir sayfanın köşesi kıvrılmış.",
                "\"...iz sürerken asla arkana bakmadan ilerleme. Kurt seni önden değil, yandan izler.\"\n\nKenarda kurşun kalemle: Kurt değil.");
            Book(d, "Book_Fishing", new Vector3(7.7f, gf + 0.79f, 7.55f), 95f, new Color(0.15f, 0.28f, 0.35f),
                "Liard'da Balıkçılık", "Su lekeli bir balıkçılık kitabı.",
                "Buz üstünde balık tutmak için deliği her gün aynı yerde aç. Buz, açtığın yeri hatırlar.");
            Book(d, "Book_Radio", new Vector3(2.4f, gf + 1.95f, 10.3f), 0f, new Color(0.2f, 0.22f, 0.2f),
                "Telsiz Operatörü El Kitabı", "Devlet basımı, 1971.",
                "Madde 14: Operatör, kimliği doğrulanmamış hiçbir istasyona konum bildirmez.\n\n(Biri bu maddeyi kırmızıyla üç kez çizmiş.)");

            // Candle in a saucer on the work desk, with a small living flame light.
            Model("plate", d, new Vector3(7.6f, gf + 0.76f, 8.85f)).transform.localScale = Vector3.one * 0.7f;
            Cylinder("Candle", d, new Vector3(7.6f, gf + 0.77f, 8.85f), 0.02f, 0.12f, 10, matPaper, Quaternion.identity);
            Light flame = PointLight("CandleFlame", d, new Vector3(7.6f, gf + 0.92f, 8.85f), new Color(1f, 0.6f, 0.25f), 0.35f, 2.2f);
            flame.gameObject.AddComponent<Yanki.Atmosphere.LightFlicker>();

            // A large painting over the bed: a dark lake and the tree line under a low sky.
            Texture2D picture = SaveTexture("T_Painting_Lake", 256, PaintingPixel, false);
            Material paint = SaveMaterial("M_Painting_Lake", Shader.Find("Yanki/PropLit"), m =>
            {
                m.SetTexture("_BaseMap", picture);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_SnowAmount", 0f);
                m.SetFloat("_Roughness", 0.9f);
            });
            const float px0 = 2.45f, px1 = 3.95f, py0 = 1.25f, py1 = 2.2f, pz = 6.135f;
            Box("PaintingFrame", d, new Vector3(px0 - 0.06f, gf + py0 - 0.06f, pz), new Vector3(px1 + 0.06f, gf + py1 + 0.06f, pz + 0.035f), matWoodDark, false);
            // A plain quad: a ProBuilder box with its mesh swapped turned back into the box on reload.
            GameObject canvas = GameObject.CreatePrimitive(PrimitiveType.Quad);
            canvas.name = "PaintingCanvas";
            Object.DestroyImmediate(canvas.GetComponent<Collider>());
            canvas.transform.SetParent(d, false);
            canvas.transform.SetPositionAndRotation(new Vector3((px0 + px1) * 0.5f, gf + (py0 + py1) * 0.5f, pz + 0.04f), Quaternion.Euler(0f, 180f, 0f));
            canvas.transform.localScale = new Vector3(px1 - px0, py1 - py0, 1f);
            canvas.GetComponent<MeshRenderer>().sharedMaterial = paint;
        }

        /// <summary>A small hardback lying flat, with its title printed on the cover; inspectable.</summary>
        private static void Book(Transform parent, string name, Vector3 at, float yaw, Color cover, string title, string description, string text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Material coverMat = Lit("M_" + name, cover, texFabric, 4f, 0f);
            LBox("Cover", go.transform, new Vector3(-0.08f, 0f, -0.11f), new Vector3(0.08f, 0.03f, 0.11f), coverMat);
            LBox("Pages", go.transform, new Vector3(-0.075f, 0.003f, -0.105f), new Vector3(0.082f, 0.027f, 0.105f), matPaper);
            TextMeshPro label = Handwriting(go.transform, title, new Vector2(0.15f, 0.12f), 0.031f, "SemiBold");
            label.color = new Color(0.9f, 0.82f, 0.55f);
            label.alignment = TextAlignmentOptions.Center;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.015f, 0f);
            box.size = new Vector3(0.16f, 0.04f, 0.22f);
            go.AddComponent<InspectableItem>().Configure(title, description, text, FlatPresent, 0.36f);
        }

        /// <summary>Dark oil-painted lake: low grey sky, a band of black spruce, a still lake reflecting it.</summary>
        private static Color PaintingPixel(int x, int y)
        {
            float u = x / 256f, v = y / 256f;
            float n = Fbm(x, y, 256, 4, 6);
            float treeTop = 0.55f + 0.12f * Mathf.Abs(Mathf.Sin(u * 61f)) * Mathf.Abs(Mathf.Sin(u * 23f + 1f)) + (n - 0.5f) * 0.04f;
            Color sky = Color.Lerp(new Color(0.42f, 0.44f, 0.46f), new Color(0.25f, 0.27f, 0.3f), v);
            Color trees = new Color(0.07f, 0.09f, 0.08f);
            Color lake = Color.Lerp(new Color(0.12f, 0.15f, 0.17f), new Color(0.2f, 0.23f, 0.25f), (0.38f - v) * 2.5f);
            Color c = v > treeTop ? sky : v > 0.4f ? trees : lake;
            // A single pale figure standing at the edge of the trees, very small.
            if (Mathf.Abs(u - 0.68f) < 0.006f && v > 0.4f && v < 0.47f) c = new Color(0.55f, 0.55f, 0.52f);
            return c * (1.35f + n * 0.5f);
        }
    }
}
