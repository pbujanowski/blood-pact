namespace BloodPact.Core.Ui.Components;

public struct UiButtonComponent
{
    public string ActionId;
    public UiColor NormalColor;
    public UiColor FocusedColor;
    public UiColor PressedColor;
    public UiColor DisabledColor;
    public bool IsEnabled;
    public bool IsPressed;
    public bool WasClicked;
}
