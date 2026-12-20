using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yanki.Core;
using Yanki.Player;

namespace Yanki.UI
{
    /// <summary>
    /// A typed sheet of rules, pinned over the screen once: the tower's house rules, shown the
    /// first time the operator lets someone in. Built at runtime on its own overlay canvas (no
    /// scene object), uses the HUD's font, holds the player still until it is dismissed.
    /// </summary>
    public static class RulesCard
    {
        public static bool IsOpen { get; private set; }

        public static IEnumerator Show(string title, string[] rules, string footer)
        {
            var key = new object();
            PlayerMotor player = Game.Player;
            if (player != null) player.AddLock(key, PlayerLock.All);
            IsOpen = true;

            TMP_FontAsset font = null;
            foreach (TMP_Text existing in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (existing.font == null) continue;
                // The upright face; italics only for the footer note.
                if (font == null || existing.font.name.Contains("Regular")) font = existing.font;
                if (font.name.Contains("Regular")) break;
            }

            var root = new GameObject("RulesCard");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            Image dim = Rect<Image>(root.transform, "Dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dim.color = new Color(0f, 0f, 0f, 0.72f);

            // An old sheet of paper, slightly crooked.
            Image paper = Rect<Image>(root.transform, "Paper", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 960f));
            paper.color = new Color(0.82f, 0.78f, 0.68f, 1f);
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            Image edge = Rect<Image>(paper.transform, "Stain", new Vector2(0f, 0f), new Vector2(1f, 0.16f), Vector2.zero, Vector2.zero);
            edge.color = new Color(0.55f, 0.47f, 0.33f, 0.18f);

            TMP_Text heading = Text(paper.transform, font, title, 46f, FontStyles.Bold, new Vector2(0.08f, 0.84f), new Vector2(0.92f, 0.95f));
            heading.alignment = TextAlignmentOptions.Center;

            var body = new System.Text.StringBuilder();
            for (int i = 0; i < rules.Length; i++) body.Append(i + 1).Append(". ").Append(rules[i]).Append(i < rules.Length - 1 ? "\n\n" : "");
            TMP_Text list = Text(paper.transform, font, body.ToString(), 28f, FontStyles.Normal, new Vector2(0.08f, 0.13f), new Vector2(0.92f, 0.83f));
            list.enableAutoSizing = true;
            list.fontSizeMin = 20f;
            list.fontSizeMax = 28f;
            list.alignment = TextAlignmentOptions.TopLeft;
            list.lineSpacing = 4f;

            TMP_Text foot = Text(paper.transform, font, footer, 24f, FontStyles.Italic, new Vector2(0.06f, 0.025f), new Vector2(0.94f, 0.105f));
            foot.alignment = TextAlignmentOptions.Center;
            foot.color = new Color(0.25f, 0.2f, 0.15f, 0.85f);

            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                group.alpha = t / 0.5f;
                yield return null;
            }
            group.alpha = 1f;

            // Read it first: dismissing only works after a moment.
            yield return new WaitForSecondsRealtime(1.5f);
            while (!Dismissed()) yield return null;

            for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1f - t / 0.4f;
                yield return null;
            }
            Object.Destroy(root);
            IsOpen = false;
            if (player != null) player.RemoveLock(key);
        }

        private static bool Dismissed()
        {
            // Automated test runs (dialogue on auto) read it as dismissed.
            if (Yanki.Dialogue.DialogueRunner.AutoAdvance) return true;
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            return (k != null && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame))
                   || (m != null && m.leftButton.wasPressedThisFrame);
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

        private static TMP_Text Text(Transform parent, TMP_FontAsset font, string text, float size, FontStyles style, Vector2 min, Vector2 max)
        {
            var t = Rect<TextMeshProUGUI>(parent, "Text", min, max, Vector2.zero, Vector2.zero);
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = new Color(0.12f, 0.1f, 0.08f, 1f);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }
    }
}
