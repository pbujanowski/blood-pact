using System.Numerics;

namespace BloodPact.Core.Ecs.Components;

public struct AiStateComponent
{
    public AiState State;
    public Vector2 HomePosition;
    public Vector2 PatrolOffset;
    public float PatrolSpeed;
    public float ChaseSpeed;
    public float AggroRange;
    public float LeashRange;
    public float AttackRange;
    public bool PatrolForward;
    public float BarkCooldownRemaining;
}
