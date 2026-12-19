using UnityEngine;

namespace Viva.CharacterFramework
{
    public sealed class SocializeBehavior : CharacterBehavior
    {
        [Header("Socialize")]
        [SerializeField, Range(0f, 1f)] private float startUrgency = 0.3f;
        [SerializeField, Min(0.5f)] private float socialDistance = 2f;
        [SerializeField, Min(0.5f)] private float regenPerMinute = 12f;
        [SerializeField, Range(50f, 100f)] private float satisfiedValue = 85f;
        [SerializeField, Min(10f)] private float maxSeconds = 90f;
        [SerializeField, Min(0.1f)] private float repathInterval = 0.4f;
        [SerializeField, Min(1f)] private float faceTurnSpeed = 200f;

        private Transform target;
        private float elapsed;
        private float nextRepathTime;
        private bool finished;

        protected override string DefaultBehaviorId => "socialize";
        protected override string DefaultDisplayName => "Socializing";

        public override bool IsFinished => finished;
        public override ConditionMask ActivityConditions => ConditionMask.Resting;

        public override float EvaluateUtility()
        {
            CharacterNeeds needs = Needs;
            CharacterAffinity affinity = Affinity;
            if (needs == null || affinity == null || affinity.IsRebellious)
            {
                return 0f;
            }
            if (Brain.PlayerTransform == null || !Brain.AgentUsable)
            {
                return 0f;
            }

            float urgency = needs.GetUrgency(NeedType.Social);
            if (IsRunning)
            {
                return Mathf.Max(urgency, 0.3f);
            }
            return urgency >= startUrgency ? urgency : 0f;
        }

        public override void OnEnter()
        {
            target = Brain.PlayerTransform;
            finished = target == null;
            elapsed = 0f;
            nextRepathTime = 0f;
        }

        public override void OnTick(float deltaTime)
        {
            if (finished) return;

            elapsed += deltaTime;
            CharacterNeeds needs = Needs;

            if (target == null || elapsed >= maxSeconds || (needs != null && needs.GetValue(NeedType.Social) >= satisfiedValue))
            {
                finished = true;
                return;
            }

            Vector3 offset = target.position - transform.position;
            offset.y = 0f;

            if (offset.sqrMagnitude > (socialDistance + 0.5f) * (socialDistance + 0.5f))
            {
                if (Time.time < nextRepathTime)
                {
                    return;
                }
                nextRepathTime = Time.time + repathInterval;
                Brain.TryMoveTo(target.position);
                return;
            }

            if (offset.sqrMagnitude <= socialDistance * socialDistance)
            {
                Brain.StopMoving();
                Brain.FaceDirection(offset, faceTurnSpeed, deltaTime);
                if (needs != null)
                {
                    needs.Modify(NeedType.Social, regenPerMinute / 60f * deltaTime);
                }
            }
        }

        public override void OnExit()
        {
            Brain.StopMoving();
            target = null;
            finished = false;
        }
    }
}