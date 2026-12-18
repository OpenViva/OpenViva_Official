using System;
using Unity.VisualScripting;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public class HeadpatController : MonoBehaviour
    {
        public enum State
        {
            Idle,
            Snapping,
            Holding,
            Releasing,
        }

        public enum ReleaseReason
        {
            Lost,
            SourceLost,
            Interrupted,
            Refused,
            Rough,
            Disabled,
            NeckStrain,
        }

        [Header("References")]
        [SerializeField] private CharacterBrain brain;
        [SerializeField] private Transform headBone;
        [SerializeField] private SphereCollider headSphere;
        [SerializeField] private Vector3 headCenterOffset = Vector3.zero;
        [SerializeField, Min(0.01f)] private float fallbackHeadRadius = 0.11f;
        [SerializeField] private MonoBehaviour handSource;
        [SerializeField] private bool logStates = false;
        public Vector3 HeadCenterOffset { set => headCenterOffset = value; }
        public float FallbackHeadRadius { set => fallbackHeadRadius = Mathf.Max(0.01f, value); }
        [SerializeField] private InteractionSource source = InteractionSource.DesktopMouse;

        [Header("Capture")]
        [SerializeField, Range(-1f, 1f)] private float captureTopDot = 0.3f;

        [Header("Cooldowns")]
        [SerializeField, Min(0f)] private float reattemptCooldown = 0.6f;
        [SerializeField, Min(0f)] private float roughCooldown = 1.5f;

        [Header("Snap Blending")]
        [SerializeField, Min(0.01f)] private float snapBlendInSeconds = 0.8f;
        [SerializeField, Min(0.01f)] private float snapBlendOutSeconds = 0.4f;
        [SerializeField, Min(0f)] private float surfaceSkin = 0.01f;
        [SerializeField] private Vector3 palmRotationOffset = new Vector3(0f, 8f, -90f);

        [Header("Strokes")]
        [SerializeField, Min(0f)] private float softSpeed = 0.2f;
        [SerializeField, Min(0f)] private float roughSpeed = 1.8f;
        [SerializeField, Min(0.05f)] private float roughToleranceSeconds = 0.5f;
        [SerializeField, Min(0.1f)] private float gentleSecondsToAccept = 1f;

        [Header("Neck Strain")]
        [SerializeField, Min(0f)] private float neckStrainThreshold = 0.18f;
        [SerializeField, Min(0.05f)] private float neckStrainToleranceSeconds = 0.9f;

        [Header("Mood")]
        [SerializeField, Min(0f)] private float gentleMoodGainPerSec = 8f;
        [SerializeField, Min(0f)] private float roughtMoodLossPerSec = 25f;
        [SerializeField, Min(0f)] private float stillMoodLossPerSec = 8f;
        [SerializeField, Min(0f)] private float stillMoodGraceSeconds = 1.2f;

        [Header("Head Look")]
        [SerializeField, Range(0f, 1f)] private float lookWeight = 1f;
        [SerializeField, Min(0.01f)] private float lookSmoothingSeconds = 2f;
        [SerializeField, Range(0f, 89f)] private float lookDeadzoneDeg = 45f;
        [SerializeField, Range(0f, 90f)] private float lookRegionForwardDeg = 40f;
        [SerializeField, Min(0f)] private float lookGain = 200f;
        [SerializeField, Min(0f)] private float lookMaxAngleDeg = 30f;
        [SerializeField, Min(0f)] private float chestShare = 0.4f;
        [SerializeField, Min(0f)] private float neckShare = 0.6f;
        [SerializeField, Min(0f)] private float chestTurnDegPerSec = 1800f;
        [SerializeField, Min(0f)] private float neckTurnDegPerSec = 2700f;
        [SerializeField, Min(0f)] private float headTurnDegPerSec = 3000f;


        private IHeadpatHand hand;
        private bool ready;
        private State state = State.Idle;
        private ReleaseReason releaseReason;
        private float blend;
        private float gentleness;
        private float gentleTotal;
        private float roughTimer;
        private float softCooldown = 1f;
        private float cooldownUntil;
        private Vector3 surfaceDirection = Vector3.up;
        private Vector3 surfacePoint;
        private Transform instigator;
        private HandSide handSide = HandSide.None;
        private Transform resolvedNeck;
        private Transform resolvedChest;
        private Vector3 smoothedHand;
        private float stillTime;
        private float neckStrainTimer;

        public event Action BeganPat;
        public event Action AcceptedPat;
        public event Action RoughPat;
        public event Action<ReleaseReason> EndedPat;

        public State CurrentState => state;
        public bool IsPatting => state != State.Idle;
        public float Blend => blend;
        public float Gentleness => gentleness;
        public float Roughness01 => Mathf.Clamp01(roughTimer / roughToleranceSeconds);
        public Vector3 SurfacePoint => surfacePoint;

        public CharacterMood Mood => brain != null ? brain.Mood : null;

        public Transform HeadBone { set => headBone = value; }
        public MonoBehaviour HandSource { set => handSource = value; }

        #region Lifecycle
        private void Awake()
        {
            if (brain == null)
            {
                brain = GetComponent<CharacterBrain>();
            }
            hand = handSource as IHeadpatHand;

            if (brain == null)
            {
                Debug.LogError("[Headpat Controller] No CharacterBrain found!", this);
            }
            if (headBone == null)
            {
                Debug.LogError("[Headpat Controller] Head bone is not assigned!", this);
            }
            if (hand == null)
            {
                Debug.LogError("[Headpat Controller] Hand Source must implement IHeadPatHand!", this);
            }

            EnsureHeadSphere();
            ResolveLookBones();

            ready = brain != null && headBone != null && hand != null;
        }

        private void OnDisable()
        {
            if (state == State.Idle) return;

            if (brain != null)
            {
                InteractionContext end = InteractionContext.Physical(
                    InteractionType.HeadPat, InteractionPhase.End, source, instigator, 
                    HumanBodyBones.Head, surfacePoint, Vector3.zero, 0f, 0f, handSide);

                brain.Interact(in end);
            }

            if (hand != null)
            {
                hand.ReleaseSnapPose();
            }
            state = State.Idle;
            blend = 0f;
        }

        private void OnValidate()
        {
            if (roughSpeed < softSpeed)
            {
                roughSpeed = softSpeed;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (headBone == null && headSphere == null)
            {
                return;
            }

            GetHead(out Vector3 center, out float radius);
            Gizmos.color = new Color(1f, 0.5f, 0.8f, 0.5f);
            Gizmos.DrawWireSphere(center, radius);

            if (state != State.Idle)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawSphere(surfacePoint, 0.01f);
            }
        }

        private void Update()
        {
            if (!ready) return;

            float deltaTime = Time.deltaTime;
            IHeadpatHand currHand = hand;

            if (state == State.Idle)
            {
                if (currHand != null && currHand.IsPresent && Time.time >= cooldownUntil)
                {
                    TryBegin(currHand);
                }
                return;
            }

            if (state != State.Releasing)
            {
                TrackActive(currHand, deltaTime);
            }

            AdvanceBlend(deltaTime);

            if (state != State.Idle)
            {
                ApplySnap(currHand);
            }
        }

        private void LateUpdate()
        {
            if (!ready || state == State.Idle || lookWeight <= 0 || blend <= 0)
            {
                return;
            }
            IHeadpatHand h = hand;
            if (h == null) return;

            float deltaTime = Time.deltaTime;
            float alpha = Mathf.Clamp01(deltaTime / lookSmoothingSeconds);
            smoothedHand = Vector3.Lerp(smoothedHand, h.Position, alpha);
            ApplyLook(smoothedHand, deltaTime);
        }
        #endregion

        #region States
        private void TryBegin(IHeadpatHand currHand)
        {
            GetHead(out Vector3 center, out float radius);

            Vector3 fromCenter = currHand.Position - center;
            float distance = fromCenter.magnitude;
            if (distance < 1e-4f) return;
            if (distance - radius < currHand.SnapDistance) return;

            Vector3 direction = fromCenter / distance;
            if (Vector3.Dot(direction, headBone.up) < captureTopDot) return;

            instigator = currHand.Owner;
            handSide = currHand.Side;
            surfaceDirection = direction;
            surfacePoint = center + direction * (radius + surfaceSkin);

            InteractionResult result = Send(InteractionType.HeadPat, InteractionPhase.Begin, 1f, 0f, currHand.Position, currHand.Velocity);
            if (result != InteractionResult.Accepted)
            {
                cooldownUntil = Time.time + reattemptCooldown;
                return;
            }

            state = State.Snapping;
            blend = 0f;
            smoothedHand = currHand.Position;
            gentleness = 0f;
            gentleTotal = 0f;
            roughTimer = 0f;
            softCooldown = 1f;
            stillTime = 0f;
            neckStrainTimer = 0f;
            if (logStates)
            {
                Debug.Log($"[HeadPat] snapped ({handSide}), distance to head {distance - radius:F3} m", this);
            }
            BeganPat?.Invoke();
        }

        private void TrackActive(IHeadpatHand currHand, float deltaTime)
        {
            if (currHand == null || !currHand.IsPresent)
            {
                BeginRelease(ReleaseReason.SourceLost);
                return;
            }

            GetHead(out Vector3 center, out float radius);
            Vector3 fromCenter = currHand.Position - center;
            float distance = fromCenter.magnitude;
            Vector3 direction = distance > 1e-4f ? fromCenter / distance : surfaceDirection;

            if (distance - radius > currHand.ReleaseDistance)
            {
                BeginRelease(ReleaseReason.Lost);
                return;
            }

            surfaceDirection = direction;
            surfacePoint = center + direction * (radius + surfaceSkin);

            bool overbent = blend >= 0.8f && SidewaysPull() > neckStrainThreshold;
            if (overbent)
            {
                neckStrainTimer += deltaTime;
                CharacterMood m = Mood;
                if (m != null)
                {
                    m.AddPerSecond(-roughtMoodLossPerSec, deltaTime);
                }
                if (neckStrainTimer >= neckStrainToleranceSeconds)
                {
                    BeginRelease(ReleaseReason.NeckStrain);
                    return;
                }
            }
            else
            {
                neckStrainTimer = Mathf.Max(0f, neckStrainTimer - deltaTime * 2f);
                UpdateStrokes(currHand.Velocity, deltaTime);
            }

            if (roughTimer >= roughToleranceSeconds)
            {
                BeginRelease(ReleaseReason.Rough);
                return;
            }

            InteractionResult result = Send(
                InteractionType.HeadPat, InteractionPhase.Sustain,
                Mathf.Lerp(0.2f, 1f, gentleness), deltaTime, currHand.Position, currHand.Velocity);

            if (result == InteractionResult.Rejected)
            {
                BeginRelease(ReleaseReason.Interrupted);
            }
            else if (result == InteractionResult.Refused)
            {
                BeginRelease(ReleaseReason.Refused);
            }
        }

        private void UpdateStrokes(Vector3 handVelocity, float deltaTime)
        {
            Vector3 horizontal = handVelocity;
            horizontal.y = 0f;
            float speed = horizontal.magnitude * blend;

            CharacterMood m = Mood;
            if (m != null)
            {
                ApplyMoodStroke(speed, deltaTime, m);
            }

            if (speed >= roughSpeed)
            {
                roughTimer += deltaTime;
                softCooldown = 0f;
                gentleness = Mathf.Max(0f, gentleness - deltaTime * 4f);
            }
            else if (speed >= softSpeed)
            {
                roughTimer = Mathf.Max(0f, roughTimer - deltaTime);
                softCooldown = 0f;
                gentleness = Mathf.Min(gentleness + deltaTime * 2f, 1.1f);

                if (gentleness >= 1f)
                {
                    gentleTotal += deltaTime;
                    if (gentleTotal > gentleSecondsToAccept)
                    {
                        gentleTotal = 0f;
                        AcceptedPat?.Invoke();
                    }
                }
            }
            else
            {
                roughTimer = Mathf.Max(0f, roughTimer - deltaTime);
                softCooldown = Mathf.Min(1f, softCooldown + deltaTime);
                gentleness = Mathf.Max(0f, gentleness - deltaTime * 4f * softCooldown);
            }

            if (gentleness <= 0f)
            {
                gentleTotal = 0f;
            }
        }

        private void AdvanceBlend(float deltaTime)
        {
            bool releasing = state == State.Releasing;
            float target = releasing ? 0f : 1f;
            float duration = releasing ? snapBlendOutSeconds : snapBlendInSeconds;
            blend = Mathf.MoveTowards(blend, target, deltaTime / duration);

            if (!releasing && state == State.Snapping && blend >= 1f)
            {
                state = State.Holding;
            }

            if (releasing && blend <= 0f)
            {
                Finish();
            }
        }

        private void ApplySnap(IHeadpatHand currHand)
        {
            if (currHand == null) return;

            float eased = Mathf.SmoothStep(0f, 1f, blend);
            Vector3 position = Vector3.Lerp(currHand.Position, surfacePoint, eased);
            Quaternion palm = SafeLook(surfaceDirection) * Quaternion.Euler(palmRotationOffset);
            Quaternion rotation = Quaternion.Slerp(currHand.Rotation, palm, eased);

            currHand.ApplySnapPose(position, rotation, eased);
        }

        private void BeginRelease(ReleaseReason reason)
        {
            if (state == State.Idle || state == State.Releasing) return;

            state = State.Releasing;
            releaseReason = reason;
            cooldownUntil = Time.time + (reason == ReleaseReason.Rough ? roughCooldown : reattemptCooldown);

            Send(InteractionType.HeadPat, InteractionPhase.End, 0f, 0f, surfacePoint, Vector3.zero);

            if (reason == ReleaseReason.Rough)
            {
                RoughPat?.Invoke();
                Send(InteractionType.Poke, InteractionPhase.Instant, 1f, 0f, surfacePoint, Vector3.zero);
            }
        }

        private void Finish()
        {
            ReleaseReason reason = releaseReason;

            state = State.Idle;
            blend = 0f;
            gentleness = 0f;
            gentleTotal = 0f;
            roughTimer = 0f;

            if (hand != null)
            {
                hand.ReleaseSnapPose();
            }
            if (logStates)
            {
                Debug.Log($"[Headpat] ended: {reason}", this);
            }
            EndedPat?.Invoke(reason);
        }

        /// <summary>
        /// End the current headpat immediately.
        /// </summary>
        public void Cancel()
        {
            BeginRelease(ReleaseReason.Interrupted);
        }
        #endregion

        #region Helpers
        private InteractionResult Send(InteractionType type, InteractionPhase phase, float intensity, float deltaTime, Vector3 point, Vector3 velocity)
        {
            if (brain == null)
            {
                return InteractionResult.Rejected;
            }

            InteractionContext context = InteractionContext.Physical(
                type, phase, source, instigator, HumanBodyBones.Head, point, velocity, 
                intensity, deltaTime, handSide);

            InteractionHub hub = InteractionHub.Instance;
            if (phase == InteractionPhase.End || hub == null)
            {
                return brain.Interact(in context);
            }

            return hub.Submit(brain, in context);
        }

        private void GetHead(out Vector3 center, out float radius)
        {
            if (headSphere != null)
            {
                Transform transform = headSphere.transform;
                center = transform.TransformPoint(headSphere.center);
                radius = headSphere.radius * MaxScale(transform);
            }
            else
            {
                center = headBone.TransformPoint(headCenterOffset);
                radius = fallbackHeadRadius * MaxScale(headBone);
            }
        }

        private Quaternion SafeLook(Vector3 forward)
        {
            Vector3 up = headBone.up;
            if (Mathf.Abs(Vector3.Dot(forward, up)) > 0.98f)
            {
                up = headBone.right;
            }
            return Quaternion.LookRotation(forward, up);
        }

        private static float MaxScale(Transform transform)
        {
            Vector3 scale = transform.lossyScale;
            return Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
        }

        private void EnsureHeadSphere()
        {
            if (headSphere != null || headBone == null) return;

            SphereCollider sphereCollider = headBone.GetComponent<SphereCollider>();
            if (sphereCollider == null)
            {
                sphereCollider = headBone.gameObject.AddComponent<SphereCollider>();
                sphereCollider.center = headCenterOffset;
                sphereCollider.radius = fallbackHeadRadius;
                sphereCollider.isTrigger = true;
                Debug.Log($"[Headpat Controller] No Sphere Collider on {headBone.name}; added a trigger collider with radius {fallbackHeadRadius:F3}", this);
            }

            headSphere = sphereCollider;
        }

        private float SidewaysPull()
        {
            Vector3 offset = smoothedHand - headBone.position;
            return Vector3.ProjectOnPlane(offset, transform.up).magnitude;
        }

        private void ApplyMoodStroke(float speed, float deltaTime, CharacterMood mood)
        {
            if (speed >= roughSpeed)
            {
                stillTime = 0f;
                mood.AddPerSecond(-roughtMoodLossPerSec, deltaTime);
            }
            else if (speed >= softSpeed)
            {
                stillTime = 0f;
                mood.AddPerSecond(gentleMoodGainPerSec, deltaTime);
            }
            else
            {
                stillTime += deltaTime;
                if (stillTime > stillMoodGraceSeconds)
                {
                    mood.AddPerSecond(-stillMoodLossPerSec, deltaTime);
                }
            }
        }

        private void ApplyLook(Vector3 handPos, float deltaTime)
        {
            GetHead(out Vector3 center, out _);
            Vector3 fromCenter = handPos - center;
            float distance = fromCenter.magnitude;
            if (distance < 1e-4f) return;

            Vector3 regionAxis = LookRegionAxis();
            Vector3 direction = fromCenter / distance;
            float excessDeg = Mathf.Max(0f, Vector3.Angle(regionAxis, direction) - lookDeadzoneDeg);
            if (excessDeg <= 0.001f) return;

            Vector3 effectiveDir = Vector3.RotateTowards(regionAxis, direction, excessDeg * Mathf.Deg2Rad, 0f);
            Vector3 localTarget = headBone.InverseTransformPoint(center + effectiveDir * distance) * blend;

            float pitch = Mathf.Clamp(localTarget.z * lookGain, -lookMaxAngleDeg, lookMaxAngleDeg);
            float yaw = Mathf.Clamp(localTarget.x * -lookGain, -lookMaxAngleDeg, lookMaxAngleDeg);

            float reoughness = Roughness01;
            float spineWeight = lookWeight * blend * (0.1f + reoughness * 0.3f);
            float neckWeight = lookWeight * blend * (0.5f + reoughness * 0.5f);

            if (resolvedChest != null)
            {
                Quaternion target = resolvedChest.rotation * Quaternion.Euler(pitch * chestShare, yaw * chestShare, 0f);
                resolvedChest.rotation = TurnToward(resolvedChest.rotation, target, spineWeight, chestTurnDegPerSec * deltaTime);
            }

            if (resolvedNeck != null)
            {
                Quaternion target = resolvedNeck.rotation * Quaternion.Euler(pitch * neckShare, -yaw * neckShare, 0f);
                resolvedNeck.rotation = TurnToward(resolvedNeck.rotation, target, neckWeight, neckTurnDegPerSec * deltaTime);
            }

            Quaternion headTarget = Quaternion.FromToRotation(regionAxis, effectiveDir) * headBone.rotation;
            headBone.rotation = TurnToward(headBone.rotation, headTarget, neckWeight, headTurnDegPerSec * deltaTime);
        }

        private static Quaternion TurnToward(Quaternion current, Quaternion target, float weight, float maxDegrees)
        {
            Quaternion goal = Quaternion.LerpUnclamped(current, target, weight);
            return Quaternion.RotateTowards(current, goal, maxDegrees);
        }

        private Vector3 LookRegionAxis()
        {
            return Vector3.RotateTowards(headBone.up, headBone.forward, lookRegionForwardDeg * Mathf.Deg2Rad, 0f).normalized;
        }

        private void ResolveLookBones()
        {
            resolvedNeck = null;
            resolvedChest = null;
            if (headBone == null) return;

            Animator anim = brain.Animator;
            if (anim != null && anim.isHuman)
            {
                resolvedNeck = Usable(anim.GetBoneTransform(HumanBodyBones.Neck));
                resolvedChest = Usable(anim.GetBoneTransform(HumanBodyBones.UpperChest));
                if (resolvedChest == null)
                {
                    resolvedChest = Usable(anim.GetBoneTransform(HumanBodyBones.Chest));
                }
            }

            if (resolvedNeck == null)
            {
                resolvedNeck = FindAbove(headBone, "neck", 4);
            }
            if (resolvedNeck == null)
            {
                resolvedNeck = Usable(headBone.parent);
            }

            if (resolvedChest == null)
            {
                resolvedChest = FindAbove(resolvedNeck != null ? resolvedNeck : headBone, "chest", 4);
            }
            if (resolvedChest == null)
            {
                resolvedChest = FindAbove(resolvedNeck != null ? resolvedNeck : headBone, "spine", 4);
            }
            if (resolvedChest == null && resolvedNeck != null)
            {
                resolvedChest = Usable(resolvedNeck.parent);
            }

            if (resolvedNeck == null || resolvedChest == null)
            {
                Debug.LogWarning("[Headpat Controller] Neck or Chest not found on this model!", this);
            }
        }

        private Transform FindAbove(Transform from, string nameFragment, int maxDepth)
        {
            if (from == null) return null;
            Transform t = from.parent;
            for (int i = 0; i < maxDepth && t != null && t != transform; i++, t = t.parent)
            {
                if (t.name.ToLowerInvariant().Contains(nameFragment))
                {
                    return t;
                }
            }
            return null;
        }

        private Transform Usable(Transform t)
        {
            return t != null && t != transform ? t : null;
        }
        #endregion
    }
}