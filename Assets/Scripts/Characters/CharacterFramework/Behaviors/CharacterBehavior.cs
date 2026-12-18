using UnityEngine;

namespace Viva.CharacterFramework
{
    public enum RagdollPolicy
    {
        /// <summary>Animation driven with the usual physical reactions</summary>
        Default,
        /// <summary>Completely off</summary>
        PhysicsSuspended
    }

    public abstract class CharacterBehavior : MonoBehaviour
    {
        [Header("Behavior")]
        [SerializeField] private string behaviorId;
        [SerializeField] private string displayName;
        [Tooltip("Scales this behavior's utility score (0 disables it)")]
        [SerializeField, Range(0f, 2f)] private float weight = 1f;
        [Tooltip("Seconds after the behavior ends before it may start autonomously again")]
        [SerializeField, Min(0f)] private float restartCooldown = 2f;
        [Tooltip("Seconds the behavior must run before utility scores may replace it")]
        [SerializeField, Min(0f)] private float minRunSeconds = 1.5f;

        private float runStartTime;
        private float lastExitTime = float.NegativeInfinity;

        public CharacterBrain Brain { get; private set; }
        public bool IsRunning { get; private set; }
        public float Weight => weight;
        public float TimeInBehavior => IsRunning ? Time.time - runStartTime : 0f;
        public bool IsOnCooldown => Time.time - lastExitTime < restartCooldown;

        public string BehaviorId => string.IsNullOrEmpty(behaviorId) ? DefaultBehaviorId : behaviorId;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? DefaultDisplayName : displayName;

        protected abstract string DefaultBehaviorId { get; }
        protected virtual string DefaultDisplayName => DefaultBehaviorId;

        protected CharacterNeeds Needs => Brain != null ? Brain.Needs : null;
        protected CharacterAffinity Affinity => Brain != null ? Brain.Affinity : null;
        protected CharacterPersonality Personality => Brain != null ? Brain.Personality : null;

        #region Selection
        /// <summary> Autonomous behaviors compete by utility score. Command-only behaviors return false </summary>
        public virtual bool IsAutonomous => true;

        /// <summary> Brain falls back to this behavior when nothing else scores above zero </summary>
        public virtual bool IsFallback => false;

        public virtual float EvaluateUtility()
        {
            return 0f;
        }

        public virtual bool CanStart()
        {
            return !IsOnCooldown;
        }

        public virtual bool CanBeInterrupted => TimeInBehavior >= minRunSeconds;

        public virtual bool IsFinished => false;
        #endregion

        #region Commands
        public virtual bool HandlesCommand(InteractionType type)
        {
            return false;
        }

        public virtual bool CanAcceptCommand(in InteractionContext context)
        {
            return false;
        }

        public virtual void OnCommandReceived(in InteractionContext context)
        {

        }
        #endregion

        #region Char State When Active
        public virtual ConditionMask ActivityConditions => ConditionMask.None;
        public virtual RagdollPolicy RagdollPolicy => RagdollPolicy.Default;

        public virtual bool BlocksPhysicalInteraction => false;

        public virtual bool WantsAgentDisabled => false;
        #endregion

        #region Lifecycle
        protected virtual void OnInitialize()
        {

        }

        public virtual void OnEnter()
        {

        }

        public virtual void OnTick(float deltaTime)
        {

        }

        public virtual void OnExit()
        {

        }

        internal void Initialize(CharacterBrain owner)
        {
            Brain = owner;
            OnInitialize();
        }

        internal void BeginRun()
        {
            IsRunning = true;
            runStartTime = Time.time;
            OnEnter();
        }

        internal void EndRun()
        {
            if (!IsRunning) return;

            OnExit();
            IsRunning = false;
            lastExitTime = Time.time;
        }
        #endregion
    }
}