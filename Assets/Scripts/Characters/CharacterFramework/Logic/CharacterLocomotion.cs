using System;
using UnityEngine;
using UnityEngine.AI;

namespace Viva.CharacterFramework
{
    public enum MovementState
    {
        Walk,
        Run,
    }

    [DisallowMultipleComponent]
    public sealed class CharacterLocomotion : MonoBehaviour
    {
        [Header("Movement Switch Distances")]
        [SerializeField, Min(0.5f)] private float runStartDistance = 8f;
        [SerializeField, Min(0.5f)] private float walkReseumeDistance = 3f;

        [Header("Speed (m/s, before the MoveSpeed trait)")]
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.5f;
        [SerializeField, Min(0.1f)] private float runSpeed = 4f;

        [Header("Turning")]
        [SerializeField, Min(1f)] private float turnSpeed = 240f;
        [Tooltip("When the path faces this more degrees away from the facing direction, stand and turn first")]
        [SerializeField, Range(0f, 180f)] private float turnFirstAngle = 50f;

        [Header("Animator Bools (empty if unused)")]
        [SerializeField] private string runningBool = "Running";
        [Tooltip("Float for actual speed divided by walk speed (1 = walking pace)")]
        [SerializeField] private string speedFloat = "Speed";
        [SerializeField] private string playbackRateFloat = "PlaybackRate";

        [SerializeField] private CharacterBrain brain;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Animator animator;

        private int runningHash;
        private int speedHash;
        private int playbackRateHash;
        private MovementState movementType = MovementState.Walk;
        private bool hasDestination;
        private bool allowRunning = true;
        private float speedScale = 1f;
        private Vector3 destination;

        public MovementState MovementType => movementType;
        public bool IsRunning => movementType == MovementState.Run;
        public bool HasDestination => hasDestination;
        public Vector3 Destination => destination;
        public float RunStartDistance => runStartDistance;
        public float WalkResumeDistance => walkReseumeDistance;

        /// <summary>Raised when the gait changes. Used for footstep sounds or a different animation set</summary>
        public event Action<MovementState> MovementStateChanged;

        #region Lifecycles
        private void Awake()
        {
            if (TryGetComponent<CharacterBrain>(out CharacterBrain foundBrain))
            {
                brain = foundBrain;
            }
            else
            {
                Debug.LogError("[Character Locomotion] No CharacterBrain found.", this);
            }

            if (TryGetComponent<NavMeshAgent>(out NavMeshAgent foundAgent))
            {
                agent = foundAgent;
            }
            else
            {
                Debug.LogError("[Character Locomotion] No NavMeshAgent found.", this);
            }

            if (animator == null)
            {
                animator = GetComponent<Animator>();

                if (animator == null)
                {
                    animator = GetComponentInChildren<Animator>();
                }
            }

            runningHash = string.IsNullOrEmpty(runningBool) ? 0 : Animator.StringToHash(runningBool);
            speedHash = string.IsNullOrEmpty(speedFloat) ? 0 : Animator.StringToHash(speedFloat);
            playbackRateHash = string.IsNullOrEmpty(playbackRateFloat) ? 0 : Animator.StringToHash(playbackRateFloat);
        }

        private void Update()
        {
            if (hasDestination && agent != null && agent.enabled)
            {
                if (!agent.pathPending && !agent.hasPath)
                {
                    hasDestination = false;
                    SetMovementState(MovementState.Walk);
                }
                else
                {
                    UpdateMovementState(GetRemainingDistance());

                    bool turningFirst = TurnTwardPath();
                    agent.speed = turningFirst ? 0f : GetCurrentSpeed();
                }
            }

            UpdateAnimator();
        }

        private void UpdateAnimator()
        {
            if (animator == null) return;

            bool live = agent != null && agent.enabled && agent.isOnNavMesh;
            float ration = live && walkSpeed > 0f ? agent.velocity.magnitude / walkSpeed : 0f;

            bool moving = ration > 0.05f;
            float blend = moving ? Mathf.Max(1f, ration) : 0f;
            float rate = moving ? ration / blend : 1f;

            if (speedHash != 0)
            {
                animator.SetFloat(speedHash, blend);
            }
            if (playbackRateHash != 0)
            {
                animator.SetFloat(playbackRateHash, rate);
            }
        }
        #endregion

        #region Public API
        public bool MoveTo(Vector3 target, bool canRun = true, float scale = 1f)
        {
            if (brain == null || agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                return false;
            }

            allowRunning = canRun;
            speedScale = Mathf.Max(0.05f, scale);
            agent.isStopped = brain.IsAutonomyPaused;

            if (!agent.SetDestination(target)) return false;

            destination = target;
            hasDestination = true;

            UpdateMovementState(GetRemainingDistance());
            bool turningFirst = Quaternion.Angle(transform.rotation, Quaternion.LookRotation(GetHeading(), Vector3.up)) > turnFirstAngle;
            agent.speed = turningFirst ? 0f : GetCurrentSpeed();
            return true;
        }

        public void Stop()
        {
            hasDestination = false;
            if (agent != null && agent.enabled && agent.isOnNavMesh && agent.hasPath)
            {
                agent.ResetPath();
            }
            SetMovementState(MovementState.Walk);
        }

        public void SetDistances(float runStart, float walkResume)
        {
            runStartDistance = Mathf.Max(0.5f, runStart);
            walkReseumeDistance = Mathf.Clamp(walkResume, 0.1f, runStartDistance - 0.1f);
        }
        #endregion

        #region Internals
        private void UpdateMovementState(float remaining)
        {
            if (movementType == MovementState.Walk)
            {
                if (allowRunning && remaining > runStartDistance)
                {
                    SetMovementState(MovementState.Run);
                }
            }
            else if (!allowRunning || remaining <= walkReseumeDistance)
            {
                SetMovementState(MovementState.Walk);
            }
        }

        private float GetRemainingDistance()
        {
            if (agent.pathPending)
            {
                return Vector3.Distance(transform.position, destination);
            }

            float remaining = agent.remainingDistance;
            if (float.IsInfinity(remaining) || float.IsNaN(remaining))
            {
                return Vector3.Distance(transform.position, destination);
            }

            return remaining;
        }

        private bool TurnTwardPath()
        {
            Vector3 heading = GetHeading();
            if (heading.sqrMagnitude < 0.01f)
            {
                return false;
            }

            Quaternion target = Quaternion.LookRotation(heading, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
            return Quaternion.Angle(transform.rotation, target) > turnFirstAngle;
        }

        private Vector3 GetHeading()
        {
            Vector3 point = agent.hasPath ? agent.steeringTarget : destination;
            point.y = transform.position.y;
            return point - transform.position;
        }

        private float GetCurrentSpeed()
        {
            float baseSpeed = movementType == MovementState.Run ? runSpeed : walkSpeed;
            return baseSpeed * GetMoveSpeedStat() * speedScale;
        }

        private float GetMoveSpeedStat()
        {
            CharacterPersonality personality = brain.Personality;
            if (personality == null) return 1f;

            CharacterNeeds needs = brain.Needs;
            ConditionMask conditions = needs != null ? needs.ActiveConditions : ConditionMask.None;
            return personality.GetStatMultiplier(CharacterStat.MoveSpeed, conditions);
        }

        private void SetMovementState(MovementState next)
        {
            if (next == movementType) return;

            movementType = next;
            if (animator != null && runningHash != 0)
            {
                animator.SetBool(runningHash, movementType == MovementState.Run);
            }

            MovementStateChanged?.Invoke(movementType);
        }
        #endregion

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (walkReseumeDistance >= runStartDistance)
                walkReseumeDistance = Mathf.Max(0.1f, runStartDistance - 0.5f);
            if (runSpeed < walkSpeed)
                runSpeed = walkSpeed;
        }
#endif
    }
}