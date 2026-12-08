namespace BloodPact.Core.Ecs.Components;

public enum Faction : byte
{
    Player,
    Enemy,
    Neutral
}

public struct FactionComponent
{
    public Faction Value;
}
