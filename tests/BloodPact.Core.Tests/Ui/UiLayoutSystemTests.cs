using System.Numerics;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using BloodPact.Core.Ui.Systems;

namespace BloodPact.Core.Tests.Ui;

public sealed class UiLayoutSystemTests
{
    [Theory]
    [InlineData(UiAnchor.TopLeft, 10f, 20f, 10f, 20f)]
    [InlineData(UiAnchor.TopRight, -10f, 20f, 1170f, 20f)]
    [InlineData(UiAnchor.BottomLeft, 10f, -20f, 10f, 650f)]
    [InlineData(UiAnchor.BottomCenter, 0f, -10f, 590f, 660f)]
    [InlineData(UiAnchor.Center, 0f, 0f, 590f, 335f)]
    public void Update_WhenAnchoredInViewport_ComputesExpectedScreenBounds(
        UiAnchor anchor,
        float offsetX,
        float offsetY,
        float expectedX,
        float expectedY)
    {
        using var uiWorld = new UiWorld();
        var entity = uiWorld.Entities.Create(new UiTransformComponent
        {
            Anchor = anchor,
            Offset = new Vector2(offsetX, offsetY),
            Size = new Vector2(100f, 50f),
            IsVisible = true
        });

        new UiLayoutSystem().Update(uiWorld.Entities, viewportWidth: 1280f, viewportHeight: 720f);

        var bounds = uiWorld.Entities.Get<UiTransformComponent>(entity).ComputedBounds;
        Assert.Equal(expectedX, bounds.X);
        Assert.Equal(expectedY, bounds.Y);
        Assert.Equal(100f, bounds.Width);
        Assert.Equal(50f, bounds.Height);
    }

    [Fact]
    public void Update_WhenSizeIsNegative_ThrowsInvalidDataException()
    {
        using var uiWorld = new UiWorld();
        uiWorld.Entities.Create(new UiTransformComponent
        {
            Anchor = UiAnchor.TopLeft,
            Size = new Vector2(-10f, 20f),
            IsVisible = true
        });

        Assert.Throws<InvalidDataException>(
            () => new UiLayoutSystem().Update(uiWorld.Entities, viewportWidth: 800f, viewportHeight: 600f));
    }
}
