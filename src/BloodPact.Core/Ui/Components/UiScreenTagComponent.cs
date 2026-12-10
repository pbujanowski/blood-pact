namespace BloodPact.Core.Ui.Components;

public enum UiScreen : byte
{
    None = 0,
    CharacterSheet = 1,
    PowerTree = 2,
    QuestLog = 3,
    Dialogue = 4,
    MainMenu = 5,
    PauseMenu = 6,
    OptionsMenu = 7,
    CharacterCreator = 8
}

public struct UiScreenTagComponent
{
    public UiScreen Screen;
    public bool IsRoot;
}
