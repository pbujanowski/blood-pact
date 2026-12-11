using Arch.Core;
using BloodPact.Core.Content;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Quests;

namespace BloodPact.Core.Tests.Content;

public sealed class EntityTextureKeyTests
{
    [Theory]
    [InlineData("feral_ghoul", "enemy_feral_ghoul")]
    [InlineData("grave_hound", "enemy_grave_hound")]
    [InlineData("witch_hunter", "enemy_witch_hunter")]
    [InlineData("huntmaster_varr", "enemy_huntmaster_varr")]
    public void ForEnemyArchetype_WhenKnownArchetype_ReturnsManifestKey(string archetype, string expected)
    {
        Assert.Equal(expected, EntityTextureKeys.ForEnemyArchetype(archetype));
    }

    [Theory]
    [InlineData("moon_chalice", "item_moon_chalice")]
    [InlineData("burial_token", "item_burial_token")]
    [InlineData("blood_vial", "item_blood_vial")]
    public void ForPickupItem_WhenKnownItem_ReturnsManifestKey(string itemId, string expected)
    {
        Assert.Equal(expected, EntityTextureKeys.ForPickupItem(itemId));
    }

    [Fact]
    public void ForEnemyArchetype_WhenKeyAlreadyPrefixed_DoesNotDuplicatePrefix()
    {
        Assert.Equal("enemy_feral_ghoul", EntityTextureKeys.ForEnemyArchetype("enemy_feral_ghoul"));
    }

    [Fact]
    public void ForPickupItem_WhenKeyAlreadyPrefixed_DoesNotDuplicatePrefix()
    {
        Assert.Equal("item_blood_vial", EntityTextureKeys.ForPickupItem("item_blood_vial"));
    }

    [Fact]
    public void ScenarioBootstrapper_WhenEnemiesAndPickupsSpawn_AssignsSpriteTextureKeys()
    {
        const string json = """
        {
          "name": "Sprite Keys",
          "playerSpawn": { "x": 0, "y": 0 },
          "enemies": [
            {
              "id": "ghoul_1", "archetype": "feral_ghoul", "faction": "Enemy", "x": 2, "y": 2,
              "patrolOffsetX": 0, "patrolOffsetY": 0, "maxHealth": 10, "meleeDamage": 1,
              "meleeRange": 1, "meleeHalfAngleRadians": 1, "meleeCooldownSeconds": 1,
              "meleeWindupSeconds": 0.1, "meleeActiveSeconds": 0.1, "meleeRecoverySeconds": 0.1,
              "staggerHealthThresholdFraction": 0.2, "staggerDurationSeconds": 1, "xpReward": 1,
              "patrolSpeed": 1, "chaseSpeed": 1, "aggroRange": 1, "leashRange": 1, "attackRange": 1
            }
          ],
          "pickups": [
            { "id": "pickup_1", "itemId": "moon_chalice", "x": 3, "y": 3 }
          ],
          "quests": [],
          "dialogues": []
        }
        """;

        var scenario = ScenarioJsonLoader.Deserialize(json);
        var session = ScenarioBootstrapper.CreateSession(scenario);
        var query = new QueryDescription().WithAll<SpriteComponent>();
        var textureKeys = new List<string>();

        session.World.Entities.Query(in query, (Entity _, ref SpriteComponent sprite) =>
        {
            textureKeys.Add(sprite.TextureKey);
        });

        Assert.Contains("enemy_feral_ghoul", textureKeys);
        Assert.Contains("item_moon_chalice", textureKeys);
    }
}
