namespace BloodPact.Core.App;

public enum GameFlowState : byte
{
    MainMenu = 0,
    Playing = 1,
    Paused = 2,
    CharacterCreator = 3
}

public enum MenuScreen : byte
{
    None = 0,
    MainMenu = 1,
    PauseMenu = 2,
    Options = 3
}

public enum MenuAction : byte
{
    None = 0,
    NewGame = 1,
    Resume = 2,
    OpenOptions = 3,
    Back = 4,
    MainMenu = 5,
    ExitGame = 6
}
