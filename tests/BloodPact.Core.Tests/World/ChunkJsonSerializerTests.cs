using System.Text.Json;
using BloodPact.Core.World;

namespace BloodPact.Core.Tests.World;

public sealed class ChunkJsonSerializerTests
{
    [Fact]
    public void Deserialize_WhenChunkWasSerialized_RestoresCoordinatesAndTiles()
    {
        var tileIds = Enumerable.Range(0, ChunkData.TileCount)
            .Select(index => index % (TileCatalog.Wall + 1))
            .ToArray();
        var chunk = new ChunkData(-2, 3, tileIds);

        var result = ChunkJsonSerializer.Deserialize(ChunkJsonSerializer.Serialize(chunk));

        Assert.Equal(chunk.X, result.X);
        Assert.Equal(chunk.Y, result.Y);
        Assert.Equal(chunk.TileIds, result.TileIds);
    }

    [Fact]
    public void Serialize_WhenTileCountIsIncorrect_ThrowsInvalidDataException()
    {
        var chunk = new ChunkData(0, 0, new int[ChunkData.TileCount - 1]);

        Assert.Throws<InvalidDataException>(() => ChunkJsonSerializer.Serialize(chunk));
    }

    [Fact]
    public void Deserialize_WhenTileCountIsIncorrect_ThrowsJsonException()
    {
        const string json = """{"x":0,"y":0,"tileIds":[0]}""";

        Assert.Throws<JsonException>(() => ChunkJsonSerializer.Deserialize(json));
    }

    [Fact]
    public void Serialize_WhenTileIdIsNegative_ThrowsInvalidDataException()
    {
        var tileIds = new int[ChunkData.TileCount];
        tileIds[ChunkData.TileCount - 1] = -1;
        var chunk = new ChunkData(0, 0, tileIds);

        Assert.Throws<InvalidDataException>(() => ChunkJsonSerializer.Serialize(chunk));
    }

    [Fact]
    public void Serialize_WhenTileIdIsUndefined_ThrowsInvalidDataException()
    {
        var tileIds = new int[ChunkData.TileCount];
        tileIds[0] = TileCatalog.Wall + 1;
        var chunk = new ChunkData(0, 0, tileIds);

        Assert.Throws<InvalidDataException>(() => ChunkJsonSerializer.Serialize(chunk));
    }

    [Fact]
    public void Deserialize_WhenJsonIsNull_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => ChunkJsonSerializer.Deserialize("null"));
    }
}
