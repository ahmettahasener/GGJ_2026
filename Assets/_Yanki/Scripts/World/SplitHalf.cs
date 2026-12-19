using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>A split half lying by the chopping block.</summary>
    public class SplitHalf : MonoBehaviour, IInteractable
    {
        [SerializeField] private ChoppingBlock block;

        public string Prompt => "Odunu topla";
        public bool CanInteract => block != null;
        public void Interact() => block.Collected(transform);

#if UNITY_EDITOR
        public void Configure(ChoppingBlock owner) => block = owner;
#endif
    }
}
