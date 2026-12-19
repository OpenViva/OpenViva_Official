using System.Collections.Generic;
using UnityEngine;

namespace Viva.Interaction
{
    public class PlayerInteractionHandler : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SmartTargetDetector detector;

        protected Player _player;

        // Tracks what each hand is currently holding
        private Dictionary<HandSide, IItemInteractable> heldObjects = new();
        private bool _isDropModifierHeld = false;

        private void Awake()
        {
            heldObjects[HandSide.Left] = null;
            heldObjects[HandSide.Right] = null;
        }

        private void Start()
        {
            _player = FindFirstObjectByType<Player>();
            detector = GetComponent<SmartTargetDetector>();

            AssignInputs();
        }

        private void ProcessInteraction(HandSide hand, bool isVRDropButtonPressed = false)
        {
            IPointerSource pointerSource = detector.GetActivePointer(hand);

            // 1. If the hand is holding something, Use it.
            if (heldObjects[hand] != null)
            {
                if (_isDropModifierHeld && Globals.isDesktopMode)
                {
                    DropHeldObject(hand);
                }
                else if (isVRDropButtonPressed && !Globals.isDesktopMode)
                {
                    DropHeldObject(hand);
                }
                else
                {
                    Transform handTransform = CheckHandSide(hand);
                    GameObject worldTarget = detector.PerformCast(pointerSource);

                    // 1. World target can accept this?
                    if (worldTarget != null && worldTarget.TryGetComponent(out IItemInteractable targetInteractable))
                    {
                        if (targetInteractable.CanInteractWith(handTransform))
                        {
                            if (heldObjects[hand].ExecuteAction(gameObject, hand, handTransform, worldTarget.transform))
                            {
                                return;
                            }
                        }
                    }

                    // 2. Can this item interact with the world target?
                    if (worldTarget != null && heldObjects[hand].CanInteractWith(worldTarget.transform))
                    {
                        if (heldObjects[hand].ExecuteAction(gameObject, hand, handTransform, worldTarget.transform))
                        {
                            return;
                        }
                    }

                    // 3. Use the item itself (default)
                    if (heldObjects[hand].CurrentType == InteractionType.Use)
                    {
                        heldObjects[hand].ExecuteAction(gameObject, hand, handTransform);
                    }
                }
                return;
            }

            // IF in VR and hand is empty, end interaction
            if (isVRDropButtonPressed && !Globals.isDesktopMode) return;

            // 2. If hand is empty, check the world.
            GameObject target = detector.PerformCast(pointerSource);

            if (target != null && target.TryGetComponent(out IItemInteractable interactable))
            {
                Transform handTransform = CheckHandSide(hand);
                bool success = interactable.ExecuteAction(gameObject, hand, handTransform);

                // 3. If the interaction was a Grab and it succeeded, register it to the hand
                if (success && interactable.CurrentType != InteractionType.Interact)
                {
                    heldObjects[hand] = interactable;

                    // Disable outline script when grabbing
                    target.GetComponent<Outline>().enabled = false;
                }
            }
        }

        private void DropHeldObject(HandSide hand)
        {
            IItemInteractable interactable = heldObjects[hand];
            if (interactable != null)
            {
                interactable.OnDropped(hand);

                ReleaseObject(hand);
            }
        }

        // Public method allowing objects to free up the hand
        public void ReleaseObject(HandSide hand)
        {
            heldObjects[hand] = null;
        }

        private void OnDesktopLeftGrab()
        {
            if (!Globals.isDesktopMode) return;
            ProcessInteraction(HandSide.Left);
        }

        private void OnDesktopRightGrab()
        {
            if (!Globals.isDesktopMode) return;
            ProcessInteraction(HandSide.Right);
        }

        private void OnVRLeftGrab()
        {
            if (Globals.isDesktopMode) return;
            ProcessInteraction(HandSide.Left);
        }

        private void OnVRRightGrab()
        {
            if (Globals.isDesktopMode) return;
            ProcessInteraction(HandSide.Right);
        }

        private void OnVRLeftDrop()
        {
            if (Globals.isDesktopMode) return;
            ProcessInteraction(HandSide.Left, true);
        }

        private void OnVRRightDrop()
        {
            if (Globals.isDesktopMode) return;
            ProcessInteraction(HandSide.Right, true);
        }

        #region Helper Methods
        private void AssignInputs()
        {
            _player.Controls.Viva.Run.started += context => _isDropModifierHeld = true;
            _player.Controls.Viva.Run.canceled += context => _isDropModifierHeld = false;

            _player.Controls.Viva.DesktopLeftGrab.performed += context => OnDesktopLeftGrab();
            _player.Controls.Viva.DesktopRightGrab.performed += context => OnDesktopRightGrab();

            _player.Controls.Viva.VRLeftGrab.performed += context => OnVRLeftGrab();
            _player.Controls.Viva.VRRightGrab.performed += context => OnVRRightGrab();

            _player.Controls.Viva.VRLeftDrop.performed += context => OnVRLeftDrop();
            _player.Controls.Viva.VRRightDrop.performed += context => OnVRRightDrop();
        }

        private Transform CheckHandSide(HandSide hand)
        {
            return hand switch
            {
                HandSide.Any => detector.rightHandTransform,
                HandSide.Left => detector.leftHandTransform,
                HandSide.Right => detector.rightHandTransform,
                _ => detector.rightHandTransform,
            };
        }
        #endregion
    }
}