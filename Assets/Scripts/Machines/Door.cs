using UnityEngine;
using GGJ_2026.Managers;
using System.Collections;
using GGJ_2026.Interactions;
using GGJ_2026.UI;

namespace GGJ_2026.Machines
{
    public class Door : MachineBase
    {
        [Header("Door Settings")]
        [SerializeField] private float _openAngle = 90f; 
        [SerializeField] private float _openDuration = 1.0f; 
        [SerializeField] private bool _isOpen = false; 
        [SerializeField] private bool canOpenable = true;

        [SerializeField] AudioClip doorOpen;
        [SerializeField] AudioClip doorLock;
        
        public bool CanOpen
        {
            get => canOpenable;
            set => canOpenable = value;
        }

        [Header("Pivot Settings")]
        [SerializeField] private Transform _doorPivot; 

        private bool _isAnimating = false;
        private Quaternion _closedRotation;
        private Quaternion _openRotation;

        private void Awake()
        {
            _electricityCost = 0f; 

            if (_doorPivot == null)
            {
                _doorPivot = transform;
            }

            _closedRotation = _doorPivot.localRotation;
            _openRotation = _closedRotation * Quaternion.Euler(0f, _openAngle, 0f);
        }

        private void Start()
        {
            if (_isOpen)
            {
                _doorPivot.localRotation = _openRotation;
            }
        }

        public override string GetInteractionText()
        {
            return canOpenable ? base.GetInteractionText() : "Door Locked";
        }

        public override void OnInteract()
        {
            if (!canOpenable)
            {
                if (doorLock != null) PlayMachineSound(doorLock);
                return;
            }

            if (_isAnimating) return;

            if (_isOpen)
            {
                StartCoroutine(CloseDoor());
            }
            else
            {
                StartCoroutine(OpenDoor());
            }
        }

        private IEnumerator OpenDoor()
        {
            if (doorOpen != null) PlayMachineSound(doorOpen);

            _isAnimating = true;

            float elapsed = 0f;
            Quaternion startRotation = _doorPivot.localRotation;

            while (elapsed < _openDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / _openDuration;
                t = 1f - Mathf.Pow(1f - t, 3);
                _doorPivot.localRotation = Quaternion.Slerp(startRotation, _openRotation, t);
                yield return null;
            }

            _doorPivot.localRotation = _openRotation;
            _isOpen = true;
            _isAnimating = false;
        }

        private IEnumerator CloseDoor()
        {
            if (doorOpen != null) PlayMachineSound(doorOpen);

            _isAnimating = true;

            float elapsed = 0f;
            Quaternion startRotation = _doorPivot.localRotation;

            while (elapsed < _openDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / _openDuration;
                t = 1f - Mathf.Pow(1f - t, 3);
                _doorPivot.localRotation = Quaternion.Slerp(startRotation, _closedRotation, t);
                yield return null;
            }

            _doorPivot.localRotation = _closedRotation;
            _isOpen = false;
            _isAnimating = false;
        }

        public void ForceOpen()
        {
            if (_isOpen) return;
            StartCoroutine(OpenDoor());
        }
        public void ForceClose()
        {
            if (!_isOpen) return;
            StartCoroutine(CloseDoor());
        }
    }
}
