using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// The lookout's binoculars. Using them narrows the camera (scroll to zoom), shows the
    /// binocular overlay (Yanki/UI/Binoculars shader) and slows the mouse. Things marked with
    /// BinocularTarget count as "seen" after they stay near the centre of the view for a moment.
    /// E, Esc or right click puts them down.
    /// </summary>
    public class BinocularView : MonoBehaviour, IInteractable
    {
        [SerializeField] private string targetId = "binoculars";
        [SerializeField] private CanvasGroup overlay;
        [SerializeField] private Vector2 fovRange = new Vector2(5f, 16f);
        [SerializeField] private float startFov = 11f;
        [SerializeField] private float seenSeconds = 0.45f;
        [Tooltip("Walking further than this from the stand puts the binoculars back.")]
        [SerializeField] private float carryRange = 9f;

        private Camera viewCamera;
        private float previousFov;
        private float fov;
        private int enteredFrame;
        [Tooltip("The pair lying on the table: hidden while they are in the player's hands.")]
        [SerializeField] private GameObject heldProp;

        /// <summary>True while the player is looking through the binoculars.</summary>
        public static bool Active { get; private set; }

        public static event Action<string> TargetSeen;

        public string Prompt => "Dürbünle bak";

        public bool CanInteract => !Active;

        private void Awake()
        {
            if (overlay != null)
            {
                overlay.alpha = 0f;
                overlay.gameObject.SetActive(false);
            }
        }

        public void Interact()
        {
            if (Active) return;
            viewCamera = Camera.main;
            if (viewCamera == null) return;

            Active = true;
            enteredFrame = Time.frameCount;
            previousFov = viewCamera.fieldOfView;
            fov = startFov;
            viewCamera.fieldOfView = fov;
            // In the hands now: the pair on the table goes, and the player can walk along the parapet.
            if (heldProp != null) heldProp.SetActive(false);
            if (Game.Player != null) Game.Player.LookScale = fov / previousFov;
            if (overlay != null)
            {
                overlay.gameObject.SetActive(true);
                overlay.alpha = 1f;
            }

            if (Game.Tasks != null) Game.Tasks.Report(TaskCompletion.Interact, targetId);
            TaskTarget.RaiseInteracted(targetId);
        }

        private void Update()
        {
            if (!Active || viewCamera == null) return;

            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) fov = Mathf.Clamp(fov - Mathf.Sign(scroll) * 1.2f, fovRange.x, fovRange.y);
            }
            viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, fov, 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (Game.Player != null) Game.Player.LookScale = viewCamera.fieldOfView / Mathf.Max(1f, previousFov);

            DetectTargets();

            bool exit = Time.frameCount != enteredFrame &&
                        ((keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
                         || (mouse != null && mouse.rightButton.wasPressedThisFrame));
            bool interrupted = Game.Flow != null && Game.Flow.Phase == GamePhase.Ending;
            if (Game.Player != null && Vector3.Distance(Game.Player.transform.position, transform.position) > carryRange) interrupted = true;
            if (exit || interrupted) Exit();
        }

        /// <summary>
        /// Anything inside the binocular frame counts, not just the dead centre. A target keeps
        /// reporting while it is in view, so seeing it before the task asked for it does not lock
        /// the task later (the old bug: seen once, never reported again).
        /// </summary>
        private void DetectTargets()
        {
            IReadOnlyList<BinocularTarget> targets = BinocularTarget.All;
            for (int i = 0; i < targets.Count; i++)
            {
                BinocularTarget target = targets[i];
                bool inView = InFrame(target);
                target.Watch(inView ? Time.deltaTime : -Time.deltaTime * 2f);
                if (target.WatchedSeconds < seenSeconds) continue;
                bool first = !target.IsSeen;
                if (first || Time.time - target.LastReported > 1.5f)
                {
                    target.MarkSeen();
                    if (Game.Tasks != null) Game.Tasks.Report(TaskCompletion.Interact, target.Id);
                    TaskTarget.RaiseInteracted(target.Id);
                    if (first) TargetSeen?.Invoke(target.Id);
                }
            }
        }

        /// <summary>Inside the two lenses (the overlay covers most of the screen) and in range.</summary>
        private bool InFrame(BinocularTarget target)
        {
            Vector3 point = target.Centre;
            Vector3 to = point - viewCamera.transform.position;
            if (to.magnitude > target.MaxDistance) return false;
            Vector3 v = viewCamera.WorldToViewportPoint(point);
            if (v.z <= 0f) return false;
            float x = (v.x - 0.5f) / 0.46f, y = (v.y - 0.5f) / 0.44f;
            return x * x + y * y <= 1f + target.ExtraAngle * 0.05f;
        }

        public void Exit()
        {
            if (!Active) return;
            Active = false;
            if (viewCamera != null) viewCamera.fieldOfView = previousFov;
            if (Game.Player != null)
            {
                Game.Player.RemoveLock(this);
                Game.Player.LookScale = 1f;
            }
            if (overlay != null)
            {
                overlay.alpha = 0f;
                overlay.gameObject.SetActive(false);
            }
            if (heldProp != null) heldProp.SetActive(true);
        }

        private void OnDisable() => Exit();

#if UNITY_EDITOR
        public void Configure(CanvasGroup overlayGroup, GameObject prop = null)
        {
            overlay = overlayGroup;
            heldProp = prop;
        }
#endif
    }
}
