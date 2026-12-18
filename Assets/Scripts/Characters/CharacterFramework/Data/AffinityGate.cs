using UnityEngine;

namespace Viva.CharacterFramework
{
    public enum AffinityGateMode
    {
        None,
        MinAffinity,
        MinTier
    }

    /// <summary>
    /// Reusable affinity requirement for tasks, dialogue options and interactions.
    /// </summary>
    [System.Serializable]
    public struct AffinityGate
    {
        public AffinityGateMode mode;
        [Range(-100f, 100f)] public float minAffinity;
        public AffinityTier minTier;

        public static AffinityGate AtAffinity(float affinity)
        {
            return new AffinityGate { mode = AffinityGateMode.MinAffinity, minAffinity = affinity };
        }

        public static AffinityGate AtTier(AffinityTier tier)
        {
            return new AffinityGate { mode = AffinityGateMode.MinTier, minTier = tier };
        }

        /// <summary>
        /// Affinity needed to pass the gate. Settings can be null and defaults are used
        /// </summary>
        /// <param name="settings"></param>
        /// <returns></returns>
        public readonly float GetRequiredAffinity(AffinitySettingsSO settings)
        {
            switch (mode)
            {
                case AffinityGateMode.MinAffinity: return minAffinity;
                case AffinityGateMode.MinTier:
                    return settings != null
                        ? settings.GetTierMinAffinity(minTier)
                        : AffinitySettingsSO.DefaultTierMinAffinity(minTier);
                default: return AffinitySettingsSO.MinAffinity;
            }
        }

        public readonly bool IsMet(float affinity, AffinitySettingsSO settings)
        {
            return mode == AffinityGateMode.None || affinity >= GetRequiredAffinity(settings);
        }
    }
}