namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// Tracks whether the player is concealed by nocturnal shadows. Unlit players
/// open fights with a damage bonus and are harder for enemies to detect.
/// </summary>
public struct ShadowStealthComponent
{
    public bool IsInShadows;
    public float StealthDamageMultiplier;
    public float AggroRadiusMultiplier;
}
