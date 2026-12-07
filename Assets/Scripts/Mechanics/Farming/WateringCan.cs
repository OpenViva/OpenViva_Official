using UnityEngine;
using Viva.Interaction;

public class WateringCan : MonoBehaviour, IItemInteractable
{
    public InteractionType CurrentType { get; private set; } = InteractionType.Grab;

    private Rigidbody _rb;
    private bool _isPouring = false;
    private Animator _animator;
    private const string ANIMATOR_PARAM = "IsPouring";

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _animator = GetComponent<Animator>();
    }

    public bool ExecuteAction(GameObject interactor, HandSide hand, Transform handTransform)
    {
        if (CurrentType == InteractionType.Grab)
        {
            Debug.Log($"Grabbed Flashlight with {hand} hand.");

            // 1. Parent object to the hand (Assume interactor has a way to get hand transforms)
            transform.SetParent(handTransform);
            transform.localPosition = Vector3.zero;

            // 2. Disable physics while held
            _rb.isKinematic = true;
            _rb.useGravity = false;

            // 2. Change layer so SmartTargetDetector stops highlighting it
            gameObject.layer = LayerMask.NameToLayer("Default");

            // 3. Transition State so the next click triggers "Use"
            CurrentType = InteractionType.Use;

            // (VR) Send strong haptics to controllers
            if (hand == HandSide.Left && !Globals.isDesktopMode) PlayerManager.Instance.VRLeftHaptics.SendHapticImpulse(0.5f, 0.25f);
            else if (hand == HandSide.Right && !Globals.isDesktopMode) PlayerManager.Instance.VRRightHaptics.SendHapticImpulse(0.5f, 0.25f);

            return true;
        }
        else if (CurrentType == InteractionType.Use)
        {
            _isPouring = !_isPouring;
            _animator.SetBool(ANIMATOR_PARAM, _isPouring);

            // (VR) Send weak haptics to controllers
            if (hand == HandSide.Left)
                PlayerManager.Instance.VRLeftHaptics.SendHapticImpulse(0.25f, 0.1f);
            else if (hand == HandSide.Right)
                PlayerManager.Instance.VRRightHaptics.SendHapticImpulse(0.25f, 0.1f);

            return true;
        }

        return false;
    }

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

        _isPouring = false;
        _animator.SetBool(ANIMATOR_PARAM, _isPouring);

        // (VR) Send weak haptics to controllers
        if (hand == HandSide.Left && !Globals.isDesktopMode)
            PlayerManager.Instance.VRLeftHaptics.SendHapticImpulse(0.25f, 0.1f);
        else if (hand == HandSide.Right && !Globals.isDesktopMode)
            PlayerManager.Instance.VRRightHaptics.SendHapticImpulse(0.25f, 0.1f);
    }
}
