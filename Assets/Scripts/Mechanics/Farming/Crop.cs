using UnityEngine;
using Viva.Interaction;

// Crop that can be harvested once grown
public class Crop : MonoBehaviour/*, IItemInteractable*/
{
    // FIELDS

    // Private
    private float _timeAtInit;      // The time at which this crop was initialized
    private float _timeToMaturity;  // How long it takes for this seed to grow

    // PROPERTIES

    // Initialize crop with given seed data
    public void InitCrop(Seed seed)
    {
        _timeToMaturity = seed.TimeToMaturity;

        _timeAtInit = Time.time;
    }
}
