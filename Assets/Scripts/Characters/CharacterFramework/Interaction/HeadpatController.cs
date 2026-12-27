using System;
using System.Collections.Generic;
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

        private const string ZoneName = "HeadpatZone";

        [Header("References")]
        [SerializeField] private CharacterBrain brain;
        [SerializeField] private Transform headBone;
        [SerializeField] private SphereCollider headSphere;
        [SerializeField] private Vector3 headCenterOffset = new(0f, -0.05f, 0f);
        [SerializeField, Min(0.01f)] private float fallbackHeadRadius = 0.11f;
        [SerializeField] private MonoBehaviour handSource;
        [SerializeField] private bool logStates = false;
        public Vector3 HeadCenterOffset { set => headCenterOffset = value; }
        public float FallbackHeadRadius { set => fallbackHeadRadius = Mathf.Max(0.01f, value); }
        [SerializeField] private MonoBehaviour[] handSources;
        [SerializeField] private InteractionSource source = InteractionSource.DesktopMouse;

        [Header("Activation")]
        [SerializeField, Min(0f)] private float contactMargin = 0.035f;
        [SerializeField, Min(0f)] private float minEntryHeight = 0.02f;
        [SerializeField, Min(0f)] private float movingSpeedSq = 0.01f;
        [SerializeField] private float movingAwayDot = 0.05f;

        [Header("Release")]
        [SerializeField, Min(0f)] private float minHoldSeconds = 0.12f;
        [SerializeField, Min(0f)] private float lateralExitToleranceSeconds = 0.10f;
        [SerializeField, Min(0f)] private float dropBelowHeight = 0.15f;

        [Header("KB Hand")]
        [SerializeField, Min(0f)] private float kbReleaseMargin = 0.18f;
        [SerializeField, Min(0f)] private float kbLiftReleaseHeight = 0.085f;
        [SerializeField, Min(0f)] private float kbLateralExitToleranceSeconds = 0.16f;
        [SerializeField, Min(0f)] private float kbMagnetismMargin = 0.045f;
        [SerializeField, Range(0, 1)] private float kbMagnetismStrength = 0.35f;
        [SerializeField, Range(-1, 1)] private float magnetismMinUpDot = 0.25f;
        [SerializeField, Range(-1, 1)] private float detectionMinUpDot = 0.25f;

        [Header("Cooldowns")]
        [SerializeField, Min(0f)] private float reattemptCooldown = 0.6f;
        [SerializeField, Min(0f)] private float endCooldown = 0.25f;
        [SerializeField, Min(0f)] private float roughCooldown = 1.5f;
        [SerializeField, Min(0f)] private float neckStrainCooldown = 1.2f;

        [Header("Snap Blending")]
        [SerializeField, Min(0.01f)] private float snapBlendInSeconds = 0.8f;
        [SerializeField, Min(0.01f)] private float snapBlendOutSeconds = 0.4f;
        [SerializeField, Min(0f)] private float surfaceSkin = 0.01f;
        [SerializeField] private Vector3 palmRotationOffset = new Vector3(0f, 8f, -90f);

        public enum PalmRollSource { CharacterForward, HandRight, HandUp, }

        [SerializeField] private PalmRollSource palmRollSource = PalmRollSource.CharacterForward;
        [SerializeField, Range(10f, 90f)] private float patCapDegrees = 45f;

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

        private readonly List<IHeadpatHand> hands = new();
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
        private float startTime;
        private float lateralExitTimer;
        private Quaternion snapStartRotation = Quaternion.identity;
        private bool snapStartCaptured;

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
        public MonoBehaviour[] HandSources { set => handSources = value; }

        #region Lifecycle
        private void Awake()
        {
            if (brain == null)
            {
                brain = GetComponent<CharacterBrain>();
            }

            hands.Clear();
            if (handSources != null)
            {
                foreach (MonoBehaviour m in handSources)
                {
                    if (m is IHeadpatHand candidate)
                    {
                        hands.Add(candidate);
                    }
                }
            }

            if (brain == null)
            {
                Debug.LogError("[Headpat Controller] No CharacterBrain found!", this);
            }
            if (headBone == null)
            {
                Debug.LogError("[Headpat Controller] Head bone is not assigned!", this);
            }
            if (hands.Count == 0)
            {
                Debug.LogError("[Headpat Controller] No headpat hands. Set hand sources to the left and right hands!", this);
            }

            EnsureHeadSphere();
            CreateHeadZone();
            ResolveLookBones();

            Collider[] own = GetComponentsInChildren<Collider>(true);
            foreach (IHeadpatHand h in hands)
            {
                h.IgnoreCollidersOf(own);
            }

            ready = brain != null && headBone != null && hands.Count > 0;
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
            Gizmos.color = new Color(1f, 0.5f, 0.8f, 0.2f);
            Gizmos.DrawWireSphere(center, radius + contactMargin);

            if (state != State.Idle)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawSphere(surfacePoint, 0.01f);
            }
        }

        public void OnZoneEnter(HeadpatPalm palm) => TryBegin(palm);
        public void OnZoneStay(HeadpatPalm palm) => TryBegin(palm);

        private void Update()
        {
            if (!ready || state == State.Idle) return;

            float deltaTime = Time.deltaTime;
            IHeadpatHand currHand = hand;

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
        private void TryBegin(HeadpatPalm palm)
        {
            if (!ready || state != State.Idle || palm == null)
            {
                return;
            }
            if (Time.time < cooldownUntil) return;

            IHeadpatHand h = palm.HandOwner;
            if (h == null || !h.IsPresent) return;

            Vector3 handPos = h.Position;
            GetHead(out Vector3 center, out float radius);

            Vector3 fromCenter = handPos - center;
            float distance = fromCenter.magnitude;
            if (distance < 1e-4f) return;

            Vector3 velocity = h.Velocity;
            if (velocity.sqrMagnitude > movingSpeedSq && Vector3.Dot(velocity, fromCenter) > movingAwayDot)
            {
                return;
            }

            float heightAbove = Vector3.Dot(handPos - headBone.position, headBone.up);
            if (heightAbove < minEntryHeight) return;

            if (SurfaceGap(handPos, center, radius, h.PalmRadius) > contactMargin)
            {
                return;
            }

            Vector3 direction = fromCenter / distance;
            instigator = h.Owner;
            handSide = h.Side;
            surfaceDirection = direction;
            surfacePoint = center + direction * (radius + surfaceSkin);

            InteractionResult result = Send(InteractionType.HeadPat, InteractionPhase.Begin, 1f, 0f, handPos, velocity);
            if (result != InteractionResult.Accepted)
            {
                if (logStates)
                {
                    Debug.Log($"[Headpat Controller] begin {result} ({handSide}). The brain refused or the hub refused a gate!", this);
                }

                cooldownUntil = Time.time + reattemptCooldown;
                return;
            }

            hand = h;
            state = State.Snapping;
            startTime = Time.time;
            blend = 0f;
            smoothedHand = handPos;
            gentleness = 0f;
            gentleTotal = 0f;
            roughTimer = 0f;
            softCooldown = 1f;
            stillTime = 0f;
            neckStrainTimer = 0f;
            lateralExitTimer = 0f;
            if (logStates)
            {
                Debug.Log($"[Headpat Controller] started ({handSide}), gap to head {SurfaceGap(handPos, center, radius, h.PalmRadius):F3} m", this);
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
            Vector3 handPos = currHand.Position;
            Vector3 fromCenter = handPos - center;
            Vector3 direction = fromCenter.sqrMagnitude > 1e-8f ? fromCenter.normalized : surfaceDirection;

            float distance = fromCenter.magnitude;
            Vector3 regionAxis = LookRegionAxis();
            if (distance < radius && Vector3.Dot(direction, regionAxis) < detectionMinUpDot)
            {
                Vector3 horizontal = Vector3.ProjectOnPlane(direction, regionAxis);
                if (horizontal.sqrMagnitude < 1e-4f) horizontal = transform.forward;
                float flat = Mathf.Sqrt(Mathf.Max(0f, 1f - detectionMinUpDot * detectionMinUpDot));
                direction = (horizontal.normalized * flat + regionAxis * detectionMinUpDot).normalized;
            }

            Vector3 capAxis = LookRegionAxis();
            float capRad = patCapDegrees * Mathf.Deg2Rad;
            if (Vector3.Dot(direction, capAxis) < Mathf.Cos(capRad))
            {
                direction = Vector3.RotateTowards(capAxis, direction, capRad, 0f).normalized;
            }

            surfaceDirection = direction;
            surfacePoint = center + direction * (radius + surfaceSkin);

            bool keyboard = currHand.IsKeyboardHand;
            float verticalOffset = Vector3.Dot(fromCenter, transform.up);
            float releaseMargin = keyboard ? Mathf.Max(contactMargin, kbReleaseMargin) : contactMargin;
            bool touching = SurfaceGap(handPos, center, radius, currHand.PalmRadius) <= releaseMargin;
            bool liftedAboveKB = keyboard && verticalOffset > radius + kbLiftReleaseHeight;
            bool pastMinHold = Time.time - startTime >= minHoldSeconds || blend >= 0.99f;

            if ((!touching || liftedAboveKB) && pastMinHold)
            {
                if (verticalOffset > radius * 0.5f)
                {
                    BeginRelease(ReleaseReason.Lost);
                    return;
                }

                lateralExitTimer += deltaTime;
                float tolerance = keyboard ? Mathf.Max(lateralExitToleranceSeconds, kbLateralExitToleranceSeconds) : lateralExitToleranceSeconds;
                if (lateralExitTimer >= tolerance)
                {
                    BeginRelease(ReleaseReason.Lost);
                    return;
                }
            }
            else
            {
                lateralExitTimer = 0f;
            }

            if (verticalOffset < -dropBelowHeight && blend >= 0.99f)
            {
                BeginRelease(ReleaseReason.Lost);
                return;
            }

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
                Mathf.Lerp(0.2f, 1f, gentleness), deltaTime, handPos, currHand.Velocity);

            if (result == InteractionResult.Rejected)
            {
                BeginRelease(ReleaseReason.Interrupted);
            }
            else if (result == InteractionResult.Refused)
            {
                BeginRelease(ReleaseReason.Refused);
            }
        }

        private static float SurfaceGap(Vector3 handPos, Vector3 center, float headRadius, float palmRadius)
        {
            return Vector3.Distance(handPos, center) - headRadius - palmRadius;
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

            if (!snapStartCaptured)
            {
                snapStartRotation = currHand.Rotation;
                snapStartCaptured = true;
            }

            float eased = Mathf.SmoothStep(0f, 1f, blend);
            float pull = eased * SnapPull(currHand);
            Vector3 position = Vector3.Lerp(currHand.Position, surfacePoint, pull);
            Quaternion palm = HandLook(surfaceDirection, currHand) * Quaternion.Euler(palmRotationOffset);
            Quaternion rotation = Quaternion.Slerp(snapStartRotation, palm, pull);

            currHand.ApplySnapPose(position, rotation, eased);
        }

        private void BeginRelease(ReleaseReason reason)
        {
            if (state == State.Idle || state == State.Releasing) return;

            state = State.Releasing;
            releaseReason = reason;
            cooldownUntil = Time.time + CooldownFor(reason);

            Send(InteractionType.HeadPat, InteractionPhase.End, 0f, 0f, surfacePoint, Vector3.zero);

            if (reason == ReleaseReason.Rough)
            {
                RoughPat?.Invoke();
                Send(InteractionType.Poke, InteractionPhase.Instant, 1f, 0f, surfacePoint, Vector3.zero);
            }
        }

        private float CooldownFor(ReleaseReason reason)
        {
            switch (reason)
            {
                case ReleaseReason.Rough: return roughCooldown;
                case ReleaseReason.NeckStrain: return neckStrainCooldown;
                case ReleaseReason.Refused: return reattemptCooldown;
                default: return endCooldown;
            }
        }

        private void Finish()
        {
            ReleaseReason reason = releaseReason;

            state = State.Idle;
            snapStartCaptured = false;
            blend = 0f;
            gentleness = 0f;
            gentleTotal = 0f;
            roughTimer = 0f;
            lateralExitTimer = 0f;

            if (hand != null)
            {
                hand.ReleaseSnapPose();
            }
            if (logStates)
            {
                Debug.Log($"[Headpat Controller] ended: {reason}", this);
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

        private float SnapPull(IHeadpatHand h)
        {
            if (!h.IsKeyboardHand) return 1f;

            GetHead(out Vector3 center, out float radius);
            Vector3 fromCenter = h.Position - center;
            float distance = fromCenter.magnitude;
            if (distance < radius) return 1f;
            if (distance < 1e-4f) return 0f;

            if (Vector3.Dot(fromCenter / distance, LookRegionAxis()) < magnetismMinUpDot)
            {
                return 0f;
            }

            return distance - radius <= kbMagnetismMargin ? kbMagnetismStrength : 0f;
        }

        private Quaternion HandLook(Vector3 forward, IHeadpatHand h)
        {
            Vector3 roll;
            switch (palmRollSource)
            {
                case PalmRollSource.HandRight: roll = h.Rotation * Vector3.right; break;
                case PalmRollSource.HandUp: roll = h.Rotation * Vector3.up; break;
                default: roll = transform.forward; break;
            }

            if (Mathf.Abs(Vector3.Dot(forward, roll)) > 0.98f)
            {
                roll = transform.right;
            }

            return Quaternion.LookRotation(forward, roll);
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

        private void CreateHeadZone()
        {
            if (headSphere == null) return;

            Transform parent = headSphere.transform;
            Transform zoneT = parent.Find(ZoneName);
            if (zoneT == null)
            {
                GameObject go = new GameObject(ZoneName);
                zoneT = go.transform;
                zoneT.SetParent(parent, false);
            }

            HeadpatZone zone = zoneT.GetComponent<HeadpatZone>();
            if (zone == null)
            {
                zone = zoneT.gameObject.AddComponent<HeadpatZone>();
            }

            SphereCollider collider = zoneT.GetComponent<SphereCollider>();
            if (collider == null)
            {
                collider = zoneT.gameObject.AddComponent<SphereCollider>();
            }
            collider.isTrigger = true;
            collider.center = headSphere.center;
            collider.radius = headSphere.radius + contactMargin / Mathf.Max(1e-4f, MaxScale(parent));

            zone.Bind(this);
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