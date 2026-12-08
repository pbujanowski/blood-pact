namespace BloodPact.Core.Ui.Components;

public enum HudElementRole : byte
{
    HealthOrb,
    HealthText,
    BloodOrb,
    BloodText,
    MoonBadge,
    MoonLabel,
    PrimaryAttackSlot,
    PrimaryAttackLabel,
    DashSlot,
    DashLabel,
    FeedSlot,
    FeedLabel
}

public struct UiHudElementComponent
{
    public HudElementRole Role;
}
