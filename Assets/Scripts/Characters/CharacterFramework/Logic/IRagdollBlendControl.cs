using UnityEngine;

namespace Viva.CharacterFramework
{
    public interface IRagdollBlendControl
    {
        bool IsAvailable { get; }
        void SetIKTarget(HumanBodyBones bone, Transform target, float weight);
        void ClearIKTargets();
        void RecoverToKeyframes(float duration);
        void SetPhysicsSuspended(bool suspend);
        void SetFullRagdoll(bool active);
    }
}