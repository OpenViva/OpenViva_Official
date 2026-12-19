using FIMSpace.FProceduralAnimation;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public class CharacterRagdollBridge : MonoBehaviour, IRagdollBlendControl, IBoneImpactSource
    {
        private const int MaxPendingImpacts = 8;
        private const int HandCount = 2;

        private struct PendingImpact
        {
            public HumanBodyBones bone;
            public Vector3 impulse;
        }

        [Header("Ragdoll Animator 2")]
        [SerializeField] private RagdollAnimator2 ragdollAnimator;
        [SerializeField] private bool useMuscleReduction = true;
        [SerializeField, Range(0.1f, 3f)] private float muscleResetDuration = 1f;
        [SerializeField, Range(0.1f, 3f)] private float muscleFallDuration = 0.75f;

        [Header("Impacts")]
        [SerializeField] private LayerMask impactLayers = -0;
        [SerializeField, Min(0f)] private float minReportedImpulse = 0.5f;

        private readonly Transform[] handTargets = new Transform[HandCount];
        private readonly float[] handWeights = new float[HandCount];
        private readonly PendingImpact[] pendingImpacts = new PendingImpact[MaxPendingImpacts];
        private readonly Dictionary<Transform, HumanBodyBones> boneLookup = new();

        private Action<RA2BoneCollisionHandler, Collision> collisionCallback;
        private CharacterAnimatorIKRelay ikRelay;
        private RagdollHandler.EAnimatingMode? appliedMode;
        private int pendingCount;
        private bool boneLookupBuilt;
        private bool collisionsSubscribed;
        private bool fullRagdoll;
        private bool suspended;
        private bool faulted;
        private bool warnedIKBone;

        // Public state
        public RagdollHandler Handler => ragdollAnimator != null ? ragdollAnimator.Settings : null;

        public bool IsAvailable
        {
            get
            {
                if (faulted || !isActiveAndEnabled) return false;

                return ragdollAnimator != null && ragdollAnimator.isActiveAndEnabled && ragdollAnimator.Settings != null;
            }
        }

        public bool IsFullRagdoll => fullRagdoll;
        public bool IsPhysicsSuspended => suspended && !fullRagdoll;

        public event Action<HumanBodyBones, Vector3> BoneImpacted;

        #region Lifecycle 
        private void Reset()
        {
            if (TryGetComponent(out RagdollAnimator2 foundRagdollAnimator))
            {
                ragdollAnimator = foundRagdollAnimator;
            }
            else
            {
                ragdollAnimator = GetComponentInChildren<RagdollAnimator2>(true);
            }
        }

        private void Awake()
        {
            if (ragdollAnimator == null)
            {
                if (TryGetComponent(out RagdollAnimator2 foundRagdollAnimator))
                {
                    ragdollAnimator = foundRagdollAnimator;
                }
                else
                {
                    ragdollAnimator = GetComponentInChildren<RagdollAnimator2>(true);
                }
            }

            if (ragdollAnimator == null)
            {
                Debug.LogError("[Char Ragdoll Bridge] No RagdollAnimator 2 found on this character!");
            }

            collisionCallback = OnDummyBoneCollision;
            EnsureIKRelay();
        }

        private void Update()
        {
            if (!collisionsSubscribed)
            {
                TrySubscribeCollisions();
            }
            ProcessPendingImpacts();
        }

        private void OnEnable()
        {
            faulted = false;
            fullRagdoll = false;
            suspended = false;
            appliedMode = null;
            pendingCount = 0;
            ClearHandTargets();

            EnsureIKRelay();
            if (ikRelay != null)
            {
                ikRelay.IKPass += OnAnimatorIKPass;
            }
        }

        private void OnDisable()
        {
            if (ikRelay != null)
            {
                ikRelay.IKPass -= OnAnimatorIKPass;
            }
            ClearHandTargets();

            UnsubscribeCollisions();
            pendingCount = 0;
        }
        #endregion

        #region IRagdollBlendControl: Model
        public void SetFullRagdoll(bool active)
        {
            if (fullRagdoll == active) return;

            fullRagdoll = active;
            ApplyDesiredMode(muscleResetDuration);
        }

        public void SetPhysicsSuspended(bool value)
        {
            if (suspended == value) return;

            suspended = value;
            ApplyDesiredMode(muscleResetDuration);
        }

        public void RecoverToKeyframes(float duration)
        {
            ClearIKTargets();

            if (fullRagdoll || !IsAvailable) return;

            try
            {
                Handler.User_ResetOverrideBlends();

                if (useMuscleReduction)
                {
                    RagdollHandlerUtilities.User_FadeMusclesPower(ragdollAnimator, 1f, Mathf.Max(0.05f, duration), 0f);
                    // TODO: Handle different parts of the body Muscle's power fade differently if needed
                }
            }
            catch (Exception ex)
            {
                Fault(ex);
            }
        }

        private void ApplyDesiredMode(float fadeSeconds)
        {
            if (!IsAvailable) return;

            RagdollHandler.EAnimatingMode desired = fullRagdoll
                ? RagdollHandler.EAnimatingMode.Falling
                : (suspended ? RagdollHandler.EAnimatingMode.Off :
                RagdollHandler.EAnimatingMode.Standing);

            if (appliedMode.HasValue && appliedMode.Value == desired)
            {
                return;
            }

            bool wasSetBefore = appliedMode.HasValue;

            try
            {
                RagdollHandlerUtilities.User_SwitchFallState(ragdollAnimator, desired);

                if (useMuscleReduction)
                {
                    if (desired == RagdollHandler.EAnimatingMode.Falling)
                    {
                        RagdollHandlerUtilities.User_FadeMusclesPower(ragdollAnimator, 0f, muscleFallDuration, 0f);
                    }
                    else if (desired == RagdollHandler.EAnimatingMode.Standing && wasSetBefore)
                    {
                        RagdollHandlerUtilities.User_FadeMusclesPower(ragdollAnimator, 1f, Mathf.Max(0.05f, fadeSeconds), 0f);
                    }
                }

                appliedMode = desired;
            }
            catch (Exception ex)
            {
                Fault(ex);
            }
        }

        private void Fault(Exception exception)
        {
            faulted = true;
            Debug.LogError("[Char Ragdoll Bridge] A RagdollAnimator 2 call failed. The bridge reposrts itself unavailable until it is re-enabled!"
                + exception, this);
        }
        #endregion

        #region IRagdollBlendControl: Hand IK
        public void SetIKTarget(HumanBodyBones bone, Transform target, float weight)
        {
            int index = HandIndex(bone);
            if (index < 0)
            {
                if (!warnedIKBone)
                {
                    warnedIKBone = true;
                    Debug.LogWarning("[Char Ragdoll Bridge] Animator IK only supports either left or right hand!", this);
                }
                return;
            }

            if (target == null || weight <= 0f)
            {
                handTargets[index] = null;
                handWeights[index] = 0f;
                return;
            }

            handTargets[index] = target;
            handWeights[index] = Mathf.Clamp01(weight);
        }

        public void ClearIKTargets()
        {
            ClearHandTargets();
        }

        private void ClearHandTargets()
        {
            for (int i = 0; i < HandCount; i++)
            {
                handTargets[i] = null;
                handWeights[i] = 0f;
            }
        }

        private static int HandIndex(HumanBodyBones bone)
        {
            if (bone == HumanBodyBones.LeftHand) return 0;
            if (bone == HumanBodyBones.RightHand) return 1;
            return -1;
        }

        private void OnAnimatorIKPass(int layerIndex)
        {
            Animator animator = ragdollAnimator != null ? ragdollAnimator.Mecanim : null;
            if (animator == null) return;

            for (int i = 0; i < HandCount; i++)
            {
                AvatarIKGoal goal = i == 0 ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
                Transform target = handTargets[i];
                float weight = target != null ? handWeights[i] : 0f;

                animator.SetIKPositionWeight(goal, weight);
                animator.SetIKRotationWeight(goal, 0f);

                if (weight > 0f)
                {
                    animator.SetIKPosition(goal, target.position);
                }
            }
        }

        private void EnsureIKRelay()
        {
            if (ikRelay != null) return;

            Animator animator = ragdollAnimator != null ? ragdollAnimator.Mecanim : null;
            if (animator == null)
            {
                Debug.LogWarning("[Char Ragdoll Bridge] No Animator found, hand IK is disabled!", this);
                return;
            }

            ikRelay = animator.GetComponent<CharacterAnimatorIKRelay>();
            if (ikRelay == null)
            {
                ikRelay = animator.gameObject.AddComponent<CharacterAnimatorIKRelay>();
            }
        }
        #endregion

        #region Bone Lookup and Touch Helpers
        public bool IsOwnPhysicalTransform(Transform candidate)
        {
            return candidate != null && Handler != null && Handler.ContainsPhysicalBoneTransform(candidate);
        }

        public bool TryResolvePhysicalBone(Transform physicalBone, out HumanBodyBones bone)
        {
            bone = HumanBodyBones.Head;
            if (!IsAvailable || physicalBone == null) return false;

            EnsureBoneLookup();

            Transform source = RagdollHandlerUtilities.User_GetSourceBoneByPhysicalBone(ragdollAnimator, physicalBone);
            return source != null && boneLookup.TryGetValue(source, out bone);
        }

        public Collider GetNearestPhysicalCollider(Vector3 worldPoint)
        {
            if (!IsAvailable) return null;
            return RagdollHandlerUtilities.User_GetNearestRagdollColliderToPosition(ragdollAnimator, worldPoint);
        }

        private void EnsureBoneLookup()
        {
            if (boneLookupBuilt || ragdollAnimator == null) return;

            Animator animator = ragdollAnimator.Mecanim;
            if (animator == null) return;

            boneLookupBuilt = true;
            boneLookup.Clear();

            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                Transform boneTransform = animator.GetBoneTransform((HumanBodyBones)i);
                if (boneTransform != null && !boneLookup.ContainsKey(boneTransform))
                {
                    boneLookup.Add(boneTransform, (HumanBodyBones)i);
                }
            }
        }
        #endregion

        #region Impacts
        private void TrySubscribeCollisions()
        {
            RagdollHandler handler = Handler;
            if (handler == null || !handler.WasInitialized) return;

            handler.AddToDummyBoneCollisionEnterActions(collisionCallback);
            collisionsSubscribed = true;
        }

        private void UnsubscribeCollisions()
        {
            if (!collisionsSubscribed) return;

            collisionsSubscribed = false;
            if (ragdollAnimator == null) return;

            RagdollHandler handler = Handler;
            if (handler != null)
            {
                handler.RemoveFromDummyBoneCollisionEnterActions(collisionCallback);
            }
        }

        private void OnDummyBoneCollision(RA2BoneCollisionHandler hitted, Collision collision)
        {
            if (collision == null || collision.contactCount == 0 || !IsAvailable)
            {
                return;
            }
            if (((1 << collision.gameObject.layer) & impactLayers.value) == 0)
            {
                return;
            }
            if (IsOwnPhysicalTransform(collision.collider.transform)) return;
            if (pendingCount >= MaxPendingImpacts) return;

            Collider ownCollider = collision.GetContact(0).thisCollider;
            if (!TryResolvePhysicalBone(ownCollider.transform, out HumanBodyBones bone))
            {
                return;
            }

            pendingImpacts[pendingCount++] = new PendingImpact { bone = bone, impulse = collision.impulse };
        }

        private void ProcessPendingImpacts()
        {
            for (int i = 0; i < pendingCount; i++)
            {
                ReportBoneImpact(pendingImpacts[i].bone, pendingImpacts[i].impulse);
            }
            pendingCount = 0;
        }

        public void ReportBoneImpact(HumanBodyBones bone, Vector3 impulse)
        {
            if (impulse.sqrMagnitude < minReportedImpulse * minReportedImpulse)
            {
                return;   
            }

            BoneImpacted?.Invoke(bone, impulse);
        }
        #endregion

        [ContextMenu("Test/Full Ragdoll ON")]
        private void TestRagdollOn() => SetFullRagdoll(true);

        [ContextMenu("Test/Full Ragdoll OFF (stand up)")]
        private void TestRagdollOff() => SetFullRagdoll(false);

        [ContextMenu("Test/Suspend Physics (sleep)")]
        private void TestSuspend() => SetPhysicsSuspended(true);

        [ContextMenu("Test/Resume Physics")]
        private void TestResume() => SetPhysicsSuspended(false);

        [ContextMenu("Test/Report hard hit on the head")]
        private void TestHardHit() => ReportBoneImpact(HumanBodyBones.Head, transform.forward * 20f);
    }
}