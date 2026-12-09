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
    FeedLabel,
    ObjectiveText
}

public struct UiHudElementComponent
{
    public HudElementRole Role;
}
