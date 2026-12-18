using UnityEngine;

namespace Viva.CharacterFramework
{
    public sealed class SleepBehavior : CharacterBehavior
    {
        private enum Phase
        {
            GoingToBed,
            Sleeping,
        }

        [Header("Sleep")]
        [SerializeField, Range(0f, 1f)] private float startUrgency = 0.4f;
        [SerializeField, Range(50f, 100f)] private float wakeEnergy = 90f;
        [SerializeField, Min(1f)] private float nightUtilityMultiplier = 1.25f;
        [SerializeField, Range(0.1f, 1f)] private float runningFloor = 0.35f;

        [Header("Bed")]
        [SerializeField, Min(1f)] private float bedSearchRadius = 30f;
        [SerializeField] private bool allowSleepInPlace = true;
        [SerializeField, Min(1f)] private float arriveTimeout = 25f;
        [SerializeField, Min(0.05f)] private float settleSeconds = 0.8f;

        [Header("Animator")]
        [SerializeField] private string sleepingBool = "Sleeping";

        [Header("Waking Up")]
        [SerializeField, Min(0f)] private float wakeCooldownSeconds = 10f;

        private int sleepingHash;
        private SleepSpot spot;
        private Phase phase;
        private float phaseTime;
        private bool finished;
        private Vector3 settleFromPosition;
        private Quaternion settleFromRotation;
        private float cooldownUntil;

        protected override string DefaultBehaviorId => "sleep";
        protected override string DefaultDisplayName => "Sleeping";

        private bool IsAsleep => IsRunning && phase == Phase.Sleeping;

        public override bool IsFinished => finished;
        public override ConditionMask ActivityConditions => IsAsleep ? ConditionMask.Sleeping : ConditionMask.None;
        public override RagdollPolicy RagdollPolicy => IsAsleep ? RagdollPolicy.PhysicsSuspended : RagdollPolicy.Default;
        public override bool BlocksPhysicalInteraction => IsAsleep;
        public override bool WantsAgentDisabled => IsAsleep;

        protected override void OnInitialize()
        {
            sleepingHash = string.IsNullOrEmpty(sleepingBool) ? 0 : Animator.StringToHash(sleepingBool);
        }

        public override bool CanStart()
        {
            if (Time.time < cooldownUntil || !base.CanStart())
            {
                return false;
            }

            return allowSleepInPlace || SleepSpot.FindNearestFree(transform.position, bedSearchRadius, this) != null;
        }

        public override float EvaluateUtility()
        {
            if (!IsRunning && Time.time < cooldownUntil)
            {
                return 0f;
            }

            CharacterNeeds needs = Needs;
            if (needs == null) return 0f;

            float urgency = needs.GetUrgency(NeedType.Energy);
            ITimeOfDayProvider time = needs.TimeProvider;
            if (time != null && time.IsNight)
            {
                urgency *= nightUtilityMultiplier;
            }

            if (IsRunning)
            {
                return Mathf.Max(urgency, runningFloor);
            }

            return urgency >= startUrgency ? urgency : 0f;
        }

        public override void OnEnter()
        {
            finished = false;
            phase = Phase.GoingToBed;
            phaseTime = 0f;

            spot = SleepSpot.FindNearestFree(transform.position, bedSearchRadius, this);
            if (spot != null && !spot.TryReserve(this))
            {
                spot = null;
            }

            if (spot != null)
            {
                if (Brain.TryMoveTo(spot.EntryPosition)) return;

                spot.Release(this);
                spot = null;
            }

            if (allowSleepInPlace)
            {
                BeginSleeping();
            }
            else
            {
                finished = true;
            }
        }

        public override void OnTick(float deltaTime)
        {
            if (finished) return;

            phaseTime += deltaTime;

            if (phase == Phase.GoingToBed)
            {
                bool arrived = phaseTime > 0.3f && Brain.HasArrived(0.6f);
                if (arrived || phaseTime > arriveTimeout)
                {
                    BeginSleeping();
                }
                return;
            }

            if (spot != null && phaseTime < settleSeconds)
            {
                float time = phaseTime / settleSeconds;
                transform.SetPositionAndRotation(
                    Vector3.Lerp(settleFromPosition, spot.SleepPosition, time),
                    Quaternion.Slerp(settleFromRotation, spot.SleepRotation, time));
            }

            CharacterNeeds needs = Needs;
            if (needs != null && needs.GetValue(NeedType.Energy) >= wakeEnergy)
            {
                finished = true;
            }
        }

        public override void OnExit()
        {
            Animator animator = Brain.Animator;
            if (animator != null && sleepingHash != 0)
            {
                animator.SetBool(sleepingHash, false);
            }

            if (spot != null)
            {
                Brain.PlaceAt(spot.EntryPosition);
                spot.Release(this);
            }
            spot = null;
            cooldownUntil = Time.time + wakeCooldownSeconds;
            phase = Phase.GoingToBed;
            finished = false;
            Brain.StopMoving();
        }

        private void BeginSleeping()
        {
            phase = Phase.Sleeping;
            phaseTime = 0f;
            settleFromPosition = transform.position;
            settleFromRotation = transform.rotation;

            Brain.StopMoving();

            Animator animator = Brain.Animator;
            if (animator != null && sleepingHash != 0)
            {
                animator.SetBool(sleepingHash, true);
            }
        }
    }
}