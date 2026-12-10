using BloodPact.Core.World;

namespace BloodPact.Core.Tests.World;

public sealed class TileCatalogTests
{
    [Fact]
    public void IsBlocked_WhenTileIsWall_ReturnsTrue()
    {
        Assert.True(TileCatalog.IsBlocked(TileCatalog.Wall));
    }

    [Theory]
    [InlineData(TileCatalog.Grass)]
    [InlineData(TileCatalog.Path)]
    [InlineData(TileCatalog.StoneFloor)]
    [InlineData(TileCatalog.GraveSoil)]
    [InlineData(TileCatalog.ChapelFloor)]
    public void IsBlocked_WhenTileIsWalkable_ReturnsFalse(int tileId)
    {
        Assert.False(TileCatalog.IsBlocked(tileId));
    }

    [Fact]
    public void IsDefined_WhenTileIdIsUnsupported_ReturnsFalse()
    {
        Assert.False(TileCatalog.IsDefined(-1));
        Assert.False(TileCatalog.IsDefined(TileCatalog.Wall + 1));
    }

    [Fact]
    public void TryGet_WhenTileIdIsValid_ReturnsDefinition()
    {
        var found = TileCatalog.TryGet(TileCatalog.ChapelFloor, out var definition);

        Assert.True(found);
        Assert.Equal(TileCatalog.ChapelFloor, definition.Id);
        Assert.Equal("chapel-floor", definition.Name);
        Assert.False(definition.IsBlocked);
    }
}
