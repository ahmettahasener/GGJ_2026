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

        /// <summary>Puts the item back, as the exit key does (the autopilot uses it).</summary>
        public void Close()
        {
            if (item != null) returning = true;
        }

        private InspectableItem item;
        private Transform originalParent;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private Vector3 originalLocalPosition;
        private Quaternion originalLocalRotation;
        private Collider[] colliders;
        private bool[] colliderStates;
        private Quaternion held;           // item rotation relative to the camera
        private Quaternion present;        // the item's presenting pose, before the player turns it
        private float yaw;                 // turntable spin, degrees (mouse x)
        private float pitch;               // tilt toward/away from the camera, degrees (mouse y), clamped
        private float distance;
        private float blend;               // 0 = in the world, 1 = in front of the camera
        private bool returning;
        private int startFrame;
        private bool dragging;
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
            originalLocalPosition = t.localPosition;
            originalLocalRotation = t.localRotation;
            colliders = item.GetComponentsInChildren<Collider>();
            colliderStates = new bool[colliders.Length];
            for (int i = 0; i < colliders.Length; i++)
            {
                colliderStates[i] = colliders[i].enabled;
                colliders[i].enabled = false;
            }
            present = item.PresentRotation;
            held = present;
            yaw = 0f;
            pitch = 0f;
            distance = item.ViewDistance;
            blend = 0f;
            returning = false;
            dragging = false;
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
                // The cursor stays locked: a free cursor stopped the drag at the screen edge, and the
                // jump when it re-locked spun the item. The click that picked the item up does not
                // count as a drag; a new press does, and its first frame is skipped.
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                if (mouse.leftButton.wasPressedThisFrame && Time.frameCount > startFrame) dragging = true;
                else if (!mouse.leftButton.isPressed) dragging = false;
                else if (dragging)
                {
                    Vector2 delta = Vector2.ClampMagnitude(mouse.delta.ReadValue() * rotateSpeed, 12f);
                    // Turntable: spin about the screen's vertical, tilt about the screen's horizontal.
                    // Two plain angles (no accumulated quaternion), so no roll creeps in and right
                    // is always right.
                    yaw -= delta.x;
                    pitch = Mathf.Clamp(pitch + delta.y, -80f, 80f);
                    held = Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(yaw, Vector3.up) * present;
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
                inspectLight.transform.position = view.position + view.up * 0.45f - view.right * 0.35f;
                inspectLight.intensity = 0.35f * eased;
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
            // Back where it lay in whatever holds it (a drawer may have moved since).
            if (originalParent != null) t.SetLocalPositionAndRotation(originalLocalPosition, originalLocalRotation);
            else t.SetPositionAndRotation(originalPosition, originalRotation);
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i] != null) colliders[i].enabled = colliderStates[i];
            InspectableItem done = item;
            item = null;
            centreFor = null;
            if (overlay != null) overlay.alpha = 0f;
            if (inspectLight != null) inspectLight.enabled = false;
            if (Game.Player != null) Game.Player.RemoveLock(this);
            done.OnInspected();
            // Read and put back in a drawer: the drawer is pushed shut.
            SwitchableProp holder = originalParent != null ? originalParent.GetComponentInParent<SwitchableProp>() : null;
            if (holder != null && holder.Slides && holder.IsOn) holder.Set(false);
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
