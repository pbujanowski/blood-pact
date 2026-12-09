using BloodPact.Core.App;
using BloodPact.Core.Settings;

namespace BloodPact.Core.Tests.App;

public sealed class GameFlowStateMachineTests
{
    [Fact]
    public void StartNewGame_FromMainMenu_EntersPlayingState()
    {
        var flow = new GameFlowStateMachine();

        flow.StartNewGame();

        Assert.Equal(GameFlowState.Playing, flow.State);
        Assert.Equal(MenuScreen.None, flow.ActiveMenu);
        Assert.True(flow.NewGameRequested);
        Assert.True(flow.IsGameplayActive);
    }

    [Fact]
    public void PauseAndResume_DuringPlaying_TogglesPausedState()
    {
        var flow = new GameFlowStateMachine();
        flow.StartNewGame();
        flow.ClearTransientRequests();

        flow.Pause();

        Assert.Equal(GameFlowState.Paused, flow.State);
        Assert.Equal(MenuScreen.PauseMenu, flow.ActiveMenu);
        Assert.False(flow.IsGameplayActive);

        flow.Resume();

        Assert.Equal(GameFlowState.Playing, flow.State);
        Assert.Equal(MenuScreen.None, flow.ActiveMenu);
        Assert.True(flow.IsGameplayActive);
    }

    [Fact]
    public void OpenOptions_FromPause_BackReturnsToPauseMenu()
    {
        var flow = new GameFlowStateMachine();
        flow.StartNewGame();
        flow.Pause();

        flow.HandleMenuAction(MenuAction.OpenOptions);

        Assert.Equal(GameFlowState.Paused, flow.State);
        Assert.Equal(MenuScreen.Options, flow.ActiveMenu);
        Assert.Equal(MenuScreen.PauseMenu, flow.OptionsReturnMenu);

        flow.HandleMenuAction(MenuAction.Back);

        Assert.Equal(GameFlowState.Paused, flow.State);
        Assert.Equal(MenuScreen.PauseMenu, flow.ActiveMenu);
    }

    [Fact]
    public void OpenOptions_FromMainMenu_BackReturnsToMainMenu()
    {
        var flow = new GameFlowStateMachine();

        flow.HandleMenuAction(MenuAction.OpenOptions);
        flow.HandleMenuAction(MenuAction.Back);

        Assert.Equal(GameFlowState.MainMenu, flow.State);
        Assert.Equal(MenuScreen.MainMenu, flow.ActiveMenu);
    }

    [Fact]
    public void ReturnToMainMenu_FromPause_RequestsSessionExitToMenu()
    {
        var flow = new GameFlowStateMachine();
        flow.StartNewGame();
        flow.Pause();

        flow.HandleMenuAction(MenuAction.MainMenu);

        Assert.Equal(GameFlowState.MainMenu, flow.State);
        Assert.Equal(MenuScreen.MainMenu, flow.ActiveMenu);
        Assert.True(flow.ReturnToMainMenuRequested);
        Assert.False(flow.IsGameplayActive);
    }

    [Fact]
    public void ExitGame_FromMenu_SetsExitRequested()
    {
        var flow = new GameFlowStateMachine();

        flow.HandleMenuAction(MenuAction.ExitGame);

        Assert.True(flow.ExitRequested);
    }

    [Fact]
    public void ApplySettings_NormalizesValues()
    {
        var flow = new GameFlowStateMachine();
        var settings = new GameSettings
        {
            Audio = new AudioSettings { MasterVolume = 500, MusicVolume = -2, SfxVolume = 40 },
            Video = new VideoSettings { Resolution = (ResolutionPreset)99, UiScalePercent = 999, VSync = false, Fullscreen = true },
            Controls = new ControlSettings { InvertAimY = true, VibrationEnabled = false }
        };

        flow.ApplySettings(settings);

        Assert.Equal(100, flow.Settings.Audio.MasterVolume);
        Assert.Equal(0, flow.Settings.Audio.MusicVolume);
        Assert.Equal(40, flow.Settings.Audio.SfxVolume);
        Assert.Equal(ResolutionPreset.R1280x720, flow.Settings.Video.Resolution);
        Assert.Equal(140, flow.Settings.Video.UiScalePercent);
        Assert.True(flow.Settings.Video.Fullscreen);
        Assert.False(flow.Settings.Video.VSync);
        Assert.True(flow.Settings.Controls.InvertAimY);
        Assert.False(flow.Settings.Controls.VibrationEnabled);
    }
}
