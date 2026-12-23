using FIMSpace.FProceduralAnimation;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Viva.CharacterFramework;

[RequireComponent(typeof(CharacterAssembler))]
[RequireComponent(typeof(PhysicsAttacher))]
public class RagdollSpawner : MonoBehaviour
{
    [Header("Prefab Settings")]
    [SerializeField] private string tagToGive = "Interactable";
    [SerializeField] private GameObject selectorPrefab;

    [Header("References")]
    [Tooltip("Drag the object named Player that will move")]
    [SerializeField] private Transform playerFollowObject;
    [SerializeField] private Transform player;
    [SerializeField] private DesktopHeadpatHand[] desktopHeadpatHands;
    [SerializeField] private Transform spawnLocation;

    [Header("Setup Mode")]
    [SerializeField] private bool useFrameworkSetup = false;
    [SerializeField] private CharacterProfileSO frameworkProfile;
    [SerializeField] private AffinitySettingsSO frameworkAffinitySettings;

    [Header("Testing (Framework)")]
    [SerializeField] private bool addTestTools = false;
    [SerializeField] private Transform frameworkTestPoint;
    [SerializeField] private Vector3 headpatCenterOffset = Vector3.zero;
    [SerializeField, Min(0.01f)] private float headpatRadius = 0.11f;

    [Header("Animation Settings")]
    [SerializeField] private RuntimeAnimatorController animationControllerName;

    [Header("Ragdoll Extra Features")]
    [SerializeField] private List<RagdollAnimatorFeatureBase> extraFeaturesList;

    [Header("UI Reference")]
    [SerializeField] private GameObject listContentObject;
    [SerializeField] private GameObject characterItemPrefab;

    [Header("NavMesh Agent Settings")]
    [SerializeField] private float agentSpeed = 1.5f;
    [SerializeField] private float agentRadius = 0.3f;
    [SerializeField] private float agentHeight = 1.4f;
    [SerializeField] private float stoppingDistance = 1f;

    [Header("Debug")]
    [SerializeField] private GameObject characterPrefab;
    [SerializeField] private PhysicsAttacher _physicsAttacher;
    [SerializeField] private CharacterAssembler _characterReader;
    [SerializeField] private List<GameObject> loadedCharacters;
    
    private Vector3 _startingCoords;
    private List<PhysicsBoneData> physicsBoneDataList;

    #region Unity Methods
    private void Start()
    {
        _startingCoords = transform.position;

        _physicsAttacher = GetComponent<PhysicsAttacher>();

        _characterReader = GetComponent<CharacterAssembler>();

        if (_characterReader != null)
        {
            _characterReader.ReloadAllCharacters(); // Initial reload
        }

        StartCoroutine(ReloadRoutine());
    }

    private void OnEnable()
    {
        Globals.OnBookOpened += FillBookCharacters;
    }

    private void OnDestroy()
    {
        Globals.OnBookOpened -= FillBookCharacters;
    }
    #endregion

    #region Public Access
    public void ReloadAllCharacters()
    {
        StartCoroutine(ReloadRoutine());
    }
    #endregion

    private IEnumerator ReloadRoutine()
    {
        yield return StartCoroutine(_characterReader.ReloadAllCharacters());

        List<CharacterAssembler.CharacterModel> loadedModels = _characterReader.GetAllModels();

        loadedCharacters.Clear();
        foreach (var model in loadedModels)
        {
            loadedCharacters.Add(model.prefab);
        }

        FillBookCharacters();
        yield return null;
    }
    
    private void FillBookCharacters()
    {
        foreach (Transform child in listContentObject.transform)
        {
            Destroy(child.gameObject);
        }

        List<CharacterAssembler.CharacterModel> allModels = _characterReader.GetAllModels();
        
        foreach (var model in allModels)
        {
            GameObject newEntry = Instantiate(characterItemPrefab, listContentObject.transform);

            var item = newEntry.GetComponent<CharacterListItem>();

            item.SetupButton(model.bundleName, model.vivaCharacterData.Info.Name, SpawnAndSetupRagdoll);
        }
    }

    private GameObject SpawnCharacter(GameObject prefabToSpawn)
    {
        GameObject instance = Instantiate(prefabToSpawn, spawnLocation.position, spawnLocation.rotation.normalized);
        instance.name = "RagdollCharacter_" + Time.frameCount;

        return instance;
    }

    private void SpawnAndSetupRagdoll(string bundleName)
    {
        if (characterPrefab == null) return;

        CharacterAssembler.CharacterModel importedModel = _characterReader.GetModelByName(bundleName);
        characterPrefab = importedModel.prefab;
        loadedCharacters.Add(importedModel.prefab);

        GameObject newChar = SpawnCharacter(characterPrefab);

        // New Framework setup
        if (useFrameworkSetup)
        {
            newChar.SetActive(false);
        }

        newChar.layer = LayerMask.NameToLayer(tagToGive);

        BoxCollider newCollider = newChar.AddComponent<BoxCollider>();
        newCollider.size = new Vector3(0.6f, 2, 0.6f);
        newCollider.center = new Vector3(0, 1, 0);
        newCollider.isTrigger = true;

        AssignAnimatorController(newChar, animationControllerName);

        // Find root bones for cloth physics if script is present
        if (importedModel.vivaCharacterData != null)
        {
            physicsBoneDataList = importedModel.vivaCharacterData.PhysicsBones;
        }

        // 1. Add the component
        RagdollAnimator2 ragdoll = newChar.AddComponent<RagdollAnimator2>();

        // 2. Set BaseTransform BEFORE setup!
        ragdoll.Settings.BaseTransform = newChar.transform;

        // 3. Auto-detect bones and generate colliders, rigidbodies, joints, dummy, etc.
        ragdoll.TryFindBonesAndDoFullSetup();

        // 4. Add and configure NavMeshAgent
        if (!newChar.TryGetComponent<NavMeshAgent>(out var agent))
        {
            agent = newChar.AddComponent<NavMeshAgent>();
        }

        // TODO: Either change this to a name or dropdown based variable or make sure "Humanoid" is always the first type
        agent.agentTypeID = 0;
        agent.speed = agentSpeed;
        agent.radius = agentRadius;
        agent.height = agentHeight;
        agent.baseOffset = -0.03f;
        agent.angularSpeed = 3600f;
        agent.acceleration = 8f;
        agent.stoppingDistance = stoppingDistance;

        // Important for ragdoll compatibility
        // When ragdoll is active (Falling mode), disable NavMeshAgent movement
        agent.updatePosition = true;
        agent.updateRotation = false;
        agent.autoBraking = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.GoodQualityObstacleAvoidance;

        // 5. Old additional scripts, skipped in new framework as they interfere
        if (!useFrameworkSetup)
        {
            if (!newChar.TryGetComponent(out RagdollController _))
            {
                newChar.AddComponent<RagdollController>();
            }

            if (!newChar.TryGetComponent(out NavAgentController navAgentController))
            {
                navAgentController = newChar.AddComponent<NavAgentController>();
            }
            navAgentController.startingCoords = _startingCoords;
            navAgentController.target = playerFollowObject;
        }

        // 6. Enable and set initial state
        ragdoll.enabled = true;

        // Fill in all the selected Extra features
        AddRagdollFeatures(ragdoll);
        
        ragdoll.User_SwitchFallState(RagdollHandler.EAnimatingMode.Standing);

        // 7. Set up cloth physics
        if (physicsBoneDataList.Count != 0)
        {
            // TODO: Use PhysicsBone parameters instead of default values here
            _physicsAttacher.CreateBoneCloth(newChar, physicsBoneDataList);
        }
        else
        {
            Debug.LogError("Root bones List for cloth physics is empty or missing on character!");
        }

        // 8. Add additional scripts
        SpawnSelectorVisuals newSelectorScript = newChar.AddComponent<SpawnSelectorVisuals>();
        newSelectorScript.SpawnPrefab = selectorPrefab;
        newSelectorScript.SpawnSelectorVisual(newChar.transform);

        CharacterInteractable newInteractableScript = newChar.AddComponent<CharacterInteractable>();
        newInteractableScript.selectionArrow = newSelectorScript.SpawnedSelector;
        newInteractableScript.SetSelectedVisual(false);
        newInteractableScript.characterName = importedModel.vivaCharacterData.CharacterName;

        Outline newOutline = newChar.AddComponent<Outline>();
        newOutline.enabled = false;

        // 9. New Framework setup Components
        if (useFrameworkSetup)
        {
            AddFrameworkComponents(newChar);
            ConfigureFramework(newChar, importedModel);
            newChar.SetActive(true);
        }

        ragdoll.Settings.Initialize(ragdoll, newChar); // Prevents some runtime exceptions

        // Lower the thickness of the automatically created colliders
        ReduceAndUpdateThickness(ragdoll);

        Debug.Log($"Ragdoll fully auto-setup on {newChar.name}");
    }

    private static void AddFrameworkComponents(GameObject character)
    {
        // Bridge and touch detection
        character.AddComponent<CharacterRagdollBridge>();
        character.AddComponent<BodyPartTouchDetector>();

        // Core components
        character.AddComponent<PersonalityGenerator>();
        character.AddComponent<CharacterAffinity>();
        character.AddComponent<CharacterNeeds>();
        character.AddComponent<CharacterMood>();
        character.AddComponent<CharacterBrain>();
        character.AddComponent<DesktopHugSequence>();
        character.AddComponent<HeadpatController>();
        character.AddComponent<HeadpatAnimator>();

        // Behaviors
        character.AddComponent<IdleBehavior>();
        character.AddComponent<FollowBehavior>();
        character.AddComponent<MoveToLocationBehavior>();
        character.AddComponent<SleepBehavior>();
        character.AddComponent<EatBehavior>();
        character.AddComponent<WorkBehavior>();
        character.AddComponent<SocializeBehavior>();
        character.AddComponent<RebelliousIdleBehavior>();
    }

    private void ConfigureFramework(GameObject character, CharacterAssembler.CharacterModel model)
    {
        if (frameworkProfile == null || frameworkAffinitySettings == null)
        {
            Debug.LogError("[Ragdoll Spawner] Framework setup needs both a profile and affinity settings!", this);
        }

        character.GetComponent<PersonalityGenerator>().Profile = frameworkProfile;
        character.GetComponent<CharacterAffinity>().Settings = frameworkAffinitySettings;

        CharacterBrain brain = character.GetComponent<CharacterBrain>();
        brain.DefaultPlayer = player;

        HeadpatController headPat = character.GetComponent<HeadpatController>();
        GameObject headObject = VivaUtilities.FindGameObjectByPath(character, model.vivaCharacterData.Info.HeadBonePath);
        headPat.HeadBone = headObject != null ? headObject.transform : null;
        headPat.HeadCenterOffset = headpatCenterOffset;
        headPat.FallbackHeadRadius = headpatRadius;

        headPat.HandSources = desktopHeadpatHands;

        if (headObject == null)
        {
            Debug.LogError($"[Ragdoll Spawer] Head bone not found at {model.vivaCharacterData.Info.HeadBonePath} on {character.name}", character);
        }

        if (addTestTools)
        {
            CharacterTestTools tools = character.AddComponent<CharacterTestTools>();
            tools.TestPoint = frameworkTestPoint;
        }
    }

    private void ReduceAndUpdateThickness(RagdollAnimator2 ragdoll)
    {
        ragdoll.Handler.Chains[0].ChainThicknessMultiplier = 0.6f;
        ragdoll.Handler.Chains[1].ChainThicknessMultiplier = 0.6f;
        ragdoll.Handler.Chains[2].ChainThicknessMultiplier = 0.6f;

        if (ragdoll.Handler.Chains.Count > 3)
        {
            ragdoll.Handler.Chains[3].ChainThicknessMultiplier = 0.6f;
        }
        if (ragdoll.Handler.Chains.Count > 4)
        {
            ragdoll.Handler.Chains[4].ChainThicknessMultiplier = 0.6f;
        }

        ragdoll.Settings.User_UpdateAllBonesParametersAfterManualChanges();
    }

    private void AddRagdollFeatures(RagdollAnimator2 ragdoll)
    {
        if (ragdoll != null && extraFeaturesList.Count > 0)
        {
            foreach (var extraFeature in extraFeaturesList)
            {
                ragdoll.Handler.AddRagdollFeature(extraFeature);
            }
        }
    }

    private void AssignAnimatorController(GameObject characterRoot, RuntimeAnimatorController animatorController)
    {
        if (animatorController == null)
        {
            Debug.LogWarning("[Chara Loader] No Animator Controller specified.");
            return;
        }

        Animator animator = characterRoot.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            Debug.LogWarning($"[Chara Loader] No Animator found on character {characterRoot.name}");
            return;
        }

        if (animatorController != null)
        {
            animator.runtimeAnimatorController = animatorController;
            Debug.Log($"[Chara Loader] Assigned Animator Controller: {animatorController}");
        }
        else
        {
            Debug.LogError($"[Chara Loader] Failed to load Animator Controller: {animatorController}");
        }
    }
}
