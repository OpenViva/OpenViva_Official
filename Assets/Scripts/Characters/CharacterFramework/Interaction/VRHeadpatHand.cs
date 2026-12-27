using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class VRHeadpatHand : MonoBehaviour, IHeadpatHand
    {
        [SerializeField] private Transform trackedHand;
        [SerializeField] private Transform playerRoot;
        [SerializeField] private Transform visualHand;
        [SerializeField] private HandSide side = HandSide.Right;
        [SerializeField, Min(0.005f)] private float palmRadius = 0.04f;
        [SerializeField] private Vector3 handRotationOffset = new(0f, -90f, -90f);
        [SerializeField] private Vector3 surfaceRotationOffset = Vector3.zero;
        [SerializeField, Range(10f, 180f)] private float maxSwingDegrees = 50f;
        [SerializeField, Min(0.05f)] private float maxHandSpeed = 3f;
        [SerializeField, Min(0.1f)] private float maxHandTurnRate = 10f;

        private HeadpatPalm palm;
        private Vector3 velocity;
        private Vector3 lastPosition;
        private bool initialized;
        private bool snapped;
        private float snapWeight;
        private Vector3 snapPosition;
        private Quaternion snapRotation = Quaternion.identity;

        public float SnapWeight => snapWeight;
        public Vector3 SnapPosition => snapPosition;
        public Quaternion SnapRotation => snapRotation;
        public bool IsPresent => isActiveAndEnabled && trackedHand != null && trackedHand.gameObject.activeInHierarchy;
        public Vector3 Position => trackedHand != null ? trackedHand.position : Vector3.zero;
        public Quaternion Rotation => trackedHand != null ? trackedHand.rotation * Quaternion.Euler(handRotationOffset) : Quaternion.identity;
        public Vector3 Velocity => velocity;
        public float PalmRadius => palmRadius;
        public bool IsKeyboardHand => false;
        public Transform Owner => playerRoot != null ? playerRoot : transform;
        public HandSide Side => side;

        public Transform PalmTransform => palm != null ? palm.transform : null;

        private void Awake()
        {
            EnsurePalm();
        }

        private void Update()
        {
            EnsurePalm();

            if (trackedHand == null)
            {
                palm.SetTarget(Vector3.zero, Quaternion.identity, false);
                return;
            }

            float deltaTime = Time.deltaTime;
            Vector3 current = trackedHand.position;
            if (initialized && deltaTime > 0f)
            {
                velocity = (current - lastPosition) / deltaTime;
            }
            lastPosition = current;
            initialized = true;

            palm.SetTarget(current, Rotation, IsPresent);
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
                palm.SetTarget(Vector3.zero, Quaternion.identity, false);
            }
        }

        private void OnDestroy()
        {
            if (palm != null)
            {
                Destroy(palm.gameObject);
            }
        }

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

        public void IgnoreCollidersOf(Collider[] colliders)
        {
            EnsurePalm();
            palm.RememberCharacterColliders(colliders);
        }

        private void EnsurePalm()
        {
            if (palm == null)
            {
                palm = HeadpatPalm.Create(this, palmRadius, side.ToString());
                palm.SetSurfaceOffset(surfaceRotationOffset);
                palm.SetLimits(maxSwingDegrees, null, 0f, maxHandSpeed, maxHandTurnRate);

                if (Owner != null)
                {
                    palm.IgnorePermamently(Owner.GetComponentsInChildren<Collider>(true));
                }
            }
        }
    }
}