using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Yanki.UI
{
    /// <summary>
    /// A key hint at the bottom of the screen ("[G] Start the evening questioning") that stays up
    /// until the key is pressed. Built at runtime on its own overlay canvas (no scene object), uses
    /// the HUD's font; the player keeps moving freely while it is shown.
    /// </summary>
    public static class KeyPrompt
    {
        /// <summary>Shows the hint and waits for the key (and for canPress, if given, to be true).</summary>
        public static IEnumerator WaitFor(Key key, string text, System.Func<bool> canPress = null)
        {
            TMP_FontAsset font = null;
            foreach (TMP_Text existing in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (existing.font == null) continue;
                if (font == null || existing.font.name.Contains("Regular")) font = existing.font;
                if (font.name.Contains("Regular")) break;
            }

            var root = new GameObject("KeyPrompt");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 350;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var plateGo = new GameObject("Plate", typeof(RectTransform));
            plateGo.transform.SetParent(root.transform, false);
            var plate = plateGo.AddComponent<Image>();
            plate.color = new Color(0.03f, 0.03f, 0.04f, 0.72f);
            var rect = (RectTransform)plateGo.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.16f);
            rect.sizeDelta = new Vector2(760f, 74f);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(plateGo.transform, false);
            var label = labelGo.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = 32f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.92f, 0.88f, 0.8f, 1f);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;

            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                group.alpha = t / 0.35f;
                yield return null;
            }
            group.alpha = 1f;

            while (true)
            {
                // The hint sits where the subtitles are: it gives way to any line on screen and
                // comes back once the box is clear, so the two never print over each other.
                bool clear = Yanki.Core.Game.Dialogue == null || !Yanki.Core.Game.Dialogue.TextOnScreen;
                bool ready = clear && (canPress == null || canPress());
                // A slow pulse so it is not missed.
                float want = !clear ? 0f : ready ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f) : 0.35f;
                group.alpha = !clear ? Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 4f) : want;
                Keyboard k = Keyboard.current;
                if (ready && k != null && k[key].wasPressedThisFrame) break;
                // Automated test runs (dialogue on auto) do not wait for a key.
                if (ready && Yanki.Dialogue.DialogueRunner.AutoAdvance && group.alpha > 0.99f) break;
                yield return null;
            }
            Object.Destroy(root);
        }
    }
}
