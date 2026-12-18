using System;
using UnityEngine;

namespace Viva.CharacterFramework
{
    public enum ArchetypeSelection
    {
        /// <summary>Only weighted random traits, no template</summary>
        None,
        /// <summary>Pick a template by its random weight</summary>
        Random,
        /// <summary>Always use the template at Forced Archetype Index</summary>
        Forced
    }

    [CreateAssetMenu(fileName = "PersonalityGenerationSettings", menuName = "Character Framework/Personality Generation Settings", order = 14)]
    public sealed class PersonalityGenerationSettingsSO : ScriptableObject
    {
        [Serializable]
        public struct WeightedTrait
        {
            public TraitSO trait;
            [Tooltip("Relative chance. 0 excludes the trait from random picks")]
            [Min(0f)] public float weight;
        }

        [Serializable]
        public struct NeedDecayShift
        {
            public NeedType need;
            [Tooltip("+40 = decays 40% faster than the profile base, -20 = 20% slower")]
            [Range(-100f, 300f)] public float changePercent;
        }

        public sealed class Archetype
        {
            [SerializeField] private string archetypeName = "New Archetype";
            [Tooltip("Chance of being picked when selection mode is Random")]
            [SerializeField, Min(0f)] private float randomWeight = 1f;
            [SerializeField] private TraitSO[] forcedTraits = Array.Empty<TraitSO>();
            [Tooltip("Fill remaining trait slots (up to the settings trait count) from the weighted pool")]
            [SerializeField] private bool fillWithRandomTraits = true;
            [SerializeField] private NeedDecayShift[] decayShifts = Array.Empty<NeedDecayShift>();
            [SerializeField] private string[] favoriteFoodIds = Array.Empty<string>();
            [SerializeField] private string[] dislikedFoodIds = Array.Empty<string>();

            public string ArchetypeName => archetypeName;
            public float RandomWeight => randomWeight;
            public TraitSO[] ForcedTraits => forcedTraits;
            public bool FillWithRandomTraits => fillWithRandomTraits;
            public string[] FavoriteFoodIds => favoriteFoodIds;
            public string[] DislikedFoodIds => dislikedFoodIds;

            public float GetDecayMultiplier(NeedType need)
            {
                float multiplier = 1f;
                for (int i = 0; i < decayShifts.Length; i++)
                {
                    if (decayShifts[i].need == need)
                        multiplier *= 1f + decayShifts[i].changePercent * 0.01f;
                }
                return Mathf.Max(0f, multiplier);
            }
        }

        [Header("Traits")]
        [SerializeField] private WeightedTrait[] traitPool = Array.Empty<WeightedTrait>();
        [Tooltip("Target total traits per character, including authored and archetype traits")]
        [SerializeField, Min(0)] private int minTraits = 1;
        [SerializeField, Min(0)] private int maxTraits = 3;

        [Header("Archetypes")]
        [SerializeField] private ArchetypeSelection archetypeSelection = ArchetypeSelection.None;
        [SerializeField, Min(0)] private int forcedArchetypeIndex;
        [SerializeField] private Archetype[] archetypes = Array.Empty<Archetype>();

        [Header("Food Preferences")]
        [SerializeField] private string[] foodPool = Array.Empty<string>(); // IDs might change to something else in the future
        [SerializeField, Min(0)] private int minFavoriteFoods = 1;
        [SerializeField, Min(0)] private int maxFavoriteFoods = 3;
        [SerializeField, Min(0)] private int minDislikedFoods = 0;
        [SerializeField, Min(0)] private int maxDislikedFoods = 2;

        [Header("Activity Dislikes (behavior ids)")]
        [SerializeField] private string[] activityPool = Array.Empty<string>(); // So do the activity IDs
        [SerializeField, Min(0)] private int minDislikedActivities = 0;
        [SerializeField, Min(0)] private int maxDislikedActivities = 1;

        [Header("Base Stat Variance")]
        [Tooltip("Each need's base decay is randomly scaled by up to this percent in either direction.")]
        [SerializeField, Range(0f, 90f)] private float decayVariancePercent = 15f;
        [Tooltip("Each need's start value is shifted by up to this many points in either direction.")]
        [SerializeField, Range(0f, 50f)] private float startValueVariance = 10f;

        #region Public Accessors
        public WeightedTrait[] TraitPool => traitPool;
        public int MinTraits => minTraits;
        public int MaxTraits => maxTraits;
        public ArchetypeSelection ArchetypeMode => archetypeSelection;
        public int ForcedArchetypeIndex => forcedArchetypeIndex;
        public int ArchetypeCount => archetypes.Length;
        public string[] FoodPool => foodPool;
        public int MinFavoriteFoods => minFavoriteFoods;
        public int MaxFavoriteFoods => maxFavoriteFoods;
        public int MinDislikedFoods => minDislikedFoods;
        public int MaxDislikedFoods => maxDislikedFoods;
        public string[] ActivityPool => activityPool;
        public int MinDislikedActivities => minDislikedActivities;
        public int MaxDislikedActivities => maxDislikedActivities;
        public float DecayVariancePercent => decayVariancePercent;
        public float StartValueVariance => startValueVariance;
        #endregion

        /// <summary>
        /// Returns null when the index is out of range
        /// </summary>
        /// <param name="index"></param>
        /// <returns></returns>
        public Archetype GetArchetype(int index)
        {
            if (index < 0 || index >= archetypes.Length) return null;
            return archetypes[index];
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            maxTraits = Mathf.Max(minTraits, maxTraits);
            maxFavoriteFoods = Mathf.Max(minFavoriteFoods, maxFavoriteFoods);
            maxDislikedFoods = Mathf.Max(minDislikedFoods, maxDislikedFoods);
            maxDislikedActivities = Mathf.Max(minDislikedActivities, maxDislikedActivities);
            if (traitPool == null) traitPool = Array.Empty<WeightedTrait>();
            if (archetypes == null) archetypes = Array.Empty<Archetype>();
            if (foodPool == null) foodPool = Array.Empty<string>();
            if (activityPool == null) activityPool = Array.Empty<string>();
        }
#endif
    }
}