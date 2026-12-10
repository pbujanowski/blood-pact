using BloodPact.Core.Content;

namespace BloodPact.Core.Tests.Content;

public sealed class WorldMapJsonLoaderTests
{
    [Fact]
    public void Deserialize_WhenWorldIsValid_ReturnsChunksAndBounds()
    {
        var chunkTiles = string.Join(',', Enumerable.Repeat(0, 1024));
        var json = "{" +
                   "\"name\":\"Test World\"," +
                   "\"chunkWidth\":32,\"chunkHeight\":32," +
                   "\"chunks\":[{" +
                   "\"x\":0,\"y\":0,\"tileIds\":[" + chunkTiles + "]" +
                   "}]}";

        var world = WorldMapJsonLoader.Deserialize(json);

        Assert.Equal("Test World", world.Name);
        Assert.Single(world.Chunks);
        var bounds = world.GetWorldBounds();
        Assert.Equal((0f, 0f, 32f, 32f), bounds);
        Assert.True(world.IsInsideBounds(0f, 0f));
        Assert.False(world.IsInsideBounds(32f, 0f));
    }

    [Fact]
    public void TryGetTile_WhenCoordinateIsInsideChunk_ReturnsTileId()
    {
        var tiles = Enumerable.Repeat(0, 1024).ToArray();
        tiles[1 + 2 * 32] = 7;
        var world = new WorldMapDefinition("W", 32, 32, [new BloodPact.Core.World.ChunkData(0, 0, tiles)]);

        var found = world.TryGetTile(1, 2, out var tileId);

        Assert.True(found);
        Assert.Equal(7, tileId);
    }

    [Fact]
    public void Deserialize_WhenChunkIsDuplicate_ThrowsInvalidDataException()
    {
        var chunkTiles = string.Join(',', Enumerable.Repeat(0, 1024));
        var json = "{" +
                   "\"name\":\"Bad\"," +
                   "\"chunkWidth\":32,\"chunkHeight\":32," +
                   "\"chunks\":[" +
                   "{\"x\":0,\"y\":0,\"tileIds\":[" + chunkTiles + "]}," +
                   "{\"x\":0,\"y\":0,\"tileIds\":[" + chunkTiles + "]}" +
                   "]}";

        var ex = Assert.Throws<InvalidDataException>(() => WorldMapJsonLoader.Deserialize(json));
        Assert.Contains("duplicate", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Deserialize_WhenChunkContainsUnknownTileId_ThrowsInvalidDataException()
    {
        var tiles = Enumerable.Repeat(0, 1024).ToArray();
        tiles[0] = 99;
        var json = "{" +
                   "\"name\":\"Bad\"," +
                   "\"chunkWidth\":32,\"chunkHeight\":32," +
                   "\"chunks\":[{\"x\":0,\"y\":0,\"tileIds\":[" + string.Join(',', tiles) + "]}]}";

        var ex = Assert.Throws<InvalidDataException>(() => WorldMapJsonLoader.Deserialize(json));
        Assert.Contains("tile ID", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
