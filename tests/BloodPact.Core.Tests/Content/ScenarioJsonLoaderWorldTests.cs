using BloodPact.Core.Content;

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
}
