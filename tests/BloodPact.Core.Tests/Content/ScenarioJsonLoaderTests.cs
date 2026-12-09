using BloodPact.Core.Content;

namespace BloodPact.Core.Tests.Content;

public sealed class ScenarioJsonLoaderTests
{
    [Fact]
    public void Deserialize_WhenScenarioIsValid_ReturnsDefinitions()
    {
        const string json = """
        {
          "name": "Test Scenario",
          "playerSpawn": { "x": 3, "y": 4 },
          "moon": { "phase": "Waxing", "phaseDurationSeconds": 30, "elapsedInPhaseSeconds": 1 },
          "obstacles": [ { "x": 1, "y": 2, "halfWidth": 0.5, "halfHeight": 0.5 } ],
          "enemies": [
            {
              "id": "e1", "archetype": "witch_hunter", "faction": "Enemy", "x": 5, "y": 6, "patrolOffsetX": 1, "patrolOffsetY": 0,
              "maxHealth": 100, "meleeDamage": 10, "meleeRange": 1.6, "meleeHalfAngleRadians": 1.0, "meleeCooldownSeconds": 1.2,
              "meleeWindupSeconds": 0.2, "meleeActiveSeconds": 0.1, "meleeRecoverySeconds": 0.2, "staggerHealthThresholdFraction": 0.2,
              "staggerDurationSeconds": 5, "xpReward": 60, "patrolSpeed": 1.5, "chaseSpeed": 3, "aggroRange": 6, "leashRange": 9, "attackRange": 1.3
            }
          ],
          "npcs": [
            { "id": "n1", "name": "Elder", "dialogueId": "d1", "grantsQuestId": "q1", "x": 2, "y": 2, "interactRadius": 2 }
          ],
          "quests": [
            { "questId": "q1", "title": "Q", "description": "D", "objectiveType": "kill", "requiredCount": 1, "targetFaction": "enemy", "rewardXp": 10 }
          ],
          "dialogues": [
            { "dialogueId": "d1", "speaker": "Elder", "lines": ["hi"], "grantsQuestId": "q1" }
          ]
        }
        """;

        var scenario = ScenarioJsonLoader.Deserialize(json);

        Assert.Equal("Test Scenario", scenario.Name);
        Assert.Equal(3f, scenario.PlayerSpawn.X);
        Assert.Equal(4f, scenario.PlayerSpawn.Y);
        Assert.Single(scenario.Obstacles);
        Assert.Single(scenario.Enemies);
        Assert.Single(scenario.Npcs);
        Assert.Single(scenario.Quests);
        Assert.Single(scenario.Dialogues);
        Assert.Equal("q1", scenario.Npcs[0].GrantsQuestId);
    }

    [Fact]
    public void Deserialize_WhenNpcReferencesMissingDialogue_ThrowsInvalidDataException()
    {
        const string json = """
        {
          "playerSpawn": { "x": 0, "y": 0 },
          "npcs": [ { "id": "n1", "name": "Elder", "dialogueId": "missing", "x": 1, "y": 1, "interactRadius": 2 } ],
          "quests": [],
          "dialogues": []
        }
        """;

        var ex = Assert.Throws<InvalidDataException>(() => ScenarioJsonLoader.Deserialize(json));
        Assert.Contains("missing dialogue", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Deserialize_WhenDuplicateQuestId_ThrowsInvalidDataException()
    {
        const string json = """
        {
          "playerSpawn": { "x": 0, "y": 0 },
          "quests": [
            { "questId": "q1", "title": "Q1", "description": "", "objectiveType": "kill", "requiredCount": 1, "targetFaction": "enemy", "rewardXp": 1 },
            { "questId": "q1", "title": "Q2", "description": "", "objectiveType": "kill", "requiredCount": 1, "targetFaction": "enemy", "rewardXp": 1 }
          ]
        }
        """;

        var ex = Assert.Throws<InvalidDataException>(() => ScenarioJsonLoader.Deserialize(json));
        Assert.Contains("duplicate quest id", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
