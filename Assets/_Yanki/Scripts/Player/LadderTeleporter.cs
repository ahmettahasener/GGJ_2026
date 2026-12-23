using System.Collections;
using UnityEngine;
using Yanki.Core;

namespace Yanki.Player
{
    /// <summary>
    /// Ladders and hatches: a short fade, then the player is moved to the destination
    /// (the design uses a teleport instead of climbing animation).
    /// </summary>
    public class LadderTeleporter : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Tırman";
        [SerializeField] private Transform destination;
        [SerializeField] private float fadeSeconds = 0.35f;
        [Tooltip("Not usable while something hunts the player (the roof is no escape).")]
        [SerializeField] private bool closedDuringChase;

        [Header("Hatch (optional)")]
        [Tooltip("Hinge of a hatch lid on the way: swung open while climbing through, dropped shut after.")]
        [SerializeField] private Transform hatchHinge;
        [SerializeField] private Vector3 hatchOpenEuler = new Vector3(105f, 0f, 0f);
        [SerializeField] private AudioSource hatchAudio;
        [SerializeField] private AudioClip hatchOpenClip;
        [SerializeField] private AudioClip hatchShutClip;

        private bool busy;
        private Quaternion hatchClosed;
        private bool hatchKnown;

        public string Prompt => prompt;
        public bool CanInteract => !busy && destination != null && !(closedDuringChase && Game.Flow != null && Game.Flow.Phase == GamePhase.Chase);

        public void Interact()
        {
            if (CanInteract) StartCoroutine(Climb());
        }

        private IEnumerator Climb()
        {
            busy = true;
            PlayerMotor player = Game.Player;
            if (player != null) player.AddLock(this, PlayerLock.All);
            // The lid is pushed up first (heard and seen before the fade), then dropped behind.
            if (hatchHinge != null)
            {
                Play(hatchOpenClip, 0.8f);
                yield return SwingHatch(1f, 0.45f);
            }
            if (Game.Fader != null) yield return Game.Fader.FadeOut(fadeSeconds);
            if (player != null) player.Teleport(destination.position, destination.rotation);
            yield return new WaitForSeconds(0.15f);
            if (Game.Fader != null) yield return Game.Fader.FadeIn(fadeSeconds);
            if (player != null) player.RemoveLock(this);
            if (hatchHinge != null)
            {
                yield return new WaitForSeconds(0.25f);
                yield return SwingHatch(0f, 0.35f);
                Play(hatchShutClip, 0.7f);
            }
            busy = false;
        }

        private void Awake() => RememberHatch();

        private void RememberHatch()
        {
            if (hatchKnown || hatchHinge == null) return;
            hatchClosed = hatchHinge.localRotation;
            hatchKnown = true;
        }

        /// <summary>Swings the lid to <paramref name="open"/> (0 shut, 1 open), eased.</summary>
        private IEnumerator SwingHatch(float open, float seconds)
        {
            RememberHatch();
            Quaternion opened = hatchClosed * Quaternion.Euler(hatchOpenEuler);
            Quaternion from = hatchHinge.localRotation, to = Quaternion.Slerp(hatchClosed, opened, open);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                hatchHinge.localRotation = Quaternion.Slerp(from, to, k);
                yield return null;
            }
            hatchHinge.localRotation = to;
        }

        private void Play(AudioClip clip, float volume)
        {
            if (hatchAudio == null || clip == null) return;
            hatchAudio.pitch = Random.Range(0.9f, 1.02f);
            hatchAudio.PlayOneShot(clip, volume);
        }

#if UNITY_EDITOR
        public void Configure(string promptText, Transform target, bool chaseClosed = false)
        {
            closedDuringChase = chaseClosed;
            prompt = promptText;
            destination = target;
        }

        public void ConfigureHatch(Transform hinge, Vector3 openEuler, AudioSource source, AudioClip open, AudioClip shut)
        {
            hatchHinge = hinge;
            hatchOpenEuler = openEuler;
            hatchAudio = source;
            hatchOpenClip = open;
            hatchShutClip = shut;
        }
#endif
    }
}
