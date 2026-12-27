using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class DesktopHeadpatHand : MonoBehaviour, IHeadpatHand
    {
        [SerializeField] private HandSide handSide = HandSide.Right;
        [SerializeField] private Camera playerCam;
        [SerializeField] private Transform playerRoot;
        [SerializeField] private Transform visualHand;
        [SerializeField] private bool createProxyWhenEmpty = true;
        [SerializeField] private Vector2 restOffset = new Vector2(0.25f, 0f);
        [SerializeField, Min(0.1f)] private float reachDistance = 0.6f;
        [SerializeField, Min(0.005f)] private float palmRadius = 0.04f;
        [SerializeField] private Vector3 handRotationOffset = new(0f, -90f, -90f);
        [SerializeField] private Vector3 surfaceRotationOffset = Vector3.zero;
        [SerializeField, Range(10f, 180f)] private float maxSwingDegrees = 50f;
        [SerializeField, Min(0.05f)] private float maxHandSpeed = 3f;
        [SerializeField, Min(0.1f)] private float maxHandTurnRate = 10f;
        [SerializeField, Min(0f)] private float cameraDistanceRadius = 0.3f;

        private GameObject proxy;
        private HeadpatPalm palm;
        private Vector3 position;
        private Vector3 velocity;
        private bool snapped;
        private bool initizalized;
        private float snapWeight;
        private Vector3 snapPosition;
        private Quaternion snapRotation = Quaternion.identity;

        public bool IsPresent => isActiveAndEnabled && playerCam != null && Globals.isDesktopMode;
        public Vector3 Position => position;
        public Quaternion Rotation => playerCam != null ? playerCam.transform.rotation * Quaternion.Euler(handRotationOffset) : Quaternion.identity;
        public Vector3 Velocity => velocity;
        public float PalmRadius => palmRadius;
        public bool IsKeyboardHand => true;
        public Transform Owner => playerRoot;
        public HandSide Side => handSide;
        public float SnapWeight => snapWeight;
        public Vector3 SnapPosition => snapPosition;
        public Quaternion SnapRotation => snapRotation;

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

            if (visualHand == null && createProxyWhenEmpty)
            {
                CreateProxy();
            }

            EnsurePalm();
        }

        private void Update()
        {
            EnsurePalm();

            if (playerCam == null)
            {
                palm.SetTarget(position, Rotation, false);
                return;
            }

            float deltaTime = Time.deltaTime;
            Transform cam = playerCam.transform;
            Vector3 newPosition = cam.position + cam.forward * reachDistance + cam.right * restOffset.x + cam.up * restOffset.y;

            if (initizalized && deltaTime > 0f)
            {
                velocity = (newPosition - position) / deltaTime;
            }

            position = newPosition;
            initizalized = true;

            palm.SetTarget(position, Rotation, IsPresent);
        }

        private void LateUpdate()
        {
            if (visualHand != null && palm != null && IsPresent)
            {
                visualHand.SetPositionAndRotation(palm.Position, palm.Rotation);
            }
        }

        private void OnDisable()
        {
            if (palm != null)
            {
                palm.EndSnap();
                palm.SetTarget(position, Rotation, false);
            }
        }

        private void OnDestroy()
        {
            if (proxy != null)
            {
                Destroy(proxy);
            }

            if (palm != null)
            {
                Destroy(palm.gameObject);
            }
        }

        #region Pose
        public void ApplySnapPose(Vector3 position, Quaternion rotation, float blend)
        {
            EnsurePalm();
            if (!snapped)
            {
                palm.BeginSnap();
            }

            snapped = true;
            snapWeight = blend;
            snapPosition = position;
            snapRotation = rotation;
            palm.SetSnapPose(position, rotation);
        }

        public void ReleaseSnapPose()
        {
            snapped = false;
            snapWeight = 0f;
            EnsurePalm();
            palm.EndSnap();
        }
        #endregion

        #region Helpers
        private void EnsurePalm()
        {
            if (palm == null)
            {
                palm = HeadpatPalm.Create(this, palmRadius, handSide.ToString());
                palm.SetSurfaceOffset(surfaceRotationOffset);
                palm.SetLimits(maxSwingDegrees, playerCam != null ? playerCam.transform : null, cameraDistanceRadius, maxHandSpeed, maxHandTurnRate);

                if (Owner != null)
                {
                    palm.IgnorePermamently(Owner.GetComponentsInChildren<Collider>(true));
                }
            }
        }

        public void IgnoreCollidersOf(Collider[] colliders)
        {
            EnsurePalm();
            palm.RememberCharacterColliders(colliders);
        }

        private void CreateProxy()
        {
            proxy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            proxy.name = $"HeadpatHandProxy ({handSide})";
            Destroy(proxy.GetComponent<Collider>());
            proxy.transform.localScale = Vector3.one * 0.08f;
            visualHand = proxy.transform;
        }
        #endregion
    }
}