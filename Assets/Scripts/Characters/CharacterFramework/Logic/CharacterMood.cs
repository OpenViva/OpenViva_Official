using System;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class CharacterMood : MonoBehaviour
    {
        public enum Status
        {
            Angry,
            Natural,
            Happy
        }

        [Header("Mood Tiers")]
        [SerializeField, Range(MinValue, MaxValue)] private float value = 65f;
        [SerializeField, Min(0f)] private float angryBelow = 35f;
        [SerializeField, Min(0f)] private float happyFrom = 85f;

        public event Action<Status> StatusChanged;

        public float Value => value;
        public Status CurrentStatus => status;
        public float AngryBelow => angryBelow;
        public float HappyFrom => happyFrom;

        public const float MinValue = 0f;
        public const float MaxValue = 120f;

        private Status status;

        private void Awake()
        {
            status = GetStatus(value);
        }

        private void OnValidate()
        {
            if (happyFrom < angryBelow)
            {
                happyFrom = angryBelow;
            }
        }

        /// <summary>
        /// Change mood by a rate over time.
        /// </summary>
        /// <param name="amountPerSecond"></param>
        /// <param name="deltaTime"></param>
        public void AddPerSecond(float amountPerSecond, float deltaTime)
        {
            Add(amountPerSecond * deltaTime);
        }

        /// <summary>
        /// Immediate change (ex: reward).
        /// </summary>
        /// <param name="amount"></param>
        public void Add(float amount)
        {
            SetValue(value + amount);
        }

        /// <summary>
        /// Sets the mood directly.
        /// </summary>
        /// <param name="newValue"></param>
        public void SetValue(float newValue)
        {
            value = Mathf.Clamp(newValue, MinValue, MaxValue);
            Status now = GetStatus(value);
            if (now == status) return;

            status = now;
            StatusChanged?.Invoke(now);
        }

        public Status GetStatus(float candidate)
        {
            if (candidate < angryBelow)
            {
                return Status.Angry;
            }

            if (candidate < happyFrom)
            {
                return Status.Natural;
            }

            return Status.Happy;
        }
    }
}