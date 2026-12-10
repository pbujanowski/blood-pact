using BloodPact.Core.Content;
using BloodPact.Core.World;
using BloodPact.Data;

namespace BloodPact.Core.Tests.Content;

public sealed class ScenarioJsonLoaderWorldTests
{
    [Fact]
    public void Deserialize_WhenScenarioIncludesWorldAndProps_LoadsThem()
    {
        var chunkTiles = string.Join(',', Enumerable.Repeat(0, 1024));
        var json = "{" +
                   "\"name\":\"W\"," +
                   "\"playerSpawn\":{\"x\":1,\"y\":1}," +
                   "\"world\":{\"name\":\"Region\",\"chunkWidth\":32,\"chunkHeight\":32,\"chunks\":[{\"x\":0,\"y\":0,\"tileIds\":[" + chunkTiles + "]}]}," +
                   "\"props\":[{\"id\":\"p1\",\"kind\":\"tent\",\"x\":2,\"y\":2,\"halfWidth\":1,\"halfHeight\":0.5,\"blocksMovement\":true}]," +
                   "\"quests\":[],\"dialogues\":[],\"npcs\":[],\"enemies\":[],\"pickups\":[]," +
                   "\"obstacles\":[] }";

        var scenario = ScenarioJsonLoader.Deserialize(json);

        Assert.NotNull(scenario.World);
        Assert.Single(scenario.World!.Chunks);
        Assert.Single(scenario.Props);
        Assert.Equal("tent", scenario.Props[0].Kind);
        Assert.True(scenario.Props[0].BlocksMovement);
    }

    [Fact]
    public void Deserialize_WhenSpawnOutsideWorldBounds_ThrowsInvalidDataException()
    {
        var chunkTiles = string.Join(',', Enumerable.Repeat(0, 1024));
        var json = "{" +
                   "\"name\":\"W\"," +
                   "\"playerSpawn\":{\"x\":100,\"y\":1}," +
                   "\"world\":{\"name\":\"Region\",\"chunkWidth\":32,\"chunkHeight\":32,\"chunks\":[{\"x\":0,\"y\":0,\"tileIds\":[" + chunkTiles + "]}]}," +
                   "\"props\":[],\"quests\":[],\"dialogues\":[],\"npcs\":[],\"enemies\":[],\"pickups\":[],\"obstacles\":[] }";

        var ex = Assert.Throws<InvalidDataException>(() => ScenarioJsonLoader.Deserialize(json));
        Assert.Contains("spawn", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Deserialize_WhenPlayerSpawnIsOnBlockedTile_ThrowsInvalidDataException()
    {
        var tiles = Enumerable.Repeat(0, 1024).ToArray();
        tiles[1 * 32 + 1] = 5;
        var json = "{" +
                   "\"name\":\"W\"," +
                   "\"playerSpawn\":{\"x\":1,\"y\":1}," +
                   "\"world\":{\"name\":\"Region\",\"chunkWidth\":32,\"chunkHeight\":32,\"chunks\":[{\"x\":0,\"y\":0,\"tileIds\":[" + string.Join(',', tiles) + "]}]}," +
                   "\"props\":[],\"quests\":[],\"dialogues\":[],\"npcs\":[],\"enemies\":[],\"pickups\":[],\"obstacles\":[] }";

        var ex = Assert.Throws<InvalidDataException>(() => ScenarioJsonLoader.Deserialize(json));
        Assert.Contains("blocked tile", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Deserialize_WhenEnemyIsOutsideWorldBounds_ThrowsInvalidDataException()
    {
        var chunkTiles = string.Join(',', Enumerable.Repeat(0, 1024));
        var json = "{" +
                   "\"name\":\"W\"," +
                   "\"playerSpawn\":{\"x\":1,\"y\":1}," +
                   "\"world\":{\"name\":\"Region\",\"chunkWidth\":32,\"chunkHeight\":32,\"chunks\":[{\"x\":0,\"y\":0,\"tileIds\":[" + chunkTiles + "]}]}," +
                   "\"enemies\":[{\"id\":\"e1\",\"archetype\":\"ghoul\",\"x\":100,\"y\":1}]," +
                   "\"props\":[],\"quests\":[],\"dialogues\":[],\"npcs\":[],\"pickups\":[],\"obstacles\":[] }";

        var ex = Assert.Throws<InvalidDataException>(() => ScenarioJsonLoader.Deserialize(json));
        Assert.Contains("Enemy 'e1'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Deserialize_WhenPrologueContentIsLoaded_ContainsExplorableWorldAndPlacedContent()
    {
        var path = ScenarioContentStore.GetPrologueScenarioPath();
        Assert.True(File.Exists(path), $"Missing prologue scenario at '{path}'.");

        var scenario = ScenarioJsonLoader.Deserialize(File.ReadAllText(path));

        Assert.NotNull(scenario.World);
        Assert.Equal(6, scenario.World!.Chunks.Count);
        var bounds = scenario.World.GetWorldBounds();
        Assert.True(bounds.MaxX - bounds.MinX >= 64f);
        Assert.True(bounds.MaxY - bounds.MinY >= 64f);
        Assert.True(scenario.World.TryGetTile((int)scenario.PlayerSpawn.X, (int)scenario.PlayerSpawn.Y, out var spawnTile));
        Assert.False(TileCatalog.IsBlocked(spawnTile));
        Assert.True(scenario.World.Chunks.Sum(chunk => chunk.TileIds.Count(tileId => TileCatalog.IsBlocked(tileId))) > 0);
        Assert.True(scenario.Quests.Count >= 4);
        Assert.True(scenario.Npcs.Count >= 5);
        Assert.True(scenario.Props.Count >= 2);
    }
}
