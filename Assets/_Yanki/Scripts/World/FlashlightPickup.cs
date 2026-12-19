using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>The flashlight lying on the radio desk. Taking it adds it to the operator's kit.</summary>
    public class FlashlightPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string targetId = "flashlight";

        public string Prompt => "El fenerini al";
        public bool CanInteract => !Flashlight.Owned;

        private void Start()
        {
            if (Flashlight.Owned) gameObject.SetActive(false);
        }

        public void Interact()
        {
            if (Flashlight.Instance != null) Flashlight.Instance.Grant();
            else if (Game.World != null) Game.World.SetFlag(Flashlight.OwnedFlag);
            if (Game.Tasks != null) Game.Tasks.Report(TaskCompletion.Interact, targetId);
            TaskTarget.RaiseInteracted(targetId);
            if (Game.Dialogue != null && !Game.Dialogue.IsBusy) Game.Dialogue.ThinkNow("flashlight.taken");
            gameObject.SetActive(false);
        }
    }
}
