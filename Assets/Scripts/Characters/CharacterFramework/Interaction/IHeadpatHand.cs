using UnityEngine;

namespace Viva.CharacterFramework
{
    public interface IHeadpatHand
    {
        bool IsPresent { get; }
        Vector3 Position { get; }
        Quaternion Rotation { get; }
        Vector3 Velocity { get; }
        float PalmRadius { get; }
        bool IsKeyboardHand { get; }
        Transform Owner { get; }
        HandSide Side { get; }
        float SnapWeight { get; }
        Vector3 SnapPosition { get; }
        Quaternion SnapRotation { get; }
        void ApplySnapPose(Vector3 position, Quaternion rotation, float blend);
        void ReleaseSnapPose();
        void IgnoreCollidersOf(Collider[] colliders);
    }
}