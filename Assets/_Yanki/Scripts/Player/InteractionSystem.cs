using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Yanki.Core;
using Yanki.Dialogue;

namespace Yanki.Player
{
    /// <summary>Raycasts from the camera and triggers the IInteractable under the reticle (E or left click).</summary>
    public class InteractionSystem : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private float maxDistance = 2.4f;
        [SerializeField] private LayerMask layers = ~0;

        private IInteractable focused;

        public IInteractable Focused => focused;

        /// <summary>Raised when the interactable under the reticle changes (null = nothing).</summary>
        public event Action<IInteractable> FocusChanged;

        private void Awake()
        {
            if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
            if (motor == null) TryGetComponent(out motor);
        }

        private void Update()
        {
            DialogueRunner dialogue = Game.Dialogue;
            bool talking = dialogue != null && (dialogue.IsBusy || dialogue.LastClosedFrame == Time.frameCount);
            bool blocked = talking || (motor != null && motor.IsLookLocked);
            IInteractable hit = blocked ? null : Probe();
            SetFocus(hit);

            if (focused == null) return;

            bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                           || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            if (pressed) focused.Interact();
        }

        private IInteractable Probe()
        {
            if (viewCamera == null) return null;

            var ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hitInfo, maxDistance, layers, QueryTriggerInteraction.Collide)) return null;

            // Several on one object (a chore and its task marker): the first that can be used now.
            foreach (IInteractable interactable in hitInfo.collider.GetComponentsInParent<IInteractable>())
                if (interactable.CanInteract) return interactable;
            return null;
        }

        private void SetFocus(IInteractable next)
        {
            if (ReferenceEquals(next, focused)) return;
            focused = next;
            FocusChanged?.Invoke(focused);
        }
    }
}
