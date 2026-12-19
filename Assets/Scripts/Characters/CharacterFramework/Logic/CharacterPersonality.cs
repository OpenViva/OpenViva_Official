using System;
using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [Serializable]
    public sealed class CharacterPersonality
    {
        [SerializeField] private bool isGenerated;
        [SerializeField] private int seed;
        [SerializeField] private string archetypeName;
        [SerializeField] private TraitSO[] traits = Array.Empty<TraitSO>();
        [SerializeField] private string[] favoriteFoodIds = Array.Empty<string>();
        [SerializeField] private string[] dislikedFoodIds = Array.Empty<string>();
        [SerializeField] private string[] dislikedActivityIds = Array.Empty<string>();
        [SerializeField] private float[] needDecayPerMinute = new float[NeedTypeInfo.Count];
        [SerializeField] private float[] needStartValues = new float[NeedTypeInfo.Count];

        public bool IsGenerated => isGenerated;
        public int Seed => seed;
        public string ArchetypeName => archetypeName;
        public int TraitCount => traits.Length;
        public TraitSO GetTrait(int index) => traits[index];
        public IReadOnlyList<string> FavoriteFoodIds => favoriteFoodIds;
        public IReadOnlyList<string> DislikedFoodIds => dislikedFoodIds;
        public IReadOnlyList<string> DislikedActivityIds => dislikedActivityIds;

        public void Populate(
            int generationSeed,
            string archetype,
            TraitSO[] newTraits,
            string[] favoriteFoods,
            string[] dislikedFoods,
            string[] dislikedActivities,
            float[] decayPerMinute,
            float[] startValues)
        {
            seed = generationSeed;
            archetypeName = archetype;
            traits = newTraits ?? Array.Empty<TraitSO>();
            favoriteFoodIds = favoriteFoods ?? Array.Empty<string>();
            dislikedFoodIds = dislikedFoods ?? Array.Empty<string>();
            dislikedActivityIds = dislikedActivities ?? Array.Empty<string>();
            needDecayPerMinute = decayPerMinute ?? new float[NeedTypeInfo.Count];
            needStartValues = startValues ?? new float[NeedTypeInfo.Count];
            isGenerated = true;
        }

        public bool HasTrait(TraitSO trait)
        {
            if (trait == null) return false;
            for (int i = 0; i < traits.Length; i++)
            {
                if (traits[i] == trait) return true;
            }
            return false;
        }

        #region Needs
        public float GetStartValue(NeedType need)
        {
            return SafeGet(needStartValues, (int)need, 100f);
        }

        /// <summary>
        /// Base decay per minute before trait modifiers of this character
        /// </summary>
        /// <param name="need"></param>
        /// <returns></returns>
        public float GetBaseDecayPerMinute(NeedType need)
        {
            return SafeGet(needDecayPerMinute, (int)need, 1f);
        }

        /// <summary>
        /// Get the final decay per second under the active conditions
        /// </summary>
        /// <param name="need"></param>
        /// <param name="conditions"></param>
        /// <returns></returns>
        public float GetDecayPerSecond(NeedType need, ConditionMask conditions = ConditionMask.None)
        {
            float multiplier = 1f;
            for (int i = 0; i < traits.Length; i++)
            {
                if (traits[i] != null)
                {
                    multiplier *= traits[i].GetNeedDecayMultiplier(need, conditions);
                }
            }
            return GetBaseDecayPerMinute(need) * multiplier / 60f;
        }

        /// <summary>
        /// Combined trait multiplier for a core stat (1 is unchanged)
        /// </summary>
        /// <param name="stat"></param>
        /// <param name="conditions"></param>
        /// <returns></returns>
        public float GetStatMultiplier(CharacterStat stat, ConditionMask conditions = ConditionMask.None)
        {
            float multiplier = 1f;
            for (int i = 0; i < traits.Length; i++)
            {
                if (traits[i] != null)
                {
                    multiplier *= traits[i].GetStatMultiplier(stat, conditions);
                }
            }
            return multiplier;
        }
        #endregion

        #region Affinity
        /// <summary>
        /// Combined trait multiplier for an affinity delta
        /// </summary>
        /// <param name="interaction"></param>
        /// <param name="isGain"></param>
        /// <returns></returns>
        public float GetAffinityMultiplier(InteractionType interaction, bool isGain)
        {
            float multiplier = 1f;
            for (int i = 0; i < traits.Length; i++)
            {
                if (traits[i] != null)
                {
                    multiplier *= traits[i].GetAffinityMultiplier(interaction, isGain);
                }
            }
            return multiplier;
        }
        #endregion

        #region Preferences
        /// <summary>
        /// +1 Favorite, -1 Disliked, 0 no opinion
        /// </summary>
        /// <param name="foodId"></param>
        /// <returns></returns>
        public int GetFoodPreference(string foodId)
        {
            if (string.IsNullOrEmpty(foodId)) return 0;
            for (int i = 0; i < favoriteFoodIds.Length; i++)
            {
                if (string.Equals(favoriteFoodIds[i], foodId, StringComparison.Ordinal)) return 1;
            }
            for (int i = 0; i < dislikedFoodIds.Length; i++)
            {
                if (string.Equals(dislikedFoodIds[i], foodId, StringComparison.Ordinal)) return -1;
            }
            return 0;
        }

        public bool IsActivityDisliked(string behaviorId)
        {
            if (string.IsNullOrEmpty(behaviorId)) return false;
            for (int i = 0; i < dislikedActivityIds.Length; i++)
            {
                if (string.Equals(dislikedActivityIds[i], behaviorId, StringComparison.Ordinal)) return true;
            }
            return false;
        }
        #endregion

        private static float SafeGet(float[] values, int index, float fallback)
        {
            return values != null && index >= 0 && index < values.Length ? values[index] : fallback;
        }
    }
}