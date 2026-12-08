namespace BloodPact.Core.Ui.Components;

public enum UiScreen : byte
{
    None = 0,
    CharacterSheet = 1,
    PowerTree = 2
}

public struct UiScreenTagComponent
{
    public UiScreen Screen;
    public bool IsRoot;
}
