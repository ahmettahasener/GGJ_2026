using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using Yanki.Atmosphere;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Inspectable story items: the viewer UI, handwritten notes whose text is on the paper itself,
    /// photos rendered from the level at build time (aged on the CPU) and personal effects of the
    /// missing operator Thomas Avery.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private static readonly Vector3 FlatPresent = new Vector3(-90f, 0f, 0f);
        private static readonly Vector3 ObjectPresent = new Vector3(15f, 180f, 0f);
        private static readonly Color Ink = new Color(0.1f, 0.12f, 0.24f);

        private static void BuildInspection(Transform story)
        {
            Transform items = Group("Inspectables", story);
            BuildInspectionViewer(story);
            BuildNotes(items);
            BuildPhotos(items);
            BuildPersonalEffects(items);
        }

        // ------------------------------------------------------------------ viewer

        private static void BuildInspectionViewer(Transform story)
        {
            Canvas canvas = OverlayCanvas("InspectionCanvas", story, 35);
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup));
            Stretch((RectTransform)panel.transform, canvas.transform);
            var group = panel.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            // Soft dark bands behind the text, top and bottom; the 3D dim plane does the rest.
            TMP_Text title = Label("Title", panel.transform, "SemiBold", 40f, new Vector2(0.5f, 0.9f), new Vector2(1400f, 60f));
            TMP_Text description = Label("Description", panel.transform, "Italic", 27f, new Vector2(0.5f, 0.84f), new Vector2(1300f, 80f));
            TMP_Text transcript = Label("Transcript", panel.transform, "Regular", 26f, new Vector2(0.8f, 0.48f), new Vector2(560f, 640f));
            transcript.alignment = TextAlignmentOptions.TopLeft;
            transcript.color = new Color(0.92f, 0.9f, 0.84f);
            TMP_Text help = Label("Help", panel.transform, "Regular", 20f, new Vector2(0.5f, 0.05f), new Vector2(1400f, 40f));
            help.text = "Sol tık + sürükle: çevir   ·   Tekerlek: yaklaştır   ·   E / Sağ tık: bırak";
            help.color = new Color(0.75f, 0.73f, 0.68f);

            var lightGo = new GameObject("InspectLight");
            lightGo.transform.SetParent(story, false);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 2.5f;
            light.color = new Color(1f, 0.93f, 0.82f);
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var viewer = canvas.gameObject.AddComponent<InspectionViewer>();
            viewer.Configure(group, title, description, transcript, light);
            EditorUtility.SetDirty(viewer);
        }

        // ------------------------------------------------------------------ notes

        private static void BuildNotes(Transform items)
        {
            float desk = GroundFloor + 0.76f;
            // Thomas's work desk in the radio room (x 7.1..7.86, z 7.4..9.0); the reader sits west of it.
            Note(items, "Note_Diary", new Vector3(7.42f, desk, 8.55f), 95f, new Vector2(0.15f, 0.21f),
                "Thomas'ın günlüğünden bir sayfa",
                "Kâğıt nemden kabarmış. Son satırlar aceleyle yazılmış.",
                "29 Ekim '86\n\nTelsizde yine o boşluk. Kanal 4'ü dinlerken biri nefes alıyordu. Oda buz gibiydi ama camda buğu yoktu.\n\nŞerif Ray'e anlattım, güldü: \"Kule adamı yapar bunu, Tom.\"\n\nBu gece kapıyı kilitliyorum. Kim çalarsa çalsın.\n\n— T.A.",
                "notes");
            Note(items, "Note_RadioLog", new Vector3(7.45f, desk, 7.65f), 84f, new Vector2(0.16f, 0.22f),
                "Telsiz kayıt defteri",
                "Röle 7'nin gece kayıtları. Son satırın mürekkebi dağılmış.",
                "TELSİZ KAYDI — RÖLE 7\n\n02:40  Kanal 2 — parazit\n03:05  Kanal 4 — kadın sesi: \"Tom, aç kapıyı\"\n03:12  Kanal 4 — KENDİ SESİM.\n            Ben konuşmuyordum.\n03:13  Telsizi kapattım.\n            Hâlâ duyuyorum.",
                "notes");
            // House rules on the guest-room table, for whoever shelters here.
            Note(items, "Note_Rules", new Vector3(-1.95f, desk, -2.45f), 170f, new Vector2(0.15f, 0.21f),
                "Kulede kalanlar için",
                "Daktiloyla yazılmış, altına elle eklemeler yapılmış.",
                "KULEDE KALANLAR İÇİN\n\n1. Gece kapıyı tanımadığın kimseye açma.\n2. Telsizde adını ve kimin nerede olduğunu söyleme. DİNLİYOR.\n3. Soğukta nefesine bak. Buhar çıkmıyorsa o insan değil.\n4. Kimseyle yalnız kalma.\n5. Seni çağıran sesin peşinden ormana girme.");
            // Maintenance note on the generator plinth.
            Note(items, "Note_Generator", new Vector3(-6.4f, BasementFloor + 0.122f, 2.85f), -80f, new Vector2(0.14f, 0.19f),
                "Bakım notu",
                "Yağlı parmak izleriyle kaplı bir kâğıt.",
                "JENERATÖR — 2 Kasım\n\nYakıt hortumu yine gevşemiş. Ben gevşetmedim.\n\nSigortalar her gece aynı saatte atıyor: 03:12.\n\nYedek sigortalar sigorta odasındaki dolapta.");

            // Thomas's later pages, found one by one over the days (the day scripts uncover them):
            // what came in, what came to the window, and what he wrote at the end.
            DiaryPage(items, "Note_Diary_Day3", OnTopOf("drawer_cabinet", new Vector3(-7.55f, GroundFloor, 1.35f), new Vector3(0f, 0f, 0.05f)), 75f,
                "Thomas'ın günlüğünden yırtılmış bir sayfa",
                "Çekmecenin üstünde, katlanmış. Biri buraya bırakmış.",
                "3 Kasım '86\n\nBir yolcu geldi. Avcı. Adı Pete. Telsizde adını söylemişti, kapıda tekrar söyledi. İçeri aldım.\n\nGece uyurken nefesini dinledim.\nNefes almıyordu.\n\nSabah yatağı soğuktu. Hiç yatılmamış gibi.\nKapı içeriden kilitliydi.\n\n— T.A.",
                "note.diary2");
            DiaryPage(items, "Note_Diary_Day5", new Vector3(-5.9f, BasementFloor + 0.122f, 2.55f), -95f,
                "Thomas'ın günlüğünden bir sayfa",
                "Jeneratörün dibinde, yağa bulanmış.",
                "7 Kasım '86\n\nMargaret dün gece camın dışındaydı.\nMavi hırkası. Elinde çay bardağı.\n\nSaçları yanlış taraftan ayrılmıştı.\n\nAçmadım. Bütün gece camın önünde durdu, bana gülümsedi. Hiç üşümedi.\n\nKasabadakiler ona bir ad veriyor. Yazmayacağım. Adını yazarsan gelir.",
                "note.diary3");
            DiaryPage(items, "Note_Diary_Day7", new Vector3(7.6f, GroundFloor + 0.76f, 8.15f), 120f,
                "Thomas'ın son sayfası",
                "Masanın arkasına düşmüş. Mürekkep yer yer sıçramış.",
                "Kapıyı aç Tom. Kapıyı aç Tom. Kapıyı aç Tom.\n\nBunu ben yazmadım.\nAma benim el yazım.\n\nYirmi üçüncü gün. Margaret ormanda bekliyor. Gidiyorum.\n\nBunu okuyan kimse: telsizde adını söyleme. Kapıyı kimseye açma.\nBana da.",
                "note.diary4");
        }

        /// <summary>A diary page that starts hidden; a day script shows it on its day.</summary>
        private static void DiaryPage(Transform items, string name, Vector3 position, float yaw, string title, string description,
                                      string text, string remark)
        {
            GameObject page = Note(items, name, position, yaw, new Vector2(0.15f, 0.21f), title, description, text, null, remark);
            page.SetActive(false);
        }

        /// <summary>A point on the top of the named prop nearest <paramref name="near"/> (or near itself if none).</summary>
        private static Vector3 OnTopOf(string propName, Vector3 near, Vector3 offset)
        {
            Transform best = null;
            float bestDistance = 2f;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.Contains(propName)) continue;
                float d = Vector3.Distance(new Vector3(t.position.x, near.y, t.position.z), near);
                if (d < bestDistance) { bestDistance = d; best = t; }
            }
            Renderer[] renderers = best != null ? best.GetComponentsInChildren<Renderer>() : new Renderer[0];
            if (renderers.Length == 0) return near + offset + Vector3.up * 0.8f;
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            return new Vector3(b.center.x, b.max.y + 0.002f, b.center.z) + offset;
        }

        /// <summary>A sheet of paper lying flat with its handwriting on it, inspectable.</summary>
        private static GameObject Note(Transform parent, string name, Vector3 position, float yaw, Vector2 size,
                                       string title, string description, string text, string taskTarget = null, string remark = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            LocalBox("Paper", root.transform, new Vector3(-size.x * 0.5f, 0f, -size.y * 0.5f), new Vector3(size.x * 0.5f, 0.002f, size.y * 0.5f), matPaper);
            Handwriting(root.transform, text, size, 0.0025f);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.01f, 0f);
            box.size = new Vector3(size.x, 0.02f, size.y);
            root.AddComponent<InspectableItem>().Configure(title, description, text, FlatPresent, 0.33f, taskTarget, remark);
            return root;
        }

        /// <summary>Ink text lying on a sheet (local +y up, top of the page towards local +z).</summary>
        private static TextMeshPro Handwriting(Transform parent, string text, Vector2 size, float lift, string weight = "Italic")
        {
            var go = new GameObject("Ink", typeof(RectTransform), typeof(TextMeshPro));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localPosition = new Vector3(0f, lift, 0f);
            rect.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rect.sizeDelta = new Vector2(size.x - 0.022f, size.y - 0.024f);
            var tmp = go.GetComponent<TextMeshPro>();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GeneratedFolder + "/Fonts/Spectral-" + weight + " SDF.asset");
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.color = Ink;
            tmp.enableAutoSizing = false;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.enableWordWrapping = true;
            tmp.lineSpacing = -4f;
            // TMP's own auto-size gets stuck at its minimum in the editor: fit the size by hand,
            // as large as the sheet allows.
            float room = rect.sizeDelta.y;
            for (float fit = 0.2f; fit >= 0.03f; fit -= 0.004f)
            {
                tmp.fontSize = fit;
                tmp.ForceMeshUpdate();
                if (tmp.textBounds.size.y <= room) break;
            }
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return tmp;
        }

        // ------------------------------------------------------------------ photos

        private static void BuildPhotos(Transform items)
        {
            // 1) The tree line with something standing in it. Rendered with a gaunt figure, then the figure is removed.
            Object.FindFirstObjectByType<DayNightCycle>()?.ApplyNow();
            Vector3 figureBase = OnGround(new Vector3(-17f, 0f, -38f));
            // Taken from the porch, a little above it, so the figure stands against the snow.
            Vector3 shotFrom = OnGround(new Vector3(-8f, 0f, -22f)) + Vector3.up * 3.2f;
            ClearSightLine(shotFrom, figureBase);
            // The figure is the Echo itself (the same body the player meets later), posed for a moment.
            GameObject figure = null;
            EchoStalker echo = Object.FindFirstObjectByType<EchoStalker>();
            Vector3 echoPos = Vector3.zero;
            Quaternion echoRot = Quaternion.identity;
            if (echo != null)
            {
                echoPos = echo.transform.position;
                echoRot = echo.transform.rotation;
                Vector3 toCamera = shotFrom - figureBase;
                toCamera.y = 0f;
                echo.transform.SetPositionAndRotation(figureBase, Quaternion.LookRotation(toCamera.normalized) * Quaternion.Euler(0f, 18f, 0f));
                Animator pose = echo.GetComponentInChildren<Animator>();
                if (pose != null)
                {
                    pose.Rebind();
                    pose.Update(0f);
                    pose.Update(0.7f);
                }
            }
            else figure = BuildPhotoFigure(figureBase);
            Texture2D treeLine = RenderPhoto("Photo_TreeLine", shotFrom, figureBase + Vector3.up * 1.1f, 26f, 1f);
            if (figure != null) Object.DestroyImmediate(figure);
            if (echo != null)
            {
                echo.transform.SetPositionAndRotation(echoPos, echoRot);
                Animator pose = echo.GetComponentInChildren<Animator>();
                if (pose != null) pose.Rebind();
            }
            // 2) The tower on Thomas's first day.
            Vector3 towerShot = OnGround(new Vector3(-6f, 0f, -30f)) + Vector3.up * 1.7f;
            ClearSightLine(towerShot, new Vector3(0f, towerShot.y, -8f));
            Texture2D tower = RenderPhoto("Photo_Tower", towerShot, new Vector3(-0.5f, 5f, 0f), 44f);

            float desk = GroundFloor + 0.79f;
            Photo(items, "Photo_TreeLine", treeLine, new Vector3(5.45f, desk, 10.8f), 196f,
                "Fotoğraf: ağaç hattı",
                "Arkasında kurşun kalemle bir not var.",
                "2 Kasım — ağaç hattı.\nÇektiğimde orada kimse yoktu.");
            Photo(items, "Photo_Tower", tower, new Vector3(-7.2f, GroundFloor + 0.665f, 4.4f), 160f,
                "Fotoğraf: kule",
                "Köşesi kıvrılmış bir polaroid.",
                "Kule, ilk gün.\n3 Ekim '86 — T.A.");
        }

        /// <summary>A tall, thin dark shape among the trees: only ever seen in the photo.</summary>
        private static GameObject BuildPhotoFigure(Vector3 basePoint)
        {
            Transform f = new GameObject("PhotoFigure").transform;
            f.position = OnGround(basePoint);
            f.rotation = Quaternion.Euler(0f, 30f, 0f);
            Material dark = matIron;
            LocalBox("Legs", f, new Vector3(-0.13f, 0f, -0.08f), new Vector3(0.13f, 1.15f, 0.08f), dark);
            LocalBox("Body", f, new Vector3(-0.2f, 1.1f, -0.1f), new Vector3(0.2f, 1.95f, 0.1f), dark);
            LocalBox("Head", f, new Vector3(-0.1f, 1.98f, -0.1f), new Vector3(0.1f, 2.28f, 0.1f), dark);
            LocalBox("ArmL", f, new Vector3(-0.3f, 0.55f, -0.05f), new Vector3(-0.22f, 1.9f, 0.05f), dark);
            LocalBox("ArmR", f, new Vector3(0.22f, 0.5f, -0.05f), new Vector3(0.3f, 1.9f, 0.05f), dark);
            return f.gameObject;
        }

        /// <summary>No trunk between the camera and what the photo is of.</summary>
        private static void ClearSightLine(Vector3 from, Vector3 to)
        {
            var points = new System.Collections.Generic.List<Vector3>();
            for (int i = 1; i <= 24; i++) points.Add(Vector3.Lerp(from, to, i / 25f));
            RemoveTreesNear(points, 1.6f);
        }

        /// <summary>Renders the level from a viewpoint into an aged, grainy photo texture asset.</summary>
        private static Texture2D RenderPhoto(string name, Vector3 from, Vector3 lookAt, float fov, float age = 0f)
        {
            const int w = 512, h = 400;
            var camGo = new GameObject("PhotoCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from));
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 3000f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            // No URP post here: in an editor render request it comes out near black. The photo
            // gets its own grading below.
            data.renderPostProcessing = false;
            // sRGB target: the PNG holds display colours, not linear ones (which read far too dark).
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;

            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
            else cam.Render();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = previous;
            cam.targetTexture = null;
            Object.DestroyImmediate(camGo);
            rt.Release();
            Object.DestroyImmediate(rt);

            // Age it: faded warm colours, crushed blacks lifted, vignette, grain.
            var random = new System.Random(name.GetHashCode());
            Color[] px = tex.GetPixels();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Pushed exposure, like a cheap flash film in poor light.
                    Color c = px[y * w + x];
                    c = new Color(Mathf.Pow(c.r, 1.25f), Mathf.Pow(c.g, 1.25f), Mathf.Pow(c.b, 1.25f));   // a bit of contrast
                    float luma = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    var sepia = new Color(luma * 1.07f, luma * 0.98f, luma * 0.82f);
                    c = Color.Lerp(c, sepia, 0.65f);
                    c = c * 0.9f + new Color(0.08f, 0.07f, 0.055f);
                    float dx = (x / (float)w - 0.5f) * 1.6f, dy = (y / (float)h - 0.5f) * 1.6f;
                    float vignette = Mathf.Clamp01(1f - (dx * dx + dy * dy) * Mathf.Lerp(0.55f, 0.95f, age));
                    float grain = ((float)random.NextDouble() - 0.5f) * Mathf.Lerp(0.09f, 0.13f, age);
                    c = c * vignette + new Color(grain, grain, grain);
                    if (age > 0f) c = Darkened(c, x, y, w, h, age);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();

            string folder = GeneratedFolder + "/Photos";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(GeneratedFolder, "Photos");
            string path = folder + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Decades in a drawer: underexposed and browned, water stains with darker tide lines,
        /// a few hairline scratches and a corner gone almost black.
        /// </summary>
        private static Color Darkened(Color c, int x, int y, int w, int h, float age)
        {
            float u = x / (float)w, v = y / (float)h;
            c *= Mathf.Lerp(1f, 0.6f, age);
            c = Color.Lerp(c, new Color(c.r * 0.95f + 0.02f, c.g * 0.82f + 0.01f, c.b * 0.6f), age * 0.7f);
            float blot = Mathf.PerlinNoise(u * 4.2f + 13.1f, v * 3.4f + 2.7f);
            float stain = Mathf.Clamp01((blot - 0.6f) * 9f);
            float tide = Mathf.Clamp01(1f - Mathf.Abs(blot - 0.6f) * 60f);
            c = Color.Lerp(c, new Color(c.r * 0.78f, c.g * 0.64f, c.b * 0.42f), stain * age);
            c = Color.Lerp(c, new Color(0.16f, 0.1f, 0.05f), tide * 0.55f * age);
            float corner = Mathf.Clamp01((u + (1f - v) - 1.45f) * 3f);
            c = Color.Lerp(c, new Color(0.05f, 0.035f, 0.025f), corner * age);
            // Scratches: thin near-vertical lines where the emulsion is gone.
            // Two short, slanted, broken scratches (not even rain-like streaks).
            float[,] lines = { { 0.31f, 0.18f, 0.62f, 0.22f }, { 0.74f, 0.45f, 0.9f, -0.35f } };   // x, v from, v to, slope
            for (int i = 0; i < 2; i++)
            {
                float v0 = lines[i, 1], v1 = lines[i, 2];
                if (v < v0 || v > v1) continue;
                float sx = lines[i, 0] + (v - v0) * lines[i, 3] + Mathf.Sin(v * 23f + i) * 0.002f;
                if (Mathf.Abs(u - sx) < 0.0009f && Mathf.PerlinNoise(v * 14f, i * 7f) > 0.38f)
                    c = Color.Lerp(c, new Color(0.62f, 0.58f, 0.5f), 0.35f * age);
            }
            return c;
        }

        /// <summary>A polaroid lying on a surface: the rendered picture, a white border, the caption written below.</summary>
        private static GameObject Photo(Transform parent, string name, Texture2D picture, Vector3 position, float yaw,
                                        string title, string description, string caption)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            const float cw = 0.108f, ch = 0.13f;
            LocalBox("Card", root.transform, new Vector3(-cw * 0.5f, 0f, -ch * 0.5f), new Vector3(cw * 0.5f, 0.0015f, ch * 0.5f), matPaper);
            Material photoMat = SaveMaterial("M_" + name, Shader.Find("Yanki/PropLit"), m =>
            {
                m.SetTexture("_BaseMap", picture);
                // Printed photos are matte and a little faded: a full-white base blew out under the inspect light.
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.72f, 0.7f, 0.66f));
                m.SetFloat("_SnowAmount", 0f);
                m.SetFloat("_Roughness", 0.85f);
            });
            // Picture window in the upper part of the card (top of the photo towards local +z).
            // Not a ProBuilder box with its mesh swapped: that turns back into the box on reload.
            var image = new GameObject("Picture");
            image.transform.SetParent(root.transform, false);
            image.AddComponent<MeshFilter>().sharedMesh = FlatQuad();
            image.AddComponent<MeshRenderer>().sharedMaterial = photoMat;
            image.transform.localPosition = new Vector3(0f, 0.0018f, 0.0168f);
            image.transform.localScale = new Vector3(0.094f, 1f, 0.0735f);
            TextMeshPro ink = Handwriting(root.transform, caption, new Vector2(cw, 0.045f), 0.002f);
            ink.transform.localPosition = new Vector3(0f, 0.002f, -0.042f);
            ink.alignment = TextAlignmentOptions.Center;
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.01f, 0f);
            box.size = new Vector3(cw, 0.02f, ch);
            root.AddComponent<InspectableItem>().Configure(title, description, caption, FlatPresent, 0.24f);
            return root;
        }

        private static Mesh flatQuad;

        /// <summary>A 1x1 quad lying in XZ facing +y, uv (0,0) at -x -z.</summary>
        private static Mesh FlatQuad()
        {
            if (flatQuad != null) return flatQuad;
            string path = GeneratedFolder + "/Meshes/FlatQuad.asset";
            flatQuad = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (flatQuad != null) return flatQuad;
            flatQuad = new Mesh { name = "FlatQuad" };
            flatQuad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
            flatQuad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            flatQuad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            flatQuad.RecalculateNormals();
            flatQuad.RecalculateTangents();
            if (!AssetDatabase.IsValidFolder(GeneratedFolder + "/Meshes")) AssetDatabase.CreateFolder(GeneratedFolder, "Meshes");
            AssetDatabase.CreateAsset(flatQuad, path);
            return flatQuad;
        }

        // ------------------------------------------------------------------ personal effects

        private static void BuildPersonalEffects(Transform items)
        {
            float workDesk = GroundFloor + 0.76f;
            Effect(items, "pocket_watch", new Vector3(-6.62f, GroundFloor + 0.55f, 5.45f), 30f, 1.3f, 0.22f,
                "Cep saati", "Kapağında T.A. harfleri kazılı. Akrep ve yelkovan 3:12'de durmuş.");
            Effect(items, "round_spectacles", new Vector3(7.7f, workDesk, 8.75f), 110f, 1f, 0.24f,
                "Gözlük", "Bir camı çatlamış. Thomas onsuz okuyamazdı. Neden burada bıraktı?");
            Effect(items, "magnifying_glass_01", new Vector3(7.73f, workDesk, 7.75f), 0f, 1f, 0.3f,
                "Büyüteç", "Harita okumak için. Sapına bıçakla kazınmış: T.A.");
            Effect(items, "vintage_lighter", new Vector3(-0.85f, workDesk, -2.55f), 60f, 1.2f, 0.2f,
                "Çakmak", "Benzinli eski bir çakmak. Hâlâ yanıyor.");
            Effect(items, "cigarette_pack", new Vector3(-0.95f, workDesk, -2.3f), -25f, 1.1f, 0.22f,
                "Sigara paketi", "Yarısı dolu. Birkaç tanesi yakılıp hemen söndürülmüş.");
            Effect(items, "vintage_flashlight", L(-5.7f, RoofTop + 11 * 0.19f + 0.55f, -3.14f), 35f, 1f, 0.3f,
                "El feneri", "Pili bitmiş. Camında kurumuş, kahverengi lekeler var.");
            Effect(items, "old_gas_mask", new Vector3(2.15f, BasementFloor + 0.85f, 1.45f), -100f, 0.7f, 0.4f,
                "Gaz maskesi", "Soğuk Savaş'tan kalma. Filtresi sökülmüş, içi buz tutmuş.");
            BuildShelfAndRoomDressing(items);
        }

        // ------------------------------------------------------------------ the hall bookshelf, the rooms

        // Shelf tops of wooden_bookshelf_worn as placed in the guest room (measured off its mesh).
        private static readonly float[] ShelfTops = { 0.108f, 0.392f, 0.672f, 0.96f, 1.277f, 1.663f };
        private const float ShelfX0 = 1.78f, ShelfX1 = 2.92f, ShelfFront = -0.02f;

        /// <summary>
        /// The hall bookshelf filled (rows of old books, a few things in the gaps, some of them to
        /// pick up) and more lived-in clutter in the guest room and the bedrooms.
        /// </summary>
        private static void BuildShelfAndRoomDressing(Transform items)
        {
            Transform dressing = Group("Dressing", items.parent);
            var rng = new System.Random(2026);
            Color[] coverColors =
            {
                new Color(0.32f, 0.12f, 0.1f), new Color(0.14f, 0.2f, 0.28f), new Color(0.18f, 0.24f, 0.14f),
                new Color(0.42f, 0.34f, 0.22f), new Color(0.12f, 0.11f, 0.1f), new Color(0.5f, 0.44f, 0.36f)
            };
            var covers = new Material[coverColors.Length];
            for (int i = 0; i < covers.Length; i++) covers[i] = Lit("M_ShelfBook" + i, coverColors[i], texFabric, 6f, 0f);
            float gf = GroundFloor;
            float S(int shelf) => gf + ShelfTops[shelf];
            float Room(int shelf) => shelf + 1 < ShelfTops.Length ? ShelfTops[shelf + 1] - ShelfTops[shelf] - 0.04f : 0.3f;

            // Bottom shelf: a full row of big books, the first-aid box at the end.
            BookRow(dressing, rng, covers, ShelfX0, 2.5f, S(0), Room(0), 0.2f);
            Prop("medical_box", dressing, new Vector3(2.72f, S(0), 0.1f), 170f, 1f, false);
            // Second: books with a gap, one fallen over across the gap.
            BookRow(dressing, rng, covers, ShelfX0, 2.3f, S(1), Room(1), 0.17f);
            Box("BookFallen", dressing, new Vector3(2.34f, S(1), ShelfFront + 0.01f), new Vector3(2.56f, S(1) + 0.035f, ShelfFront + 0.17f), covers[1], false);
            BookRow(dressing, rng, covers, 2.6f, ShelfX1, S(1), Room(1), 0.17f);
            // Third: half a row, and an almanac lying flat to read.
            BookRow(dressing, rng, covers, ShelfX0, 2.4f, S(2), Room(2), 0.17f);
            Book(items, "Book_Almanac", new Vector3(2.68f, S(2), 0.07f), 180f, new Color(0.38f, 0.3f, 0.16f),
                "Çiftçi Almanağı 1968",
                "Sayfa kenarları kıvrılmış. Kış bölümünde biri kurşun kalemle notlar almış.",
                "ARALIK — Uzun gece ayı.\n\nKenar notu, kurşun kalemle:\n\"Kar üç gün dinmezse yoldan kimse gelmez.\nGelen olursa, kimin geldiğine iyi bak.\"");
            // Fourth: photographs and the postcards.
            Prop("standing_picture_frame_01", dressing, new Vector3(1.95f, S(3), 0.1f), 165f, 1f, false);
            Effect(items, "postcard_set_01", new Vector3(2.36f, S(3), 0.05f), 190f, 0.42f, 0.3f,
                "Kartpostallar", "Hepsi aynı kasabadan, hepsi boş. Hiçbiri gönderilmemiş.");
            BookRow(dressing, rng, covers, 2.62f, ShelfX1, S(3), Room(3), 0.16f);
            // Fifth: a row and the notepads.
            BookRow(dressing, rng, covers, ShelfX0, 2.55f, S(4), Room(4), 0.17f);
            Prop("office_notepads", dressing, new Vector3(2.75f, S(4), 0.1f), 200f, 0.24f, false);
            // Top shelf: the tower's old maintenance binder.
            BookRow(dressing, rng, covers, 2.36f, ShelfX1, S(5), Room(5), 0.17f);
            Effect(items, "binder_notebook", new Vector3(2.08f, S(5), 0.1f), 175f, 0.8f, 0.34f,
                "Bakım defteri",
                "Kulenin bakım kayıtları. Son sayfada aynı cümle, farklı tarihlerle üç kez yazılmış: 'Jeneratör gece kendiliğinden durdu.'");

            // Guest room table: the guest book and a deck of cards left mid-game.
            Effect(items, "clipboard", new Vector3(-1.3f, gf + 0.76f, -3.1f), -15f, 1f, 0.32f,
                "Misafir listesi",
                "Fırtınada mahsur kalanların adları, yıllara göre. 1974 kışında altı ad yazılmış, beşinin üstü çizilmiş.");
            for (int i = 0; i < 5; i++)
                Box("Card", dressing, new Vector3(-2.45f + i * 0.07f, gf + 0.79f, -2.45f - (i % 2) * 0.03f),
                    new Vector3(-2.39f + i * 0.07f, gf + 0.792f, -2.36f - (i % 2) * 0.03f), matPaper, false);
            Box("CardDeck", dressing, new Vector3(-2.05f, gf + 0.785f, -2.5f), new Vector3(-1.99f, gf + 0.815f, -2.41f), covers[0], false);
            // Someone's suitcase against the wall between the sofas.
            Box("Suitcase", dressing, new Vector3(-5.2f, gf, -5.75f), new Vector3(-4.65f, gf + 0.38f, -5.55f), Lit("M_Suitcase", new Color(0.3f, 0.2f, 0.13f), texFabric, 4f, 0f));

            // Small bedroom: a framed photo on the tall chest, a folded blanket and a book on the bed.
            Prop("fancy_picture_frame_01", dressing, new Vector3(-7.55f, gf + 1.88f, 1.35f), 90f, 1f, false);
            Box("BedBlanket", dressing, new Vector3(-7.7f, gf + 0.62f, 5.3f), new Vector3(-6.9f, gf + 0.68f, 5.75f), matFabricGreen, false);
            Book(items, "Book_Prayer", new Vector3(-7.4f, gf + 0.62f, 4.0f), 200f, new Color(0.1f, 0.1f, 0.12f),
                "Cep İncili",
                "Çok okunmuş, sırtı kırık. Bir sayfanın köşesi kıvrılmış.",
                "Kıvrılmış sayfada, altı çizili:\n\n\"Kapıyı çalanın sesini tanımıyorsan,\nkapıyı açma.\"\n\nAltında, mürekkeple: Bu ayet değil. Bunu kim yazdı?");
            // Radio room: a photo on the nightstand by the cot, a blanket folded at its foot.
            Prop("standing_picture_frame_01", dressing, new Vector3(4.5f, gf + 0.81f, 6.3f), 250f, 1f, false);
            Box("CotBlanket", dressing, new Vector3(3.6f, gf + 0.62f, 6.3f), new Vector3(4.1f, gf + 0.68f, 7.05f), matFabricGreen, false);
        }

        /// <summary>Books standing in a row on a shelf, spines out towards -z (the room).</summary>
        private static void BookRow(Transform parent, System.Random rng, Material[] covers, float x0, float x1, float y, float room, float depth)
        {
            float x = x0;
            while (true)
            {
                float w = 0.025f + (float)rng.NextDouble() * 0.035f;
                if (x + w > x1) break;
                float h = Mathf.Min(room, 0.15f + (float)rng.NextDouble() * 0.09f);
                float d = depth - (float)rng.NextDouble() * 0.03f;
                Box("ShelfBook", parent, new Vector3(x, y, ShelfFront + 0.01f), new Vector3(x + w, y + h, ShelfFront + 0.01f + d), covers[rng.Next(covers.Length)], false);
                x += w + 0.002f;
            }
        }

        private static GameObject Effect(Transform parent, string id, Vector3 position, float yaw, float scale, float viewDistance,
                                         string title, string description)
        {
            GameObject go = Prop(id, parent, position, yaw, scale, true);
            go.AddComponent<InspectableItem>().Configure(title, description, null, ObjectPresent, viewDistance);
            return go;
        }
    }
}
