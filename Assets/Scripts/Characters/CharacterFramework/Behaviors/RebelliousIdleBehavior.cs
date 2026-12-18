using Steamworks;
using System.Threading.Tasks;
using UnityEngine;

namespace Viva.CharacterFramework
{
    public sealed class RebelliousIdleBehavior : CharacterBehavior
    {
        [Header("Rebellion")]
        [SerializeField, Range(0f, 1f)] private float utilityWhenRebellious = 0.45f;
        [SerializeField, Min(1f)] private float walkAwayDistance = 8f;
        [SerializeField, Range(0.1f, 1f)] private float walkAwaySpeedMultiplier = 0.8f;
        [SerializeField, Min(1f)] private float turnSpeed = 200f;

        [Header("Animator")]
        [SerializeField] private string crossArmsBool = "CrossArms";
        [SerializeField] private string ignorePlayerBool = "IgnorePlayer";

        private int crossArmsHash;
        private int ignoreHash;
        private RebelliousAction action;
        private float actionEndTime;

        protected override string DefaultBehaviorId => "rebellious_idle";
        protected override string DefaultDisplayName => "Sulking";

        public RebelliousAction CurrentAction => action;
        public override ConditionMask ActivityConditions => ConditionMask.Resting;

        protected override void OnInitialize()
        {
            crossArmsHash = string.IsNullOrEmpty(crossArmsBool) ? 0 : Animator.StringToHash(crossArmsBool);
            ignoreHash = string.IsNullOrEmpty(ignorePlayerBool) ? 0 : Animator.StringToHash(ignorePlayerBool);
        }

        public override float EvaluateUtility()
        {
            return Affinity != null && Affinity.IsRebellious ? utilityWhenRebellious : 0f;
        }

        public override void OnEnter()
        {
            BeginAction(Affinity.PickRebelliousAction());
        }

        public override void OnTick(float deltaTime)
        {
            if (action == RebelliousAction.IgnorePlayer)
            {
                Transform player = Brain.PlayerTransform;
                if (player != null)
                {
                    Brain.FaceDirection(transform.position - player.position, turnSpeed, deltaTime);
                }
            }

            if (Time.time >= actionEndTime)
            {
                BeginAction(Affinity.PickRebelliousAction());
            }
        }

        public override void OnExit()
        {
            SetFlags(false, false);
            Brain.StopMoving();
        }

        private void BeginAction(RebelliousAction next)
        {
            action = next;
            actionEndTime = Time.time + Affinity.GetNextRebelliousActionDelay();

            switch (next)
            {
                case RebelliousAction.WalkAway:
                    SetFlags(false, false);
                    if (!TryWalkAway())
                    {
                        BeginStanding(RebelliousAction.CrossArms);
                    }
                    break;

                case RebelliousAction.IgnorePlayer:
                    BeginStanding(RebelliousAction.IgnorePlayer);
                    break;

                default:
                    BeginStanding(RebelliousAction.CrossArms);
                    break;
            }
        }

        private void BeginStanding(RebelliousAction stance)
        {
            action = stance;
            Brain.StopMoving();
            SetFlags(stance == RebelliousAction.CrossArms, stance == RebelliousAction.IgnorePlayer);
        }

        private bool TryWalkAway()
        {
            Vector3 away;
            Transform player = Brain.PlayerTransform;

            if (player != null)
            {
                away = transform.position - player.position;
                away.y = 0f;
            }
            else
            {
                away = Vector3.zero;
            }

            if (away.sqrMagnitude < 0.01f)
            {
                Vector2 random = Random.insideUnitSphere;
                away = new Vector3(random.x, 0f, random.y);
                if (away.sqrMagnitude < 0.01f)
                {
                    away = Vector3.forward;
                }
            }

            Vector3 desired = transform.position + away.normalized * walkAwayDistance;
            return Brain.TrySamplePoint(desired, 3f, out Vector3 point) 
                && Brain.TryMoveTo(point, false, walkAwaySpeedMultiplier);
        }

        private void SetFlags(bool crossArms, bool ignorePlayer)
        {
            Animator animator = Brain.Animator;
            if (animator == null) return;

            if (crossArmsHash != 0)
            {
                animator.SetBool(crossArmsHash, crossArms);
            }
            if (ignoreHash != 0)
            {
                animator.SetBool(ignoreHash, ignorePlayer);
            }
        }
    }
}