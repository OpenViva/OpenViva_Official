using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class BodyPartTouchDetector : MonoBehaviour
    {
        [SerializeField] private CharacterRagdollBridge bridge;
        [SerializeField, Min(0f)] private float snapDistance = 0.15f;
        [SerializeField, Min(0.01f)] private float rayDistance = 1.5f;
        [SerializeField] private LayerMask rayMask = -1;

        private void Awake()
        {
            if (TryGetComponent(out CharacterRagdollBridge foundBridge))
            {
                bridge = foundBridge;
            }
        }

        public bool TryResolveCollider(Collider collider, out HumanBodyBones bone, out BodyRegion region)
        {
            bone = HumanBodyBones.Head;
            region = BodyRegion.Other;

            if (bridge == null || collider == null || !bridge.IsOwnPhysicalTransform(collider.transform))
            {
                return false;
            }
            if (!bridge.TryResolvePhysicalBone(collider.transform, out bone))
            {
                return false;
            }

            region = BodyRegionUtil.FromBone(bone);
            return true;
        }

        public bool TryResolvePoint(Vector3 worldPoint, out HumanBodyBones bone, out BodyRegion region)
        {
            bone = HumanBodyBones.Head;
            region = BodyRegion.Other;

            Collider nearest = bridge != null ? bridge.GetNearestPhysicalCollider(worldPoint) : null;
            if (nearest == null) return false;

            float distance = nearest.bounds.SqrDistance(worldPoint);
            if (distance > snapDistance * snapDistance) return false;

            return TryResolveCollider(nearest, out bone, out region);
        }

        public bool TryResolveRay(Ray ray, out HumanBodyBones bone, out BodyRegion region)
        {
            bone = HumanBodyBones.Head;
            region = BodyRegion.Other;

            if (!Physics.Raycast(ray, out RaycastHit hit, rayDistance, rayMask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            return TryResolveCollider(hit.collider, out bone, out region);
        }
    }
}