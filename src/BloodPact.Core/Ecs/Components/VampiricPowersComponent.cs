namespace BloodPact.Core.Ecs.Components;

public enum VampiricBranch : byte
{
    Crimson,
    Shadow,
    Beast
}

[Flags]
public enum VampiricPowerFlags : uint
{
    None = 0,
    BloodLance = 1 << 0,
    CrimsonNova = 1 << 1,
    LifeDrainAura = 1 << 2,
    MistStep = 1 << 3,
    BatSwarm = 1 << 4,
    ShadowCloak = 1 << 5,
    ClawsFrenzy = 1 << 6,
    WolfSprint = 1 << 7,
    FearHowl = 1 << 8
}

public readonly record struct VampiricPowerDefinition(
    VampiricPowerFlags Flag,
    VampiricBranch Branch,
    string Name,
    int Cost,
    VampiricPowerFlags Prerequisite);

public struct VampiricPowersComponent
{
    public int AvailableSkillPoints;
    public VampiricPowerFlags UnlockedPowers;
    public float ActivePowerCooldownSeconds;
    public float ActivePowerCooldownRemaining;
    public float ActivePowerBloodCost;
    public float ActivePowerRadius;
    public float ActivePowerDamage;
    public bool IsPowerRequested;
}
