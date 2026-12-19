using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class CharacterBrain : MonoBehaviour, IInteractable
    {
        [Header("References")]
        [SerializeField] private PersonalityGenerator personalitySource;
        [SerializeField] private CharacterAffinity affinity;
        [SerializeField] private CharacterNeeds needs;
        [SerializeField] private CharacterMood mood;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Animator animator;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private DesktopHugSequence hugSequence; // TODO: create the hug sequence
        [SerializeField, Min(0f)] private float hugAffinitySeconds = 6f;
        private float hugAffinityTimeLeft;
        [SerializeField] private Transform interactionAnchor;
        [SerializeField] private Transform defaultPlayer;
        [SerializeField] private CharacterBehavior[] behaviors = Array.Empty<CharacterBehavior>();

        [Header("Behavior Selection")]
        [SerializeField, Min(0.05f)] private float reevaluateInterval = 0.25f;
        [SerializeField, Range(0f, 0.5f)] private float currentBehaviorBonus = 0.1f;
        [SerializeField, Range(0f, 1f)] private float dislikedActivityMultiplier = 0.5f;
        [SerializeField] private bool criticalNeedsInterruptCommands;

        [Header("Interaction")]
        [SerializeField] private bool holdHandsFollowsPlayer = true;
        [SerializeField, Min(0.1f)] private float physicalHoldTimeout = 0.75f;
        [Tooltip("Time after leaving the forced ragdoll before the char acts again")]
        [SerializeField, Min(0f)] private float ragdollRecoverSeconds = 1.2f;

        [Header("Impacts")]
        [SerializeField, Min(0f)] private float wakeHitForce = 4f;
        [SerializeField, Min(0f)] private float knockdownForce = 15f;
        [SerializeField, Min(0f)] private float getUpDelaySeconds = 3f;

        private IRagdollBlendControl ragdoll;
        private IBoneImpactSource impactSource;
        private float getUpTimer;
        private CharacterBehavior current;
        private CharacterBehavior activeCommand;
        private CharacterBehavior faLlback;
        private float[] lastScores = Array.Empty<float>();
        private bool[] definitionWarned = Array.Empty<bool>();
        private float nextEvaluateTime;
        private CharacterLocomotion locomotion;
        private Transform lastInstigator;
        private RagdollPolicy appliedPolicy = RagdollPolicy.Default;

        // --- Pauses ---
        private bool hugPaused;
        private bool holdPaused;
        private bool lastPaused;

        // --- Sustained Phys Contact
        private bool holdActive;
        private InteractionType holdType;
        private float lastHoldTime;
        private bool holdStartedFollow;

        [Header("Poke Reaction")]
        [SerializeField] private string staggerTrigger = "Stagger";
        [SerializeField, Min(0)] private float staggerSeconds = 1.2f;
        private float staggerUntil;

        // --- Desktop Hug
        private InteractionDefinitionSO hugDefinition;
        private Transform hugInstigator;
        private InteractionSource hugSource;

        // --- Forced Ragdoll ---
        private bool isRagdolled;
        private bool recovering;
        private float recoverTimer;

        // --- Public State ---
        public CharacterNeeds Needs => needs;
        public CharacterMood Mood => mood;
        public CharacterAffinity Affinity => affinity;
        public CharacterProfileSO Profile => personalitySource != null ? personalitySource.Profile : null;
        public NavMeshAgent Agent => agent;
        public CharacterLocomotion Locomotion => locomotion;
        public Animator Animator => animator;

        public Transform DefaultPlayer { set => defaultPlayer = value; }

        public CharacterPersonality Personality
        {
            get
            {
                if (personalitySource == null) return null;
                CharacterPersonality personality = personalitySource.Personality;
                return personality != null && personality.IsGenerated ? personality : null;
            }
        }

        public CharacterBehavior CurrentBehavior => current;
        public CharacterBehavior ActiveCommandBehavior => activeCommand;
        public bool IsRagdolled => isRagdolled;
        public bool IsAutonomyPaused => hugPaused || holdPaused || Time.time < staggerUntil;

        public Transform PlayerTransform => lastInstigator != null ? lastInstigator : defaultPlayer;

        public int BehaviorCount => behaviors.Length;
        public CharacterBehavior GetBehavior(int index) => behaviors[index];

        public float GetLastScore(int index) => index >= 0 && index < lastScores.Length ? lastScores[index] : 0f;

        public T GetBehavior<T>() where T : CharacterBehavior
        {
            for (int i = 0; i < behaviors.Length; i++)
            {
                if (behaviors[i] is T typed) return typed;
            }
            return null;
        }

        public event Action<CharacterBehavior, CharacterBehavior> BehaviorChanged;
        public event Action<CharacterBehavior> CommandChanged;
        public event Action<UnityEngine.Object> GiftReceived;

        #region Lifecycle
        private void Awake()
        {
            if (personalitySource == null)
            {
                personalitySource = GetComponent<PersonalityGenerator>();
            }
            if (affinity == null)
            {
                affinity = GetComponent<CharacterAffinity>();
            }
            if (needs == null)
            {
                needs = GetComponent<CharacterNeeds>();
            }
            if (mood == null)
            {
                mood = GetComponent<CharacterMood>();
            }
            if (agent == null)
            {
                agent = GetComponent<NavMeshAgent>();
            }
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }
            if (interactionAnchor == null)
            {
                interactionAnchor = transform;
            }

            if (ragdoll == null)
            {
                ragdoll = GetComponent<IRagdollBlendControl>();

                if (ragdoll == null)
                {
                    ragdoll = GetComponentInChildren<IRagdollBlendControl>();
                }
            }

            if (impactSource == null)
            {
                impactSource = GetComponent<IBoneImpactSource>();

                if (impactSource == null)
                {
                    impactSource = GetComponentInChildren<IBoneImpactSource>();
                }
            }

            if (behaviors == null || behaviors.Length == 0)
            {
                behaviors = GetComponents<CharacterBehavior>();

                if (behaviors == null)
                {
                    behaviors = GetComponentsInChildren<CharacterBehavior>();
                }
            }

            lastScores = new float[behaviors.Length];
            definitionWarned = new bool[InteractionTypeInfo.Count];
            locomotion = GetComponent<CharacterLocomotion>();
            if (locomotion == null)
            {
                locomotion = gameObject.AddComponent<CharacterLocomotion>();
            }

            for (int i = 0; i < behaviors.Length; i++)
            {
                if (behaviors[i] == null) continue;
                behaviors[i].Initialize(this);
                if (faLlback == null && behaviors[i].IsFallback)
                {
                    faLlback = behaviors[i];
                }
            }

            if (affinity == null)
            {
                Debug.LogError("[Character Brain] CharacterAffinity is missing, interactions will be rejected.", this);
            }
            if (needs == null)
            {
                Debug.LogWarning("[Character Brain] CharacterNeeds is missing, need based behaviors stay idle.", this);
            }
        }

        private void Start()
        {
            // Spread the first evaluation of many characters over a few frames.
            nextEvaluateTime = Time.time + UnityEngine.Random.value * reevaluateInterval;
            EvaluateBehaviors();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;

            //TickHugSustain(deltaTime); // TODO: Implement hug sequence sustained tick
            TickPhysicalHold();
            TickStagger();

            if (isRagdolled)
            {
                TickAutoGetUp(deltaTime);
                TickRagdollRecovery(deltaTime);
                return;
            }

            if (!IsAutonomyPaused)
            {
                if (current != null)
                {
                    current.OnTick(deltaTime);
                    if (current != null && current.IsFinished) FinishCurrent();
                }

                if (Time.time >= nextEvaluateTime)
                {
                    nextEvaluateTime = Time.time + reevaluateInterval;
                    EvaluateBehaviors();
                }
            }

            UpdateConditions();
            ApplyRagdollPolicy();
        }

        private void OnEnable()
        {
            if (affinity != null)
            {
                affinity.RebelliousStateChanged += OnRebellionStateChanged;
            }
            if (impactSource != null)
            {
                impactSource.BoneImpacted += OnBoneImpacted;
            }

            // TODO: Implement hug sequence
            //if (hugSequence != null)
            //{
            //    hugSequence.HugStarted += OnHugStarted;
            //    hugSequence.HugEnded += OnHugEnded;
            //}
        }

        private void OnDisable()
        {
            if (affinity != null)
            {
                affinity.RebelliousStateChanged -= OnRebellionStateChanged;
            }
            if (impactSource != null)
            {
                impactSource.BoneImpacted += OnBoneImpacted;
            }
            getUpTimer = 0;

            // TODO: Implement hug sequence
            //if (hugSequence != null)
            //{
            //    hugSequence.HugStarted -= OnHugStarted;
            //    hugSequence.HugEnded -= OnHugEnded;
            //}

            if (current != null)
            {
                current.EndRun();
                current = null;
            }
            activeCommand = null;

            holdActive = false;
            hugPaused = false;
            holdPaused = false;

            if (appliedPolicy != RagdollPolicy.Default && RagdollUsable())
            {
                ragdoll.SetPhysicsSuspended(false);
            }
            appliedPolicy = RagdollPolicy.Default;
        }
        #endregion

        #region Behavior Selection
        private void EvaluateBehaviors()
        {
            if (activeCommand != null)
            {
                bool breaks = criticalNeedsInterruptCommands && needs != null && needs.AnyCritical;
                if (!breaks) return;
                CancelCommand();
                return;
            }

            CharacterPersonality personality = Personality;
            CharacterBehavior best = null;
            float bestScore = 0f;

            for (int i = 0; i < behaviors.Length; i++)
            {
                lastScores[i] = 0f;

                CharacterBehavior behavior = behaviors[i];
                if (behavior == null || !behavior.isActiveAndEnabled || !behavior.IsAutonomous) continue;

                bool isCurrent = behavior == current;
                if (!isCurrent && !behavior.CanStart()) continue;

                float score = behavior.EvaluateUtility() * behavior.Weight;
                if (score <= 0f) continue;

                if (personality != null && personality.IsActivityDisliked(behavior.BehaviorId))
                {
                    score *= dislikedActivityMultiplier;
                }
                if (isCurrent)
                {
                    score += currentBehaviorBonus;
                }

                lastScores[i] = score;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = behavior;
                }
            }

            if (best == null) best = faLlback;
            if (best == null || best == current) return;

            // Do not cut a behavior short before its minimum run time (finished ones are always replaceable).
            if (current != null && !current.IsFinished && !current.CanBeInterrupted) return;

            SwitchTo(best);
        }

        private void SwitchTo(CharacterBehavior next)
        {
            CharacterBehavior previous = current;
            if (previous != null)
            {
                previous.EndRun();
            }

            current = next;
            if (next != null)
            {
                next.BeginRun();
            }

            UpdateConditions();
            BehaviorChanged?.Invoke(previous, next);
        }

        private void FinishCurrent()
        {
            CharacterBehavior finished = current;
            bool wasCommand = finished == activeCommand;

            finished.EndRun();
            current = null;
            if (wasCommand)
            {
                activeCommand = null;
                CommandChanged?.Invoke(null);
            }

            UpdateConditions();
            BehaviorChanged?.Invoke(finished, null);
            EvaluateBehaviors();
        }

        private void StartCommand(CharacterBehavior behavior, in InteractionContext context)
        {
            CharacterBehavior previous = current;
            if (previous != null)
            {
                previous.EndRun();
            }

            behavior.OnCommandReceived(in context);

            bool commandChanged = activeCommand != behavior;
            current = behavior;
            activeCommand = behavior;
            behavior.BeginRun();

            UpdateConditions();
            if (previous != behavior)
            {
                BehaviorChanged?.Invoke(previous, behavior);
            }
            if (commandChanged)
            {
                CommandChanged?.Invoke(behavior);
            }
        }

        private void CancelCommand()
        {
            if (activeCommand == null) return;

            CharacterBehavior command = activeCommand;
            activeCommand = null;

            if (current == command)
            {
                command.EndRun();
                current = null;
                UpdateConditions();
                BehaviorChanged?.Invoke(command, null);
            }

            CommandChanged?.Invoke(null);
            EvaluateBehaviors();
        }

        private static bool IsMovementCommand(InteractionType type)
        {
            return type == InteractionType.Follow || type == InteractionType.GoToLocation
                || type == InteractionType.CallToPlayer || type == InteractionType.Work;
        }

        private void PrepareAgenForCommand()
        {
            if (isRagdolled || agent == null) return;
            if (current != null && current.WantsAgentDisabled)
            {
                WakeUp();
            }
            if (!agent.enabled)
            {
                SetAgentEnabled(true);
            }
        }

        private void BeginStagger()
        {
            if (IsRagdolled) return;

            staggerUntil = Time.time + staggerSeconds;
            if (locomotion != null)
            {
                locomotion.Stop();
            }

            int hash = string.IsNullOrEmpty(staggerTrigger) ? 0 : Animator.StringToHash(staggerTrigger);
            if (animator != null && hash != 0)
            {
                animator.SetTrigger(hash);
            }

            UpdatePauseState();
        }

        private void TickStagger()
        {
            if (staggerUntil <= 0 || Time.time < staggerUntil)
            {
                return;
            }

            staggerUntil = 0f;
            UpdatePauseState();
        }

        private string ReportIgnored(in InteractionContext context)
        {
            CharacterBehavior behavior = FindCommandBehavior(context.Type);
            if (behavior == null)
            {
                return "no enabled behavior under tis character handles it";
            }
            if (context.Instigator == null && PlayerTransform == null)
            {
                return "no instigator and no default player (set DefaultPlayer on the brain)";
            }
            if (!AgentUsable)
            {
                return $"the NavMeshAgent is not on the NavMesh (agent enabled = {agent != null && agent.enabled}, " +
                    $"isOnNavMesh = {agent != null && agent.isOnNavMesh}); Check the spawn point and the baked NavMesh";
            }
            return $"{behavior.GetType().Name} refused in CanAcceptCommand";
        }

        private CharacterBehavior FindCommandBehavior(InteractionType type)
        {
            for (int i = 0; i < behaviors.Length; i++)
            {
                CharacterBehavior behavior = behaviors[i];
                if (behavior != null && behavior.isActiveAndEnabled && behavior.HandlesCommand(type))
                {
                    return behavior;
                }
            }
            return null;
        }

        private void UpdateConditions()
        {
            if (needs != null)
            {
                needs.SetActivityConditions(current != null ? current.ActivityConditions : ConditionMask.None);
            }
        }

        private void OnRebellionStateChanged(bool rebellious)
        {
            if (rebellious)
            {
                CancelCommand();
            }
        }
        #endregion

        #region IInteractable
        public string InteractableId
        {
            get
            {
                CharacterProfileSO profile = Profile;
                return profile != null ? profile.CharacterId : name;
            }
        }

        public Transform InteractionAnchor => interactionAnchor != null ? interactionAnchor : transform;

        public bool CanInteract(in InteractionContext context)
        {
            if (!isActiveAndEnabled || affinity == null) return false;
            if (isRagdolled) return false;

            InteractionDefinitionSO definition = ResolveDefinition(in context);
            if (definition == null) return false;

            if (definition.Channel == InteractionChannel.Physical)
            {
                if (current != null && current.BlocksPhysicalInteraction)
                {
                    return false;
                }
                if (context.HasBone && !definition.AllowsRegion(context.Region))
                {
                    return false;
                }
                //if (context.Type == InteractionType.Hug && context.IsDesktopSource && hugSequence != null && hugSequence.IsActive)
                //{
                //    return false;
                //} // TODO: Implement hug sequence
                return true;
            }

            if (context.Type == InteractionType.Stop) return true;

            // Rebellious chars must still get the chance to refuese commands and still react to it
            if (affinity.WillRefuseCommand(context.Type)) return true;

            CharacterBehavior behavior = FindCommandBehavior(context.Type);
            return behavior != null && behavior.CanAcceptCommand(in context);
        }

        public InteractionResult Interact(in InteractionContext context)
        {
            if (context.Type == InteractionType.Poke && context.Phase == InteractionPhase.Instant)
            {
                BeginStagger();
            }

            InteractionDefinitionSO definition = ResolveDefinition(in context);
            if (definition == null || affinity == null)
            {
                return InteractionResult.Rejected;
            }

            if (context.Instigator != null)
            {
                lastInstigator = context.Instigator;
            }

            if (context.Phase == InteractionPhase.End)
            {
                if (holdActive && holdType == context.Type)
                {
                    EndHold();
                }
                return InteractionResult.Ignored;
            }

            InteractionResult result = affinity.ApplyInteraction(in context, definition);

            if (result == InteractionResult.Refused)
            {
                if (holdActive && holdType == context.Type)
                {
                    EndHold();
                }
                if (context.Phase == InteractionPhase.Sustain)
                {
                    React(definition, false);
                }
                return result;
            }

            if (result != InteractionResult.Accepted) return result;

            if (IsMovementCommand(context.Type))
            {
                PrepareAgenForCommand();
            }

            if (!Execute(in context, definition))
            {
                Debug.LogWarning($"[Character Brain] {context.Type} ignored on {name}: {ReportIgnored(in context)}!", this);
                return InteractionResult.Ignored;
            }

            ApplyNeedDeltas(definition, in context);
            if (context.Phase != InteractionPhase.Sustain)
            {
                React(definition, true);
            }
            return InteractionResult.Accepted;
        }

        public int GetAvailableInteractions(InteractionSource source, List<InteractionDefinitionSO> results)
        {
            CharacterProfileSO profile = Profile;
            if (results == null || profile == null || affinity == null) return 0;

            PlatformMask platform = PlatformFor(source);
            int start = results.Count;

            for (int i = 0; i < profile.InteractionCount; i++)
            {
                InteractionDefinitionSO definition = profile.GetInteraction(i);
                if (definition == null || !definition.ShowInWheel) continue;
                if (!definition.IsAvailableOn(platform)) continue;
                if (!affinity.MeetsRequirements(definition)) continue;
                results.Add(definition);
            }

            for (int i = 0; i < results.Count; i++)
            {
                InteractionDefinitionSO item = results[i];
                int j = i - 1;
                while (j >= start && results[j].WheelOrder > item.WheelOrder)
                {
                    results[j + 1] = results[j];
                    j--;
                }
                results[j + 1] = item;
            }

            return results.Count - start;
        }

        private InteractionDefinitionSO ResolveDefinition(in InteractionContext context)
        {
            if (context.Definition != null)
            {
                return context.Definition;
            }

            CharacterProfileSO profile = Profile;
            if (profile != null && profile.TryGetInteraction(context.Type, out InteractionDefinitionSO found))
            {
                return found;
            }

            int index = (int)context.Type;
            if (index >= 0 && index < definitionWarned.Length && !definitionWarned[index])
            {
                definitionWarned[index] = true;
                Debug.LogWarning($"[Character Brain] No InteractionDefinitionSO for {context.Type} in the profile's interaction set, the request is rejected.", this);
            }

            return null;
        }

        private static PlatformMask PlatformFor(InteractionSource source)
        {
            switch (source)
            {
                case InteractionSource.DesktopMouse:
                case InteractionSource.DesktopWheel:
                    return PlatformMask.Desktop;
                case InteractionSource.VRGesture:
                case InteractionSource.VRWheel:
                    return PlatformMask.VR;
                default:
                    InteractionHub hub = InteractionHub.Instance;
                    return hub != null ? hub.ActivePlatform : PlatformMask.Desktop;
            }
        }
        #endregion

        #region Executing Interactions
        private bool Execute(in InteractionContext context, InteractionDefinitionSO definition)
        {
            switch (context.Type)
            {
                case InteractionType.Stop:
                    CancelCommand();
                    return true;

                case InteractionType.Follow:
                case InteractionType.GoToLocation:
                case InteractionType.CallToPlayer:
                case InteractionType.Work:
                    {
                        CharacterBehavior behavior = FindCommandBehavior(context.Type);
                        if (behavior == null || !behavior.CanAcceptCommand(in context)) return false;
                        StartCommand(behavior, in context);
                        return true;
                    }

                case InteractionType.Hug: return ExecuteHug(in context, definition);

                case InteractionType.HoldHands:
                case InteractionType.HeadPat:
                    if (context.Phase == InteractionPhase.Begin || context.Phase == InteractionPhase.Sustain)
                    {
                        BeginOrRefreshHold(in context);
                    }
                    return true;

                case InteractionType.Gift:
                    GiftReceived?.Invoke(context.Payload);
                    return true;

                default: return true; // Poke and anything custom (needs and reaction only!)
            }
        }

        private bool ExecuteHug(in InteractionContext context, InteractionDefinitionSO definition)
        {
            // TODO: Implement hug sequence HERE
            return true;
        }

        private void ApplyNeedDeltas(InteractionDefinitionSO definition, in InteractionContext context)
        {
            if (needs == null) return;

            for (int i = 0; i < definition.NeedDeltaCount; i++)
            {
                InteractionDefinitionSO.NeedDelta delta = definition.GetNeedDelta(i);
                float amount = context.Phase == InteractionPhase.Sustain
                    ? delta.amountPerSecond * context.DeltaTime
                    : delta.amount;
                if (amount != 0f)
                {
                    needs.Modify(delta.need, amount);
                }
            }
        }

        private void React(InteractionDefinitionSO definition, bool accepted)
        {
            int hash = accepted ? definition.AcceptTriggerHash : definition.RefuseTriggerHash;
            if (animator != null && hash != 0)
            {
                animator.SetTrigger(hash);
            }

            AudioClip clip = accepted ? definition.AcceptSound : definition.RefuseSound;
            if (audioSource != null && clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }
        #endregion

        #region Desktop Hug
        // TODO: Implement Desktop hug sequence

        private void OnHugStarted()
        {
            EndHold();
            hugAffinityTimeLeft = hugAffinitySeconds;
            hugPaused = true;
            UpdatePauseState();
        }

        private void OnHugEnded()
        {
            hugPaused = false;
            hugDefinition = null;
            hugInstigator = null;
            UpdatePauseState();
        }

        private void TickHugSustain(float deltaTime)
        {
            if (hugSequence == null || hugDefinition == null) return;
            if (hugSequence.State != DesktopHugSequence.HugState.Holding) return;

            float step = Mathf.Min(deltaTime, hugAffinityTimeLeft);
            hugAffinityTimeLeft -= step;

            InteractionContext sustain = InteractionContext.Physical(
                InteractionType.Hug, InteractionPhase.Sustain, hugSource, hugInstigator,
                HumanBodyBones.LastBone, transform.position, Vector3.zero, 1f, step);

            if (step > 0f)
            {
                affinity.ApplyInteraction(in sustain, hugDefinition);
            }

            ApplyNeedDeltas(hugDefinition, in sustain);
        }
        #endregion

        #region Sustained Physical Contact
        private void BeginOrRefreshHold(in InteractionContext context)
        {
            lastHoldTime = Time.time;
            if (holdActive) return;

            holdActive = true;
            holdType = context.Type;

            if (holdType == InteractionType.HoldHands)
            {
                //BeginHoldHands(in context); // UNIMPLEMENTED
            }
            else
            {
                // Patting or a VR hug (char stands still for as long as the contact lasts)
                holdPaused = true;
                UpdatePauseState();
            }
        }

        private void EndHold()
        {
            if (!holdActive) return;
            holdActive = false;

            if (holdType == InteractionType.HoldHands)
            {
                if (RagdollUsable()) ragdoll.ClearIKTargets();
                if (holdStartedFollow && activeCommand != null && activeCommand.HandlesCommand(InteractionType.Follow))
                {
                    CancelCommand();
                }
                holdStartedFollow = false;
            }
            else
            {
                holdPaused = false;
                UpdatePauseState();
            }
        }

        private void TickPhysicalHold()
        {
            if (holdActive && Time.time - lastHoldTime > physicalHoldTimeout)
                EndHold();
        }
        #endregion

        #region Forced Ragdoll
        public void SetForcedRagdoll(bool active)
        {
            if (active)
            {
                if (isRagdolled && !recovering) return;

                isRagdolled = true;
                recovering = false;

                // if (hugSequence != null && hugSequence.IsActive) hugSequence.Abort(); // TODO: Enable this if hug sequence is implemented
                EndHold();
                StopMoving();
                SetAgentEnabled(false);

                if (RagdollUsable())
                {
                    ragdoll.SetFullRagdoll(true);
                }
            }
            else if (isRagdolled && !recovering)
            {
                if (RagdollUsable())
                {
                    ragdoll.SetFullRagdoll(false);
                }

                getUpTimer = 0f;
                recovering = true;
                recoverTimer = ragdollRecoverSeconds;
            }
        }

        private void TickRagdollRecovery(float deltaTime)
        {
            if (!recovering) return;

            recoverTimer -= deltaTime;
            if (recoverTimer > 0f) return;

            recovering = false;
            isRagdolled = false; // RefreshAgentState re-enables and replaces the agent next frame
        }

        public void Knockdown()
        {
            WakeUp();
            SetForcedRagdoll(true);
            getUpTimer = getUpDelaySeconds;
        }

        public void WakeUp()
        {
            if (current == null || !current.BlocksPhysicalInteraction) return;

            FinishCurrent();
            ApplyRagdollPolicy(); // Turn physics back on right away
        }

        private void OnBoneImpacted(HumanBodyBones bone, Vector3 force)
        {
            float strength = force.magnitude;

            if (knockdownForce > 0f && strength >= knockdownForce)
            {
                Knockdown();
            }
            else if (wakeHitForce > 0f && strength >= wakeHitForce)
            {
                WakeUp();
            }
        }

        private void TickAutoGetUp(float deltaTime)
        {
            if (getUpTimer <= 0f || recovering) return;

            getUpTimer -= deltaTime;

            if (getUpTimer <= 0f)
            {
                SetForcedRagdoll(false);
            }
        }
        #endregion

        #region Physics Change
        private bool RagdollUsable()
        {
            if (ragdoll == null) return false;
            if (ragdoll is UnityEngine.Object unityObject && unityObject == null)
            {
                return false;
            }
            return ragdoll.IsAvailable;
        }

        private void ApplyRagdollPolicy()
        {
            RagdollPolicy desired = current != null ? current.RagdollPolicy : RagdollPolicy.Default;
            if (desired == appliedPolicy) return;

            appliedPolicy = desired;
            if (RagdollUsable())
            {
                ragdoll.SetPhysicsSuspended(desired == RagdollPolicy.PhysicsSuspended);
            }
        }
        #endregion

        #region Navigation Helpers (used by behaviors)
        public bool AgentUsable => agent != null && agent.enabled && agent.isOnNavMesh;

        public bool AgentHasPath => AgentUsable && (agent.hasPath || agent.pathPending);

        public bool TrySamplePoint(Vector3 position, float maxDistance, out Vector3 result)
        {
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, maxDistance, NavMesh.AllAreas))
            {
                result = hit.position;
                return true;
            }

            result = position;
            return false;
        }

        /// <summary>
        /// Starts a move through <see cref="CharacterLocomotion"/>, which picks walk or run by distance.
        /// </summary>
        /// <param name="destination"></param>
        /// <param name="canRun">False forces walking (random walks, walking away, etc.)</param>
        /// <param name="speedScale">Extra multiplier</param>
        /// <returns></returns>
        public bool TryMoveTo(Vector3 destination, bool canRun = true, float speedScale = 1f)
        {
            return locomotion != null && locomotion.MoveTo(destination, canRun, speedScale);
        }

        public void StopMoving()
        {
            if (locomotion != null)
            {
                locomotion.Stop();
            }
        }

        public void PlaceAt(Vector3 position)
        {
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                position = hit.position;
            }
            transform.position = position;
            if (agent != null && agent.enabled)
            {
                agent.Warp(position);
            }
        }

        public bool HasArrived(float tolerance)
        {
            if (!AgentUsable || agent.pathPending)
            {
                return false;
            }
            return agent.remainingDistance <= Mathf.Max(tolerance, agent.stoppingDistance);
        }

        public void FaceDirection(Vector3 direction, float degreesPerSecond, float deltaTime)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;

            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degreesPerSecond * deltaTime);
        }

        private void RefreshAgentState()
        {
            if (agent == null || hugPaused) return;

            bool desired = current == null || !current.WantsAgentDisabled;
            if (agent.enabled == desired) return;

            if (!desired)
            {
                agent.enabled = false;
                return;
            }

            agent.enabled = true;
            WarpToNavMesh();
        }

        private void SetAgentEnabled(bool enabledState)
        {
            if (agent == null || agent.enabled == enabledState) return;

            agent.enabled = enabledState;
            if (enabledState)
            {
                WarpToNavMesh();
            }
        }

        private void WarpToNavMesh()
        {
            if (agent == null || !agent.enabled) return;
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
        }

        private void UpdatePauseState()
        {
            bool paused = IsAutonomyPaused;
            if (paused == lastPaused) return;
            lastPaused = paused;

            if (AgentUsable)
            {
                agent.isStopped = paused;
            }
        }
        #endregion
    }
}