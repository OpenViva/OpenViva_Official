using UnityEngine;

namespace Viva.CharacterFramework
{
    [CreateAssetMenu(fileName = "AffinitySettings", menuName = "Character Framework/Affinity Settings", order = 13)]
    public class AffinitySettingsSO : ScriptableObject
    {
        public const float MinAffinity = -100f;
        public const float MaxAffinity = 100f;

        [Header("Tiers")]
        [SerializeField, Range(-99f, 97f)] private float neutralMin = -10f;
        [SerializeField, Range(-98f, 98f)] private float friendlyMin = 20f;
        [SerializeField, Range(-97f, 99f)] private float trustedMin = 50f;
        [SerializeField, Range(-96f, 100f)] private float companionMin = 80f;

        [Header("Task Efficiency (linear between the two points)")]
        [SerializeField, Range(-100f, 100f)] private float efficiencyMinAffinity = -50f;
        [SerializeField, Min(0f)] private float efficiencyAtMin = 0.5f;
        [SerializeField, Range(-100f, 100f)] private float efficiencyMaxAffinity = 100f;
        [SerializeField, Min(0f)] private float efficiencyAtMax = 1.5f;

        [Header("Disobedience")]
        [Tooltip("Below this affinity the character refuses listed commands and turns rebellious")]
        [SerializeField, Range(-100f, 0f)] private float disobedienceThreshold = -20f;
        [Tooltip("Affinity must rise this far above the threshold before the character stops being rebellious")]
        [SerializeField, Min(0f)] private float disobedienceRecoveryMargin = 5f;
        [Tooltip("Extra efficiency multiplier while rebellious (applied on top of the affinity curve)")]
        [SerializeField, Range(0f, 1f)] private float rebelliousEfficiencyMultiplier = 0.5f;
        [SerializeField]
        private InteractionType[] refusedCommands =
        {
            InteractionType.Follow,
            InteractionType.GoToLocation,
            InteractionType.Work
        };
        [SerializeField, Min(0.5f)] private float rebelliousActionIntervalMin = 6f;
        [SerializeField, Min(0.5f)] private float rebelliousActionIntervalMax = 14f;
        [SerializeField, Min(0f)] private float crossArmsWeight = 1f;
        [SerializeField, Min(0f)] private float walkAwayWeight = 1f;
        [SerializeField, Min(0f)] private float ignorePlayerWeight = 1f;

        public float NeutralMin => neutralMin;
        public float DisobedienceThreshold => disobedienceThreshold;
        public float DisobedienceRecoveryMargin => disobedienceRecoveryMargin;
        public float RebelliousEfficiencyMultiplier => rebelliousEfficiencyMultiplier;
        public float RebelliousActionIntervalMin => rebelliousActionIntervalMin;
        public float RebelliousActionIntervalMax => rebelliousActionIntervalMax;

        public AffinityTier GetTier(float affinity)
        {
            if (affinity >= companionMin) return AffinityTier.Companion;
            if (affinity >= trustedMin) return AffinityTier.Trusted;
            if (affinity >= friendlyMin) return AffinityTier.Friendly;
            if (affinity >= neutralMin) return AffinityTier.Neutral;
            return AffinityTier.Hostile;
        }

        public float GetTierMinAffinity(AffinityTier tier)
        {
            switch (tier)
            {
                case AffinityTier.Neutral: return neutralMin;
                case AffinityTier.Friendly: return friendlyMin;
                case AffinityTier.Trusted: return trustedMin;
                case AffinityTier.Companion: return companionMin;
                default: return MinAffinity;
            }
        }

        /// <summary>
        /// Fallback thresholds used by gates when no settings asset is available
        /// </summary>
        /// <param name="tier"></param>
        /// <returns></returns>
        public static float DefaultTierMinAffinity(AffinityTier tier)
        {
            switch (tier)
            {
                case AffinityTier.Neutral: return -10;
                case AffinityTier.Friendly: return 20;
                case AffinityTier.Trusted: return 50;
                case AffinityTier.Companion: return 80;
                default: return MinAffinity;
            }
        }

        /// <summary>
        /// Task efficiency multiplier from affinity alone (0.5x at -50 up to 1.5x at +100 by default)
        /// </summary>
        /// <param name="affinity"></param>
        /// <returns></returns>
        public float GetEfficiency(float affinity)
        {
            float t = Mathf.InverseLerp(efficiencyMinAffinity, efficiencyMaxAffinity, affinity);
            return Mathf.Lerp(efficiencyAtMin, efficiencyAtMax, t);
        }

        public bool IsCommandRefused(InteractionType type)
        {
            for (int i = 0; i < refusedCommands.Length; i++)
            {
                if (refusedCommands[i] == type) return true;
            }
            return false;
        }

        public RebelliousAction PickRebelliousAction()
        {
            float total = crossArmsWeight + walkAwayWeight + ignorePlayerWeight;
            if (total <= 0f) return RebelliousAction.CrossArms;

            float roll = UnityEngine.Random.value * total;
            if (roll < crossArmsWeight) return RebelliousAction.CrossArms;
            if (roll < crossArmsWeight + walkAwayWeight) return RebelliousAction.WalkAway;
            return RebelliousAction.IgnorePlayer;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            neutralMin = Mathf.Clamp(neutralMin, -99f, 97f);
            friendlyMin = Mathf.Clamp(friendlyMin, neutralMin + 1f, 98f);
            trustedMin = Mathf.Clamp(trustedMin, friendlyMin + 1f, 99f);
            companionMin = Mathf.Clamp(companionMin, trustedMin + 1f, MaxAffinity);
            efficiencyMaxAffinity = Mathf.Max(efficiencyMaxAffinity, efficiencyMinAffinity + 1f);
            rebelliousActionIntervalMax = Mathf.Max(rebelliousActionIntervalMax, rebelliousActionIntervalMin);
            if (refusedCommands == null) refusedCommands = System.Array.Empty<InteractionType>();
        }
#endif
    }
}