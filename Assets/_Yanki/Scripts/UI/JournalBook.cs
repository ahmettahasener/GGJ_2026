using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yanki.Core;
using Yanki.Player;
using Yanki.World;

namespace Yanki.UI
{
    /// <summary>
    /// The operator's notebook (J): an open book held close, not the whole screen. The left page
    /// has pencil portraits of the guests (two columns, three rows, name and trade underneath);
    /// clicking one fills the right page with what the operator has learned, heard and seen.
    /// Built at runtime on its own overlay canvas (no scene object); driven from PauseMenu.Update.
    /// </summary>
    public static class JournalBook
    {
        public static bool IsOpen => root != null;

        private static GameObject root;
        private static readonly object lockKey = new object();
        private static readonly List<(RectTransform rect, string id)> cells = new List<(RectTransform, string)>();
        private static RectTransform prevButton, nextButton;
        private static TMP_Text detail;
        private static TMP_FontAsset font;
        private static string selected;
        private static int page;
        private static readonly Dictionary<string, Texture2D> portraits = new Dictionary<string, Texture2D>();

        private static readonly Color Ink = new Color(0.13f, 0.11f, 0.09f, 1f);
        private static readonly Color Paper = new Color(0.84f, 0.79f, 0.67f, 1f);

        /// <summary>Called every frame (PauseMenu.Update). Opens, closes and handles clicks.</summary>
        public static void Tick()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (IsOpen)
            {
                if (k.jKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || !CanStayOpen()) { Close(); return; }
                Mouse m = Mouse.current;
                if (m != null && m.leftButton.wasPressedThisFrame) Click(m.position.ReadValue());
                return;
            }
            if (k.jKey.wasPressedThisFrame && CanOpen()) Open();
        }

        private static bool CanOpen() =>
            Journal.Unlocked && CanStayOpen() && (Game.Dialogue == null || !Game.Dialogue.IsBusy)
            && !BinocularView.Active && (InspectionViewer.Instance == null || !InspectionViewer.Instance.IsInspecting);

        private static bool CanStayOpen() =>
            !PauseMenu.IsPaused && !RulesCard.IsOpen && (Game.Flow == null || Game.Flow.Phase != GamePhase.Ending);

        public static void Open()
        {
            if (IsOpen) return;
            if (Game.Player != null) Game.Player.AddLock(lockKey, PlayerLock.All);
            Build();
        }

        public static void Close()
        {
            if (root != null) Object.Destroy(root);
            root = null;
            cells.Clear();
            if (Game.Player != null) Game.Player.RemoveLock(lockKey);
        }

        // ------------------------------------------------------------------ layout

        private static void Build()
        {
            FindFont();
            root = new GameObject("JournalBook");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 380;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            Image dim = Rect<Image>(root.transform, "Dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dim.color = new Color(0f, 0f, 0f, 0.5f);
            dim.raycastTarget = false;

            // The open book, a little crooked, with a dark cover peeking out round the pages.
            Image cover = Rect<Image>(root.transform, "Cover", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1340f, 820f));
            cover.color = new Color(0.2f, 0.12f, 0.08f, 1f);
            cover.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -0.8f);
            Transform book = cover.transform;
            Image left = Page(book, "Left", new Vector2(0.015f, 0.025f), new Vector2(0.5f, 0.975f), -0.4f);
            Image right = Page(book, "Right", new Vector2(0.5f, 0.025f), new Vector2(0.985f, 0.975f), 0.3f);
            Image spine = Rect<Image>(book, "Spine", new Vector2(0.497f, 0.025f), new Vector2(0.503f, 0.975f), Vector2.zero, Vector2.zero);
            spine.color = new Color(0.35f, 0.27f, 0.18f, 0.7f);

            TMP_Text title = Text(left.transform, "KİMLER VAR", 34f, FontStyles.Bold, new Vector2(0.06f, 0.9f), new Vector2(0.94f, 0.97f));
            title.alignment = TextAlignmentOptions.Center;
            title.characterSpacing = 6f;

            List<NpcRecord> listed = Journal.Listed();
            int pages = Mathf.Max(1, Mathf.CeilToInt(listed.Count / 6f));
            page = Mathf.Clamp(page, 0, pages - 1);
            cells.Clear();
            for (int i = 0; i < 6; i++)
            {
                int index = page * 6 + i;
                if (index >= listed.Count) break;
                int col = i % 2, row = i / 2;
                var min = new Vector2(0.07f + col * 0.45f, 0.62f - row * 0.27f);
                var max = new Vector2(min.x + 0.41f, min.y + 0.265f);
                Cell(left.transform, listed[index], min, max);
            }
            if (listed.Count == 0)
            {
                TMP_Text none = Text(left.transform, "Henüz kimse yok.", 26f, FontStyles.Italic, new Vector2(0.1f, 0.4f), new Vector2(0.9f, 0.6f));
                none.alignment = TextAlignmentOptions.Center;
            }
            prevButton = nextButton = null;
            if (pages > 1)
            {
                TMP_Text prev = Text(left.transform, page > 0 ? "‹ önceki" : "", 24f, FontStyles.Normal, new Vector2(0.06f, 0.02f), new Vector2(0.4f, 0.07f));
                TMP_Text next = Text(left.transform, page < pages - 1 ? "sonraki ›" : "", 24f, FontStyles.Normal, new Vector2(0.6f, 0.02f), new Vector2(0.94f, 0.07f));
                next.alignment = TextAlignmentOptions.Right;
                prevButton = prev.rectTransform;
                nextButton = next.rectTransform;
            }

            detail = Text(right.transform, "", 22f, FontStyles.Normal, new Vector2(0.07f, 0.07f), new Vector2(0.93f, 0.95f));
            detail.enableAutoSizing = true;
            detail.fontSizeMin = 14f;
            detail.fontSizeMax = 22f;
            detail.alignment = TextAlignmentOptions.TopLeft;
            detail.lineSpacing = 2f;
            detail.overflowMode = TextOverflowModes.Truncate;

            TMP_Text foot = Text(right.transform, "[J] kapat", 20f, FontStyles.Italic, new Vector2(0.06f, 0.015f), new Vector2(0.94f, 0.055f));
            foot.alignment = TextAlignmentOptions.Right;
            foot.color = new Color(Ink.r, Ink.g, Ink.b, 0.6f);

            if (selected == null || !listed.Any(n => n.id == selected)) selected = listed.Count > 0 ? listed[0].id : null;
            ShowDetail();
        }

        private static Image Page(Transform parent, string name, Vector2 min, Vector2 max, float tilt)
        {
            Image page = Rect<Image>(parent, name, min, max, Vector2.zero, Vector2.zero);
            page.color = Paper;
            page.raycastTarget = false;
            page.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            // Age: a browned band toward the edge and a faint water stain.
            Image edge = Rect<Image>(page.transform, "Edge", new Vector2(0f, 0f), new Vector2(1f, 0.08f), Vector2.zero, Vector2.zero);
            edge.color = new Color(0.5f, 0.4f, 0.26f, 0.16f);
            Image stain = Rect<Image>(page.transform, "Stain", new Vector2(0.62f, 0.7f), new Vector2(0.9f, 0.9f), Vector2.zero, Vector2.zero);
            stain.color = new Color(0.55f, 0.42f, 0.25f, 0.07f);
            // Ruled lines.
            for (int i = 1; i < 22; i++)
            {
                float y = i / 22f;
                Image line = Rect<Image>(page.transform, "Rule", new Vector2(0.04f, y), new Vector2(0.96f, y), Vector2.zero, new Vector2(0f, 1.5f));
                line.color = new Color(0.35f, 0.45f, 0.55f, 0.12f);
                line.raycastTarget = false;
            }
            return page;
        }

        private static void Cell(Transform page, NpcRecord record, Vector2 min, Vector2 max)
        {
            Image box = Rect<Image>(page, "Cell_" + record.id, min, max, Vector2.zero, Vector2.zero);
            box.color = record.id == selected ? new Color(0.5f, 0.38f, 0.22f, 0.16f) : new Color(0f, 0f, 0f, 0f);
            cells.Add((box.rectTransform, record.id));

            // The pencil portrait, taped in a little askew.
            Image frame = Rect<Image>(box.transform, "Frame", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(134f, 153f));
            frame.color = new Color(0.93f, 0.9f, 0.82f, 1f);
            frame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ((Hash(record.id) % 7) - 3) * 0.9f);
            RawImage picture = Rect<RawImage>(frame.transform, "Portrait", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f));
            // Their own likeness, sketched from a photo; the plain silhouette only if they could never be photographed.
            picture.texture = PortraitSketch.Ensure(record.id) ?? Portrait(record.id);
            bool dead = record.status == NpcStatus.Dead;
            picture.color = dead ? new Color(0.7f, 0.66f, 0.62f, 1f) : Color.white;
            Image tape = Rect<Image>(frame.transform, "Tape", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(60f, 18f));
            tape.color = new Color(0.9f, 0.86f, 0.7f, 0.65f);
            tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            if (dead)
            {
                TMP_Text stamp = Text(frame.transform, "ÖLÜ", 40f, FontStyles.Bold, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f));
                stamp.alignment = TextAlignmentOptions.Center;
                stamp.color = new Color(0.62f, 0.05f, 0.04f, 0.85f);
                stamp.characterSpacing = 8f;
                stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 18f);
            }

            var speaker = Speaker(record.id);
            TMP_Text name = Text(box.transform, Journal.Name(record.id), 22f, FontStyles.Bold, new Vector2(0f, 0.1f), new Vector2(1f, 0.22f));
            name.alignment = TextAlignmentOptions.Center;
            TMP_Text job = Text(box.transform, speaker != null ? speaker.Occupation ?? "" : "", 16f, FontStyles.Italic, new Vector2(0f, -0.04f), new Vector2(1f, 0.1f));
            job.alignment = TextAlignmentOptions.Center;
            job.enableAutoSizing = true;
            job.fontSizeMin = 12f;
            job.fontSizeMax = 16f;
        }

        private static void Click(Vector2 pointer)
        {
            foreach (var cell in cells)
            {
                if (cell.rect != null && RectTransformUtility.RectangleContainsScreenPoint(cell.rect, pointer, null))
                {
                    selected = cell.id;
                    Rebuild();
                    return;
                }
            }
            if (prevButton != null && RectTransformUtility.RectangleContainsScreenPoint(prevButton, pointer, null)) { page--; Rebuild(); }
            else if (nextButton != null && RectTransformUtility.RectangleContainsScreenPoint(nextButton, pointer, null)) { page++; Rebuild(); }
        }

        private static void Rebuild()
        {
            if (root != null) Object.Destroy(root);
            root = null;
            Build();
        }

        // ------------------------------------------------------------------ the right page

        private static void ShowDetail()
        {
            if (detail == null) return;
            if (selected == null) { detail.text = "<i>Bir ismin üstüne tıkla.</i>"; return; }
            WorldState world = Game.World;
            NpcRecord record = world != null ? world.Get(selected) : null;
            if (record == null) { detail.text = ""; return; }
            var speaker = Speaker(selected);
            List<Journal.Entry> entries = Journal.Entries(selected);
            var b = new StringBuilder();

            b.Append("<size=135%><b>").Append(Journal.Name(selected)).Append("</b></size>");
            if (speaker != null && speaker.Age > 0) b.Append("  <alpha=#99>").Append(speaker.Age).Append("<alpha=#FF>");
            b.Append('\n');
            if (speaker != null && !string.IsNullOrEmpty(speaker.Occupation)) b.Append("<i>").Append(speaker.Occupation).Append("</i>\n");
            b.Append("<alpha=#99>").Append(record.arrivalDay).Append(". gün içeri aldım.<alpha=#FF>\n");
            if (record.status == NpcStatus.Dead)
                b.Append("<color=#8E120D><b>ÖLÜ</b> — ").Append(record.leftDay).Append(". gün.</color>\n");

            Section(b, "Halleri");
            if (record.status != NpcStatus.Dead)
            {
                Bullet(b, record.suspicion >= 2 ? "Bana güvenmiyor. Konuşurken gözünü benden ayırmıyor."
                        : record.suspicion == 1 ? "Bana karşı tedirgin." : "Bana karşı rahat görünüyor.");
                GameObject body = GuestCast.Instance != null ? GuestCast.Instance.Body(selected) : null;
                var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
                if (brain != null && brain.Unravel > 0)
                    Bullet(b, brain.Unravel > 1 ? "Uyumuyor. Kendi kendine konuşuyor, bazen saatlerce bir duvara bakıyor."
                                                : "Son günlerde dalgın, gözlerinin altı mor.");
            }
            foreach (string sighting in world.SightingsOf(selected).Distinct()) Bullet(b, Journal.SightingText(sighting));
            foreach (var e in Latest(entries, "odd", 4)) Bullet(b, e.text);
            foreach (var e in Latest(entries, "seen", 4)) Bullet(b, Capital(e.text));

            var said = Latest(entries, "said", 5).ToList();
            if (said.Count > 0)
            {
                Section(b, "Bana söyledikleri");
                foreach (var e in said) Quote(b, e);
            }

            var about = entries.Where(e => e.kind.StartsWith("about:")).ToList();
            if (about.Count > 0)
            {
                Section(b, "Başkaları hakkında");
                foreach (var group in about.GroupBy(e => e.kind.Substring(6)).Take(4))
                {
                    var last = group.Last();
                    b.Append("<b>").Append(Journal.FirstName(group.Key)).Append(":</b> ");
                    Quote(b, last);
                }
            }

            var heard = Latest(entries, "heard", 4).ToList();
            if (heard.Count > 0)
            {
                Section(b, "Kulak misafiri oldum");
                foreach (var e in heard) Quote(b, e);
            }

            var events = Latest(entries, "event", 4).ToList();
            if (events.Count > 0)
            {
                Section(b, "Notlar");
                foreach (var e in events) Bullet(b, e.day + ". gün: " + e.text);
            }
            detail.text = b.ToString();
        }

        private static IEnumerable<Journal.Entry> Latest(List<Journal.Entry> entries, string kind, int count)
        {
            var of = entries.Where(e => e.kind == kind).ToList();
            return of.Skip(Mathf.Max(0, of.Count - count));
        }

        private static void Section(StringBuilder b, string title) =>
            b.Append("\n<size=85%><b><alpha=#B0>").Append(title.ToUpper(new System.Globalization.CultureInfo("tr-TR"))).Append("</b><alpha=#FF></size>\n");

        private static void Bullet(StringBuilder b, string text) => b.Append("– ").Append(text).Append('\n');

        private static void Quote(StringBuilder b, Journal.Entry e)
        {
            string text = e.text.Length > 150 ? e.text.Substring(0, 147) + "…" : e.text;
            b.Append("<i>\"").Append(text).Append("\"</i> <size=75%><alpha=#88>(").Append(e.day).Append(". gün)<alpha=#FF></size>\n");
        }

        private static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        // ------------------------------------------------------------------ pencil portraits

        /// <summary>A head-and-shoulders sketch in graphite on old paper, different per person.</summary>
        private static Texture2D Portrait(string id)
        {
            if (portraits.TryGetValue(id, out Texture2D cached) && cached != null) return cached;
            const int w = PortraitSketch.Width, h = PortraitSketch.Height;
            int seed = Hash(id);
            var rnd = new System.Random(seed);
            var look = new Look
            {
                cx = 75f + (float)(rnd.NextDouble() - 0.5) * 6f,
                headY = 104f,
                headW = 23f + (float)rnd.NextDouble() * 5f,
                headH = 29f + (float)rnd.NextDouble() * 4f,
                shoulders = 58f + (float)rnd.NextDouble() * 12f,
                style = rnd.Next(0, 5)
            };

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Portrait_" + id };
            var px = new Color[w * h];
            var ink = new Color(0.17f, 0.16f, 0.15f, 1f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Paper: grain, foxing, browned edges.
                float grain = Mathf.PerlinNoise(x * 0.4f + seed % 97, y * 0.4f) * 0.05f;
                float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y)) / 16f;
                float brown = 1f - Mathf.Clamp01(edge);
                float fox = Mathf.PerlinNoise(x * 0.07f + seed % 31, y * 0.07f + 7f) > 0.74f ? 0.05f : 0f;
                var paper = new Color(0.88f - grain - fox - brown * 0.16f, 0.84f - grain - fox - brown * 0.2f, 0.74f - grain - fox - brown * 0.28f, 1f);

                // Graphite: soft fill, darker toward the outline, light from the upper left,
                // with long slanted pencil strokes through it.
                float d = Inside(x, y, look);
                float shade = 0f;
                if (d > 0f)
                {
                    float rim = 1f - Mathf.Clamp01(d / 7f);
                    float light = Mathf.Clamp01(((x - look.cx) * 0.5f - (y - look.headY) * 0.3f) / 40f + 0.5f);
                    float strokes = Mathf.PerlinNoise((x + y) * 0.09f + seed % 13, (x - y) * 0.9f);
                    shade = 0.42f + 0.28f * light + 0.25f * rim + (strokes - 0.5f) * 0.35f;
                }
                // A loose outline, broken here and there like a quick sketch.
                float outline = Mathf.Abs(d) < 1.3f && Mathf.PerlinNoise(x * 0.15f, y * 0.15f + seed % 17) > 0.25f ? 0.9f : 0f;
                // Stray construction strokes beyond the shape.
                float stray = d < 0f && d > -4f && Mathf.PerlinNoise((x - y) * 0.3f, seed % 7) > 0.8f ? 0.35f : 0f;
                px[y * w + x] = Color.Lerp(paper, ink, Mathf.Clamp01(Mathf.Max(shade, Mathf.Max(outline, stray))) * 0.85f);
            }
            tex.SetPixels(px);
            tex.Apply();
            portraits[id] = tex;
            return tex;
        }

        private struct Look
        {
            public float cx, headY, headW, headH, shoulders;
            public int style; // 0 bare, 1 hat, 2 thick hair, 3 long hair, 4 cap
        }

        /// <summary>Approximate distance inside the figure in pixels (negative outside).</summary>
        private static float Inside(float x, float y, Look l)
        {
            float best = -99f;
            // Head.
            best = Mathf.Max(best, Ellipse(x, y, l.cx, l.headY, l.headW, l.headH));
            // Ears.
            best = Mathf.Max(best, Ellipse(x, y, l.cx - l.headW, l.headY, 4f, 7f));
            best = Mathf.Max(best, Ellipse(x, y, l.cx + l.headW, l.headY, 4f, 7f));
            // Neck.
            float neckTop = l.headY - l.headH * 0.6f, neckBottom = l.headY - l.headH - 14f;
            if (y < neckTop && y > neckBottom) best = Mathf.Max(best, l.headW * 0.5f - Mathf.Abs(x - l.cx));
            // Shoulders and chest: a wide, rounded mound from the bottom edge.
            best = Mathf.Max(best, Ellipse(x, y, l.cx, -6f, l.shoulders, l.headY - l.headH - 8f + 6f));
            switch (l.style)
            {
                case 1: // brimmed hat
                    best = Mathf.Max(best, Ellipse(x, y, l.cx, l.headY + l.headH * 0.5f, l.headW * 1.75f, 5f));
                    best = Mathf.Max(best, Ellipse(x, y, l.cx, l.headY + l.headH * 0.8f, l.headW * 0.95f, l.headH * 0.45f));
                    break;
                case 2: // thick hair
                    best = Mathf.Max(best, Ellipse(x, y, l.cx, l.headY + l.headH * 0.28f, l.headW * 1.15f, l.headH * 0.85f));
                    break;
                case 3: // long hair to the shoulders
                    best = Mathf.Max(best, Ellipse(x, y, l.cx, l.headY + l.headH * 0.15f, l.headW * 1.18f, l.headH * 1.0f));
                    if (y < l.headY && y > l.headY - l.headH * 1.5f) best = Mathf.Max(best, l.headW * 1.15f - Mathf.Abs(x - l.cx) - Mathf.Max(0f, (l.headY - y) * 0.15f));
                    break;
                case 4: // knit cap
                    best = Mathf.Max(best, Ellipse(x, y, l.cx, l.headY + l.headH * 0.45f, l.headW * 1.08f, l.headH * 0.65f));
                    break;
            }
            return best;
        }

        /// <summary>Signed, roughly pixel-scaled distance into an ellipse.</summary>
        private static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return (1f - Mathf.Sqrt(dx * dx + dy * dy)) * Mathf.Min(rx, ry);
        }

        // ------------------------------------------------------------------ helpers

        private static Yanki.Dialogue.DialogueSpeaker Speaker(string id)
        {
            var db = Game.Dialogue != null ? Game.Dialogue.Database : null;
            return db != null && db.TryGetSpeaker(id, out var s) ? s : null;
        }

        private static int Hash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }

        private static void FindFont()
        {
            if (font != null) return;
            foreach (TMP_Text existing in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (existing.font == null) continue;
                if (font == null || existing.font.name.Contains("Regular")) font = existing.font;
                if (font.name.Contains("Regular")) break;
            }
        }

        private static T Rect<T>(Transform parent, string name, Vector2 min, Vector2 max, Vector2 position, Vector2 size) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return go.AddComponent<T>();
        }

        private static TMP_Text Text(Transform parent, string text, float size, FontStyles style, Vector2 min, Vector2 max)
        {
            var t = Rect<TextMeshProUGUI>(parent, "Text", min, max, Vector2.zero, Vector2.zero);
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = Ink;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }
    }
}
