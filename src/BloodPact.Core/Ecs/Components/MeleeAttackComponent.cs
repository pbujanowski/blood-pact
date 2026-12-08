namespace BloodPact.Core.Ecs.Components;

public struct MeleeAttackComponent
{
    public float Damage;
    public float Range;
    public float HalfAngleRadians;
    public float CooldownSeconds;
    public float CooldownRemaining;
}
