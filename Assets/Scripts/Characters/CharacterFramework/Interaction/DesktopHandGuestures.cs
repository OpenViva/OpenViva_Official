using UnityEngine;
using UnityEngine.InputSystem;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class DesktopHandGuestures : MonoBehaviour
    {
        public enum Gesture
        {
            None,
            Wave,
            Come,
            Point,
            Present,
            Poke,
            ThumbsUp,
            Fist,
            Pinch,
            Headpat,
        }

        [SerializeField] private DesktopHeadpatHand headpatHand;
        [SerializeField] private Transform fingerRoot;
        [SerializeField] private Transform[] manualBones = new Transform[15];

        [Header("Finger Curl")]
        [SerializeField] private Vector3 curlAxis = Vector3.right;
        [SerializeField, Min(0f)] private float degreesPerJoint = 80f;
        [SerializeField] private bool invertCurl = false;

        [Header("Timing")]
        [SerializeField, Min(0.1f)] private float poseBlendSpeed = 6f;
        [SerializeField, Min(0f)] private float gestureCooldown = 0.5f;

        private Player _player;
        private HandFingerRig rig;
        private readonly float[] curls = new float[HandFingerRig.Fingers];
        private readonly float[] target = new float[HandFingerRig.Fingers];
        private Gesture current = Gesture.None;
        private float gestureTime;
        private float gestureDuration;
        private float cooldownTimer;

        public Gesture Current => current;
        public string FingerReport => rig != null ? rig.Report : "not set up";

        private void Awake()
        {
            _player = FindFirstObjectByType<Player>();

            rig = new HandFingerRig(fingerRoot, manualBones, curlAxis, degreesPerJoint, invertCurl);
            if (!rig.IsValid)
            {
                Debug.LogWarning($"[Desk Hand Gestures] Finger bones not all found: {rig.Report}", this);
            }
        }

        private void Start()
        {
            AssignGestureInputs();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            cooldownTimer = Mathf.Max(0f, cooldownTimer - deltaTime);

            gestureTime += deltaTime;
            if ((current == Gesture.Wave || current == Gesture.Come || current == Gesture.ThumbsUp) && gestureTime >= gestureDuration)
            {
                current = Gesture.None;
            }

            if (headpatHand != null && headpatHand.SnapWeight > 0f)
            {
                current = Gesture.Headpat;
            }
            else if (current == Gesture.Headpat)
            {
                current = Gesture.None;
            }

            EvaluatePose();
            for (int f = 0; f < HandFingerRig.Fingers; f++)
            {
                curls[f] = Mathf.MoveTowards(curls[f], target[f], poseBlendSpeed * deltaTime);
            }
        }

        private void LateUpdate()
        {
            rig?.Apply(curls); // Apply after animator and head look
        }

        private bool CanGesture()
        {
            return headpatHand != null && headpatHand.IsPresent && headpatHand.SnapWeight <= 0f;
        }

        private void StartTimed(Gesture gesture, float seconds)
        {
            if (cooldownTimer > 0f) return;
            current = gesture;
            gestureTime = 0f;
            gestureDuration = seconds;
            cooldownTimer = gestureCooldown;
        }

        private void StartHold(Gesture gesture)
        {
            current = gesture;
            gestureTime = 0f;
            gestureDuration = float.MaxValue;
        }

        private void StopHold(Gesture gesture)
        {
            if (current == gesture)
            {
                current = Gesture.None;
            }
        }

        private void TogglePresent()
        {
            if (cooldownTimer > 0f) return;
            current = current == Gesture.Present ? Gesture.None : Gesture.Present;
            gestureTime = 0f;
            gestureDuration = float.MaxValue;
            cooldownTimer = gestureCooldown;
        }

        private void EvaluatePose()
        {
            switch (current)
            {
                case Gesture.Wave:
                    {
                        float wave = Mathf.Sin(gestureTime * 6f) * 0.15f;
                        Set(Clamp01(0.1f + wave), Clamp01(0.05f + wave * 0.8f), Clamp01(0.05f + wave), Clamp01(0.05f - wave * 0.5f), Clamp01(0.1f - wave));
                        break;
                    }
                case Gesture.Come:
                    {
                        float beck = (Mathf.Sin(gestureTime * 5f) + 1f) * 0.5f;
                        Set(0.4f, beck, beck * 0.8f, 0.65f, 0.75f);
                        break;
                    }
                case Gesture.Point:
                case Gesture.Poke:
                    Set(0.75f, 0f, 1f, 1f, 1f);
                    break;
                case Gesture.Present:
                    Set(0.15f, 0f, 0f, 0f, 0.05f);
                    break;
                case Gesture.ThumbsUp:
                    Set(0f, 1f, 1f, 1f, 1f);
                    break;
                case Gesture.Fist:
                    Set(1f, 1f, 1f, 1f, 1f);
                    break;
                case Gesture.Pinch:
                    Set(0.5f, 0.48f, 0.22f, 0.18f, 0.14f);
                    break;
                case Gesture.Headpat:
                    Set(0.10f, 0.16f, 0.20f, 0.20f, 0.22f);
                    break;
                default:
                    Set(0f, 0f, 0f, 0f, 0f);
                    break;
            }
        }

        private void Set(float thumb, float index, float middle, float ring, float pinky)
        {
            target[0] = thumb;
            target[1] = index;
            target[2] = middle;
            target[3] = ring;
            target[4] = pinky;
        }

        private static float Clamp01(float v) => Mathf.Clamp01(v);

        void OnAction1(InputAction.CallbackContext ctx)
        {
            if (ctx.performed && CanGesture()) StartTimed(Gesture.Wave, 1.5f);
        }
        void OnAction2(InputAction.CallbackContext ctx)
        {
            if (ctx.performed && CanGesture()) StartTimed(Gesture.Come, 1.2f);
        }
        void OnAction3(InputAction.CallbackContext ctx)
        {
            if (ctx.performed && CanGesture()) StartHold(Gesture.Point);
            if (ctx.canceled && CanGesture()) StopHold(Gesture.Point);
        }
        void OnAction4(InputAction.CallbackContext ctx)
        {
            if (ctx.performed && CanGesture()) TogglePresent();
        }
        void OnAction5(InputAction.CallbackContext ctx)
        {
            if (ctx.performed && CanGesture()) StartHold(Gesture.Poke);
            if (ctx.canceled && CanGesture()) StopHold(Gesture.Poke);
        }
        void OnAction6(InputAction.CallbackContext ctx)
        {
            if (ctx.performed && CanGesture()) StartTimed(Gesture.ThumbsUp, 1.5f);
        }
        void OnAction7(InputAction.CallbackContext ctx)
        {
            if (ctx.performed && CanGesture()) StartHold(Gesture.Fist);
            if (ctx.canceled && CanGesture()) StopHold(Gesture.Fist);
        }
        void OnAction8(InputAction.CallbackContext ctx)
        {
            if (ctx.performed && CanGesture()) StartHold(Gesture.Pinch);
            if (ctx.canceled && CanGesture()) StopHold(Gesture.Pinch);
        }
        void OnAction9(InputAction.CallbackContext ctx)
        {
            // Action9, nothing yet
        }

        private void AssignGestureInputs()
        {
            _player.Controls.Gestures_Desktop.Action1.performed += ctx => OnAction1(ctx);
            _player.Controls.Gestures_Desktop.Action2.performed += ctx => OnAction2(ctx);
            _player.Controls.Gestures_Desktop.Action3.performed += ctx => OnAction3(ctx);
            _player.Controls.Gestures_Desktop.Action3.canceled += ctx => OnAction3(ctx);
            _player.Controls.Gestures_Desktop.Action4.performed += ctx => OnAction4(ctx);
            _player.Controls.Gestures_Desktop.Action5.performed += ctx => OnAction5(ctx);
            _player.Controls.Gestures_Desktop.Action5.canceled += ctx => OnAction5(ctx);
            _player.Controls.Gestures_Desktop.Action6.performed += ctx => OnAction6(ctx);
            _player.Controls.Gestures_Desktop.Action7.performed += ctx => OnAction7(ctx);
            _player.Controls.Gestures_Desktop.Action7.canceled += ctx => OnAction7(ctx);
            _player.Controls.Gestures_Desktop.Action8.performed += ctx => OnAction8(ctx);
            _player.Controls.Gestures_Desktop.Action8.canceled += ctx => OnAction8(ctx);
        }
    }
}