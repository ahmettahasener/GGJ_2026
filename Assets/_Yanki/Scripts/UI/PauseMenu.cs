using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yanki.Core;
using Yanki.Player;
using Yanki.Scenario;
using Yanki.World;

namespace Yanki.UI
{
    /// <summary>
    /// Escape pauses: time and sound stop, a dark card with the options comes up. Keyboard
    /// (W/S or arrows, Enter) and mouse both work; no EventSystem is needed. Save writes this
    /// morning's checkpoint, Load restarts the saved day. In the editor and in development builds a
    /// second page lists the debug scenarios (DebugScenarios), each started on a clean reload.
    /// The UI is built at runtime on its own canvas.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        private class Item
        {
            public string label;
            public System.Action action;
            public TMP_Text text;
        }

        [SerializeField] private TMP_FontAsset font;

        public static bool IsPaused { get; private set; }

        private GameObject root;
        private RectTransform list;
        private TMP_Text heading;
        private TMP_Text footer;
        private readonly List<Item> items = new List<Item>();
        private int selected;
        private float previousTimeScale = 1f;
        private float footerUntil;
        private readonly object lockKey = new object();
        private int lastBlockedFrame = -10;

        private static bool DebugAllowed => Application.isEditor || Debug.isDebugBuild;

        private void OnDestroy()
        {
            if (IsPaused) Resume();
        }

        private void Update()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (!IsPaused)
            {
                // The notebook (J) has the keyboard while it is open; Escape closes it, not pauses.
                bool bookWasOpen = JournalBook.IsOpen;
                JournalBook.Tick();
                if (bookWasOpen || JournalBook.IsOpen) { lastBlockedFrame = Time.frameCount; return; }
                // Escape also closes the binoculars and the inspected object: not the same press.
                if (!CanPause()) lastBlockedFrame = Time.frameCount;
                bool free = Time.frameCount - lastBlockedFrame > 1;
                if (k.escapeKey.wasPressedThisFrame && free) Pause();
                else if (DebugAllowed && k.f1Key.wasPressedThisFrame && free)
                {
                    Pause();
                    ShowDebugPage();
                }
                return;
            }

            if (k.escapeKey.wasPressedThisFrame)
            {
                if (heading != null && heading.text != "DURAKLATILDI") ShowMainPage();
                else Resume();
                return;
            }
            if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) Select(selected + 1);
            if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) Select(selected - 1);

            Mouse m = Mouse.current;
            if (m != null)
            {
                Vector2 pointer = m.position.ReadValue();
                for (int i = 0; i < items.Count; i++)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(items[i].text.rectTransform, pointer, null))
                    {
                        if (i != selected) Select(i);
                        if (m.leftButton.wasPressedThisFrame) { Activate(); return; }
                    }
                }
            }
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame) Activate();
            if (footer != null && footerUntil > 0f && Time.unscaledTime > footerUntil)
            {
                footer.text = "";
                footerUntil = 0f;
            }
        }

        /// <summary>Not over the binoculars, an inspected object, the rules card or the end screen.</summary>
        private static bool CanPause()
        {
            if (BinocularView.Active || RulesCard.IsOpen) return false;
            if (Game.Flow != null && Game.Flow.Phase == GamePhase.Ending) return false;
            InspectionViewer viewer = InspectionViewer.Instance;
            return viewer == null || !viewer.IsInspecting;
        }

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (Game.Player != null) Game.Player.AddLock(lockKey, PlayerLock.All);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Build();
            ShowMainPage();
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            Time.timeScale = previousTimeScale;
            AudioListener.pause = false;
            if (root != null) Destroy(root);
            root = null;
            items.Clear();
            if (Game.Player != null) Game.Player.RemoveLock(lockKey);
        }

        // ------------------------------------------------------------------ pages

        private void ShowMainPage()
        {
            int savedDay = SaveSystem.SavedDay();
            var entries = new List<Item>
            {
                new Item { label = "Devam et", action = Resume },
                new Item { label = "Kaydet (bu sabah)", action = SaveNow },
                new Item { label = savedDay > 0 ? $"Kaydı yükle ({savedDay}. gün sabahı)" : "Kaydı yükle (kayıt yok)", action = LoadSave },
                new Item { label = "Yeni oyun", action = SessionBoot.NewGame },
            };
            if (DebugAllowed) entries.Add(new Item { label = "Test: sahneleri tetikle  [F1]", action = ShowDebugPage });
            entries.Add(new Item { label = "Oyundan çık", action = Quit });
            ShowPage("DURAKLATILDI", entries);
        }

        private void ShowDebugPage()
        {
            var entries = new List<Item>();
            foreach (DebugScenarios.Entry entry in DebugScenarios.All)
            {
                DebugScenarios.Entry captured = entry;
                entries.Add(new Item { label = entry.title, action = () => DebugScenarios.Start(captured) });
            }
            entries.Add(new Item { label = "Geri", action = ShowMainPage });
            ShowPage("TEST SAHNELERİ", entries);
            Flash("Seçilen sahne temiz bir yeniden yüklemeyle baştan kurulur.");
        }

        private void SaveNow()
        {
            bool ok = Game.Flow != null && !Game.Flow.IsDebugRun && Game.Flow.SaveCheckpoint();
            Flash(ok ? $"Kaydedildi: {Game.World.day}. gün sabahı." : "Şu an kaydedilemiyor.");
            ShowMainPage();
        }

        private void LoadSave()
        {
            if (!SaveSystem.LoadAndRestart()) Flash("Yüklenecek kayıt yok.");
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ UI

        private void Build()
        {
            if (root != null) return;
            if (font == null)
            {
                foreach (TMP_Text existing in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
                {
                    if (existing.font == null) continue;
                    if (font == null || existing.font.name.Contains("Regular")) font = existing.font;
                    if (font.name.Contains("Regular")) break;
                }
            }

            root = new GameObject("PauseMenuCanvas");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 950;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            Image dim = Rect<Image>(root.transform, "Dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dim.color = new Color(0.01f, 0.012f, 0.016f, 0.82f);
            dim.raycastTarget = false;

            heading = Text(root.transform, "", 54f, FontStyles.Normal, new Vector2(0.1f, 0.78f), new Vector2(0.9f, 0.9f));
            heading.alignment = TextAlignmentOptions.Center;
            heading.characterSpacing = 18f;
            heading.color = new Color(0.82f, 0.8f, 0.74f, 1f);

            var listGo = new GameObject("Items", typeof(RectTransform));
            list = (RectTransform)listGo.transform;
            list.SetParent(root.transform, false);
            list.anchorMin = new Vector2(0.2f, 0.14f);
            list.anchorMax = new Vector2(0.8f, 0.76f);
            list.offsetMin = list.offsetMax = Vector2.zero;

            footer = Text(root.transform, "", 24f, FontStyles.Italic, new Vector2(0.1f, 0.04f), new Vector2(0.9f, 0.11f));
            footer.alignment = TextAlignmentOptions.Center;
            footer.color = new Color(0.65f, 0.62f, 0.56f, 0.9f);
        }

        private void ShowPage(string title, List<Item> entries)
        {
            if (root == null) Build();
            heading.text = title;
            for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
            items.Clear();
            float rowHeight = Mathf.Min(70f, 560f / Mathf.Max(1, entries.Count));
            for (int i = 0; i < entries.Count; i++)
            {
                Item item = entries[i];
                item.text = Text(list, item.label, Mathf.Min(34f, rowHeight * 0.55f), FontStyles.Normal, new Vector2(0f, 1f), new Vector2(1f, 1f));
                RectTransform rt = item.text.rectTransform;
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -i * rowHeight);
                rt.sizeDelta = new Vector2(0f, rowHeight);
                item.text.alignment = TextAlignmentOptions.Center;
                items.Add(item);
            }
            Select(0);
        }

        private void Select(int index)
        {
            if (items.Count == 0) return;
            selected = (index % items.Count + items.Count) % items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                bool on = i == selected;
                items[i].text.text = on ? "— " + items[i].label + " —" : items[i].label;
                items[i].text.color = on ? new Color(0.95f, 0.9f, 0.8f, 1f) : new Color(0.6f, 0.58f, 0.54f, 0.9f);
            }
        }

        private void Activate()
        {
            if (selected < 0 || selected >= items.Count) return;
            items[selected].action?.Invoke();
        }

        private void Flash(string message)
        {
            if (footer == null) return;
            footer.text = message;
            footerUntil = Time.unscaledTime + 4f;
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

        private TMP_Text Text(Transform parent, string text, float size, FontStyles style, Vector2 min, Vector2 max)
        {
            var t = Rect<TextMeshProUGUI>(parent, "Text", min, max, Vector2.zero, Vector2.zero);
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

#if UNITY_EDITOR
        public void Configure(TMP_FontAsset menuFont) => font = menuFont;
#endif
    }
}
