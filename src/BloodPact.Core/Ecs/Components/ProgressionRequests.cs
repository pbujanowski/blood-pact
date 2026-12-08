namespace BloodPact.Core.Ecs.Components;

public enum AttributeKind : byte
{
    Strength,
    Dexterity,
    Vitality,
    BloodPotency,
    Occultism
}

public struct AttributeAllocationRequestComponent
{
    public bool HasRequest;
    public AttributeKind Attribute;
}

public struct PowerUnlockRequestComponent
{
    public bool HasRequest;
    public VampiricPowerFlags Power;
}
