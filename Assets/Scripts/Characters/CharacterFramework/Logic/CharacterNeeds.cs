using System;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class CharacterNeeds : MonoBehaviour
    {
        public static ITimeOfDayProvider GlobalTimeProvider { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            GlobalTimeProvider = null;
        }

        [Header("References")]
        [SerializeField] private PersonalityGenerator personalitySource;
        [SerializeField] private CharacterAffinity affinity;
        [Tooltip("Optional scene object that implements ITimeOfDayProvider. Otherwise GlobalTimeProvider is used")]
        [SerializeField] private MonoBehaviour timeOfDaySource;

        [Header("Simulation")]
        [Tooltip("Scales every other rate")]
        [SerializeField, Min(0f)] private float timeScale = 1f;
        [SerializeField, Min(0f)] private float sleepEnergyRegenPerMinute = 8f;
        [SerializeField, Min(0f)] private float restEnergyRegenPerMinute = 0.5f;
        [SerializeField, Range(0f, 1f)] private float sleepingDecayMultiplier = 0.3f;
        [SerializeField, Min(0.5f)] private float urgencyExponent = 2f;
        [SerializeField, Min(0f)] private float criticalRecoveryMargin = 5f;
        [SerializeField] private bool applyNeglectToAffinity = true;

        private readonly float[] values = new float[NeedTypeInfo.Count];
        private readonly bool[] critical = new bool[NeedTypeInfo.Count];
        private ITimeOfDayProvider sceneTimeProvider;
        private ConditionMask activityConditions;
        private ConditionMask activeConditions;
        private int criticalCount;
        private bool initialized;

        public CharacterProfileSO Profile => personalitySource != null ? personalitySource.Profile : null;
        public ITimeOfDayProvider TimeProvider => sceneTimeProvider ?? GlobalTimeProvider;
        public ConditionMask ActiveConditions => activeConditions;
        public bool AnyCritical => criticalCount > 0;

        private CharacterPersonality Personality
        {
            get
            {
                if (personalitySource == null) return null;
                CharacterPersonality personality = personalitySource.Personality;
                return personality != null && personality.IsGenerated ? personality : null;
            }
        }

        /// <summary>Raised when a need enters (true) or leaves (false) the critical state.</summary>
        public event Action<NeedType, bool> NeedCriticalChange;

        #region Lifecycle
        private void Awake()
        {
            if (personalitySource == null)
            {
                personalitySource = GetComponent<PersonalityGenerator>();
            }
            if (affinity == null)
            {
                affinity = GetComponent<CharacterAffinity>();
            }

            sceneTimeProvider = timeOfDaySource as ITimeOfDayProvider;
            if (timeOfDaySource != null && sceneTimeProvider == null)
            {
                Debug.LogWarning($"[Character Needs] {timeOfDaySource.name} does not implement ITimeOfDayProvider!", this);
            }
        }

        private void Start()
        {
            EnsureInitialized();
        }

        public void Initialize()
        {
            CharacterProfileSO profile = Profile;
            CharacterPersonality personality = Personality;

            criticalCount = 0;
            for (int i = 0; i < NeedTypeInfo.Count; i++)
            {
                NeedType need = (NeedType)i;
                float start = personality != null ? personality.GetStartValue(need)
                    : profile != null ? profile.GetBaseStartValue(need)
                    : 100f;

                values[i] = Mathf.Clamp(start, 0f, 100f);
                critical[i] = values[i] <= GetThreshold(i);
                if (critical[i]) criticalCount++;
            }

            RefreshConditions();
            initialized = true;
        }

        private void EnsureInitialized()
        {
            if (!initialized)
            {
                Initialize();
            }
        }

        private void Update()
        {
            EnsureInitialized();

            float deltaTime = Time.deltaTime * timeScale;
            if (deltaTime <= 0f) return;

            RefreshConditions();

            CharacterPersonality personality = Personality;
            bool sleeping = (activeConditions & ConditionMask.Sleeping) != 0;
            bool resting = (activeConditions & ConditionMask.Resting) != 0;
            float recovery = personality != null
                ? personality.GetStatMultiplier(CharacterStat.StaminaRecovery, activeConditions)
                : 1f;

            for (int i = 0; i < NeedTypeInfo.Count; i++)
            {
                NeedType need = (NeedType)i;
                float delta;

                if (need == NeedType.Energy)
                {
                    if (sleeping)
                    {
                        delta = sleepEnergyRegenPerMinute / 60f * recovery;
                    }
                    else
                    {
                        delta = -GetDecayPerSecond(personality, need);
                        if (resting)
                        {
                            delta += restEnergyRegenPerMinute / 60f * recovery;
                        }
                    }
                }
                else
                {
                    delta = -GetDecayPerSecond(personality, need) * (sleeping ? sleepingDecayMultiplier : 1f);
                }

                values[i] = Mathf.Clamp(values[i] + delta * deltaTime, 0f, 100f);
            }

            UpdateCritical();

            if (applyNeglectToAffinity && affinity != null && criticalCount > 0)
            {
                affinity.ApplyNeglectTick(deltaTime);
            }
        }
        #endregion

        #region Queries
        public float GetValue(NeedType need)
        {
            EnsureInitialized();
            return values[(int)need];
        }

        /// <summary>
        /// 0 (empty) to 1 (full)
        /// </summary>
        /// <param name="need"></param>
        /// <returns></returns>
        public float GetNormalized(NeedType need)
        {
            return GetValue(need) * 0.01f;
        }

        /// <summary>
        /// 0 (satisfied) to 1 (desparate)
        /// </summary>
        /// <param name="need"></param>
        /// <returns></returns>
        public float GetUrgency(NeedType need)
        {
            return Mathf.Pow(1f - GetNormalized(need), urgencyExponent);
        }

        public bool IsCritical(NeedType need)
        {
            EnsureInitialized();
            return critical[(int)need];
        }

        public NeedType GetMostUrgent(out float urgency)
        {
            EnsureInitialized();

            NeedType best = NeedType.Hunger;
            urgency = float.NegativeInfinity;
            for (int i = 0; i < NeedTypeInfo.Count; i++)
            {
                float candidate = Mathf.Pow(1f - values[i] * 0.01f, urgencyExponent);
                if (candidate > urgency)
                {
                    urgency = candidate;
                    best = (NeedType)i;
                }
            }
            return best;
        }
        #endregion

        #region Changes
        public float Modify(NeedType need, float delta)
        {
            EnsureInitialized();

            int index = (int)need;
            float previous = values[index];
            values[index] = Mathf.Clamp(previous + delta, 0f, 100f);
            UpdateCritical();
            return values[index] - previous;
        }

        public void SetValue(NeedType need, float value)
        {
            EnsureInitialized();

            values[(int)need] = Mathf.Clamp(value, 0f, 100f);
            UpdateCritical();
        }

        public void SetActivityConditions(ConditionMask conditions)
        {
            activityConditions = conditions;
            RefreshConditions();
        }
        #endregion

        #region Helpers
        private float GetDecayPerSecond(CharacterPersonality personality, NeedType need)
        {
            if (personality != null)
            {
                return personality.GetDecayPerSecond(need, activeConditions);
            }

            CharacterProfileSO profile = Profile;
            return (profile != null ? profile.GetBaseDecayPerMinute(need) : 1f) / 60f;
        }

        private float GetThreshold(int index)
        {
            CharacterProfileSO profile = Profile;
            return profile != null ? profile.GetCriticalThreshold((NeedType)index) : 15f;
        }

        private void RefreshConditions()
        {
            ConditionMask mask = activityConditions;
            ITimeOfDayProvider time = TimeProvider;
            if (time != null)
            {
                mask |= time.IsNight ? ConditionMask.Nighttime : ConditionMask.Daytime;
            }
            activeConditions = mask;
        }

        private void UpdateCritical()
        {
            for (int i = 0; i < NeedTypeInfo.Count; i++)
            {
                float threshold = GetThreshold(i);
                bool isCritical = critical[i]
                    ? values[i] <= threshold + criticalRecoveryMargin
                    : values[i] <= threshold;

                if (isCritical == critical[i]) continue;

                critical[i] = isCritical;
                criticalCount += isCritical ? 1 : -1;
                NeedCriticalChange?.Invoke((NeedType)i, isCritical);
            }
        }
        #endregion
    }
}