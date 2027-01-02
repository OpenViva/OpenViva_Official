using UnityEngine;

// Crop that can be harvested once grown
public class Crop : MonoBehaviour/*, IItemInteractable*/
{
    // FIELDS

    // Private
    private float _timeAtInit;          // The time at which this crop was initialized
    private float _timeToMaturity;      // How long it takes for this seed to grow
    private float _timeOfMaturity = 0;  // When the seed will be fully grown
    private float _multiplier = 1;      // How quickly the seed is growing

    // PROPERTIES

    private void Update()
    {
        if (_timeOfMaturity != 0)
        {
            CalcTimeOfMaturity();
        }
    }

    // Initialize crop with given seed data
    public void InitCrop(Seed seed)
    {
        _timeToMaturity = seed.TimeToMaturity;
        _timeAtInit = Time.time;
    }

    // Determine at what time the crop will be fully grown.
    private void CalcTimeOfMaturity()
    {
        _timeOfMaturity = _timeAtInit + _timeToMaturity / _multiplier;
    }
}
