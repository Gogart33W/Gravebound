using Gravebound.Actors;

namespace Gravebound.World;

public interface IInteractable
{
    string InteractPrompt { get; }
    float InteractRange { get; }
    void Interact(HeroController hero);
}
