using UnityEngine;

namespace Viva.CharacterFramework
{
    public readonly struct InteractionContext
    {
        public readonly InteractionType Type;
        public readonly InteractionPhase Phase; 
        public readonly InteractionSource Source;

        /// <summary>Who is interacting (may be null for scripted calls)</summary>
        public readonly Transform Instigator;

        /// <summary>Bone that was touched. <see cref="HumanBodyBones.LastBone"/> means no bone</summary>
        public readonly HumanBodyBones Bone;

        public readonly Vector3 WorldPoint;

        /// <summary>Hand or cursor velocity at contact (world space)</summary>
        public readonly Vector3 Velocity;

        /// <summary>0..1 strength (gesture confidence, hit strength). 1 for simple commands</summary>
        public readonly float Intensity;

        /// <summary>Time covered by a Sustain tick (zero for Instant/Begin/End)</summary>
        public readonly float DeltaTime;

        public readonly HandSide Hand;

        /// <summary>Destination for GoToLocation commands</summary>
        public readonly Vector3 TargetPosition;

        /// <summary>Optional item for Gift style commands</summary>
        public readonly Object Payload;

        /// <summary>(Optional) When null the character resolves it from its profile by <see cref="Type"/></summary>
        public readonly InteractionDefinitionSO Definition;

        public InteractionContext(
            InteractionType type,
            InteractionPhase phase,
            InteractionSource source,
            Transform instigator,
            HumanBodyBones bone,
            Vector3 worldPoint,
            Vector3 velocity,
            float intensity,
            float deltaTime,
            HandSide hand,
            Vector3 targetPosition,
            Object payload,
            InteractionDefinitionSO definition)
        {
            Type = type;
            Phase = phase;
            Source = source;
            Instigator = instigator;
            Bone = bone;
            WorldPoint = worldPoint;
            Velocity = velocity;
            Intensity = intensity;
            DeltaTime = deltaTime;
            Hand = hand;
            TargetPosition = targetPosition;
            Payload = payload;
            Definition = definition;
        }

        public bool HasBone => Bone != HumanBodyBones.LastBone;
        public BodyRegion Region => HasBone ? BodyRegionUtil.FromBone(Bone) : BodyRegion.Other;
        public bool IsDesktopSource => Source == InteractionSource.DesktopMouse || Source == InteractionSource.DesktopWheel;
        public bool IsVRSource => Source == InteractionSource.VRGesture || Source == InteractionSource.VRWheel;

        /// <summary>Touch-based request on a specific bone (optionally continuous)</summary>
        public static InteractionContext Physical(
            InteractionType type,
            InteractionPhase phase,
            InteractionSource source,
            Transform instigator,
            HumanBodyBones bone,
            Vector3 worldPoint,
            Vector3 velocity,
            float intensity = 1f,
            float deltaTime = 0f,
            HandSide hand = HandSide.None,
            InteractionDefinitionSO definition = null)
        {
            return new InteractionContext(type, phase, source, instigator, bone, worldPoint, velocity,
                intensity, deltaTime, hand, Vector3.zero, null, definition);
        }

        /// <summary>Abstract command with no contact point (Follow, Stop, Call, Hug from a menu)</summary>
        public static InteractionContext Command(
            InteractionType type,
            InteractionSource source,
            Transform instigator,
            InteractionDefinitionSO definition = null)
        {
            return new InteractionContext(type, InteractionPhase.Instant, source, instigator,
                HumanBodyBones.LastBone, Vector3.zero, Vector3.zero, 1f, 0f, HandSide.None,
                Vector3.zero, null, definition);
        }

        public static InteractionContext GoTo(
            InteractionSource source,
            Transform instigator,
            Vector3 targetPosition,
            InteractionDefinitionSO definition = null)
        {
            return new InteractionContext(InteractionType.GoToLocation, InteractionPhase.Instant, source,
                instigator, HumanBodyBones.LastBone, Vector3.zero, Vector3.zero, 1f, 0f, HandSide.None,
                targetPosition, null, definition);
        }

        public static InteractionContext Gift(
            InteractionSource source,
            Transform instigator,
            Object item,
            InteractionDefinitionSO definition = null)
        {
            return new InteractionContext(InteractionType.Gift, InteractionPhase.Instant, source,
                instigator, HumanBodyBones.LastBone, Vector3.zero, Vector3.zero, 1f, 0f, HandSide.None,
                Vector3.zero, item, definition);
        }
    }

    /// <summary>Raised by providers. <c>in</c> keeps the struct from being copied per subscriber</summary>
    public delegate void InteractionRequestHandler(IInteractable target, in InteractionContext context);

    /// <summary>Raised by the hub after a request was processed, for audio, haptics and UI feedback</summary>
    public delegate void InteractionProcessedHandler(IInteractable target, in InteractionContext context, InteractionResult result);
}