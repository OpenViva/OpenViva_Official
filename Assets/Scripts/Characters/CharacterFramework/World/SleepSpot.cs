using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    public sealed class SleepSpot : MonoBehaviour
    {
        private static readonly List<SleepSpot> all = new(16);

        public static int Count => all.Count;
        public static SleepSpot Get(int index) => all[index];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
        }

        [SerializeField] private Transform sleepPoint;
        [SerializeField] private Transform entryPoint;

        private UnityEngine.Object occupant;

        public Vector3 SleepPosition => sleepPoint != null ? sleepPoint.position : transform.position;
        public Quaternion SleepRotation => sleepPoint != null ? sleepPoint.rotation : transform.rotation;
        public Vector3 EntryPosition => entryPoint != null ? entryPoint.position : transform.position;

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
            occupant = null;
        }

        public bool IsFreeFor(UnityEngine.Object requester)
        {
            return occupant == null || occupant == requester;
        }

        public bool TryReserve(UnityEngine.Object requester)
        {
            if (!IsFreeFor(requester)) return false;
            occupant = requester;
            return true;
        }

        public void Release(UnityEngine.Object requester)
        {
            if (occupant == requester) occupant = null;
        }

        public static SleepSpot FindNearestFree(Vector3 from, float radius, UnityEngine.Object requester)
        {
            SleepSpot best = null;
            float bestSqr = radius * radius;

            for (int i = 0; i < all.Count; i++)
            {
                SleepSpot spot = all[i];
                if (spot == null || !spot.IsFreeFor(requester))
                {
                    continue;
                }

                float sqr = (spot.EntryPosition - from).sqrMagnitude;
                if (sqr > bestSqr) continue;

                bestSqr = sqr;
                best = spot;
            }

            return best;
        }
    }
}