using System.Numerics;

namespace BloodPact.Core.Ecs.Components;

public struct MeleeAttackRequestComponent
{
    public bool IsRequested;
    public Vector2 Direction;
}
