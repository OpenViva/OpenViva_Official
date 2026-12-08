using UnityEngine;

public class PlotPest : MonoBehaviour
{
    private FarmPlot _farmPlot;
    [SerializeField] private int _strength = 10;
    [SerializeField] private float _damageDelay = 6300f/60;

    private float _timer = 0f;

    private void Awake()
    {
        _timer = _damageDelay;
    }

    private void Update()
    {
        _timer -= Time.deltaTime;
        if (_timer <= 0) DamagePlot();
    }

    private void DamagePlot()
    {
        _farmPlot?.DamagePlot(_strength);
        _timer = _damageDelay;
    }

    public void SetFarmPlot(FarmPlot plot) => _farmPlot = plot;
}
