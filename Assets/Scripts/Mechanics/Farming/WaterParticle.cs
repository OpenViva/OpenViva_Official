using UnityEngine;

public class WaterParticle : MonoBehaviour
{
    private float _volume = 0.01f;  // How much wtaer is in this particle

    // Give water to crop
    private void OnParticleCollision(GameObject other)
    {
        if (other.layer == LayerMask.NameToLayer("Water"))
        {
            CropLogic crop = other.GetComponentInParent<CropLogic>();
            if (crop != null) crop.GiveWater(_volume);
        }
    }
}
