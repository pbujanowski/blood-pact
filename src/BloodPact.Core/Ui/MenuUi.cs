using Arch.Core;

namespace BloodPact.Core.Ui;

public readonly record struct MenuUi(Entity Root, MenuButtonUi[] Buttons);

public readonly record struct MenuButtonUi(string ActionId, Entity Button, Entity Label);

public readonly record struct OptionsMenuUi(
    Entity Root,
    Entity BackButton,
    Entity BackLabel,
    Entity MasterButton,
    Entity MasterLabel,
    Entity MusicButton,
    Entity MusicLabel,
    Entity SfxButton,
    Entity SfxLabel,
    Entity MuteButton,
    Entity MuteLabel,
    Entity ResolutionButton,
    Entity ResolutionLabel,
    Entity FullscreenButton,
    Entity FullscreenLabel,
    Entity VSyncButton,
    Entity VSyncLabel,
    Entity UiScaleButton,
    Entity UiScaleLabel,
    Entity InvertAimButton,
    Entity InvertAimLabel,
    Entity VibrationButton,
    Entity VibrationLabel);
