using System.Numerics;
using Arch.Core;
using BloodPact.Core.App;
using BloodPact.Core.Settings;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui;

public static class FlowMenuBuilder
{
    public const string ActionNewGame = "menu.new";
    public const string ActionResume = "menu.resume";
    public const string ActionOptions = "menu.options";
    public const string ActionBack = "menu.back";
    public const string ActionMainMenu = "menu.main";
    public const string ActionExit = "menu.exit";

    public const string ActionOptMaster = "opt.master";
    public const string ActionOptMusic = "opt.music";
    public const string ActionOptSfx = "opt.sfx";
    public const string ActionOptMute = "opt.mute";
    public const string ActionOptResolution = "opt.res";
    public const string ActionOptFullscreen = "opt.fullscreen";
    public const string ActionOptVsync = "opt.vsync";
    public const string ActionOptUiScale = "opt.uiscale";
    public const string ActionOptInvertAim = "opt.invertaim";
    public const string ActionOptVibration = "opt.vibration";

    private static readonly UiColor PanelBg = new(18, 14, 24, 244);
    private static readonly UiColor PanelBorder = new(112, 88, 118);
    private static readonly UiColor Text = new(235, 228, 232);
    private static readonly UiColor Muted = new(180, 166, 176);
    private static readonly UiColor Accent = new(220, 170, 120);

    public static MenuUi CreateMainMenu(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;
        var root = CreatePanel(world, UiScreen.MainMenu, true, new UiTransformComponent
        {
            Anchor = UiAnchor.Center,
            Offset = Vector2.Zero,
            Size = new Vector2(520f, 360f),
            ZOrder = 200,
            IsVisible = false
        });

        CreateText(world, UiScreen.MainMenu, "BLOOD PACT", UiAnchor.Center, new Vector2(0f, -130f), new Vector2(420f, 36f), 202, Accent, 3f, true);
        CreateText(world, UiScreen.MainMenu, "A VAMPIRE ACTION RPG", UiAnchor.Center, new Vector2(0f, -92f), new Vector2(420f, 18f), 202, Muted, 1.2f, true);

        var newGame = CreateMenuButton(world, UiScreen.MainMenu, ActionNewGame, "NEW GAME",  -10f);
        var options = CreateMenuButton(world, UiScreen.MainMenu, ActionOptions, "OPTIONS",  40f);
        var exit = CreateMenuButton(world, UiScreen.MainMenu, ActionExit, "EXIT GAME", 90f);

        LinkVertical(world, newGame.Button, options.Button);
        LinkVertical(world, options.Button, exit.Button);
        LinkVertical(world, exit.Button, newGame.Button);

        CreateText(world, UiScreen.MainMenu, "ENTER/A: CONFIRM   MOUSE: CLICK", UiAnchor.Center, new Vector2(0f, 150f), new Vector2(420f, 16f), 202, Muted, 1f, true);
        return new MenuUi(root, [newGame, options, exit]);
    }

    public static MenuUi CreatePauseMenu(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;
        var root = CreatePanel(world, UiScreen.PauseMenu, true, new UiTransformComponent
        {
            Anchor = UiAnchor.Center,
            Offset = Vector2.Zero,
            Size = new Vector2(460f, 340f),
            ZOrder = 200,
            IsVisible = false
        });

        CreateText(world, UiScreen.PauseMenu, "PAUSED", UiAnchor.Center, new Vector2(0f, -120f), new Vector2(320f, 30f), 202, Accent, 2.5f, true);
        var resume = CreateMenuButton(world, UiScreen.PauseMenu, ActionResume, "RESUME", -30f);
        var options = CreateMenuButton(world, UiScreen.PauseMenu, ActionOptions, "OPTIONS", 20f);
        var main = CreateMenuButton(world, UiScreen.PauseMenu, ActionMainMenu, "MAIN MENU", 70f);
        var exit = CreateMenuButton(world, UiScreen.PauseMenu, ActionExit, "EXIT GAME", 120f);

        LinkVertical(world, resume.Button, options.Button);
        LinkVertical(world, options.Button, main.Button);
        LinkVertical(world, main.Button, exit.Button);
        LinkVertical(world, exit.Button, resume.Button);

        CreateText(world, UiScreen.PauseMenu, "ESC/START: RESUME", UiAnchor.Center, new Vector2(0f, 150f), new Vector2(320f, 16f), 202, Muted, 1f, true);
        return new MenuUi(root, [resume, options, main, exit]);
    }

    public static OptionsMenuUi CreateOptionsMenu(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;
        var root = CreatePanel(world, UiScreen.OptionsMenu, true, new UiTransformComponent
        {
            Anchor = UiAnchor.Center,
            Offset = Vector2.Zero,
            Size = new Vector2(720f, 470f),
            ZOrder = 210,
            IsVisible = false
        });

        CreateText(world, UiScreen.OptionsMenu, "OPTIONS", UiAnchor.Center, new Vector2(0f, -200f), new Vector2(320f, 28f), 212, Accent, 2.5f, true);
        CreateText(world, UiScreen.OptionsMenu, "AUDIO", UiAnchor.Center, new Vector2(-160f, -150f), new Vector2(220f, 18f), 212, Muted, 1.3f, true);
        CreateText(world, UiScreen.OptionsMenu, "VIDEO", UiAnchor.Center, new Vector2(160f, -150f), new Vector2(220f, 18f), 212, Muted, 1.3f, true);
        CreateText(world, UiScreen.OptionsMenu, "CONTROLS", UiAnchor.Center, new Vector2(-160f, 56f), new Vector2(220f, 18f), 212, Muted, 1.3f, true);

        var master = CreateOptionRow(world, ActionOptMaster, "MASTER", -160f, -120f);
        var music = CreateOptionRow(world, ActionOptMusic, "MUSIC", -160f, -72f);
        var sfx = CreateOptionRow(world, ActionOptSfx, "SFX", -160f, -24f);
        var mute = CreateOptionRow(world, ActionOptMute, "MUTE", -160f, 24f);

        var resolution = CreateOptionRow(world, ActionOptResolution, "RESOLUTION", 160f, -120f);
        var fullscreen = CreateOptionRow(world, ActionOptFullscreen, "FULLSCREEN", 160f, -72f);
        var vsync = CreateOptionRow(world, ActionOptVsync, "VSYNC", 160f, -24f);
        var uiScale = CreateOptionRow(world, ActionOptUiScale, "UI SCALE", 160f, 24f);

        var invertAim = CreateOptionRow(world, ActionOptInvertAim, "INVERT AIM Y", -160f, 92f);
        var vibration = CreateOptionRow(world, ActionOptVibration, "VIBRATION", -160f, 140f);

        var back = CreateMenuButton(world, UiScreen.OptionsMenu, ActionBack, "BACK", 196f);
        // center back button
        SetButtonOffset(world, back.Button, new Vector2(0f, 196f));
        SetTextOffset(world, back.Label, new Vector2(0f, 196f));

        LinkVertical(world, master.Button, music.Button);
        LinkVertical(world, music.Button, sfx.Button);
        LinkVertical(world, sfx.Button, mute.Button);
        LinkVertical(world, mute.Button, invertAim.Button);
        LinkVertical(world, invertAim.Button, vibration.Button);
        LinkVertical(world, vibration.Button, back.Button);

        LinkVertical(world, resolution.Button, fullscreen.Button);
        LinkVertical(world, fullscreen.Button, vsync.Button);
        LinkVertical(world, vsync.Button, uiScale.Button);
        LinkVertical(world, uiScale.Button, back.Button);

        LinkHorizontal(world, master.Button, resolution.Button);
        LinkHorizontal(world, music.Button, fullscreen.Button);
        LinkHorizontal(world, sfx.Button, vsync.Button);
        LinkHorizontal(world, mute.Button, uiScale.Button);
        LinkHorizontal(world, invertAim.Button, uiScale.Button);
        LinkHorizontal(world, vibration.Button, back.Button);

        CreateText(world, UiScreen.OptionsMenu, "ENTER/A: CHANGE   ESC/B: BACK", UiAnchor.Center, new Vector2(0f, 228f), new Vector2(420f, 16f), 212, Muted, 1f, true);

        return new OptionsMenuUi(
            root, back.Button, back.Label,
            master.Button, master.Label,
            music.Button, music.Label,
            sfx.Button, sfx.Label,
            mute.Button, mute.Label,
            resolution.Button, resolution.Label,
            fullscreen.Button, fullscreen.Label,
            vsync.Button, vsync.Label,
            uiScale.Button, uiScale.Label,
            invertAim.Button, invertAim.Label,
            vibration.Button, vibration.Label);
    }

    public static MenuAction ParseMenuAction(string? actionId)
    {
        return actionId switch
        {
            ActionNewGame => MenuAction.NewGame,
            ActionResume => MenuAction.Resume,
            ActionOptions => MenuAction.OpenOptions,
            ActionBack => MenuAction.Back,
            ActionMainMenu => MenuAction.MainMenu,
            ActionExit => MenuAction.ExitGame,
            _ => MenuAction.None
        };
    }

    public static bool TryApplyOptionAction(string? actionId, GameSettings settings, out GameSettings updated)
    {
        ArgumentNullException.ThrowIfNull(settings);
        updated = settings;
        switch (actionId)
        {
            case ActionOptMaster:
                updated = settings with { Audio = settings.Audio with { MasterVolume = StepVolume(settings.Audio.MasterVolume) } };
                return true;
            case ActionOptMusic:
                updated = settings with { Audio = settings.Audio with { MusicVolume = StepVolume(settings.Audio.MusicVolume) } };
                return true;
            case ActionOptSfx:
                updated = settings with { Audio = settings.Audio with { SfxVolume = StepVolume(settings.Audio.SfxVolume) } };
                return true;
            case ActionOptMute:
                updated = settings with { Audio = settings.Audio with { Muted = !settings.Audio.Muted } };
                return true;
            case ActionOptResolution:
                updated = settings with { Video = settings.Video with { Resolution = NextResolution(settings.Video.Resolution) } };
                return true;
            case ActionOptFullscreen:
                updated = settings with { Video = settings.Video with { Fullscreen = !settings.Video.Fullscreen } };
                return true;
            case ActionOptVsync:
                updated = settings with { Video = settings.Video with { VSync = !settings.Video.VSync } };
                return true;
            case ActionOptUiScale:
                updated = settings with { Video = settings.Video with { UiScalePercent = StepUiScale(settings.Video.UiScalePercent) } };
                return true;
            case ActionOptInvertAim:
                updated = settings with { Controls = settings.Controls with { InvertAimY = !settings.Controls.InvertAimY } };
                return true;
            case ActionOptVibration:
                updated = settings with { Controls = settings.Controls with { VibrationEnabled = !settings.Controls.VibrationEnabled } };
                return true;
            default:
                return false;
        }
    }

    public static void SyncOptionsLabels(OptionsMenuUi ui, ArchWorld world, GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(settings);
        settings = settings.Normalized();
        SetText(world, ui.MasterLabel, $"MASTER: {settings.Audio.MasterVolume}%");
        SetText(world, ui.MusicLabel, $"MUSIC: {settings.Audio.MusicVolume}%");
        SetText(world, ui.SfxLabel, $"SFX: {settings.Audio.SfxVolume}%");
        SetText(world, ui.MuteLabel, $"MUTE: {(settings.Audio.Muted ? "ON" : "OFF")}");
        var (w, h) = settings.Video.ResolveSize();
        SetText(world, ui.ResolutionLabel, $"RES: {w}x{h}");
        SetText(world, ui.FullscreenLabel, $"FULLSCREEN: {(settings.Video.Fullscreen ? "ON" : "OFF")}");
        SetText(world, ui.VSyncLabel, $"VSYNC: {(settings.Video.VSync ? "ON" : "OFF")}");
        SetText(world, ui.UiScaleLabel, $"UI SCALE: {settings.Video.UiScalePercent}%");
        SetText(world, ui.InvertAimLabel, $"INVERT AIM Y: {(settings.Controls.InvertAimY ? "ON" : "OFF")}");
        SetText(world, ui.VibrationLabel, $"VIBRATION: {(settings.Controls.VibrationEnabled ? "ON" : "OFF")}");
    }

    private static int StepVolume(int value)
    {
        var normalized = AudioSettings.ClampVolume(value);
        var next = normalized + 10;
        return next > 100 ? 0 : next;
    }

    private static int StepUiScale(int value)
    {
        var normalized = Math.Clamp(value, 80, 140);
        var next = normalized + 10;
        return next > 140 ? 80 : next;
    }

    private static ResolutionPreset NextResolution(ResolutionPreset preset) => preset switch
    {
        ResolutionPreset.R1280x720 => ResolutionPreset.R1600x900,
        ResolutionPreset.R1600x900 => ResolutionPreset.R1920x1080,
        _ => ResolutionPreset.R1280x720
    };

    private static (Entity Button, Entity Label) CreateOptionRow(ArchWorld world, string actionId, string label, float x, float y)
    {
        var button = CreateButton(world, UiScreen.OptionsMenu, actionId, UiAnchor.Center, new Vector2(x, y), new Vector2(290f, 34f), 211);
        var text = CreateText(world, UiScreen.OptionsMenu, label, UiAnchor.Center, new Vector2(x, y), new Vector2(280f, 20f), 212, Text, 1.1f, true);
        return (button, text);
    }

    private static MenuButtonUi CreateMenuButton(ArchWorld world, UiScreen screen, string actionId, string text, float y)
    {
        var button = CreateButton(world, screen, actionId, UiAnchor.Center, new Vector2(0f, y), new Vector2(260f, 38f), 201);
        var label = CreateText(world, screen, text, UiAnchor.Center, new Vector2(0f, y), new Vector2(260f, 22f), 202, Text, 1.4f, true);
        return new MenuButtonUi(actionId, button, label);
    }

    private static void SetButtonOffset(ArchWorld world, Entity entity, Vector2 offset)
    {
        if (world.IsAlive(entity) && world.Has<UiTransformComponent>(entity))
        {
            world.Get<UiTransformComponent>(entity).Offset = offset;
        }
    }

    private static void SetTextOffset(ArchWorld world, Entity entity, Vector2 offset)
    {
        if (world.IsAlive(entity) && world.Has<UiTransformComponent>(entity))
        {
            world.Get<UiTransformComponent>(entity).Offset = offset;
        }
    }

    private static Entity CreatePanel(ArchWorld world, UiScreen screen, bool isRoot, UiTransformComponent transform)
    {
        return world.Create(
            transform,
            new UiPanelComponent { BackgroundColor = PanelBg, BorderColor = PanelBorder, BorderThickness = 2f },
            new UiScreenTagComponent { Screen = screen, IsRoot = isRoot });
    }

    private static Entity CreateText(ArchWorld world, UiScreen screen, string text, UiAnchor anchor, Vector2 offset, Vector2 size, int zOrder, UiColor color, float scale, bool centered)
    {
        return world.Create(
            new UiTransformComponent { Anchor = anchor, Offset = offset, Size = size, ZOrder = zOrder, IsVisible = false },
            new UiTextComponent { Text = text, Color = color, Scale = scale, CenterHorizontally = centered, CenterVertically = true },
            new UiScreenTagComponent { Screen = screen, IsRoot = false });
    }

    private static Entity CreateButton(ArchWorld world, UiScreen screen, string actionId, UiAnchor anchor, Vector2 offset, Vector2 size, int zOrder)
    {
        return world.Create(
            new UiTransformComponent { Anchor = anchor, Offset = offset, Size = size, ZOrder = zOrder, IsVisible = false },
            new UiButtonComponent
            {
                ActionId = actionId,
                NormalColor = new UiColor(52, 36, 50),
                FocusedColor = new UiColor(92, 54, 72),
                PressedColor = new UiColor(130, 70, 84),
                DisabledColor = new UiColor(34, 30, 38),
                IsEnabled = true
            },
            new UiFocusableComponent { Up = Entity.Null, Down = Entity.Null, Left = Entity.Null, Right = Entity.Null, IsFocused = false },
            new UiScreenTagComponent { Screen = screen, IsRoot = false });
    }

    private static void LinkVertical(ArchWorld world, Entity upper, Entity lower)
    {
        if (upper == Entity.Null || lower == Entity.Null) return;
        world.Get<UiFocusableComponent>(upper).Down = lower;
        world.Get<UiFocusableComponent>(lower).Up = upper;
    }

    private static void LinkHorizontal(ArchWorld world, Entity left, Entity right)
    {
        if (left == Entity.Null || right == Entity.Null) return;
        world.Get<UiFocusableComponent>(left).Right = right;
        world.Get<UiFocusableComponent>(right).Left = left;
    }

    private static void SetText(ArchWorld world, Entity entity, string value)
    {
        if (entity != Entity.Null && world.IsAlive(entity) && world.Has<UiTextComponent>(entity))
        {
            world.Get<UiTextComponent>(entity).Text = value;
        }
    }
}
