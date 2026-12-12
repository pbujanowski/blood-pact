using BloodPact.Core.Content;
using BloodPact.Core.World;

namespace BloodPact.Core.Tests;

public sealed class WorldMapLoaderTests
{
    private const string ValidWorldJson = """
        {
          "worldId": "vesper_outskirts",
          "name": "Vesper Outskirts",
          "tileSize": 16,
          "chunkSize": 32,
          "playerSpawn": { "x": 100, "y": 120 },
          "chunks": [
            { "chunkX": 0, "chunkY": 0, "chunkFilePath": "chunks/chunk_0_0.json" },
            { "chunkX": 1, "chunkY": 0, "chunkFilePath": "chunks/chunk_1_0.json" },
            { "chunkX": 2, "chunkY": 0, "chunkFilePath": "chunks/chunk_2_0.json" },
            { "chunkX": 0, "chunkY": 1, "chunkFilePath": "chunks/chunk_0_1.json" },
            { "chunkX": 1, "chunkY": 1, "chunkFilePath": "chunks/chunk_1_1.json" },
            { "chunkX": 2, "chunkY": 1, "chunkFilePath": "chunks/chunk_2_1.json" }
          ],
          "locations": [
            { "id": "crossroads", "name": "Crossroads", "center": { "x": 100, "y": 120 }, "discoveryRadius": 6 },
            { "id": "graveyard", "name": "Graveyard", "center": { "x": 900, "y": 200 }, "discoveryRadius": 8 },
            { "id": "chapel", "name": "Chapel Ruins", "center": { "x": 1200, "y": 800 }, "discoveryRadius": 10 }
          ]
        }
        """;

    [Fact]
    public void Deserialize_WhenWorldIsValid3By2World_ReturnsChunksAndLocations()
    {
        var world = WorldMapJsonLoader.Deserialize(ValidWorldJson);

        Assert.Equal("vesper_outskirts", world.WorldId);
        Assert.Equal("Vesper Outskirts", world.Name);
        Assert.Equal(16, world.TileSize);
        Assert.Equal(32, world.ChunkSize);
        Assert.Equal(6, world.Chunks.Count);
        Assert.Contains(world.Chunks, chunk => chunk.ChunkX == 2 && chunk.ChunkY == 1 && chunk.ChunkFilePath == "chunks/chunk_2_1.json");
        Assert.Equal(3, world.Locations.Count);
        Assert.Equal("Graveyard", world.Locations[1].Name);
        Assert.Equal(8f, world.Locations[1].DiscoveryRadius);
        Assert.Equal(100f, world.PlayerSpawn.X);
        Assert.Equal(120f, world.PlayerSpawn.Y);
        var bounds = world.GetWorldBounds();
        Assert.Equal(0f, bounds.MinX);
        Assert.Equal(0f, bounds.MinY);
        Assert.Equal(1536f, bounds.MaxX);
        Assert.Equal(1024f, bounds.MaxY);
    }

    [Fact]
    public void Deserialize_WhenChunkCoordinatesAreDuplicated_ThrowsInvalidDataException()
    {
        var json = ValidWorldJson.Replace(
            "\"chunkX\": 2, \"chunkY\": 1",
            "\"chunkX\": 0, \"chunkY\": 0");

        var exception = Assert.Throws<InvalidDataException>(() => WorldMapJsonLoader.Deserialize(json));

        Assert.Contains("Duplicate world chunk", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Deserialize_WhenPlayerSpawnIsOutsideChunkBoundingBox_ThrowsInvalidDataException()
    {
        var json = ValidWorldJson.Replace("\"x\": 100, \"y\": 120 }", "\"x\": 2000, \"y\": 120 }");

        var exception = Assert.Throws<InvalidDataException>(() => WorldMapJsonLoader.Deserialize(json));

        Assert.Contains("Player spawn", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Deserialize_WhenWorldIdIsEmpty_ThrowsInvalidDataException()
    {
        var json = ValidWorldJson.Replace("\"worldId\": \"vesper_outskirts\"", "\"worldId\": \" \"");

        Assert.Throws<InvalidDataException>(() => WorldMapJsonLoader.Deserialize(json));
    }

    [Fact]
    public void Deserialize_WhenLocationIdsAreDuplicated_ThrowsInvalidDataException()
    {
        var json = ValidWorldJson.Replace("\"id\": \"graveyard\"", "\"id\": \"crossroads\"");

        var exception = Assert.Throws<InvalidDataException>(() => WorldMapJsonLoader.Deserialize(json));

        Assert.Contains("Duplicate world location id", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Deserialize_WhenScenarioOmitsWorldFilePath_KeepsEmbeddedWorldFallback()
    {
        var chunkTiles = string.Join(',', Enumerable.Repeat(0, ChunkData.TileCount));
        var json = "{" +
                   "\"name\":\"Legacy\"," +
                   "\"playerSpawn\":{\"x\":16,\"y\":16}," +
                   "\"world\":{\"name\":\"Legacy World\",\"chunkWidth\":32,\"chunkHeight\":32,\"chunks\":[{\"x\":0,\"y\":0,\"tileIds\":[" + chunkTiles + "]}]}," +
                   "\"obstacles\":[],\"enemies\":[],\"npcs\":[],\"pickups\":[],\"props\":[],\"quests\":[],\"dialogues\":[]}";

        var scenario = ScenarioJsonLoader.Deserialize(json);

        Assert.Null(scenario.WorldFilePath);
        Assert.NotNull(scenario.World);
        Assert.Single(scenario.World!.Chunks);
    }

    [Fact]
    public void Deserialize_WhenScenarioDeclaresWorldFilePath_StoresThePath()
    {
        var json = "{" +
                   "\"name\":\"Modern\"," +
                   "\"worldFilePath\":\"worlds/vesper_outskirts.world.json\"," +
                   "\"obstacles\":[],\"enemies\":[],\"npcs\":[],\"pickups\":[],\"props\":[],\"quests\":[],\"dialogues\":[]}";

        var scenario = ScenarioJsonLoader.Deserialize(json);

        Assert.Equal("worlds/vesper_outskirts.world.json", scenario.WorldFilePath);
        Assert.Null(scenario.World);
    }

    [Fact]
    public void TryGetTile_WhenCoordinateIsInsideChunk_ReturnsTileId()
    {
        var tiles = Enumerable.Repeat(0, ChunkData.TileCount).ToArray();
        tiles[1 + 2 * 32] = 7;
        var map = new WorldTileMap("W", 32, 32, [new ChunkData(0, 0, tiles)]);

        var found = map.TryGetTile(1, 2, out var tileId);

        Assert.True(found);
        Assert.Equal(7, tileId);
    }
}
