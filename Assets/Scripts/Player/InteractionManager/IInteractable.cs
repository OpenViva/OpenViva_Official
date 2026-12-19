using UnityEngine;

namespace Viva.Interaction
{
    public enum InteractionType
    {
        Grab,
        Interact,
        Use
    }

    public interface IItemInteractable
    {
        InteractionType CurrentType { get; }

        bool ExecuteAction(GameObject interactor, HandSide hand, Transform handTransform, Transform targetTransform = null);

        void OnDropped(HandSide hand);

        bool CanInteractWith(Transform targetTransform) { return false; }
    }
}