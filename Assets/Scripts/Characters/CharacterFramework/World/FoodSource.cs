using System;
using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class FoodSource : MonoBehaviour
    {
        private static readonly List<FoodSource> all = new(32);

        public static int Count => all.Count;
        public static FoodSource Get(int index) => all[index];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
        }

        [SerializeField] private string foodId = "food";
        [SerializeField, Min(0)] private float nutrition = 35f;
        [SerializeField, Min(-1)] private int servings = -1;
        [SerializeField] private Transform eatPoint;
        [SerializeField] private bool destroyWhenEmpty;

        private UnityEngine.Object reservedBy;

        public string FoodId => foodId;
        public float Nutrition => nutrition;
        public int Servings => servings;
        public Vector3 EatPosition => eatPoint != null ? eatPoint.position : transform.position;

        public event Action<FoodSource> Consumed;

        private void OnEnable()
        {
            if (!all.Contains(this))
            {
                all.Add(this);
            }
        }

        private void OnDisable()
        {
            all.Remove(this);
            reservedBy = null;
        }

        public bool IsAvailableTo(UnityEngine.Object requester)
        {
            return servings != 0 && (reservedBy == null || reservedBy == requester);
        }

        public bool TryReserve(UnityEngine.Object requester)
        {
            if (!IsAvailableTo(requester)) return false;
            reservedBy = requester;
            return true;
        }

        public void Release(UnityEngine.Object requester)
        {
            if (reservedBy == requester) reservedBy = null;
        }

        public void Consume(UnityEngine.Object requester)
        {
            if (servings > 0) servings--;
            if (reservedBy == requester)
            {
                reservedBy = null;
            }

            Consumed?.Invoke(this);

            if (servings == 0 && destroyWhenEmpty)
            {
                Destroy(gameObject);
            }
        }
    }
}