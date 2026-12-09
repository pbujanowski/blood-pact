namespace BloodPact.Core.Settings;

public enum ResolutionPreset : byte
{
    R1280x720 = 0,
    R1600x900 = 1,
    R1920x1080 = 2
}

public sealed record AudioSettings
{
    public int MasterVolume { get; init; } = 80;
    public int MusicVolume { get; init; } = 70;
    public int SfxVolume { get; init; } = 80;
    public bool Muted { get; init; }

    public AudioSettings Normalized()
    {
        return this with
        {
            MasterVolume = ClampVolume(MasterVolume),
            MusicVolume = ClampVolume(MusicVolume),
            SfxVolume = ClampVolume(SfxVolume)
        };
    }

    public static int ClampVolume(int value) => Math.Clamp(value, 0, 100);
}

public sealed record VideoSettings
{
    public ResolutionPreset Resolution { get; init; } = ResolutionPreset.R1280x720;
    public bool Fullscreen { get; init; }
    public bool VSync { get; init; } = true;
    public int UiScalePercent { get; init; } = 100;

    public VideoSettings Normalized()
    {
        var resolution = Enum.IsDefined(Resolution) ? Resolution : ResolutionPreset.R1280x720;
        return this with
        {
            Resolution = resolution,
            UiScalePercent = Math.Clamp(UiScalePercent, 80, 140)
        };
    }

    public (int Width, int Height) ResolveSize() => Resolution switch
    {
        ResolutionPreset.R1600x900 => (1600, 900),
        ResolutionPreset.R1920x1080 => (1920, 1080),
        _ => (1280, 720)
    };
}

public sealed record ControlSettings
{
    // Minimal configurable controls setting that can be applied now.
    public bool InvertAimY { get; init; }
    public bool VibrationEnabled { get; init; } = true;

    public ControlSettings Normalized() => this;
}

public sealed record GameSettings
{
    public AudioSettings Audio { get; init; } = new();
    public VideoSettings Video { get; init; } = new();
    public ControlSettings Controls { get; init; } = new();

    public static GameSettings CreateDefault() => new();

    public GameSettings Normalized()
    {
        return new GameSettings
        {
            Audio = (Audio ?? new AudioSettings()).Normalized(),
            Video = (Video ?? new VideoSettings()).Normalized(),
            Controls = (Controls ?? new ControlSettings()).Normalized()
        };
    }
}
