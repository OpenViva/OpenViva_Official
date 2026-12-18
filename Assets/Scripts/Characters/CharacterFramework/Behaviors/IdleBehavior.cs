using UnityEngine;

namespace Viva.CharacterFramework
{
    public sealed class IdleBehavior : CharacterBehavior
    {
        [Header("Idle")]
        [SerializeField, Range(0f, 0.3f)] private float idleUtility = 0.05f;
        [SerializeField] private bool wander = true;
        [SerializeField, Min(0.5f)] private float wanderRadius = 3f;
        [SerializeField, Min(0.5f)] private float wanderIntervalMin = 6f;
        [SerializeField, Min(0.5f)] private float wanderIntervalMax = 14f;
        [SerializeField, Range(0.1f, 1f)] private float wanderSpeedMultiplier = 0.6f;

        private float nextWanderTime;

        protected override string DefaultBehaviorId => "idle";
        protected override string DefaultDisplayName => "Idle";

        public override bool IsFallback => true;
        public override ConditionMask ActivityConditions => ConditionMask.Resting;

        public override float EvaluateUtility()
        {
            return idleUtility;
        }

        public override void OnEnter()
        {
            ScheduleWander();
        }

        public override void OnTick(float deltaTime)
        {
            if (!wander || Time.time < nextWanderTime)
            {
                return;
            }
            ScheduleWander();

            Vector3 candidate = transform.position + Random.insideUnitSphere * wanderRadius;
            candidate.y = transform.position.y;

            if (Brain.TrySamplePoint(candidate, 1.5f, out Vector3 point))
            {
                Brain.TryMoveTo(point, false, wanderSpeedMultiplier);
            }
        }

        public override void OnExit()
        {
            Brain.StopMoving();
        }

        private void ScheduleWander()
        {
            nextWanderTime = Time.time + Random.Range(wanderIntervalMin, Mathf.Max(wanderIntervalMin, wanderIntervalMax));
        }
    }
}