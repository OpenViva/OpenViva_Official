using System;
using UnityEngine;

namespace Viva.CharacterFramework
{
    public sealed class WorkBehavior : CharacterBehavior
    {
        [Header("Work")]
        [SerializeField, Range(0.1f, 1f)] private float exhaustedSpeedMultiplier = 0.5f;

        [Header("Animator")]
        [SerializeField] private string workingBool = "Working";

        private int workingHash;
        private WorkTaskDefinitionSO task;
        private float progress;
        private float elapsed;
        private float efficiencyIntegral;
        private bool finished;

        public event Action<WorkTaskDefinitionSO, float, float> TaskCompleted;

        protected override string DefaultBehaviorId => "work";
        protected override string DefaultDisplayName => "Working";

        public WorkTaskDefinitionSO CurrentTask => IsRunning ? task : null;

        public float Progress01 => task != null ? Mathf.Clamp01(progress / task.BaseDurationSeconds) : 0f;

        public float EstimatedRamainingSeconds => task != null 
            ? Mathf.Max(0f, task.BaseDurationSeconds - progress) 
            : 0f;

        public override bool IsAutonomous => false;
        public override bool IsFinished => finished;
        public override ConditionMask ActivityConditions => ConditionMask.Working;

        private float CurrentEfficiency
        {
            get
            {
                float efficiency = Affinity != null ? Affinity.TaskEfficiency : 1f;
                if (Needs != null && Needs.IsCritical(NeedType.Energy))
                {
                    efficiency *= exhaustedSpeedMultiplier;
                }
                return efficiency;
            }
        }

        private float CurrentSpeed
        {
            get
            {
                CharacterPersonality personality = Personality;
                float stat = personality != null
                    ? personality.GetStatMultiplier(CharacterStat.TaskSpeed, ConditionMask.Working)
                    : 1f;
                return Mathf.Max(0.05f, CurrentEfficiency * stat);
            }
        }

        protected override void OnInitialize()
        {
            workingHash = string.IsNullOrEmpty(workingBool) ? 0 : Animator.StringToHash(workingBool);
        }

        public override bool HandlesCommand(InteractionType type)
        {
            return type == InteractionType.Work;
        }

        public override bool CanAcceptCommand(in InteractionContext context)
        {
            return context.Payload is WorkTaskDefinitionSO requested
                && Affinity != null
                && Affinity.IsTaskAvailable(requested);
        }

        public override void OnCommandReceived(in InteractionContext context)
        {
            task = context.Payload as WorkTaskDefinitionSO;
            progress = 0f;
            elapsed = 0f;
            efficiencyIntegral = 0f;
            finished = task == null;
        }

        public override void OnEnter()
        {
            Brain.StopMoving();

            Animator animator = Brain.Animator;
            if (animator != null && workingHash != 0)
            {
                animator.SetBool(workingHash, true);
            }
        }

        public override void OnTick(float deltaTime)
        {
            if (finished || task == null) return;

            float efficiency = CurrentEfficiency;
            progress += deltaTime * CurrentSpeed;
            elapsed += deltaTime;
            efficiencyIntegral += efficiency * deltaTime;

            if (Needs != null)
            {
                Needs.Modify(NeedType.Energy, -task.EnergyCostPerSecond * deltaTime);
            }

            if (progress >= task.BaseDurationSeconds)
            {
                Complete();
            }
        }

        public override void OnExit()
        {
            Animator animator = Brain.Animator;
            if(animator != null && workingHash != 0)
            {
                animator.SetBool(workingHash, false);
            }

            task = null;
            finished = false;
        }

        private void Complete()
        {
            float average = elapsed > 0f ? efficiencyIntegral / elapsed : CurrentEfficiency;
            finished = true;
            TaskCompleted?.Invoke(task, task.GetYield(average), task.GetQuality(average));
        }
    }
}