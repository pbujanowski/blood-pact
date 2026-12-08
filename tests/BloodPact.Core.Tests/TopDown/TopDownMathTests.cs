using System.Numerics;
using BloodPact.Core.TopDown;

namespace BloodPact.Core.Tests.TopDown;

public sealed class TopDownMathTests
{
    private static readonly Vector2 TileSize = new(32f, 32f);

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(1f, 0f)]
    [InlineData(0f, 1f)]
    [InlineData(12.5f, -4.25f)]
    public void ScreenToWorld_WhenPositionWasProjected_ReturnsOriginalWorldPosition(float x, float y)
    {
        var worldPosition = new Vector2(x, y);

        var result = TopDownMath.ScreenToWorld(TopDownMath.WorldToScreen(worldPosition, TileSize), TileSize);

        Assert.Equal(worldPosition.X, result.X, precision: 5);
        Assert.Equal(worldPosition.Y, result.Y, precision: 5);
    }

    [Fact]
    public void WorldToScreen_WhenPositionIsOnXAxis_ScalesByFullTileDimensions()
    {
        var result = TopDownMath.WorldToScreen(new Vector2(1f, 0f), TileSize);

        Assert.Equal(new Vector2(32f, 0f), result);
    }

    [Fact]
    public void GetDepth_WhenLayerOffsetIsProvided_AddsItToWorldDepth()
    {
        var result = TopDownMath.GetDepth(new Vector2(3f, 5f), layerOffset: 0.25f);

        Assert.Equal(5.25f, result);
    }

    [Fact]
    public void GetDepth_WhenPositionsAreOrdered_ReturnsIncreasingDepth()
    {
        var nearDepth = TopDownMath.GetDepth(new Vector2(1f, 2f));
        var farDepth = TopDownMath.GetDepth(new Vector2(1f, 3f));

        Assert.True(nearDepth < farDepth);
    }

    [Theory]
    [InlineData(0f, 32f)]
    [InlineData(-64f, 32f)]
    [InlineData(64f, 0f)]
    [InlineData(64f, -32f)]
    public void WorldToScreen_WhenTileSizeIsNotPositive_ThrowsArgumentOutOfRangeException(float width, float height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TopDownMath.WorldToScreen(Vector2.Zero, new Vector2(width, height)));
    }

    [Fact]
    public void WorldToScreen_WhenTileSizeIsNotFinite_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TopDownMath.WorldToScreen(Vector2.Zero, new Vector2(float.NaN, 32f)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TopDownMath.WorldToScreen(Vector2.Zero, new Vector2(32f, float.PositiveInfinity)));
    }
}
