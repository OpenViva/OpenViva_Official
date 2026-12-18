using UnityEngine;

namespace Viva.CharacterFramework
{
    [CreateAssetMenu(fileName = "Task_New", menuName = "Character Framework/Work Task", order = 15)]
    public sealed class WorkTaskDefinitionSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string taskId;
        [SerializeField] private string displayName = "New Task";
        [SerializeField, TextArea(2, 4)] private string description;
        [SerializeField] private Sprite icon;

        [Header("Requirements")]
        [Tooltip("Affinity needed to perform this task")]
        [SerializeField] private AffinityGate gate;

        [Header("Output")]
        [SerializeField, Min(0.1f)] private float baseDurationSeconds = 30f;
        [Tooltip("Base yield of the task before any scaling")]
        [SerializeField, Min(0f)] private float baseYield = 1f;
        [Tooltip("Item quality before efficiency scaling")]
        [SerializeField, Range(0f, 1f)] private float baseQuality = 0.6f;

        [Header("Cost")]
        [Tooltip("Energy lost per second while performing the task before trait scaling")]
        [SerializeField, Min(0f)] private float energyCostPerSecond = 0.02f;

        public string TaskId => taskId;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public AffinityGate Gate => gate;
        public float BaseDurationSeconds => baseDurationSeconds;
        public float EnergyCostPerSecond => energyCostPerSecond;

        public float GetDuration(float efficiency, float speedMultiplier)
        {
            float rate = Mathf.Max(0.05f, efficiency * speedMultiplier);
            return baseDurationSeconds / rate;
        }

        public float GetYield(float efficiency)
        {
            return baseYield * Mathf.Max(0f, efficiency);
        }

        public float GetQuality(float efficiency)
        {
            return Mathf.Clamp01(baseQuality * Mathf.Max(0f, efficiency));
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(taskId))
                taskId = name.Replace("Task_", string.Empty).ToLowerInvariant();
        }
#endif
    }
}