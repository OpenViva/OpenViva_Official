using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class HeadpatZone : MonoBehaviour
    {
        private HeadpatController controller;

        public void Bind(HeadpatController owner)
        {
            controller = owner;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (controller == null) return;
            if (other.TryGetComponent(out HeadpatPalm palm))
            {
                controller.OnZoneEnter(palm);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (controller == null) return;
            if (other.TryGetComponent(out HeadpatPalm palm))
            {
                controller.OnZoneStay(palm);
            }
        }
    }
}