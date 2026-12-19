using System;
using UnityEngine;

namespace Viva.CharacterFramework
{
    public interface IBoneImpactSource
    {
        event Action<HumanBodyBones, Vector3> BoneImpacted;
    }
}