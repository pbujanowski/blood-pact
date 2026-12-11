namespace BloodPact.Core.Ecs.Components;

public enum CharacterGender : byte
{
    Male = 0,
    Female = 1
}

public struct CharacterIdentityComponent
{
    public string Name;
    public int BloodlineIndex;
    public int FlawIndex;
    public CharacterGender Gender;
    public byte OutfitIndex;
    public byte FacialDetailIndex;
    public byte AccessoryIndex;
}
