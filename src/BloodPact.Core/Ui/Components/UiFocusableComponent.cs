using Arch.Core;

namespace BloodPact.Core.Ui.Components;

public struct UiFocusableComponent
{
    public Entity Up;
    public Entity Down;
    public Entity Left;
    public Entity Right;
    public bool IsFocused;
}
