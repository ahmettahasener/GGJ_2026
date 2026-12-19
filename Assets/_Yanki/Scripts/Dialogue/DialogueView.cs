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

        private float rootTarget, choiceTarget;
        private TMP_Text continueText;

        public TMP_Text Body => body;

        private void Awake()
        {
            SetGroup(root, false, true);
            SetGroup(choiceRoot, false, true);
            if (continueMarker != null) continueText = continueMarker.GetComponent<TMP_Text>();
        }

        private void Update()
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds);
            if (root != null) root.alpha = Mathf.MoveTowards(root.alpha, rootTarget, step);
            if (choiceRoot != null) choiceRoot.alpha = Mathf.MoveTowards(choiceRoot.alpha, choiceTarget, step);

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

        public void Hide() => SetGroup(root, false);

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
