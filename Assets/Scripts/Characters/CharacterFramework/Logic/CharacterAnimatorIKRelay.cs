using System;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public class CharacterAnimatorIKRelay : MonoBehaviour
    {
        public event Action<int> IKPass;

        private void OnAnimatorIK(int layerIndex)
        {
            IKPass?.Invoke(layerIndex);
        }
    }
}