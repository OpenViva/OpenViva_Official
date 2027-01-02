using UnityEngine;

// Crop that can be harvested once grown
public class CropLogic : MonoBehaviour/*, IItemInteractable*/
{
    // FIELDS

    // Private
    private bool _initialized = false;  // Has this crop been initialized?
    private float _timeAtInit;          // The time at which this crop was initialized
    private float _timeToMaturity;      // How long it takes for this seed to grow
    private float _timeOfMaturity;      // When the seed will be fully grown
    private float _multiplier = 1;      // How quickly the seed is growing
    private float _phase = 0;           // What phase of growth this crop is in (scale)
    private float _nextPhaseTime;       // Time at which to change to the next phase
    private float _water = 0;           // How much water this crop has

    // PROPERTIES

    private void Update()
    {
        if (!_initialized) return;

        if (_timeOfMaturity > 0) CalcTimeOfMaturity();

        Debug.Log(Time.time);
        if (Time.time >= _nextPhaseTime) NextPhase();
    }

    // Initialize crop with given seed data
    public void InitCrop(Seed seed)
    {
        _timeToMaturity = seed.TimeToMaturity;
        _timeAtInit = Time.time;
        CalcTimeOfMaturity();

        NextPhase();

        _initialized = true;
    }

    // Determine at what time the crop will be fully grown.
    private void CalcTimeOfMaturity()
    {
        _timeOfMaturity = _timeAtInit + _timeToMaturity / _multiplier;
    }

    // Transition to next phase, increasing scale
    private void NextPhase()
    {
        // Set scales
        float multiplier = _phase switch
        {
            0 => 0.1f,
            1 => 0.25f,
            2 => 0.5f,
            3 => 0.75f,
            _ => 1f
        };
        transform.localScale = new Vector3(multiplier, multiplier, multiplier);

        // Set time for next phase
        _nextPhaseTime = _timeAtInit + ((_timeOfMaturity - _timeAtInit) * multiplier);

        _phase++;
    }

    // Calculate the current multiplier
    private void CalcMultiplier() => _multiplier = 1 + (_water * 0.5f);

    public void GiveWater(float volume) { if (_water < 1) _water += volume; }
}
