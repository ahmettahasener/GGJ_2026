namespace Yanki.Player
{
    public interface IInteractable
    {
        /// <summary>Short verb shown under the reticle (Turkish), e.g. "Telsizi kullan".</summary>
        string Prompt { get; }

        bool CanInteract { get; }

        void Interact();
    }
}
