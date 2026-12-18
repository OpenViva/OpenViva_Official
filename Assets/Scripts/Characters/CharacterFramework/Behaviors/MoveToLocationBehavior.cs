using UnityEngine;
using Viva.CharacterFramework;

namespace Viva.CharacterFramework
{
    public sealed class MoveToLocationBehavior : CharacterBehavior
    {
        [Header("Move")]
        [SerializeField, Min(0.05f)] private float arrivalTolerance = 0.4f;
        [SerializeField, Min(0.5f)] private float callArrivalDistance = 2f;
        [SerializeField, Min(1f)] private float callSpeedMultiplier = 1.4f;
        [SerializeField, Min(1f)] private float timeoutSeconds = 60f;
        [SerializeField, Min(0.1f)] private float repathInterval = 0.4f;

        private InteractionType mode;
        private Vector3 destination;
        private Transform callTarget;
        private bool finished;
        private float elapsed;
        private float nextRepathTime;

        protected override string DefaultBehaviorId => "move_to_location";
        protected override string DefaultDisplayName => "Moving";

        public override bool IsAutonomous => false;
        public override bool IsFinished => finished;

        public override bool HandlesCommand(InteractionType type)
        {
            return type == InteractionType.GoToLocation || type == InteractionType.CallToPlayer;
        }

        public override bool CanAcceptCommand(in InteractionContext context)
        {
            if (!Brain.AgentUsable)
            {
                return false;
            }

            if (context.Type == InteractionType.CallToPlayer)
            {
                return context.Instigator != null || Brain.PlayerTransform != null;
            }

            return Brain.TrySamplePoint(context.TargetPosition, 2f, out _);
        }

        public override void OnCommandReceived(in InteractionContext context)
        {
            mode = context.Type;
            finished = false;
            elapsed = 0f;
            nextRepathTime = 0f;

            if (mode == InteractionType.CallToPlayer)
            {
                callTarget = context.Instigator != null ? context.Instigator : Brain.PlayerTransform;
                destination = callTarget != null ? callTarget.position : transform.position;
            }
            else
            {
                callTarget = null;
                Brain.TrySamplePoint(context.TargetPosition, 2f, out destination);
            }
        }

        public override void OnEnter()
        {
            if (!Brain.TryMoveTo(destination, true, SpeedMultiplier))
            {
                finished = true;
            }
        }

        public override void OnTick(float deltaTime)
        {
            if (finished) return;

            elapsed += deltaTime;
            if (elapsed >= timeoutSeconds)
            {
                finished = true;
                return;
            }

            if (mode == InteractionType.CallToPlayer)
            {
                if (callTarget == null)
                {
                    finished = true;
                    return;
                }

                destination = callTarget.position;
                Vector3 offset = destination - transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude <= callArrivalDistance * callArrivalDistance)
                {
                    finished = true;
                    return;
                }
            }
            else if (elapsed > 0.3f && Brain.HasArrived(arrivalTolerance))
            {
                finished = true;
                return;
            }

            if (Time.time < nextRepathTime)
            {
                return;
            }
            nextRepathTime = Time.time + repathInterval;

            if (mode == InteractionType.CallToPlayer || !Brain.AgentHasPath)
            {
                Brain.TryMoveTo(destination, true, SpeedMultiplier);
            }
        }

        public override void OnExit()
        {
            Brain.StopMoving();
            callTarget = null;
        }

        private float SpeedMultiplier => mode == InteractionType.CallToPlayer ? callSpeedMultiplier : 1f;
    }
}