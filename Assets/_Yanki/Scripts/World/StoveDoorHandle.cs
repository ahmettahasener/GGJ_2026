using UnityEngine;
using Yanki.Player;

namespace Yanki.World
{
    /// <summary>On the stove's door: opens and shuts it whenever the player likes, chore or not.</summary>
    public class StoveDoorHandle : MonoBehaviour, IInteractable
    {
        [SerializeField] private StoveMechanism stove;

        public string Prompt => stove.HandPrompt;
        public bool CanInteract => stove != null && stove.HandFree;
        public void Interact() => stove.UseByHand();

#if UNITY_EDITOR
        public void Configure(StoveMechanism owner) => stove = owner;
#endif
    }
}
