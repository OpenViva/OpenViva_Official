using UnityEngine;

// Detects player input and plants the seed in their hand
public class CropSpace : MonoBehaviour/*, IItemInteractable*/
{
    // FIELDS

    // Private
    private bool _occupied = false; // Can only hold one crop at a time

    // PROPERTIES

    // Plant a new crop in this space with the given seed.
    private void PlantCrop(Seed seed)
    {
        GameObject crop = Instantiate(seed.CropPrefab, gameObject.transform);
        crop.transform.localPosition = Vector3.zero;
        crop.GetComponent<Crop>().InitCrop(seed);
    }
}
