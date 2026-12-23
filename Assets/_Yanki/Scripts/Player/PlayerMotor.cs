using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Yanki.Core;

namespace Yanki.Player
{
    [Flags]
    public enum PlayerLock
    {
        None = 0,
        Move = 1,
        Look = 2,
        All = Move | Look
    }

    /// <summary>
    /// First-person walk/run and mouse look. Systems that need the player frozen
    /// (dialogue, car ride, sleep) add a lock with themselves as the key.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 2.3f;
        [SerializeField] private float runSpeed = 4.4f;
        [SerializeField] private float acceleration = 12f;
        [SerializeField] private float gravity = -18f;

        [Header("Look")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float mouseSensitivity = 0.08f;
        [SerializeField] private float pitchLimit = 85f;

        [Header("Head bob")]
        [SerializeField] private float bobAmplitude = 0.035f;
        [SerializeField] private float bobFrequency = 1.8f;

        private readonly Dictionary<object, PlayerLock> locks = new Dictionary<object, PlayerLock>();
        private CharacterController controller;
        private Vector3 planarVelocity;
        private float verticalVelocity;
        private float pitch;
        private float bobPhase;
        private Vector3 pivotRestLocal;

        public bool IsRunning { get; private set; }
        public float PlanarSpeed => planarVelocity.magnitude;
        public Transform CameraPivot => cameraPivot;
        public float Pitch => pitch;
        public bool IsLookLocked => (CurrentLock & PlayerLock.Look) != 0;
        public bool IsHeld => CurrentLock != PlayerLock.None;

        /// <summary>Multiplies mouse look (binoculars slow it down with the zoom).</summary>
        public float LookScale { get; set; } = 1f;

        /// <summary>Raised each footstep (for footstep audio).</summary>
        public event Action Footstep;

        private PlayerLock CurrentLock
        {
            get
            {
                PlayerLock combined = PlayerLock.None;
                foreach (PlayerLock value in locks.Values) combined |= value;
                return combined;
            }
        }

        private void Awake()
        {
            Game.Register(this);
            controller = GetComponent<CharacterController>();
            if (cameraPivot == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }

            if (cameraPivot != null)
            {
                pivotRestLocal = cameraPivot.localPosition;
                pitch = NormalizeAngle(cameraPivot.localEulerAngles.x);
            }
        }

        private void OnEnable() => RefreshCursor();

        private void Update()
        {
            PlayerLock current = CurrentLock;
            if ((current & PlayerLock.Look) == 0) HandleLook();
            HandleMovement((current & PlayerLock.Move) == 0);
        }

        public void AddLock(object key, PlayerLock mode)
        {
            if (key == null) return;
            locks[key] = mode;
            RefreshCursor();
        }

        public void RemoveLock(object key)
        {
            if (key == null) return;
            locks.Remove(key);
            RefreshCursor();
        }

        /// <summary>Moves the player instantly (ladder to roof, scripted wake-up spots).</summary>
        public void Teleport(Vector3 position, Quaternion bodyRotation)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, bodyRotation.eulerAngles.y, 0f));
            controller.enabled = true;
            planarVelocity = Vector3.zero;
            verticalVelocity = 0f;
        }

        /// <summary>Test hook (autopilot): movement input instead of the keyboard (x strafe, y forward).</summary>
        public Vector2 AutoInput { get; set; }

        /// <summary>Test hook (autopilot): run while moving forward.</summary>
        public bool AutoRun { get; set; }

        public void SetPitch(float degrees)
        {
            float limit = pitchCap > 0f ? Mathf.Min(pitchLimit, pitchCap) : pitchLimit;
            pitch = Mathf.Clamp(degrees, -limit, limit);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void HandleLook()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || cameraPivot == null) return;

            Vector2 delta = mouse.delta.ReadValue() * (mouseSensitivity * LookScale);
            transform.Rotate(0f, delta.x, 0f);
            if (yawLimit > 0f) ClampYaw();
            SetPitch(pitch - delta.y);
        }

        private float yawLimit;
        private float yawCentre;
        private float pitchCap;

        /// <summary>
        /// Keeps the head within reach of where it faces now (seated in the car, standing before
        /// someone questioned): at most yawDegrees either way, pitchDegrees up or down. Seated
        /// (parented to a seat), the seat's forward is the centre.
        /// </summary>
        public void LimitLook(float yawDegrees, float pitchDegrees)
        {
            yawLimit = Mathf.Max(0f, yawDegrees);
            yawCentre = transform.eulerAngles.y;
            pitchCap = Mathf.Max(0f, pitchDegrees);
            if (yawLimit > 0f) ClampYaw();
            SetPitch(pitch);
        }

        public void ClearLookLimit()
        {
            yawLimit = 0f;
            pitchCap = 0f;
        }

        private void ClampYaw()
        {
            if (transform.parent != null)
            {
                float off = Mathf.Clamp(Mathf.DeltaAngle(0f, transform.localEulerAngles.y), -yawLimit, yawLimit);
                transform.localRotation = Quaternion.Euler(0f, off, 0f);
                return;
            }
            float worldOff = Mathf.Clamp(Mathf.DeltaAngle(yawCentre, transform.eulerAngles.y), -yawLimit, yawLimit);
            transform.rotation = Quaternion.Euler(0f, yawCentre + worldOff, 0f);
        }

        private void HandleMovement(bool inputAllowed)
        {
            Vector2 input = Vector2.zero;
            IsRunning = false;

            Keyboard keyboard = Keyboard.current;
            if (inputAllowed && keyboard != null)
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
                input = Vector2.ClampMagnitude(input, 1f);
                IsRunning = keyboard.leftShiftKey.isPressed && input.y > 0.1f;
            }
            // The autopilot walks with the same controller (collisions, steps, doors) as a player.
            if (inputAllowed && AutoInput.sqrMagnitude > 0.0001f)
            {
                input = Vector2.ClampMagnitude(AutoInput, 1f);
                IsRunning = AutoRun && input.y > 0.1f;
            }

            // Seated (car intro) or mid-teleport: the controller is off, nothing to move.
            if (!controller.enabled)
            {
                planarVelocity = Vector3.zero;
                verticalVelocity = 0f;
                return;
            }

            float speed = IsRunning ? runSpeed : walkSpeed;
            Vector3 desired = (transform.right * input.x + transform.forward * input.y) * speed;
            planarVelocity = Vector3.MoveTowards(planarVelocity, desired, acceleration * Time.deltaTime);

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;

            controller.Move((planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
            UpdateHeadBob();
        }

        private void UpdateHeadBob()
        {
            if (cameraPivot == null) return;

            float speed = planarVelocity.magnitude;
            if (speed > 0.2f && controller.isGrounded)
            {
                float previous = bobPhase;
                // One step per half cycle, at a real stride: ~0.8 m walking (about 2.8 steps/s),
                // ~1.5 m running (about 3 steps/s, longer and heavier rather than frantic).
                float stride = Mathf.Lerp(0.82f, 1.5f, Mathf.InverseLerp(walkSpeed, runSpeed, speed));
                bobPhase += Time.deltaTime * (speed / stride) * Mathf.PI;
                if (Mathf.Floor(previous / Mathf.PI) != Mathf.Floor(bobPhase / Mathf.PI)) Footstep?.Invoke();
            }
            else
            {
                bobPhase = Mathf.MoveTowards(bobPhase, Mathf.Round(bobPhase / Mathf.PI) * Mathf.PI, Time.deltaTime * 4f);
            }

            float offset = Mathf.Abs(Mathf.Sin(bobPhase)) * bobAmplitude * Mathf.Clamp(speed / walkSpeed, 0f, 1.6f);
            cameraPivot.localPosition = pivotRestLocal + Vector3.up * offset;
        }

        private void RefreshCursor()
        {
            bool lookLocked = IsLookLocked;
            Cursor.lockState = lookLocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = lookLocked;
        }

        private static float NormalizeAngle(float angle) => angle > 180f ? angle - 360f : angle;
    }
}
