using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yanki.Player;

namespace Yanki.UI
{
    /// <summary>Center reticle that brightens over an interactable and shows its prompt.</summary>
    public class InteractionHud : MonoBehaviour
    {
        [SerializeField] private InteractionSystem interaction;
        [SerializeField] private Image reticle;
        [SerializeField] private TMP_Text prompt;
        [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.35f);
        [SerializeField] private Color activeColor = new Color(1f, 1f, 1f, 0.95f);

        private void Start()
        {
            if (interaction == null) interaction = FindFirstObjectByType<InteractionSystem>();
            if (interaction != null) interaction.FocusChanged += HandleFocus;
            HandleFocus(null);
        }

        private void OnDestroy()
        {
            if (interaction != null) interaction.FocusChanged -= HandleFocus;
        }

        // The [E] prompt sits where the answer list appears: it steps aside while one is up.
        private void Update()
        {
            if (prompt == null) return;
            bool hide = Yanki.Core.Game.Dialogue != null && Yanki.Core.Game.Dialogue.Choosing;
            prompt.enabled = !hide;
        }

        private void HandleFocus(IInteractable target)
        {
            if (reticle != null)
            {
                reticle.color = target != null ? activeColor : idleColor;
                reticle.rectTransform.localScale = Vector3.one * (target != null ? 1.6f : 1f);
            }

            if (prompt != null) prompt.text = target != null ? $"[E] {target.Prompt}" : string.Empty;
        }
    }
}
