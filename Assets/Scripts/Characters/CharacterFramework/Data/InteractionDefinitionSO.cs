using System;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [CreateAssetMenu(fileName = "Interaction_New", menuName = "Character Framework/Interaction Definition", order = 12)]
    public class InteractionDefinitionSO : ScriptableObject
    {
        [Serializable]
        public struct NeedDelta
        {
            public NeedType need;

            [Tooltip("Applied once on Begin/Instant. Positive restores the need")]
            public float amount;

            [Tooltip("Applied every second while the interaction is sustained")]
            public float amountPerSecond;
        }

        [Header("Identity")]
        [SerializeField] private string interactionId;
        [SerializeField] private string displayName = "New Interaction";
        [SerializeField] private Sprite icon;
        [SerializeField] private InteractionType type = InteractionType.Poke;
        [SerializeField] private InteractionChannel channel = InteractionChannel.Physical;

        [Header("Availability")]
        [SerializeField] private PlatformMask platforms = PlatformMask.All;
        [Tooltip("Body regions this interaction can target. Ignored for Command interactions")]
        [SerializeField] private BodyRegionMask allowedRegions = BodyRegionMask.All;
        [SerializeField] private bool requiresTargetPosition;
        [SerializeField] private bool requiresPayload;
        [Tooltip("Affinity requirement")]
        [SerializeField] private AffinityGate gate;

        [Header("Wheel UI")]
        [SerializeField] private bool showInWheel;
        [SerializeField] private int wheelOrder;

        [Header("Affinity")]
        [Tooltip("Applied once on Begin/Instant, before trait scaling")]
        [SerializeField, Range(-50f, 50f)] private float affinityDelta = 1f;
        [Tooltip("Applied every second while sustained (head pat, hold hands)")]
        [SerializeField, Range(-20f, 20f)] private float affinityPerSecond;
        [Tooltip("Minimum seconds between two accepted Begin/Instant uses")]
        [SerializeField, Min(0f)] private float cooldownSeconds = 0.25f;

        [Header("Repeats")]
        [Tooltip("None: no repeat rules. HarmfulPenalty: rough pats, eye pokes, throws. DiminishingGain: positive interactions such as head pats")]
        [SerializeField] private RepeatMode repeatMode = RepeatMode.None;
        [Tooltip("HarmfulPenalty: uses inside the window that are allowed before the penalty starts")]
        [SerializeField, Min(1)] private int repeatsBeforeAnnoyed = 4;
        [Tooltip("Seconds of idle time that reset the count. HarmfulPenalty counts from the first use in the window")]
        [SerializeField, Min(0.1f)] private float repeatWindowSeconds = 6f;
        [Tooltip("HarmfulPenalty: extra affinity loss for each use beyond the allowed repeats")]
        [SerializeField, Range(0f, 20f)] private float repeatPenalty = 1.5f;
        [Tooltip("DiminishingGain: each repeat gives this fraction of the previous gain. 0.7 means 100%, 70%, 49%...")]
        [SerializeField, Range(0.05f, 1f)] private float diminishPerRepeat = 0.7f;
        [Tooltip("DiminishingGain: uses before the interaction rests")]
        [SerializeField, Min(1)] private int repeatLimit = 5;
        [Tooltip("DiminishingGain: how long the interaction rests after reaching the limit")]
        [SerializeField, Min(0.5f)] private float repeatCooldownSeconds = 15f;

        [Header("Needs")]
        [SerializeField] private NeedDelta[] needDeltas = Array.Empty<NeedDelta>();

        [Header("Reaction")]
        [Tooltip("Animator trigger played on accept. Leave empty for none")]
        [SerializeField] private string acceptTrigger;
        [SerializeField] private string refuseTrigger;
        [SerializeField] private AudioClip acceptSound;
        [SerializeField] private AudioClip refuseSound;
        [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.3f;
        [SerializeField, Min(0f)] private float hapticDuration = 0.1f;

        [SerializeField, HideInInspector] private int acceptTriggerHash;
        [SerializeField, HideInInspector] private int refuseTriggerHash;

        public string InteractionId => interactionId;
        public string DisplayName => displayName;
        public Sprite Icon => icon;
        public InteractionType Type => type;
        public InteractionChannel Channel => channel;
        public PlatformMask Platforms => platforms;
        public BodyRegionMask AllowedRegions => allowedRegions;
        public bool RequiresTargetPosition => requiresTargetPosition;
        public bool RequiresPayload => requiresPayload;
        public AffinityGate Gate => gate;
        public bool ShowInWheel => showInWheel;
        public int WheelOrder => wheelOrder;
        public float AffinityDelta => affinityDelta;
        public float AffinityPerSecond => affinityPerSecond;
        public float CooldownSeconds => cooldownSeconds;
        public RepeatMode RepeatMode => repeatMode;
        public int RepeatsBeforeAnnoyed => repeatsBeforeAnnoyed;
        public float RepeatWindowSeconds => repeatWindowSeconds;
        public float RepeatPenalty => repeatPenalty;
        public float DiminishPerRepeat => diminishPerRepeat;
        public int RepeatLimit => repeatLimit;
        public float RepeatCooldownSeconds => repeatCooldownSeconds;
        public int NeedDeltaCount => needDeltas.Length;
        public AudioClip AcceptSound => acceptSound;
        public AudioClip RefuseSound => refuseSound;
        public float HapticAmplitude => hapticAmplitude;
        public float HapticDuration => hapticDuration;

        // Cached Animator hash, 0 when no trigger is set
        public int AcceptTriggerHash => acceptTriggerHash;
        public int RefuseTriggerHash => refuseTriggerHash;

        public NeedDelta GetNeedDelta(int index) => needDeltas[index];

        public bool IsAvailableOn(PlatformMask platform) => (platforms & platform) != 0;

        public bool AllowsRegion(BodyRegion region) => BodyRegionUtil.Contains(allowedRegions, region);

        private void OnEnable()
        {
            CacheHashes();
        }

        private void CacheHashes()
        {
            acceptTriggerHash = string.IsNullOrEmpty(acceptTrigger) ? 0 : Animator.StringToHash(acceptTrigger);
            refuseTriggerHash = string.IsNullOrEmpty(refuseTrigger) ? 0 : Animator.StringToHash(refuseTrigger);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(interactionId))
            {
                interactionId = name.Replace("Interaction_", string.Empty).ToLowerInvariant();
            }
            if (needDeltas == null) needDeltas = Array.Empty<NeedDelta>();
            CacheHashes();
        }
#endif
    }
}