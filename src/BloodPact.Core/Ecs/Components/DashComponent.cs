using System.Numerics;

namespace BloodPact.Core.Ecs.Components;

public struct DashComponent
{
    public bool IsRequested;
    public Vector2 Direction;
    public float Speed;
    public float DurationSeconds;
    public float CooldownSeconds;
    public float InvulnerabilitySeconds;
    public float RemainingSeconds;
    public float CooldownRemaining;
}
