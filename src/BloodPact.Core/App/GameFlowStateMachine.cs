using BloodPact.Core.Settings;

namespace BloodPact.Core.App;

public sealed class GameFlowStateMachine
{
    public GameFlowState State { get; private set; } = GameFlowState.MainMenu;
    public MenuScreen ActiveMenu { get; private set; } = MenuScreen.MainMenu;
    public MenuScreen OptionsReturnMenu { get; private set; } = MenuScreen.MainMenu;
    public GameSettings Settings { get; private set; }
    public bool ExitRequested { get; private set; }
    public bool NewGameRequested { get; private set; }
    public bool ReturnToMainMenuRequested { get; private set; }
    public bool CharacterCreatorResetRequested { get; private set; }

    public GameFlowStateMachine(GameSettings? settings = null)
    {
        Settings = (settings ?? GameSettings.CreateDefault()).Normalized();
    }

    public bool IsGameplayActive => State == GameFlowState.Playing && ActiveMenu == MenuScreen.None;

    public void ClearTransientRequests()
    {
        NewGameRequested = false;
        ReturnToMainMenuRequested = false;
    }

    public void ApplySettings(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Settings = settings.Normalized();
    }

    /// <summary>Enters the character creator from the main menu and requests a fresh builder.</summary>
    public void BeginCharacterCreator()
    {
        State = GameFlowState.CharacterCreator;
        ActiveMenu = MenuScreen.None;
        NewGameRequested = false;
        ExitRequested = false;
        CharacterCreatorResetRequested = true;
    }

    /// <summary>Completes the pact and requests a brand new gameplay session.</summary>
    public void ConfirmPact()
    {
        if (State != GameFlowState.CharacterCreator)
        {
            return;
        }

        State = GameFlowState.Playing;
        ActiveMenu = MenuScreen.None;
        OptionsReturnMenu = MenuScreen.PauseMenu;
        NewGameRequested = true;
        ExitRequested = false;
    }

    /// <summary>Leaves the character creator, returning to the main menu and clearing builder state.</summary>
    public void CancelCharacterCreator()
    {
        if (State != GameFlowState.CharacterCreator)
        {
            return;
        }

        State = GameFlowState.MainMenu;
        ActiveMenu = MenuScreen.MainMenu;
        OptionsReturnMenu = MenuScreen.MainMenu;
        CharacterCreatorResetRequested = true;
    }

    /// <summary>Clears the pending builder reset once the creator has consumed it.</summary>
    public void AcknowledgeCharacterCreatorReset()
    {
        CharacterCreatorResetRequested = false;
    }

    public void StartNewGame()
    {
        State = GameFlowState.Playing;
        ActiveMenu = MenuScreen.None;
        OptionsReturnMenu = MenuScreen.PauseMenu;
        NewGameRequested = true;
        ExitRequested = false;
    }

    public void Pause()
    {
        if (State != GameFlowState.Playing)
        {
            return;
        }

        State = GameFlowState.Paused;
        ActiveMenu = MenuScreen.PauseMenu;
        OptionsReturnMenu = MenuScreen.PauseMenu;
    }

    public void Resume()
    {
        if (State != GameFlowState.Paused)
        {
            return;
        }

        State = GameFlowState.Playing;
        ActiveMenu = MenuScreen.None;
    }

    public void OpenOptions()
    {
        OptionsReturnMenu = ActiveMenu == MenuScreen.Options ? OptionsReturnMenu : ActiveMenu;
        ActiveMenu = MenuScreen.Options;
        if (State == GameFlowState.Playing)
        {
            State = GameFlowState.Paused;
        }
    }

    public void BackFromOptions()
    {
        if (ActiveMenu != MenuScreen.Options)
        {
            return;
        }

        ActiveMenu = OptionsReturnMenu == MenuScreen.None ? MenuScreen.MainMenu : OptionsReturnMenu;
        State = ActiveMenu == MenuScreen.PauseMenu ? GameFlowState.Paused : GameFlowState.MainMenu;
        if (ActiveMenu == MenuScreen.PauseMenu)
        {
            OptionsReturnMenu = MenuScreen.PauseMenu;
        }
    }

    public void ReturnToMainMenu()
    {
        State = GameFlowState.MainMenu;
        ActiveMenu = MenuScreen.MainMenu;
        OptionsReturnMenu = MenuScreen.MainMenu;
        ReturnToMainMenuRequested = true;
    }

    public void RequestExit()
    {
        ExitRequested = true;
    }

    public void HandleMenuAction(MenuAction action)
    {
        switch (action)
        {
            case MenuAction.NewGame:
                BeginCharacterCreator();
                break;
            case MenuAction.Resume:
                Resume();
                break;
            case MenuAction.OpenOptions:
                OpenOptions();
                break;
            case MenuAction.Back:
                if (State == GameFlowState.CharacterCreator)
                {
                    CancelCharacterCreator();
                }
                else if (ActiveMenu == MenuScreen.Options)
                {
                    BackFromOptions();
                }
                break;
            case MenuAction.MainMenu:
                ReturnToMainMenu();
                break;
            case MenuAction.ExitGame:
                RequestExit();
                break;
            case MenuAction.None:
            default:
                break;
        }
    }
}
