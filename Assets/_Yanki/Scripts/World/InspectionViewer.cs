using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Yanki.Core;
using Yanki.Player;

namespace Yanki.World
{
    /// <summary>
    /// Survival-horror style item inspection: the item glides in front of the camera, the world
    /// behind dims, left-drag turns it, the wheel brings it closer, E / right click / Esc puts it
    /// back where it was. A small light travels with the camera so items read in dark rooms.
    /// </summary>
    public class InspectionViewer : MonoBehaviour
    {
        [SerializeField] private CanvasGroup overlay;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text descriptionLabel;
        [SerializeField] private TMP_Text transcriptLabel;
        [SerializeField] private Light inspectLight;
        [SerializeField] private float rotateSpeed = 0.25f;
        [SerializeField] private float moveTime = 0.25f;
        [SerializeField] private AudioClip pickUpSound;

        public static InspectionViewer Instance { get; private set; }

        public bool IsInspecting => item != null;

        private InspectableItem item;
        private Transform originalParent;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private Collider[] colliders;
        private bool[] colliderStates;
        private Quaternion held;           // item rotation relative to the camera
        private float distance;
        private float blend;               // 0 = in the world, 1 = in front of the camera
        private bool returning;
        private int startFrame;
        private AudioSource audioSource;

        private void Awake()
        {
            Instance = this;
            if (overlay != null) overlay.alpha = 0f;
            if (inspectLight != null) inspectLight.enabled = false;
            audioSource = GetComponent<AudioSource>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Inspect(InspectableItem target)
        {
            if (item != null || target == null) return;
            item = target;
            Transform t = item.transform;
            originalParent = t.parent;
            originalPosition = t.position;
            originalRotation = t.rotation;
            colliders = item.GetComponentsInChildren<Collider>();
            colliderStates = new bool[colliders.Length];
            for (int i = 0; i < colliders.Length; i++)
            {
                colliderStates[i] = colliders[i].enabled;
                colliders[i].enabled = false;
            }
            held = item.PresentRotation;
            distance = item.ViewDistance;
            blend = 0f;
            returning = false;
            startFrame = Time.frameCount;

            if (Game.Player != null) Game.Player.AddLock(this, PlayerLock.All);
            if (titleLabel != null) titleLabel.text = item.Title;
            if (descriptionLabel != null) descriptionLabel.text = item.Description;
            if (transcriptLabel != null) transcriptLabel.text = item.Transcript;
            if (inspectLight != null) inspectLight.enabled = true;
            if (audioSource != null && pickUpSound != null) audioSource.PlayOneShot(pickUpSound, 0.6f);
        }

        private void Update()
        {
            if (item == null) return;
            Camera cam = Camera.main;
            if (cam == null) { Finish(); return; }

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (!returning && Time.frameCount > startFrame + 1)
            {
                bool exit = (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
                            || (mouse != null && mouse.rightButton.wasPressedThisFrame);
                if (exit) returning = true;
            }

            if (!returning && mouse != null)
            {
                if (mouse.leftButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue() * rotateSpeed;
                    // Turn around the camera's axes, so dragging always feels the same way round.
                    held = Quaternion.AngleAxis(-delta.x, Vector3.up) * Quaternion.AngleAxis(delta.y, Vector3.right) * held;
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 0.04f, item.ViewDistance * 0.55f, item.ViewDistance * 1.6f);
            }

            blend = Mathf.MoveTowards(blend, returning ? 0f : 1f, Time.unscaledDeltaTime / moveTime);
            float eased = blend * blend * (3f - 2f * blend);

            Transform view = cam.transform;
            Vector3 anchor = view.position + view.forward * distance;
            Quaternion facing = view.rotation * held;
            Transform t = item.transform;
            // Rotate around the item's visual centre, not its pivot (pivots sit at the base).
            Vector3 centreOffset = CentreOffset(t);
            t.SetPositionAndRotation(Vector3.Lerp(originalPosition, anchor, eased), Quaternion.Slerp(originalRotation, facing, eased));
            t.position -= (t.rotation * centreOffset) * eased;

            if (overlay != null) overlay.alpha = eased;
            if (inspectLight != null)
            {
                inspectLight.transform.position = view.position + view.up * 0.25f - view.right * 0.2f;
                inspectLight.intensity = 1.3f * eased;
            }

            if (returning && blend <= 0f) Finish();
        }

        private Vector3 localCentre;
        private InspectableItem centreFor;

        private Vector3 CentreOffset(Transform t)
        {
            if (centreFor == item) return localCentre;
            centreFor = item;
            var renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return localCentre = Vector3.zero;
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            // Measured in the item's local frame (scaled), at its current pose.
            return localCentre = Quaternion.Inverse(t.rotation) * (b.center - t.position);
        }

        private void Finish()
        {
            if (item == null) return;
            Transform t = item.transform;
            t.SetParent(originalParent, true);
            t.SetPositionAndRotation(originalPosition, originalRotation);
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i] != null) colliders[i].enabled = colliderStates[i];
            InspectableItem done = item;
            item = null;
            centreFor = null;
            if (overlay != null) overlay.alpha = 0f;
            if (inspectLight != null) inspectLight.enabled = false;
            if (Game.Player != null) Game.Player.RemoveLock(this);
            done.OnInspected();
        }

#if UNITY_EDITOR
        public void Configure(CanvasGroup group, TMP_Text title, TMP_Text description, TMP_Text transcript, Light light)
        {
            overlay = group;
            titleLabel = title;
            descriptionLabel = description;
            transcriptLabel = transcript;
            inspectLight = light;
        }
#endif
    }
}
