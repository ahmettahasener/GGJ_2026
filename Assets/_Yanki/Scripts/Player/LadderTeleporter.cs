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

        private bool busy;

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
            if (Game.Fader != null) yield return Game.Fader.FadeOut(fadeSeconds);
            if (player != null) player.Teleport(destination.position, destination.rotation);
            yield return new WaitForSeconds(0.15f);
            if (Game.Fader != null) yield return Game.Fader.FadeIn(fadeSeconds);
            if (player != null) player.RemoveLock(this);
            busy = false;
        }

#if UNITY_EDITOR
        public void Configure(string promptText, Transform target, bool chaseClosed = false)
        {
            closedDuringChase = chaseClosed;
            prompt = promptText;
            destination = target;
        }
#endif
    }
}
