using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Quests;

namespace BloodPact.Core.Tests.Quests;

public sealed class QuestJsonLoaderTests
{
    [Fact]
    public void Deserialize_WhenJsonIsValid_LoadsQuestDefinitions()
    {
        var json = """
            [
              {
                "questId": "hunt",
                "title": "Hunt",
                "description": "Kill enemies",
                "objectiveType": "kill",
                "requiredCount": 2,
                "targetFaction": "enemy",
                "rewardXp": 50
              },
              {
                "questId": "shrine",
                "title": "Shrine",
                "description": "Find it",
                "objectiveType": "explore",
                "requiredCount": 1,
                "targetX": 10,
                "targetY": 12,
                "targetRadius": 2,
                "rewardXp": 25
              }
            ]
            """;

        var quests = QuestJsonLoader.Deserialize(json);

        Assert.Equal(2, quests.Count);
        Assert.Equal("hunt", quests[0].QuestId);
        Assert.Equal(QuestObjectiveType.Kill, quests[0].ObjectiveType);
        Assert.Equal(Faction.Enemy, quests[0].TargetFaction);
        Assert.Equal(QuestObjectiveType.Explore, quests[1].ObjectiveType);
    }

    [Fact]
    public void Deserialize_WhenQuestIdDuplicated_ThrowsInvalidDataException()
    {
        var json = """
            [
              {"questId":"q1","title":"A","objectiveType":"kill","requiredCount":1,"targetFaction":"enemy","rewardXp":1},
              {"questId":"q1","title":"B","objectiveType":"kill","requiredCount":1,"targetFaction":"enemy","rewardXp":1}
            ]
            """;

        Assert.Throws<InvalidDataException>(() => QuestJsonLoader.Deserialize(json));
    }
}
