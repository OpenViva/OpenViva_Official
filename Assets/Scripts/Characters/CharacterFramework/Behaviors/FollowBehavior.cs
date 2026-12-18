using UnityEngine;
using UnityEngine.AI;

namespace Viva.CharacterFramework
{
    public sealed class FollowBehavior : CharacterBehavior
    {
        [Header("Follow")]
        [SerializeField, Min(0.5f)] private float followDistance = 2.2f;
        [SerializeField, Min(0.1f)] private float startHysteresis = 0.5f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.25f;
        [SerializeField, Min(1f)] private float faceTurnSpeed = 240f;

        private Transform target;
        private float nextRepathTime;
        private bool moving;

        [SerializeField] private bool logState = false;
        private float nextWarnTime;

        protected override string DefaultBehaviorId => "follow";
        protected override string DefaultDisplayName => "Following";

        public override bool IsAutonomous => false;

        public override bool IsFinished => target == null;

        public override bool HandlesCommand(InteractionType type)
        {
            return type == InteractionType.Follow;
        }

        public override bool CanAcceptCommand(in InteractionContext context)
        {
            return (context.Instigator != null || Brain.PlayerTransform != null) && Brain.AgentUsable;
        }

        public override void OnCommandReceived(in InteractionContext context)
        {
            target = context.Instigator != null ? context.Instigator : Brain.PlayerTransform;
        }

        public override void OnEnter()
        {
            moving = false;
            nextRepathTime = 0f;
        }

        public override void OnTick(float deltaTime)
        {
            if (target == null) return;

            Vector3 offset = target.position - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;

            if (moving)
            {
                if (distance <= followDistance)
                {
                    moving = false;
                    Brain.StopMoving();
                    if (logState)
                    {
                        Debug.Log($"[Follow] {name}: close enough to {target.name}, stopping", this);
                    }
                }
            }
            else if (distance > followDistance + startHysteresis)
            {
                moving = true;
                nextRepathTime = 0f;
                if (logState)
                {
                    Debug.Log($"[Follow] {name}: {distance:F2} m from {target.name}, start walking", this);
                }
            }

            if (moving)
            {
                if (Time.time < nextRepathTime) return;
                nextRepathTime = Time.time + repathInterval;

                Vector3 goal = target.position;
                if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    goal = hit.position;
                }

                if (!Brain.TryMoveTo(goal) && Time.time > nextWarnTime)
                {
                    nextWarnTime = Time.time + 2f;
                    Debug.LogWarning($"[Follow] {name}: could not path to {target.name} at {goal}. Agent usable: {Brain.AgentUsable}", this);
                }
            }
            else
            {
                Brain.FaceDirection(offset, faceTurnSpeed, deltaTime);
            }
        }

        public override void OnExit()
        {
            Brain.StopMoving();
            target = null;
            moving = false;
        }
    }
}