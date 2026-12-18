using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    public interface IInteractable
    {
        string InteractableId { get; }
        Transform InteractionAnchor { get; }
        bool CanInteract(in InteractionContext context);
        InteractionResult Interact(in InteractionContext context);
        int GetAvailableInteractions(InteractionSource soruce, List<InteractionDefinitionSO> results);
    }
}