using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public class DesktopHugSequence : MonoBehaviour
    {
        public enum HugState
        {
            Idle,
            Holding,
        }

        [Header("References")]
        [SerializeField] private Transform characterRoot;
        [SerializeField] private Animator animator;
        [SerializeField] private NavMeshAgent agent;

        [Header("Placement")]
        [SerializeField, Min(0.2f)] private float hugDistance = 0.65f;

        [Header("Animation")]
        [SerializeField] private string hugStartTrigger = "HugStart";
        [SerializeField] private string hugEndTrigger = "HugEnd";

        [Header("Exit")]
        [SerializeField] private InputActionReference exitAction;
        [SerializeField] private string fallbackExitActionName = "Pause";
        private InputAction resolvedExit;
        private bool resolvedExitLooked;
        [SerializeField] private bool allowEscToExit = true;
        [SerializeField, Min(0f)] private float exitInputDelay = 0.5f;

        private HugState state = HugState.Idle;
        private Transform playerTransform;
        private Player player;
        private float sessionTime;
        private int hugStartHash;
        private int hugEndHash;
        private bool playerLocked;
        private bool agentWasStopped;

        public HugState State => state;
        public bool IsActive => state != HugState.Idle;

        public InputActionReference ExitAction { set => exitAction = value; }

        public event Action HugStarted;
        public event Action HugEnded;

        private void Awake()
        {
            if (characterRoot == null)
            {
                characterRoot = transform;
            }
            if (animator == null)
            {
                animator = GetComponent<Animator>();

                if (animator == null)
                {
                    animator = GetComponentInChildren<Animator>();
                }
            }
            if (agent == null)
            {
                agent = GetComponent<NavMeshAgent>();
            }

            hugStartHash = string.IsNullOrEmpty(hugStartTrigger) ? 0 : Animator.StringToHash(hugStartTrigger);
            hugEndHash = string.IsNullOrEmpty(hugEndTrigger) ? 0 : Animator.StringToHash(hugEndTrigger);
        }

        private void Start()
        {
            AssignInputs();
        }

        private void OnDisable()
        {
            if (IsActive)
            {
                Abort();
            }
        }

        private void Update()
        {
            if (state != HugState.Holding) return;

            sessionTime += Time.deltaTime;
        }

        #region Public Methods
        public bool TryBegin(Transform player)
        {
            if (state != HugState.Idle) return false;

            if (player == null)
            {
                Debug.LogWarning("[Hug] Cannot start without a player transform!", this);
                return false;
            }

            playerTransform = player;
            sessionTime = 0f;

            PlacePlayer(player);
            LockPlayer(player);
            playerLocked = true;

            StopCharacter();

            if (animator != null && hugStartHash != 0)
            {
                animator.SetTrigger(hugStartHash);
            }

            state = HugState.Holding;
            HugStarted?.Invoke();
            return true;
        }

        public void RequestExit()
        {
            End();
        }

        public void Abort()
        {
            End();
        }
        #endregion

        #region Helpers
        private void PlacePlayer(Transform player)
        {
            Vector3 forward = characterRoot.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            Vector3 position = characterRoot.position + forward * hugDistance;
            position.y = player.position.y;
            player.SetPositionAndRotation(position, Quaternion.LookRotation(-forward, Vector3.up));
        }

        private void StopCharacter()
        {
            agentWasStopped = false;
            if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
            {
                return;
            }

            agentWasStopped = agent.isStopped;
            agent.isStopped = true;
            agent.ResetPath();
        }

        private void RestoreCharacter()
        {
            if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
            {
                return;
            }

            agent.isStopped = agentWasStopped;
        }

        private void End()
        {
            if (state == HugState.Idle) return;

            if (animator != null && hugEndHash != 0)
            {
                animator.SetTrigger(hugEndHash);
            }

            RestoreCharacter();

            if (playerLocked)
            {
                UnlockPlayer(playerTransform);
                playerLocked = false;
            }

            playerTransform = null;
            state = HugState.Idle;
            HugEnded?.Invoke();
        }

        private void ExitPressed()
        {
            if (allowEscToExit && sessionTime >= exitInputDelay)
            {
                End();
            }
        }

        private void AssignInputs()
        {
            player.Controls.Viva.Pause.performed += ctx => ExitPressed();
        }
        #endregion

        #region Hooks
        protected virtual void LockPlayer(Transform player)
        {
            Globals.handleMovement = false;
        }

        protected virtual void UnlockPlayer(Transform player)
        {
            Globals.handleMovement = true;
        }
        #endregion
    }
}