namespace BloodPact.Core.Input;

[Flags]
public enum GameAction
{
    None = 0,
    PrimaryAttack = 1 << 0,
    VampiricPower = 1 << 1,
    Dash = 1 << 2,
    FeedOrInteract = 1 << 3,
    Pause = 1 << 4
}
