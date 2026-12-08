namespace BloodPact.Core.Input;

[Flags]
public enum GameAction
{
    None = 0,
    PrimaryAttack = 1 << 0,
    VampiricPower = 1 << 1,
    Dash = 1 << 2,
    FeedOrInteract = 1 << 3,
    Pause = 1 << 4,
    UiUp = 1 << 5,
    UiDown = 1 << 6,
    UiLeft = 1 << 7,
    UiRight = 1 << 8,
    UiConfirm = 1 << 9,
    UiCancel = 1 << 10,
    ToggleCharacterSheet = 1 << 11,
    TogglePowerTree = 1 << 12,
    ToggleQuestLog = 1 << 13
}
