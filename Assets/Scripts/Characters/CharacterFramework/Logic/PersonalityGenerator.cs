using System;
using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class PersonalityGenerator : MonoBehaviour
    {
        [SerializeField] private CharacterProfileSO profile;
        [Tooltip("Optional")]
        [SerializeField] private PersonalityGenerationSettingsSO settingsOverride;
        [SerializeField] private bool generateOnAwake = true;
        [SerializeField] private bool useRandomSeed = true;
        [SerializeField] private int fixedSeed = 12345;
        [Tooltip("-1 follows the settings. 0 or higher forces that archetype template for this character")]
        [SerializeField] private int archetypeIndexOverride = -1;
        [SerializeField] private CharacterPersonality personality = new CharacterPersonality();

        public CharacterProfileSO Profile { get => profile; set => profile = value; }
        public CharacterPersonality Personality => personality;

        /// <summary>Raised after a personality was generated or regenerated</summary>
        public event Action<CharacterPersonality> PersonalityGenerated;

        private void Awake()
        {
            if (personality == null)
            {
                personality = new CharacterPersonality();
            }
            if (generateOnAwake && !personality.IsGenerated)
            {
                Generate();
            }
        }

        public void SetProfile(CharacterProfileSO newProfile)
        {
            profile = newProfile;
        }

        [ContextMenu("Regenerate Personality")]
        public void Generate()
        {
            int seed = useRandomSeed ? UnityEngine.Random.Range(int.MinValue, int.MaxValue) : fixedSeed;
            Generate(seed);
        }

        public void Generate(int seed)
        {
            personality = Create(profile, ResolveSettings(), seed, archetypeIndexOverride);
            PersonalityGenerated?.Invoke(personality);
        }

        private PersonalityGenerationSettingsSO ResolveSettings()
        {
            if (settingsOverride != null) return settingsOverride;
            if (profile != null && profile.GenerateProceduralPersonality)
            {
                return profile.GenerationSettings;
            }
            return null;
        }

        #region Generation
        /// <summary>
        /// Builds a personality
        /// </summary>
        /// <param name="profile"></param>
        /// <param name="settings"></param>
        /// <param name="seed"></param>
        /// <param name="archetypeOverride"></param>
        /// <returns></returns>
        public static CharacterPersonality Create(
            CharacterProfileSO profile,
            PersonalityGenerationSettingsSO settings,
            int seed,
            int archetypeOverride = -1)
        {
            System.Random rng = new System.Random(seed);

            List<TraitSO> traits = new List<TraitSO>(8);
            List<string> favorites = new List<string>(8);
            List<string> dislikes = new List<string>(8);
            List<string> dislikedActivities = new List<string>(4);

            // 1. Authored data is always kept
            if (profile != null)
            {
                AddTraits(traits, profile.GuaranteedTraits);
                AddDistinct(favorites, profile.FavoriteFoodIds);
                AddDistinct(dislikes, profile.DislikedFoodIds);
                AddDistinct(dislikedActivities, profile.DislikedActivityIds);
            }

            // 2. Archetype template
            PersonalityGenerationSettingsSO.Archetype archetype = PickArchetype(settings, rng, archetypeOverride);
            if (archetype != null)
            {
                AddTraits(traits, archetype.ForcedTraits);
                AddDistinct(favorites, archetype.FavoriteFoodIds);
                AddDistinct(dislikes, archetype.DislikedFoodIds);
            }

            // 3. Random traits
            if (settings != null && (archetype == null || archetype.FillWithRandomTraits))
            {
                int target = rng.Next(settings.MinTraits, settings.MaxTraits + 1);
                while (traits.Count < target && TryPickWeightedTrait(settings, traits, rng, out TraitSO picked))
                {
                    traits.Add(picked);
                }
            }

            // 4. Food and activity preferences
            if (settings != null)
            {
                int favoriteTarget = rng.Next(settings.MinFavoriteFoods, settings.MaxFavoriteFoods + 1);
                FillFromPool(favorites, dislikes, settings.FoodPool, favoriteTarget, rng);

                int dislikedTarget = rng.Next(settings.MinDislikedFoods, settings.MaxDislikedFoods + 1);
                FillFromPool(dislikes, favorites, settings.FoodPool, dislikedTarget, rng);

                int activityTarget = rng.Next(settings.MinDislikedActivities, settings.MaxDislikedActivities + 1);
                FillFromPool(dislikedActivities, null, settings.ActivityPool, activityTarget, rng);
            }

            // 5. Base decay and start values
            float decayVariance = settings != null ? settings.DecayVariancePercent : 0f;
            float startVariance = settings != null ? settings.StartValueVariance : 0f;
            float[] decay = new float[NeedTypeInfo.Count];
            float[] start = new float[NeedTypeInfo.Count];

            for (int i = 0; i < NeedTypeInfo.Count; i++)
            {
                NeedType need = (NeedType)i;
                float baseDecay = profile != null ? profile.GetBaseDecayPerMinute(need) : 1f;
                float baseStart = profile != null ? profile.GetBaseStartValue(need) : 100f;

                float d = baseDecay * (1f + Signed(rng) * decayVariance * 0.01f);
                if (archetype != null)
                {
                    d *= archetype.GetDecayMultiplier(need);
                }
                decay[i] = Mathf.Max(0f, d);

                start[i] = Mathf.Clamp(baseStart + Signed(rng) * startVariance, 0f, 100f);
            }

            CharacterPersonality result = new();
            result.Populate(
                seed,
                archetype != null ? archetype.ArchetypeName : string.Empty,
                traits.ToArray(),
                favorites.ToArray(),
                dislikes.ToArray(),
                dislikedActivities.ToArray(),
                decay,
                start);
            return result;
        }

        private static PersonalityGenerationSettingsSO.Archetype PickArchetype(
            PersonalityGenerationSettingsSO settings, System.Random rng, int overrideIndex)
        {
            if (settings == null)
            {
                return null;
            }
            if (overrideIndex >= 0)
            {
                return settings.GetArchetype(overrideIndex);
            }

            switch (settings.ArchetypeMode)
            {
                case ArchetypeSelection.Forced: return settings.GetArchetype(settings.ForcedArchetypeIndex);
                case ArchetypeSelection.Random:
                    double total = 0.0;
                    for (int i = 0; i < settings.ArchetypeCount; i++)
                    {
                        PersonalityGenerationSettingsSO.Archetype candidate = settings.GetArchetype(i);
                        if (candidate != null)
                        {
                            total += candidate.RandomWeight;
                        }
                    }
                    if (total <= 0.0) return null;
                    double roll = rng.NextDouble() * total;
                    double accumulated = 0.0;
                    for (int i = 0; i < settings.ArchetypeCount; i++)
                    {
                        PersonalityGenerationSettingsSO.Archetype candidate = settings.GetArchetype(i);
                        if (candidate == null) continue;
                        accumulated += candidate.RandomWeight;
                        if (roll < accumulated) return candidate;
                    }
                    return settings.GetArchetype(settings.ArchetypeCount - 1);
                default: return null;
            }
        }
        #endregion

        private static bool TryPickWeightedTrait(
            PersonalityGenerationSettingsSO settings, List<TraitSO> current, System.Random rng, out TraitSO picked)
        {
            PersonalityGenerationSettingsSO.WeightedTrait[] pool = settings.TraitPool;

            double total = 0.0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (IsEligible(pool[i], current))
                {
                    total += pool[i].weight;
                }
            }

            if (total <= 0.0)
            {
                picked = null;
                return false;
            }

            double roll = rng.NextDouble() * total;
            double accumulated = 0.0;
            TraitSO last = null;
            for (int i = 0; i < pool.Length; i++)
            {
                if (IsEligible(pool[i], current)) continue;
                last = pool[i].trait;
                accumulated += pool[i].weight;
                if (roll < accumulated)
                {
                    picked = pool[i].trait;
                    return true;
                }
            }

            picked = last;
            return picked != null;
        }

        private static bool IsEligible(PersonalityGenerationSettingsSO.WeightedTrait entry, List<TraitSO> current)
        {
            if (entry.trait == null || entry.weight <= 0f)
            {
                return false;
            }
            return IsCompatible(entry.trait, current);
        }

        private static bool IsCompatible(TraitSO candidate, List<TraitSO> current)
        {
            for (int i = 0; i < current.Count; i++)
            {
                if (current[i] == candidate || current[i].ConflictsWith(candidate))
                {
                    return false;
                }
            }
            return true;
        }

        private static void AddTraits(List<TraitSO> target, IReadOnlyList<TraitSO> source)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                TraitSO trait = source[i];
                if (trait != null && IsCompatible(trait, target))
                {
                    target.Add(trait);
                }
            }
        }

        private static void AddTraits(List<TraitSO> target, TraitSO[] source)
        {
            if (source == null) return;
            for (int i = 0; i < source.Length; i++)
            {
                TraitSO trait = source[i];
                if (trait != null && IsCompatible(trait, target))
                {
                    target.Add(trait);
                }
            }
        }

        private static void AddDistinct(List<string> target, IReadOnlyList<string> source)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                string value = source[i];
                if (!string.IsNullOrEmpty(value) && !target.Contains(value))
                {
                    target.Add(value);
                }
            }
        }

        private static void AddDistinct(List<string> target, string[] source)
        {
            if (source == null) return;
            for (int i = 0; i < source.Length; i++)
            {
                string value = source[i];
                if (!string.IsNullOrEmpty(value) && !target.Contains(value))
                {
                    target.Add(value);
                }
            }
        }

        private static void FillFromPool(
            List<string> target, List<string> forbidden, string[] pool, int targetCount, System.Random rng)
        {
            if (pool == null || pool.Length == 0 || target.Count >= targetCount) return;

            List<string> candidates = new List<string>(pool.Length);
            for (int i = 0; i < pool.Length; i++)
            {
                string entry = pool[i];
                if (string.IsNullOrEmpty(entry)) continue;
                if (target.Contains(entry)) continue;
                if (forbidden != null && forbidden.Contains(entry)) continue;
                if (!candidates.Contains(entry)) candidates.Add(entry);
            }

            while(target.Count < targetCount && candidates.Count > 0)
            {
                int index = rng.Next(candidates.Count);
                target.Add(candidates[index]);
                int lastIndex = candidates.Count - 1;
                candidates[index] = candidates[lastIndex];
                candidates.RemoveAt(lastIndex);
            }
        }

        private static float Signed(System.Random rng)
        {
            return (float)(rng.NextDouble() * 2.0 - 1.0);
        }
    }
}