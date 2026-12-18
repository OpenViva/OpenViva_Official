using System;
using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [CreateAssetMenu(fileName = "Character_New", menuName = "Character Framework/Character Profile", order = 11)]
    public sealed class CharacterProfileSO : ScriptableObject
    {
        [Serializable]
        public struct NeedConfig
        {
            public NeedType need;

            [Range(0f, 100f)] public float startValue;

            [Tooltip("Base units lost per minute before traits and generation variance")]
            [Min(0f)] public float decayPerMinute;

            [Tooltip("At or below this value the need counts as critical")]
            [Range(0f, 100f)] public float criticalThreshold;
        }

        [Header("Identity")]
        [SerializeField] private string characterId;
        [SerializeField] private string displayName = "New Character";
        [SerializeField, TextArea(3, 6)] private string bio;
        [SerializeField] private Sprite portrait;

        [Header("Needs (0..100)")]
        [SerializeField] private NeedConfig[] needs = Array.Empty<NeedConfig>();

        [Header("Personality")]
        [Tooltip("Traits this character always has. Procedural generation adds to these")]
        [SerializeField] private TraitSO[] guaranteedTraits = Array.Empty<TraitSO>();
        [Tooltip("When off, only the authored traits and preferences below are used")]
        [SerializeField] private bool generateProceduralPersonality = true;
        [SerializeField] private PersonalityGenerationSettingsSO generationSettings;

        [Header("Authored Preferences (always kept, generation adds more)")]
        [SerializeField] private string[] favoriteFoodIds = Array.Empty<string>();
        [SerializeField] private string[] dislikedFoodIds = Array.Empty<string>();
        [Tooltip("Behavior IDs (CharacterBehavior.BehaviorId) this character dislikes doing")]
        [SerializeField] private string[] dislikedActivityIds = Array.Empty<string>();

        [Header("Affinity")]
        [SerializeField, Range(-100f, 100f)] private float startingAffinity;
        [Tooltip("Affinity lost per minute while any need is critical (negligence)")]
        [SerializeField, Min(0f)] private float neglectAffinityLossPerMinute = 1f;

        [Header("Interactions")]
        [SerializeField] private InteractionDefinitionSO[] interactionSet = Array.Empty<InteractionDefinitionSO>();

        public string CharacterId => characterId;
        public string DisplayName => displayName;
        public string Bio => bio;
        public Sprite Portrait => portrait;
        public float StartingAffinity => startingAffinity;
        public float NeglectAffinityLossPerMinute => neglectAffinityLossPerMinute;

        public bool GenerateProceduralPersonality => generateProceduralPersonality;
        public PersonalityGenerationSettingsSO GenerationSettings => generationSettings;
        public IReadOnlyList<TraitSO> GuaranteedTraits => guaranteedTraits;
        public IReadOnlyList<string> FavoriteFoodIds => favoriteFoodIds;
        public IReadOnlyList<string> DislikedFoodIds => dislikedFoodIds;
        public IReadOnlyList<string> DislikedActivityIds => dislikedActivityIds;

        public int InteractionCount => interactionSet.Length;
        public InteractionDefinitionSO GetInteraction(int index) => interactionSet[index];

        #region Needs Base Values
        public float GetBaseStartValue(NeedType need)
        {
            for (int i = 0; i < needs.Length; i++)
            {
                if (needs[i].need == need)
                {
                    return needs[i].startValue;
                }
            }
            return 100f;
        }

        public float GetBaseDecayPerMinute(NeedType need)
        {
            for (int i = 0; i < needs.Length; i++)
            {
                if (needs[i].need == need)
                {
                    return needs[i].decayPerMinute;
                }
            }
            return 1f;
        }

        public float GetCriticalThreshold(NeedType need)
        {
            for (int i = 0; i < needs.Length; i++)
            {
                if (needs[i].need == need)
                {
                    return needs[i].criticalThreshold;
                }
            }
            return 15f;
        }
        #endregion

        #region Interactions
        public bool TryGetInteraction(InteractionType type, out InteractionDefinitionSO definition)
        {
            for (int i = 0; i < interactionSet.Length; i++)
            {
                InteractionDefinitionSO candidate = interactionSet[i];
                if (candidate != null && candidate.Type == type)
                {
                    definition = candidate;
                    return true;
                }
            }
            definition = null;
            return false;
        }
        #endregion

        #region Setup
        private void Reset()
        {
            needs = new[]
            {
                new NeedConfig { need = NeedType.Hunger,  startValue = 80f, decayPerMinute = 1.0f, criticalThreshold = 15f },
                new NeedConfig { need = NeedType.Energy,  startValue = 80f, decayPerMinute = 0.8f, criticalThreshold = 15f },
                new NeedConfig { need = NeedType.Social,  startValue = 60f, decayPerMinute = 0.6f, criticalThreshold = 15f },
                new NeedConfig { need = NeedType.Comfort, startValue = 70f, decayPerMinute = 0.4f, criticalThreshold = 15f },
            };
        }
        #endregion

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(characterId))
            {
                characterId = Guid.NewGuid().ToString("N");
            }
            if (needs == null) needs = Array.Empty<NeedConfig>();
            if (guaranteedTraits == null) guaranteedTraits = Array.Empty<TraitSO>();
            if (favoriteFoodIds == null) favoriteFoodIds = Array.Empty<string>();
            if (dislikedFoodIds == null) dislikedFoodIds = Array.Empty<string>();
            if (dislikedActivityIds == null) dislikedActivityIds = Array.Empty<string>();
            if (interactionSet == null) interactionSet = Array.Empty<InteractionDefinitionSO>();
        }
#endif
    }
}