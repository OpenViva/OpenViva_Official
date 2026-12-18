using UnityEngine;

namespace Viva.CharacterFramework
{
    public sealed class EatBehavior : CharacterBehavior
    {
        private enum Phase
        {
            Approaching,
            Eating,
        }

        [Header("Eat")]
        [SerializeField, Range(0f, 1f)] private float startUrgency = 0.25f; // INFO: Guessed urgency, NOT TESTED
        [SerializeField, Min(5f)] private float searchRadius = 40f;
        [SerializeField, Min(0.5f)] private float eatSeconds = 3f;
        [SerializeField, Min(0.1f)] private float reachDistance = 0.8f;
        [SerializeField, Min(1f)] private float approachTimeout = 30f;
        [SerializeField, Min(0.1f)] private float repathInterval = 0.5f;
        [SerializeField, Min(1f)] private float faceTurnSpeed = 300f;

        [Header("Preferences")]
        [SerializeField, Range(1f, 2f)] private float favoriteNutritionMultiplier = 1.25f;
        [SerializeField, Range(0.1f, 1f)] private float dislikedNutritionMultiplier = 0.6f;
        [SerializeField, Min(0f)] private float favoriteComfortBonus = 5f;
        [SerializeField, Min(0f)] private float dislikedComfortPenalty = 5f;

        [Header("Animation")]
        [SerializeField] private string eatTrigger = "Eat";

        private int eatHash;
        private FoodSource source;
        private Phase phase;
        private float phaseTime;
        private float nextRepathTime;
        private bool finished;

        protected override string DefaultBehaviorId => "eat";
        protected override string DefaultDisplayName => "Eating";

        public override bool IsFinished => finished;

        protected override void OnInitialize()
        {
            eatHash = string.IsNullOrEmpty(eatTrigger) ? 0 : Animator.StringToHash(eatTrigger);
        }

        public override float EvaluateUtility()
        {
            CharacterNeeds needs = Needs;
            if (needs == null) return 0f;

            float urgency = needs.GetUrgency(NeedType.Hunger);

            if (IsRunning)
            {
                return Mathf.Max(urgency, 0.3f);
            }
            if (urgency < startUrgency)
            {
                return 0f;
            }
            return FindBestSource() != null ? urgency : 0f;
        }

        public override void OnEnter()
        {
            finished = false;
            phase = Phase.Approaching;
            phaseTime = 0f;
            nextRepathTime = 0f;

            source = FindBestSource();
            if (source == null || !source.TryReserve(this))
            {
                source = null;
                finished = true;
                return;
            }

            if (!Brain.TryMoveTo(source.EatPosition))
            {
                finished = true;
            }
        }

        public override void OnTick(float deltaTime)
        {
            if (finished) return;
            if (source == null)
            {
                finished = true;
                return;
            }

            phaseTime += deltaTime;

            Vector3 toFood = source.EatPosition - transform.position;
            toFood.y = 0f;

            if (phase == Phase.Approaching)
            {
                bool close = toFood.sqrMagnitude <= reachDistance * reachDistance
                    || (phaseTime > 0.3f && Brain.HasArrived(reachDistance));

                if (close)
                {
                    BeginEating();
                }
                else if (phaseTime > approachTimeout)
                {
                    finished = true;
                }
                else if (Time.time >= nextRepathTime)
                {
                    nextRepathTime = Time.time + repathInterval;
                    if (!Brain.AgentHasPath)
                    {
                        Brain.TryMoveTo(source.EatPosition);
                    }
                }
                return;
            }

            Brain.FaceDirection(toFood, faceTurnSpeed, deltaTime);
            if (phaseTime >= eatSeconds)
            {
                CompleteMeal();
            }
        }

        public override void OnExit()
        {
            if (source !=null)
            {
                source.Release(this);
            }

            source = null;
            finished = false;
            Brain.StopMoving();
        }

        private void BeginEating()
        {
            phase = Phase.Eating;
            phaseTime = 0f;
            Brain.StopMoving();

            Animator animator = Brain.Animator;
            if (animator != null && eatHash != 0)
            {
                animator.SetTrigger(eatHash);
            }
        }

        private void CompleteMeal()
        {
            CharacterNeeds needs = Needs;
            CharacterPersonality personality = Personality;
            int preference = personality != null ? personality.GetFoodPreference(source.FoodId) : 0;

            float multiplier = preference > 0 ? favoriteNutritionMultiplier
                : preference < 0 ? dislikedNutritionMultiplier
                : 1f;

            if (needs != null)
            {
                needs.Modify(NeedType.Hunger, source.Nutrition * multiplier);
                if (preference > 0)
                {
                    needs.Modify(NeedType.Comfort, favoriteComfortBonus);
                }
                else if (preference < 0)
                {
                    needs.Modify(NeedType.Comfort, -dislikedComfortPenalty);
                }
            }

            source.Consume(this);
            source = null;
            finished = true;
        }

        private FoodSource FindBestSource()
        {
            CharacterPersonality personality = Personality;
            bool desparate = Needs != null && Needs.IsCritical(NeedType.Hunger);
            Vector3 position = transform.position;
            float radiusSqr = searchRadius * searchRadius;

            FoodSource best = null;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < FoodSource.Count; i++)
            {
                FoodSource candidate = FoodSource.Get(i);
                if (candidate == null || !candidate.IsAvailableTo(this))
                {
                    continue;
                }

                float sqr = (candidate.EatPosition - position).sqrMagnitude;
                if (sqr > radiusSqr) continue;

                int preference = personality != null ? personality.GetFoodPreference(candidate.FoodId) : 0;
                if (preference < 0 && !desparate) continue;

                float score = preference * 6f - Mathf.Sqrt(sqr);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }
    }
}