using UnityEngine;

public class IrrigationParticleFX : MonoBehaviour
{
    private void OnParticleCollision(GameObject other)
    {
        if (other.TryGetComponent(out IrrigationTrigger trigger)) trigger.FarmPlot.Irrigate();
    }
}
