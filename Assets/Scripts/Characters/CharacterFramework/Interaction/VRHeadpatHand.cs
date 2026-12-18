using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class VRHeadpatHand : MonoBehaviour, IHeadpatHand
    {
        [SerializeField] private Transform trackedHand;
        [SerializeField] private Transform playerRoot;
        [SerializeField] private HandSide side = HandSide.Right;
        [SerializeField] private Transform snapTarget;
        [SerializeField, Min(0f)] private float snapDistance = 0.02f;
        [SerializeField, Min(0.01f)] private float releaseDistance = 0.04f;

        private bool gripHeld;
        private Vector3 velocity;
        private Vector3 lastPosition;
        private bool initialized;

        public float SnapWeight { get; private set; }

        public bool IsPresent => gripHeld && trackedHand != null;
        public Vector3 Position => trackedHand != null ? trackedHand.position : Vector3.zero;
        public Quaternion Rotation => trackedHand != null ? trackedHand.rotation : Quaternion.identity;
        public Vector3 Velocity => velocity;
        public Transform Owner => playerRoot != null ? playerRoot : transform;
        public HandSide Side => side;
        public float SnapDistance => snapDistance;
        public float ReleaseDistance => releaseDistance;

        private void OnValidate()
        {
            if (snapDistance >= releaseDistance)
            {
                snapDistance = Mathf.Max(0f, releaseDistance - 0.005f);
            }
        }

        public void SetGripHeld(bool held)
        {
            gripHeld = held;
        }

        private void Update()
        {
            if (trackedHand == null) return;

            float deltaTime = Time.deltaTime;
            Vector3 current = trackedHand.position;
            if (initialized && deltaTime> 0f)
            {
                velocity = (current - lastPosition) / deltaTime;
            }
            lastPosition = current;
            initialized = true;
        }

        public void ApplySnapPose(Vector3 position, Quaternion rotation, float blend)
        {
            SnapWeight = blend;
            if (snapTarget != null)
            {
                snapTarget.SetPositionAndRotation(position, rotation);
            }
        }

        public void ReleaseSnapPose()
        {
            SnapWeight = 0f;
        }
    }
}