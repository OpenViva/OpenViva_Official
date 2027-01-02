using UnityEngine;
using Viva.Interaction;

// Detects player input and plants the seed in their hand
public class CropSpace : MonoBehaviour, IItemInteractable
{
    // FIELDS

    // Public
    public bool Occupied = false; // Can only hold one crop at a time
    public InteractionType CurrentType => InteractionType.Interact;

    // PROPERTIES

    // Plant a new crop in this space with the given seed.
    public void PlantCrop(Seed seed)
    {
        GameObject crop = Instantiate(seed.CropPrefab, gameObject.transform);
        crop.transform.localPosition = Vector3.zero;
        crop.GetComponent<CropLogic>().InitCrop(seed);
        Occupied = true;
        Debug.Log("Planted seed.");
    }

    public bool ExecuteAction(GameObject interactor, HandSide hand, Transform handTransform, Transform targetTransform = null) => !Occupied;

    public void OnDropped(HandSide hand) { }

    public bool CanInteractWith(Transform targetTransform) => !Occupied;
}
