namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// One fixed slot in a <see cref="StatusEffectsComponent"/>.
/// </summary>
public struct StatusEffectSlot
{
    public StatusEffectType Type;
    public float RemainingDuration;
    public float Magnitude;
}
