using UnityEngine;
using UnityEngine.InputSystem;
using Yanki.Core;

namespace Yanki.World
{
    /// <summary>
    /// The operator's flashlight: a spot light on the camera. Owned once picked up from the radio
    /// desk (a world flag, so it survives day changes); L switches it on and off. The beam sways a
    /// little behind the view and flickers now and then when the batteries are cold.
    /// </summary>
    public class Flashlight : MonoBehaviour
    {
        public const string OwnedFlag = "has_flashlight";

        [SerializeField] private Light beam;
        [SerializeField] private AudioSource clickSource;
        [SerializeField] private AudioClip clickClip;
        [SerializeField] private float lag = 12f;
        [Tooltip("The torch in the operator's hand, low in the bottom right of the view; shown while it is on.")]
        [SerializeField] private GameObject heldModel;

        private bool on;
        private Quaternion smoothed;
        private Vector3 restLocal;
        private readonly RaycastHit[] wallHits = new RaycastHit[8];
        private float flickerTimer = 20f;

        public static Flashlight Instance { get; private set; }
        /// <summary>The operator always has it on them: L works from the first minute.</summary>
        public static bool Owned => true;
        public bool IsOn => on;

        private void Awake()
        {
            Instance = this;
            if (beam != null) beam.enabled = false;
            if (heldModel != null) heldModel.SetActive(false);
            smoothed = transform.rotation;
            restLocal = transform.localPosition;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Picked up: owned from now on, and switched on so the player sees it works.</summary>
        public void Grant()
        {
            if (Game.World != null) Game.World.SetFlag(OwnedFlag);
            SetOn(true);
        }

        public void SetOn(bool value)
        {
            on = value && Owned;
            if (beam != null) beam.enabled = on;
            if (heldModel != null) heldModel.SetActive(on);
            if (clickSource != null && clickClip != null) clickSource.PlayOneShot(clickClip, 0.5f);
        }

        private void LateUpdate()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.lKey.wasPressedThisFrame && Owned) SetOn(!on);
            if (!on && beam != null && beam.enabled) beam.enabled = false;
            if (heldModel != null && heldModel.activeSelf != on) heldModel.SetActive(on);
            if (beam == null || !on) return;
            KeepOutOfWalls();

            // The hand lags the head a touch.
            Transform parent = transform.parent;
            Quaternion want = parent != null ? parent.rotation : transform.rotation;
            smoothed = Quaternion.Slerp(smoothed, want, 1f - Mathf.Exp(-lag * Time.deltaTime));
            transform.rotation = smoothed;

            flickerTimer -= Time.deltaTime;
            if (flickerTimer < 0f)
            {
                beam.intensity = Random.value < 0.5f ? 0.2f * BaseIntensity : BaseIntensity;
                if (flickerTimer < -0.35f)
                {
                    beam.intensity = BaseIntensity;
                    flickerTimer = Random.Range(25f, 70f);
                }
            }
        }

        /// <summary>
        /// The lamp sits a forearm ahead of the eyes. Up against a wall or a door that would put
        /// it (and its light) on the far side: the hand draws back instead, toward the face.
        /// </summary>
        private void KeepOutOfWalls()
        {
            Transform parent = transform.parent;
            if (parent == null) return;
            Vector3 from = parent.position;
            Vector3 rest = parent.TransformPoint(restLocal);
            Vector3 dir = rest - from;
            float length = dir.magnitude;
            if (length < 0.01f) return;
            dir /= length;
            float allowed = length;
            int count = Physics.SphereCastNonAlloc(from, 0.06f, dir, wallHits, length + 0.05f, ~0, QueryTriggerInteraction.Ignore);
            Transform root = transform.root;
            for (int i = 0; i < count; i++)
            {
                if (wallHits[i].collider == null || wallHits[i].collider.transform.IsChildOf(root)) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0f, wallHits[i].distance - 0.05f));
            }
            float t = allowed / length;
            Vector3 want = restLocal * t;
            transform.localPosition = Vector3.Lerp(transform.localPosition, want, t < 1f ? 1f : 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        private float BaseIntensity => beam != null ? beamIntensity : 0f;
        [SerializeField] private float beamIntensity = 6f;

#if UNITY_EDITOR
        public void SetHeldModel(GameObject model) => heldModel = model;

        public void Configure(Light light, AudioSource source, AudioClip click, float intensity)
        {
            beam = light;
            clickSource = source;
            clickClip = click;
            beamIntensity = intensity;
        }
#endif
    }
}
