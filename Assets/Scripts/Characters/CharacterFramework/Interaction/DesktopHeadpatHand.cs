using UnityEngine;
using UnityEngine.InputSystem;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class DesktopHeadpatHand : MonoBehaviour, IHeadpatHand
    {
        [SerializeField] private Camera playerCam;
        [SerializeField] private Transform playerRoot;
        [SerializeField] private Transform visualHand;
        [SerializeField, Min(0.1f)] private float reachDistance = 0.6f;
        [SerializeField, Min(0.05f)] private float offsetRadius = 0.45f;
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.0012f;
        [SerializeField, Min(0f)] private float returnSpeed = 4f;
        [SerializeField, Min(0f)] private float snapDistance = 0.06f;
        [SerializeField, Min(0.01f)] private float releaseDistance = 0.085f;

        private Vector2 offset;
        private Vector3 position;
        private Vector3 velocity;
        private bool present;
        private bool snapped;
        private bool initizalized;

        public bool IsPresent => present;
        public Vector3 Position => position;
        public Quaternion Rotation => playerCam != null ? playerCam.transform.rotation : Quaternion.identity;
        public Vector3 Velocity => velocity;
        public Transform Owner => playerRoot;
        public HandSide Side => HandSide.Right;
        public float SnapDistance => snapDistance;
        public float ReleaseDistance => releaseDistance;

        private void OnValidate()
        {
            if (snapDistance >= releaseDistance)
            {
                snapDistance = Mathf.Max(0f, releaseDistance - 0.01f);
            }
        }

        private void Awake()
        {
            if (playerCam == null)
            {
                playerCam = Camera.main;
            }

            if (playerCam == null)
            {
                Debug.LogError("[Desktop Headpat] No camera found!", this);
            }

            if (playerRoot == null)
            {
                playerRoot = transform;
            }
        }

        private void Update()
        {
            if (playerCam == null) return;

            float deltaTime = Time.deltaTime;
            Transform cam = playerCam.transform;

            Mouse mouse = Mouse.current;
            present = mouse != null && mouse.rightButton.isPressed;

            if (present)
            {
                offset += mouse.delta.ReadValue() * mouseSensitivity;
                if (offset.magnitude > offsetRadius)
                {
                    offset = offset.normalized * offsetRadius;
                }
            }
            else
            {
                offset = Vector2.Lerp(offset, Vector2.zero, returnSpeed * deltaTime);
            }

            Vector3 newPosition = cam.position + cam.forward * reachDistance + cam.right * offset.x + cam.up * offset.y;
            if (initizalized && deltaTime > 0f)
            {
                velocity = (newPosition - position) / deltaTime;
            }
            position = newPosition;
            initizalized = true;

            if (!snapped && visualHand != null)
            {
                visualHand.SetPositionAndRotation(position, Rotation);
            }
        }

        public void ApplySnapPose(Vector3 position, Quaternion rotation, float blend)
        {
            snapped = true;
            if (visualHand != null)
            {
                visualHand.SetPositionAndRotation(position, rotation);
            }
        }

        public void ReleaseSnapPose()
        {
            snapped = false;
            if (visualHand != null)
            {
                visualHand.SetPositionAndRotation(position, Rotation);
            }
        }
    }
}