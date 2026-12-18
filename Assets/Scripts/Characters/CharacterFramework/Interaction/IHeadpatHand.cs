using UnityEngine;

namespace Viva.CharacterFramework
{
    public interface IHeadpatHand
    {
        bool IsPresent { get; }
        Vector3 Position { get; }
        Quaternion Rotation { get; }
        Vector3 Velocity { get; }
        Transform Owner { get; }
        HandSide Side { get; }
        float SnapDistance { get; }
        float ReleaseDistance { get; }
        void ApplySnapPose(Vector3 position, Quaternion rotation, float blend);
        void ReleaseSnapPose();
    }
}