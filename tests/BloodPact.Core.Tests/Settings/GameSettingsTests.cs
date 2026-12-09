using BloodPact.Core.Settings;

namespace BloodPact.Core.Tests.Settings;

public sealed class GameSettingsTests
{
    [Fact]
    public void Normalize_WhenValuesOutOfRange_ClampsToSupportedRanges()
    {
        var settings = new GameSettings
        {
            Audio = new AudioSettings { MasterVolume = 999, MusicVolume = -10, SfxVolume = 50, Muted = true },
            Video = new VideoSettings { Resolution = (ResolutionPreset)99, UiScalePercent = 10, Fullscreen = true, VSync = false },
            Controls = new ControlSettings { InvertAimY = true, VibrationEnabled = false }
        };

        var normalized = settings.Normalized();

        Assert.Equal(100, normalized.Audio.MasterVolume);
        Assert.Equal(0, normalized.Audio.MusicVolume);
        Assert.Equal(50, normalized.Audio.SfxVolume);
        Assert.True(normalized.Audio.Muted);
        Assert.Equal(ResolutionPreset.R1280x720, normalized.Video.Resolution);
        Assert.Equal(80, normalized.Video.UiScalePercent);
        Assert.True(normalized.Video.Fullscreen);
        Assert.False(normalized.Video.VSync);
        Assert.True(normalized.Controls.InvertAimY);
        Assert.False(normalized.Controls.VibrationEnabled);
    }

    [Fact]
    public void SerializeDeserialize_WhenRoundTripped_PreservesNormalizedSettings()
    {
        var settings = new GameSettings
        {
            Audio = new AudioSettings { MasterVolume = 60, MusicVolume = 20, SfxVolume = 90, Muted = false },
            Video = new VideoSettings { Resolution = ResolutionPreset.R1920x1080, UiScalePercent = 120, Fullscreen = true, VSync = true },
            Controls = new ControlSettings { InvertAimY = true, VibrationEnabled = false }
        };

        var json = GameSettingsJsonSerializer.Serialize(settings);
        var loaded = GameSettingsJsonSerializer.Deserialize(json);

        Assert.Equal(settings.Normalized(), loaded);
    }

    [Fact]
    public void DeserializeOrDefault_WhenJsonInvalid_ReturnsDefaultSettings()
    {
        var loaded = GameSettingsJsonSerializer.DeserializeOrDefault("{ not-json");

        Assert.Equal(GameSettings.CreateDefault(), loaded);
    }
}
