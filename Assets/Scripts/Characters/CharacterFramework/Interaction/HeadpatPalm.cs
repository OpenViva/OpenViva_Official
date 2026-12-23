using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class HeadpatPalm : MonoBehaviour
    {
        private const float PositionRefresh = 6f;
        private const float RotationRefresh = 4f;
        private const float Damping = 0.9f;
        private const float MaxAcceleration = 400f;
        private const float MaxAngularAceleration = 600f;

        private Rigidbody rb;
        private SphereCollider sphereCollider;
        private IHeadpatHand handOwner;

        private Vector3 targetPosition;
        private Quaternion targetRotation = Quaternion.identity;
        private bool hasTarget;

        private bool snapping;
        private Vector3 snapPosition;
        private Quaternion snapRotation = Quaternion.identity;

        private readonly List<Collider> characterColliders = new();
        private readonly List<Collider> ignoredWhileSnapped = new();

        // Public
        public IHeadpatHand HandOwner => handOwner;
        public SphereCollider Collider => sphereCollider;

        public Vector3 Position => transform.position;
        public Quaternion Rotation => transform.rotation;

        public static HeadpatPalm Create(IHeadpatHand owner, float radius, string label)
        {
            GameObject go = new($"HeadpatPalm ({label})");
            HeadpatPalm palm = go.AddComponent<HeadpatPalm>();
            palm.handOwner = owner;

            palm.rb = go.AddComponent<Rigidbody>();
            palm.rb.mass = 1f;
            palm.rb.useGravity = false;
            palm.rb.linearDamping = 0f;
            palm.rb.interpolation = RigidbodyInterpolation.Interpolate;
            palm.rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            palm.sphereCollider = go.AddComponent<SphereCollider>();
            palm.sphereCollider.radius = Mathf.Max(0.005f, radius);
            palm.sphereCollider.isTrigger = false;
            return palm;
        }

        private void FixedUpdate()
        {
            if (!hasTarget || rb == null) return;

            if (snapping)
            {
                rb.MovePosition(snapPosition);
                rb.MoveRotation(snapRotation);
                return;
            }

            Vector3 positionError = targetPosition - rb.position;
            float wp = 2f * Mathf.PI * PositionRefresh;
            Vector3 acceleration = wp * wp * positionError - 2f * Damping * wp * rb.linearVelocity;
            if (acceleration.sqrMagnitude > MaxAcceleration * MaxAcceleration)
            {
                acceleration = acceleration.normalized * MaxAcceleration;
            }
            rb.AddForce(acceleration * rb.mass, ForceMode.Force);

            Quaternion delta = targetRotation * Quaternion.Inverse(rb.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }
            Vector3 rotationError = Mathf.Abs(angle) < 1e-3f ? Vector3.zero : axis.normalized * (angle * Mathf.Deg2Rad);

            float wr = 2f * Mathf.PI * RotationRefresh;
            Vector3 angularAcceleration = wr * wr * rotationError - 2f * Damping * wr * rb.angularVelocity;
            if (angularAcceleration.sqrMagnitude > MaxAngularAceleration * MaxAngularAceleration)
            {
                angularAcceleration = angularAcceleration.normalized * MaxAngularAceleration;
            }
            rb.AddTorque(angularAcceleration, ForceMode.Acceleration);
        }

        #region Public Methods
        public void SetTarget(Vector3 position, Quaternion rotation, bool present)
        {
            if (gameObject.activeSelf != present)
            {
                gameObject.SetActive(present);
            }
            if (!present)
            {
                hasTarget = false;
                return;
            }

            targetPosition = position;
            targetRotation = rotation;
            if (!hasTarget)
            {
                Teleport(position, rotation);
                hasTarget = true;
            }
        }

        public void RememberCharacterColliders(Collider[] colliders)
        {
            if (colliders == null) return;

            foreach (Collider c in colliders)
            {
                if (c == null || c.isTrigger || c == sphereCollider)
                {
                    return;
                }

                if (!characterColliders.Contains(c))
                {
                    characterColliders.Add(c);
                }
            }
        }

        public void BeginSnap()
        {
            if (snapping || rb == null) return;

            snapping = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;

            ignoredWhileSnapped.Clear();

            foreach (Collider c in characterColliders)
            {
                if (c == null) return;

                Physics.IgnoreCollision(sphereCollider, c, true);
                ignoredWhileSnapped.Add(c);
            }
        }

        public void SetSnapPose(Vector3 position, Quaternion rotation)
        {
            snapPosition = position;
            snapRotation = rotation;
        }

        public void EndSnap()
        {
            if (!snapping) return;

            snapping = false;
            foreach (var c in ignoredWhileSnapped)
            {
                if (c != null)
                {
                    Physics.IgnoreCollision(sphereCollider, c, false);
                }
            }
            ignoredWhileSnapped.Clear();

            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        #endregion

        #region Helpers
        private void Teleport(Vector3 position, Quaternion rotation)
        {
            rb.position = position;
            rb.rotation = rotation;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, rotation);
        }
        #endregion
    }
}
