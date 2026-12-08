using System.Numerics;

namespace BloodPact.Core.Ui.Components;

public struct UiTransformComponent
{
    public UiAnchor Anchor;
    public Vector2 Offset;
    public Vector2 Size;
    public UiBounds ComputedBounds;
    public int ZOrder;
    public bool IsVisible;
}
