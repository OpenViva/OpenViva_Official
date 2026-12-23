using UnityEngine;
using Viva.Interaction;

// An item containing multiple seeds that the player can plant
public class SeedCluster : MonoBehaviour, IItemInteractable
{
    // FIELDS

    // Serialized
    [Header("Setup")]
    [SerializeField] private Seed _seedData;            // This pack's seed information
    [SerializeField] private GameObject _seedPrefab;    // Simple seed visual
    [SerializeField] private int _seedCount = 10;       // Amount of seeds in this cluster

    [Header("Visuals")]
    [SerializeField] private GameObject _seedParent;    // GameObject under which seeds will be placed
    [SerializeField] private GameObject _packObject;    // Pack visual (for when not held)

    // Public
    public InteractionType CurrentType { get; private set; } = InteractionType.Grab;

    // Private
    private float _palmSize = 0.05f;   // Seeds will be spawned within the player's palm
    private bool _isHeld = false;   // Is this cluster being held?
    private Rigidbody _rb;          // This object's Rigidbody component

    // Constant
    private const string DEFAULT_LAYER = "Default";

    // PROPERTIES

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();

        _seedParent.SetActive(_isHeld);
        _packObject.SetActive(!_isHeld);
    }

    private void Start()
    {
        SpawnSeeds();
    }

    // Spawn the seed visuals to be shown within the player's hand
    private void SpawnSeeds()
    {
        for (int i = 0; i < _seedCount; i++)
        {
            Transform seed = Instantiate(_seedPrefab).transform;
            seed.SetParent(_seedParent.transform);
            seed.localPosition = new Vector3(Random.Range(0, _palmSize), Random.Range(0, _palmSize));
            seed.Rotate(Vector3.right * Random.Range(0, 360f));
        }
    }
    
    // Grab pack & mt seeds into hand (change visual)
    public bool ExecuteAction(GameObject interactor, HandSide hand, Transform handTransform, Transform targetTransform = null)
    {
        if (CurrentType == InteractionType.Grab)
        {
            // 1. Parent object to the hand (Assume interactor has a way to get hand transforms)
            transform.SetParent(handTransform);
            transform.localPosition = Vector3.zero;

            // 2. Disable physcis while held
            _rb.isKinematic = true;
            _rb.useGravity = false;

            // 3. Change layer so SmartTargetDetector stops highlighting it
            gameObject.layer = LayerMask.NameToLayer(DEFAULT_LAYER);

            // 4. Transition State so the next click triggers "Use"
            CurrentType = InteractionType.Use;
            ToggleIsHeld();

            // (VR) Send strong haptics to controllers
            if (hand == HandSide.Left && !Globals.isDesktopMode)
                PlayerManager.Instance.VRLeftHaptics.SendHapticImpulse(0.5f, 0.25f);
            else if (hand == HandSide.Right && !Globals.isDesktopMode)
                PlayerManager.Instance.VRRightHaptics.SendHapticImpulse(0.5f, 0.25f);

            return true;
        }

        // Check if pack is held
        if (CurrentType == InteractionType.Use && targetTransform != null)
        {
            // Check if object being looked at is a crop space and that there are seeds left
            if (targetTransform.TryGetComponent(out CropSpace cropSpace) && _seedCount > 0)
            {
                // Check if space is available
                if (cropSpace.Occupied) return false;

                // Plant the seed
                cropSpace.PlantCrop(_seedData);
                _seedCount--;
                _seedParent.transform.GetChild(_seedCount).gameObject.SetActive(false);

                // Drop and disable this pack if there are no seeds left
                if (_seedCount <= 0)
                {
                    OnDropped(hand);
                    gameObject.SetActive(false);
                }

                // (VR) Send weak haptics to controllers
                if (hand == HandSide.Left && !Globals.isDesktopMode)
                    PlayerManager.Instance.VRLeftHaptics.SendHapticImpulse(0.25f, 0.1f);
                else if (hand == HandSide.Right && !Globals.isDesktopMode)
                    PlayerManager.Instance.VRRightHaptics.SendHapticImpulse(0.25f, 0.1f);

                return true;
            }
        }

        return false;
    }

    // Store seeds (change visual) and drop pack 
    public void OnDropped(HandSide hand)
    {
        // 1. Remove the parent so it falls loose in the world
        transform.SetParent(null);

        // 2. Re-enable physics so it drops to the ground
        _rb.isKinematic = false;
        _rb.useGravity = true;

        // 3. Reset layer so it can be targeted and outlined again
        gameObject.layer = LayerMask.NameToLayer("Interactable");

        // 4. Reset state back to Grab
        CurrentType = InteractionType.Grab;
        ToggleIsHeld();

        // (VR) Send weak haptics to controllers
        if (hand == HandSide.Left && !Globals.isDesktopMode)
            PlayerManager.Instance.VRLeftHaptics.SendHapticImpulse(0.25f, 0.1f);
        else if (hand == HandSide.Right && !Globals.isDesktopMode)
            PlayerManager.Instance.VRRightHaptics.SendHapticImpulse(0.25f, 0.1f);
    }

    #region Helpers
    // Change cluster visual
    private void ToggleIsHeld()
    {
        _isHeld = !_isHeld;
        _seedParent.SetActive(_isHeld);
        _packObject.SetActive(!_isHeld);
    }
    #endregion
}
