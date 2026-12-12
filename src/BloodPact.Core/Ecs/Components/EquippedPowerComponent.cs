namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// The three active bloodline powers wielded through the single power slot.
/// </summary>
public enum VampiricPowerId : byte
{
    None = 0,
    BloodLance = 1,
    ShadowStep = 2,
    BeastHowl = 3
}

/// <summary>
/// The currently slotted active power plus its cooldown and blood cost.
/// </summary>
public struct EquippedPowerComponent
{
    public VampiricPowerId ActivePower;
    public float CooldownRemaining;
    public float BaseCooldown;
    public float BloodCost;
}
