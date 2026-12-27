using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class HeadpatPalm : MonoBehaviour
    {
        private const float PositionTrackPerSecond = 12f;  // How fast the palm closes on its target
        private const float PositionResponsePerSecond = 15f; // How fast the velocity follows that
        private const float RotationTrackPerSecond = 12f;
        private const float RotationResponsePerSecond = 15f;
        private const float MaxAngularVelocity = 32f;
        private const float Drag = 1f;
        private const float TeleportDistanceSqr = 0.75f;
        private const float LimitResponse = 0.5f;

        // Smooth the target to fix jitter
        private const float FollowPerSecond = 25f;

        private const float SurfaceBlendInPerSecond = 5f;
        private const float SurfaceBlendOutPerSecond = 3f;
        private const float ContactGraceSeconds = 0.1f;
        private const float SurfaceSwitchAngleDeg = 25f;
        private const float SurfaceSwitchDelaySeconds = 0.25f;
        private const float SurfaceFollowPerSecond = 8f;

        private Rigidbody rb;
        private SphereCollider sphereCollider;
        private IHeadpatHand handOwner;

        private Vector3 targetPosition;
        private Quaternion targetRotation = Quaternion.identity;
        private bool hasTarget;
        private Vector3 followPosition;

        private bool snapping;
        private Vector3 snapPosition;
        private Quaternion snapRotation = Quaternion.identity;

        private readonly List<Collider> characterColliders = new();
        private readonly List<Collider> ignoredWhileSnapped = new();

        // Surface contact
        private Vector3 contactNormalSum;
        private int contactSamples;
        private float lastContactTime = float.NegativeInfinity;
        private Vector3 surfaceFacing = Vector3.zero;
        private float pendingSwitchTimer;
        private float surfaceWeight;
        private Quaternion surfaceOffset = Quaternion.identity;

        // Limits
        private float maxSwingDegrees = 50f;
        private Transform limitCenter;
        private float limitRadius = 0.3f;
        private float maxSpeed = 3f;
        private float maxTurnRate = 10f;

        // Public
        public IHeadpatHand HandOwner => handOwner;
        public SphereCollider Collider => sphereCollider;

        public Vector3 Position => transform.position;
        public Quaternion Rotation => transform.rotation;
        public float SurfaceWeight => surfaceWeight;

        public static HeadpatPalm Create(IHeadpatHand owner, float radius, string label)
        {
            GameObject go = new($"HeadpatPalm ({label})");
            HeadpatPalm palm = go.AddComponent<HeadpatPalm>();
            palm.handOwner = owner;

            palm.rb = go.AddComponent<Rigidbody>();
            palm.rb.mass = 1f;
            palm.rb.useGravity = false;
            palm.rb.linearDamping = Drag;
            palm.rb.angularDamping = Drag;
            palm.rb.maxAngularVelocity = MaxAngularVelocity;
            palm.rb.interpolation = RigidbodyInterpolation.Interpolate;
            palm.rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            float r = Mathf.Max(0.005f, radius);
            palm.rb.automaticCenterOfMass = false;
            palm.rb.centerOfMass = Vector3.zero;
            palm.rb.automaticInertiaTensor = false;
            palm.rb.inertiaTensor = Vector3.one * (0.4f * palm.rb.mass * r * r);
            palm.rb.inertiaTensorRotation = Quaternion.identity;

            palm.sphereCollider = go.AddComponent<SphereCollider>();
            palm.sphereCollider.radius = r;
            palm.sphereCollider.isTrigger = false;

            palm.sphereCollider.sharedMaterial = new PhysicsMaterial
            {
                name = "HeadpatPalm",
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            return palm;
        }

        private void FixedUpdate()
        {
            if (!hasTarget || rb == null) return;

            float dt = Time.fixedDeltaTime;
            UpdateSurface(dt);

            if (snapping)
            {
                rb.MovePosition(snapPosition);
                rb.MoveRotation(snapRotation);
                return;
            }

            followPosition = Vector3.Lerp(followPosition, targetPosition, 1f - Mathf.Exp(-FollowPerSecond * dt));

            Quaternion goalRotation = targetRotation;
            if (surfaceWeight > 0f)
            {
                goalRotation = Quaternion.Slerp(targetRotation, SurfaceRotation(), surfaceWeight);
            }

            Vector3 positionError = followPosition - rb.position;
            if (positionError.sqrMagnitude > TeleportDistanceSqr)
            {
                rb.position = followPosition;
                rb.linearVelocity = Vector3.zero;
            }
            else
            {
                Vector3 desiredVelocity = positionError * PositionTrackPerSecond;
                float fraction = 1f - Mathf.Exp(-PositionResponsePerSecond * dt);
                rb.AddForce((desiredVelocity - rb.linearVelocity) * fraction, ForceMode.VelocityChange);
            }

            Quaternion rotError = goalRotation * Quaternion.Inverse(rb.rotation);
            rotError.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }

            Vector3 desiredAngular = Mathf.Abs(angle) < 1e-3f
                ? Vector3.zero
                : axis.normalized * (angle * Mathf.Deg2Rad * RotationTrackPerSecond);
            float rotFraction = 1f - Mathf.Exp(-RotationResponsePerSecond * dt);
            rb.AddTorque((desiredAngular - rb.angularVelocity) * rotFraction, ForceMode.VelocityChange);

            if (rb.linearVelocity.sqrMagnitude > maxSpeed * maxSpeed)
            {
                rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
            }
            if (rb.angularVelocity.sqrMagnitude > maxTurnRate * maxTurnRate)
            {
                rb.angularVelocity = rb.angularVelocity.normalized * maxTurnRate;
            }

            if (Mathf.Abs(angle) > maxSwingDegrees)
            {
                Vector3 towardGoal = axis.normalized * Mathf.Sign(angle);
                float alongGoal = Vector3.Dot(rb.angularVelocity, towardGoal);
                if (alongGoal < 0f)
                {
                    rb.angularVelocity -= towardGoal * alongGoal;
                }
            }

            if (limitCenter != null && limitRadius > 0f)
            {
                Vector3 fromCenter = rb.position - limitCenter.position;
                float dist = fromCenter.magnitude;
                if (dist < limitRadius)
                {
                    Vector3 dir = dist > 1e-4f ? fromCenter / dist : limitCenter.forward;
                    float penetration = limitRadius - dist;
                    rb.AddForce(dir * (penetration * LimitResponse / dt), ForceMode.VelocityChange);
                    float inward = Vector3.Dot(rb.linearVelocity, dir);
                    if (inward < 0f)
                    {
                        rb.linearVelocity -= dir * inward;
                    }
                }
            }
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

        public void SetLimits(float maxSwing, Transform center, float radius, float speedCat, float turnCap)
        {
            maxSwingDegrees = Mathf.Max(1f, maxSwing);
            limitCenter = center;
            limitRadius = Mathf.Max(0f, radius);
            maxSpeed = Mathf.Max(0.05f, speedCat);
            maxTurnRate = Mathf.Max(0.1f, turnCap);
        }

        public void SetSurfaceOffset(Vector3 eulerOffset)
        {
            surfaceOffset = Quaternion.Euler(eulerOffset);
        }

        public void IgnorePermamently(Collider[] colliders)
        {
            if (colliders == null || sphereCollider == null) return;

            foreach (Collider c in colliders)
            {
                if (c == null || c == sphereCollider || c.isTrigger) continue;
                Physics.IgnoreCollision(sphereCollider, c, true);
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
            followPosition = rb.position;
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
            followPosition = position;
            surfaceWeight = 0f;
            surfaceFacing = Vector3.zero;
            pendingSwitchTimer = 0f;
        }

        private void UpdateSurface(float deltaTime)
        {
            bool touching = Time.time - lastContactTime <= ContactGraceSeconds;

            float goal = touching ? 1f : 0f;
            float rate = touching ? SurfaceBlendInPerSecond : SurfaceBlendOutPerSecond;
            surfaceWeight = Mathf.MoveTowards(surfaceWeight, goal, rate * deltaTime);

            if (!touching || contactSamples == 0)
            {
                if (!touching)
                {
                    pendingSwitchTimer = 0f;
                }
                return;
            }

            Vector3 desired = (-contactNormalSum).normalized;
            contactNormalSum = Vector3.zero;
            contactSamples = 0;

            if (surfaceFacing.sqrMagnitude < 1e-6f)
            {
                surfaceFacing = desired;
                return;
            }

            if (Vector3.Angle(surfaceFacing, desired) <= SurfaceSwitchAngleDeg)
            {
                surfaceFacing = Vector3.Slerp(surfaceFacing, desired, 1f - Mathf.Exp(-SurfaceFollowPerSecond * deltaTime)).normalized;
                pendingSwitchTimer = 0f;
            }
            else
            {
                pendingSwitchTimer += deltaTime;
                if (pendingSwitchTimer >= SurfaceSwitchDelaySeconds)
                {
                    surfaceFacing = desired;
                    pendingSwitchTimer = 0f;
                }
            }
        }

        private Quaternion SurfaceRotation()
        {
            Vector3 up = targetRotation * Vector3.up;
            if (Mathf.Abs(Vector3.Dot(surfaceFacing, up)) > 0.98f)
            {
                up = targetRotation * Vector3.forward;
            }

            return Quaternion.LookRotation(surfaceFacing, up) * surfaceOffset;
        }

        private void OnCollisionEnter(Collision collision) => RecordContacts(collision);
        private void OnCollisionStay(Collision collision) => RecordContacts(collision);

        private void RecordContacts(Collision collision)
        {
            lastContactTime = Time.time;
            foreach (ContactPoint point in collision.contacts)
            {
                contactNormalSum += point.normal;
                contactSamples++;
            }
        }
        #endregion
    }
}
