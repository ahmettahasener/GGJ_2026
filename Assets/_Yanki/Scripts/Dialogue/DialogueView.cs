using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yanki.Dialogue
{
    /// <summary>Bottom-of-screen subtitle box and the choice list. Pure presentation; DialogueRunner drives it.</summary>
    public class DialogueView : MonoBehaviour
    {
        [Header("Subtitle")]
        [SerializeField] private CanvasGroup root;
        [SerializeField] private Image panel;
        [SerializeField] private TMP_Text speakerName;
        [SerializeField] private TMP_Text body;
        [SerializeField] private GameObject continueMarker;

        [Header("Choices")]
        [SerializeField] private CanvasGroup choiceRoot;
        [SerializeField] private TMP_Text choicePrompt;
        [SerializeField] private Button[] choiceButtons;
        [SerializeField] private TMP_Text[] choiceLabels;

        [Header("Style")]
        [SerializeField] private Color faceNameColor = new Color(0.93f, 0.8f, 0.55f);
        [SerializeField] private Color radioNameColor = new Color(0.55f, 0.85f, 0.6f);
        [SerializeField] private Color bodyColor = new Color(0.9f, 0.88f, 0.82f);
        [SerializeField] private Color thoughtColor = new Color(0.72f, 0.74f, 0.8f);
        [SerializeField] private Color panelColor = new Color(0f, 0f, 0f, 0.55f);

        [Header("Motion")]
        [SerializeField] private float fadeSeconds = 0.22f;
        [SerializeField] private float hintPulseSpeed = 2.2f;

        [Header("History")]
        [SerializeField] private float historyRise = 62f;
        [SerializeField] private float historySlideSeconds = 0.3f;
        [SerializeField] private float historyHoldSeconds = 5f;

        private float rootTarget, choiceTarget;
        private TMP_Text continueText;
        private string currentName;
        private DialogueMode currentMode;

        // The line before, moved up above the box when someone else starts talking.
        private TMP_Text history;
        private CanvasGroup historyGroup;
        private Vector2 historyHome;
        private float historyAge = -1f;
        private float currentRise;

        public TMP_Text Body => body;

        /// <summary>True while the subtitle box is (or is becoming) visible.</summary>
        public bool IsShowing => rootTarget > 0.5f;

        private void Awake()
        {
            SetGroup(root, false, true);
            SetGroup(choiceRoot, false, true);
            if (continueMarker != null) continueText = continueMarker.GetComponent<TMP_Text>();
            BuildHistory();
        }

        private void BuildHistory()
        {
            if (body == null) return;
            GameObject copy = Instantiate(body.gameObject, body.transform.parent);
            copy.name = "HistoryLine";
            foreach (Transform child in copy.transform) Destroy(child.gameObject);
            history = copy.GetComponent<TMP_Text>();
            history.text = string.Empty;
            history.raycastTarget = false;
            historyGroup = copy.AddComponent<CanvasGroup>();
            historyGroup.alpha = 0f;
            historyGroup.interactable = false;
            historyGroup.blocksRaycasts = false;
            var rect = (RectTransform)copy.transform;
            historyHome = rect.anchoredPosition;
            // Behind the live line, so the slide never covers it.
            copy.transform.SetSiblingIndex(body.transform.GetSiblingIndex());
        }

        /// <summary>
        /// The line on screen slides up and dims (with who said it), making room for the next one
        /// below it; it fades after a few seconds. Nothing on screen is simply wiped away.
        /// </summary>
        public void PushHistory()
        {
            if (history == null || body == null || !IsShowing || root == null || root.alpha < 0.3f) return;
            string text = body.text;
            if (string.IsNullOrEmpty(text) || body.maxVisibleCharacters <= 0) return;
            string who = currentMode == DialogueMode.Thought || string.IsNullOrEmpty(currentName) ? null : currentName;
            history.text = who != null ? "<size=80%><color=#c9b48a>" + who + ":</color></size> " + text : text;
            history.fontStyle = body.fontStyle;
            history.color = body.color;
            history.maxVisibleCharacters = 99999;
            // Rise by the old line's own height (two lines need twice the room) plus a clear gap.
            float width = ((RectTransform)history.transform).rect.width;
            float tall = history.GetPreferredValues(history.text, width > 1f ? width : 1200f, 0f).y;
            currentRise = Mathf.Max(historyRise, tall + 22f);
            historyAge = 0f;
        }

        public void ClearHistory()
        {
            historyAge = -1f;
            if (historyGroup != null) historyGroup.alpha = 0f;
        }

        private void UpdateHistory()
        {
            if (history == null || historyAge < 0f) return;
            historyAge += Time.unscaledDeltaTime;
            var rect = (RectTransform)history.transform;
            float slide = Mathf.SmoothStep(0f, 1f, historyAge / Mathf.Max(0.01f, historySlideSeconds));
            rect.anchoredPosition = historyHome + Vector2.up * currentRise * slide;
            float fadeOut = 1f - Mathf.Clamp01((historyAge - historyHoldSeconds) / 0.8f);
            historyGroup.alpha = Mathf.Lerp(0.95f, 0.5f, slide) * fadeOut;
            if (fadeOut <= 0f)
            {
                historyAge = -1f;
                historyGroup.alpha = 0f;
            }
        }

        private void Update()
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds);
            if (root != null) root.alpha = Mathf.MoveTowards(root.alpha, rootTarget, step);
            if (choiceRoot != null) choiceRoot.alpha = Mathf.MoveTowards(choiceRoot.alpha, choiceTarget, step);
            UpdateHistory();

            // The "continue" hint breathes slowly instead of blinking.
            if (continueText != null && continueMarker.activeSelf)
            {
                float pulse = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * hintPulseSpeed));
                continueText.alpha = pulse * 0.6f;
            }
        }

        public void Show(DialogueMode mode, string displayName)
        {
            SetGroup(root, true);
            currentName = displayName;
            currentMode = mode;
            bool hasName = !string.IsNullOrEmpty(displayName) && mode != DialogueMode.Thought;

            if (speakerName != null)
            {
                speakerName.gameObject.SetActive(hasName);
                speakerName.text = mode == DialogueMode.Radio ? $"{displayName}  <size=70%>[TELSİZ]</size>" : displayName;
                speakerName.color = mode == DialogueMode.Radio ? radioNameColor : faceNameColor;
            }

            if (body != null)
            {
                body.color = mode == DialogueMode.Thought ? thoughtColor : bodyColor;
                body.fontStyle = mode == DialogueMode.Thought ? FontStyles.Italic : FontStyles.Normal;
            }

            if (panel != null)
            {
                // Thoughts and barks float without a box.
                bool boxed = mode == DialogueMode.Face || mode == DialogueMode.Radio;
                panel.color = boxed ? panelColor : Color.clear;
            }

            SetContinue(false);
        }

        public void Hide()
        {
            SetGroup(root, false);
            ClearHistory();
        }

        public void SetContinue(bool visible)
        {
            if (continueMarker != null) continueMarker.SetActive(visible);
        }

        public void ShowChoices(string prompt, string[] options, Action<int> onPicked)
        {
            SetGroup(choiceRoot, true);
            if (choicePrompt != null) choicePrompt.text = prompt ?? string.Empty;
            EnsureButtons(options.Length);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool used = i < options.Length;
                choiceButtons[i].gameObject.SetActive(used);
                choiceButtons[i].onClick.RemoveAllListeners();
                if (!used) continue;

                int index = i;
                choiceLabels[i].text = $"{i + 1}. {options[i]}";
                choiceButtons[i].onClick.AddListener(() => onPicked?.Invoke(index));
            }
        }

        /// <summary>Door questions offer up to seven answers: clone the last button for the extra ones.</summary>
        private void EnsureButtons(int count)
        {
            if (choiceButtons == null || choiceButtons.Length == 0 || choiceButtons.Length >= count) return;
            var buttons = new System.Collections.Generic.List<Button>(choiceButtons);
            var labels = new System.Collections.Generic.List<TMP_Text>(choiceLabels);
            Button template = choiceButtons[choiceButtons.Length - 1];
            while (buttons.Count < count)
            {
                Button copy = Instantiate(template, template.transform.parent);
                copy.name = "Choice" + buttons.Count;
                buttons.Add(copy);
                labels.Add(copy.GetComponentInChildren<TMP_Text>(true));
            }
            choiceButtons = buttons.ToArray();
            choiceLabels = labels.ToArray();
        }

        public void HideChoices()
        {
            foreach (Button button in choiceButtons) button.onClick.RemoveAllListeners();
            SetGroup(choiceRoot, false);
        }

        private void SetGroup(CanvasGroup group, bool visible, bool instant = false)
        {
            if (group == null) return;
            if (group == root) rootTarget = visible ? 1f : 0f;
            else if (group == choiceRoot) choiceTarget = visible ? 1f : 0f;
            if (instant) group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }
}
