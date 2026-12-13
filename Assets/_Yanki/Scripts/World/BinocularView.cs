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
        [SerializeField] private float seenSeconds = 0.8f;

        private Camera viewCamera;
        private float previousFov;
        private float fov;
        private int enteredFrame;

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
            if (Game.Player != null)
            {
                Game.Player.AddLock(this, PlayerLock.Move);
                Game.Player.LookScale = fov / previousFov;
            }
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
            if (exit || interrupted) Exit();
        }

        private void DetectTargets()
        {
            Transform eye = viewCamera.transform;
            float tolerance = viewCamera.fieldOfView * 0.22f;
            IReadOnlyList<BinocularTarget> targets = BinocularTarget.All;
            for (int i = 0; i < targets.Count; i++)
            {
                BinocularTarget target = targets[i];
                if (target.IsSeen) continue;
                Vector3 to = target.transform.position - eye.position;
                bool inView = to.magnitude < target.MaxDistance && Vector3.Angle(eye.forward, to) < tolerance + target.ExtraAngle;
                target.Watch(inView ? Time.deltaTime : -Time.deltaTime);
                if (target.WatchedSeconds >= seenSeconds)
                {
                    target.MarkSeen();
                    if (Game.Tasks != null) Game.Tasks.Report(TaskCompletion.Interact, target.Id);
                    TaskTarget.RaiseInteracted(target.Id);
                    TargetSeen?.Invoke(target.Id);
                }
            }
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
        }

        private void OnDisable() => Exit();

#if UNITY_EDITOR
        public void Configure(CanvasGroup overlayGroup) => overlay = overlayGroup;
#endif
    }
}
