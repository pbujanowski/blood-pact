using System.Numerics;

namespace BloodPact.Core.Ecs.Components;

public struct MeleeAttackComponent
{
    public float Damage;
    public float Range;
    public float HalfAngleRadians;
    public float CooldownSeconds;
    public float CooldownRemaining;
    public float WindupSeconds;
    public float ActiveSeconds;
    public float RecoverySeconds;
    public float PhaseRemainingSeconds;
    public Vector2 ActiveDirection;
    public MeleeAttackPhase Phase;
}
