using System;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class CharacterAffinity : MonoBehaviour
    {
        private AffinitySettingsSO settings;
        private CharacterProfileSO profile;

        private PersonalityGenerator personalitySource;
        private bool initializeFromProfile = true;
        [SerializeField, Range(-100f, 100f)] private float value;

        private AffinityTier tier;
        private bool isRebellious;
        private bool ownsRuntimeSettings;
        private float[] lastAcceptTime;
        private float[] repeatWindowStart;
        private int[] repeatCount;
        private float[] repeatCooldownEnd;

        public float Value => value;
        public AffinityTier Tier => tier;
        public AffinitySettingsSO Settings { get => settings; set => settings = value; }

        /// <summary>True while below the disobedience threshold</summary>
        public bool IsRebellious => isRebellious;

        public float TaskEfficiency
        {
            get
            {
                float efficiency = settings.GetEfficiency(value);
                return isRebellious ? efficiency * settings.RebelliousEfficiencyMultiplier : efficiency;
            }
        }

        private CharacterPersonality Personality
        {
            get
            {
                if (personalitySource == null) return null;
                CharacterPersonality personality = personalitySource.Personality;
                return personality != null && personality.IsGenerated ? personality : null;
            }
        }

        public event Action<float, float> AffinityChanged;
        public event Action<AffinityTier, AffinityTier> TierChanged;
        public event Action<bool> RebelliousStateChanged;

        #region Lifecycle
        private void Awake()
        {
            if (personalitySource == null)
            {
                personalitySource = GetComponent<PersonalityGenerator>();
            }
            if (profile == null && personalitySource != null)
            {
                profile = personalitySource.Profile;
            }

            if (settings == null)
            {
                Debug.LogWarning("[Character Affinity] No AffinitySettingsSO assigned, using default values", this);
                settings = ScriptableObject.CreateInstance<AffinitySettingsSO>();
                ownsRuntimeSettings = true;
            }

            lastAcceptTime = new float[InteractionTypeInfo.Count];
            repeatWindowStart = new float[InteractionTypeInfo.Count];
            repeatCount = new int[InteractionTypeInfo.Count];
            repeatCooldownEnd = new float[InteractionTypeInfo.Count];
            for (int i = 0; i < lastAcceptTime.Length; i++)
            {
                lastAcceptTime[i] = float.NegativeInfinity;
                repeatWindowStart[i] = float.NegativeInfinity;
                repeatCooldownEnd[i] = float.NegativeInfinity;
            }

            if (initializeFromProfile && profile != null)
            {
                value = profile.StartingAffinity;
            }
            value = Mathf.Clamp(value, AffinitySettingsSO.MinAffinity, AffinitySettingsSO.MaxAffinity);

            tier = settings.GetTier(value);
            isRebellious = value < settings.DisobedienceThreshold;
        }

        private void OnDestroy()
        {
            if (ownsRuntimeSettings && settings != null)
            {
                Destroy(settings);
            }
        }
        #endregion

        #region Value Changes
        /// <summary>
        /// Sets the value directly. Raises all events
        /// </summary>
        /// <param name="newValue"></param>
        public void SetAffinity(float newValue)
        {
            AddAffinity(Mathf.Clamp(newValue, AffinitySettingsSO.MinAffinity, AffinitySettingsSO.MaxAffinity) - value);
        }

        /// <summary>
        /// Adds a delta clamped to the valid range. Returns the delta that was actually applied
        /// </summary>
        /// <param name="delta"></param>
        /// <returns></returns>
        public float AddAffinity(float delta)
        {
            if (delta == 0f) return 0f;

            float previous = value;
            value = Math.Clamp(value + delta, AffinitySettingsSO.MinAffinity, AffinitySettingsSO.MaxAffinity);
            float applied = value - previous;
            if (applied == 0f) return 0f;

            RefreshDerivedState();
            AffinityChanged?.Invoke(value, applied);
            return applied;
        }

        /// <summary>
        /// Negligence over time (CharacterNeeds calls this every frame while any need is critical)
        /// </summary>
        /// <param name="deltaTime"></param>
        public void ApplyNeglectTick(float deltaTime)
        {
            if (profile == null || deltaTime <= 0f)
            {
                return;
            }
            float loss = profile.NeglectAffinityLossPerMinute / 60f * deltaTime;
            AddAffinity(-loss);
        }

        private void RefreshDerivedState()
        {
            AffinityTier newTier = settings.GetTier(value);
            if (newTier != tier)
            {
                AffinityTier previousTier = tier;
                tier = newTier;
                TierChanged?.Invoke(previousTier, newTier);
            }

            float threshold = settings.DisobedienceThreshold;
            bool rebel = isRebellious
                ? value < threshold + settings.DisobedienceRecoveryMargin
                : value < threshold;
            if (rebel != isRebellious)
            {
                isRebellious = rebel;
                RebelliousStateChanged?.Invoke(rebel);
            }
        }
        #endregion

        #region Gates
        public bool IsGateMet(AffinityGate gate)
        {
            return gate.IsMet(value, settings);
        }

        public bool IsTaskAvailable(WorkTaskDefinitionSO task)
        {
            return task != null && IsGateMet(task.Gate);
        }

        public bool IsDialogueAvailable(DialogueOptionSO option)
        {
            return option != null && IsGateMet(option.Gate);
        }

        /// <summary>
        /// Affinity gate for an interaction, without CDs or disobedience.
        /// TODO: Use it to hide wheel entries
        /// </summary>
        /// <param name="definition"></param>
        /// <returns></returns>
        public bool MeetsRequirements(InteractionDefinitionSO definition)
        {
            return definition != null && IsGateMet(definition.Gate);
        }

        /// <summary>
        /// True while rebellious and the command is on the refused list
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        public bool WillRefuseCommand(InteractionType type)
        {
            return isRebellious && settings.IsCommandRefused(type);
        }

        public RebelliousAction PickRebelliousAction()
        {
            return settings.PickRebelliousAction();
        }

        public float GetNextRebelliousActionDelay()
        {
            return UnityEngine.Random.Range(settings.RebelliousActionIntervalMin, settings.RebelliousActionIntervalMax);
        }
        #endregion

        #region Interactions
        public InteractionResult ApplyInteraction(in InteractionContext context, InteractionDefinitionSO definition)
        {
            if (definition == null)
            {
                return InteractionResult.Rejected;
            }

            switch (context.Phase)
            {
                case InteractionPhase.End:
                    return InteractionResult.Ignored;
                case InteractionPhase.Sustain:
                    return ApplySustain(in context, definition);
                default:
                    return ApplyOneShot(in context, definition);
            }
        }

        private InteractionResult ApplyOneShot(in InteractionContext context, InteractionDefinitionSO definition)
        {
            if (IsRefused(in context, definition))
            {
                return InteractionResult.Refused;
            }

            int index = (int)context.Type;
            float now = Time.time;
            if (definition.CooldownSeconds > 0f && now - lastAcceptTime[index] < definition.CooldownSeconds)
            {
                return InteractionResult.Ignored;
            }

            float intensity = Mathf.Max(0.1f, context.Intensity);
            float delta = definition.AffinityDelta * intensity;

            if (definition.RepeatMode == RepeatMode.DiminishingGain && delta > 0f)
            {
                if (!TryUseDiminishingGain(context.Type, now, definition, out float factor))
                {
                    return InteractionResult.Ignored;
                }
                delta *= factor;
            }

            lastAcceptTime[index] = now;
            AddAffinity(delta * GetTraitMultiplier(context.Type, delta >= 0f));

            if (definition.RepeatMode == RepeatMode.HarmfulPenalty)
            {
                ApplyRepeatPenalty(context.Type, now, definition);
            }
            return InteractionResult.Accepted;
        }

        /// <summary>
        /// Harmful interactions only. Each accepted use beyond the allowed count inside the window costs extra affinity.
        /// The window starts at the first use and resets once it has passed
        /// </summary>
        /// <param name="type"></param>
        /// <param name="now"></param>
        /// <param name="definition"></param>
        private void ApplyRepeatPenalty(InteractionType type, float now, InteractionDefinitionSO definition)
        {
            int index = (int)type;
            if (now - repeatWindowStart[index] > definition.RepeatWindowSeconds)
            {
                repeatWindowStart[index] = now;
                repeatCount[index] = 0;
            }

            repeatCount[index]++;
            if (repeatCount[index] <= definition.RepeatsBeforeAnnoyed)
            {
                return;
            }

            AddAffinity(-definition.RepeatPenalty * GetTraitMultiplier(type, false));
        }

        private bool TryUseDiminishingGain(InteractionType type, float now, InteractionDefinitionSO definition, out float factor)
        {
            int index = (int)type;
            if(now < repeatCooldownEnd[index])
            {
                factor = 0f;
                return false;
            }

            if (now - lastAcceptTime[index] > definition.RepeatWindowSeconds)
            {
                repeatCount[index] = 0;
            }

            factor = Mathf.Pow(definition.DiminishPerRepeat, repeatCount[index]);
            repeatCount[index]++;

            if (repeatCount[index] >= definition.RepeatLimit)
            {
                repeatCount[index] = 0;
                repeatCooldownEnd[index] = now + definition.RepeatCooldownSeconds;
            }
            return true;
        }
        #endregion

        private InteractionResult ApplySustain(in InteractionContext context, InteractionDefinitionSO definition)
        {
            if (IsRefused(in context, definition))
            {
                return InteractionResult.Refused;
            }

            float deltaTime = context.DeltaTime;
            if (deltaTime <= 0f) return InteractionResult.Ignored;

            float intensity = Mathf.Max(0.1f, context.Intensity);
            float perSecond = definition.AffinityPerSecond * intensity;
            AddAffinity(perSecond * deltaTime * GetTraitMultiplier(context.Type, perSecond >= 0f));
            return InteractionResult.Accepted;
        }

        private bool IsRefused(in InteractionContext context, InteractionDefinitionSO definition)
        {
            if (definition.Channel == InteractionChannel.Command && WillRefuseCommand(context.Type))
            {
                return true;
            }
            return !MeetsRequirements(definition);
        }

        private float GetTraitMultiplier(InteractionType type, bool isGain)
        {
            CharacterPersonality personality = Personality;
            return personality != null ? personality.GetAffinityMultiplier(type, isGain) : 1f;
        }
    }
}