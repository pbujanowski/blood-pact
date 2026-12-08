using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class ExperienceSystemTests
{
    [Fact]
    public void CalculateXpToNextLevel_WhenLevelIsOne_ReturnsBaseValue()
    {
        var xp = ExperienceSystem.CalculateXpToNextLevel(1);

        Assert.Equal(100f, xp);
    }

    [Fact]
    public void CalculateXpToNextLevel_WhenLevelIncreases_GrowsMonotonically()
    {
        var levelOne = ExperienceSystem.CalculateXpToNextLevel(1);
        var levelFive = ExperienceSystem.CalculateXpToNextLevel(5);
        var levelTen = ExperienceSystem.CalculateXpToNextLevel(10);

        Assert.True(levelOne < levelFive);
        Assert.True(levelFive < levelTen);
    }

    [Fact]
    public void Update_WhenEnemyDies_GrantsXpOnceAndMarksRewardClaimed()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        var enemy = world.Entities.Create(
            new HealthComponent { Current = 0f, Max = 100f },
            new XpRewardComponent { Amount = 60f, Claimed = false });

        var system = new ExperienceSystem();
        system.Update(world.Entities, xpMultiplier: 1f);
        system.Update(world.Entities, xpMultiplier: 1f);

        var experience = world.Entities.Get<ExperienceComponent>(player);
        var reward = world.Entities.Get<XpRewardComponent>(enemy);
        Assert.Equal(60f, experience.CurrentXp);
        Assert.Equal(0f, experience.PendingXp);
        Assert.True(reward.Claimed);
    }

    [Fact]
    public void Update_WhenXpMultiplierIsApplied_GrantsScaledXp()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        world.Entities.Create(
            new HealthComponent { Current = 0f, Max = 100f },
            new XpRewardComponent { Amount = 60f, Claimed = false });

        new ExperienceSystem().Update(world.Entities, xpMultiplier: 1.5f);

        var experience = world.Entities.Get<ExperienceComponent>(player);
        Assert.Equal(90f, experience.CurrentXp);
    }

    [Fact]
    public void Update_WhenEnoughXpIsGranted_LevelsUpAndAwardsPoints()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        world.Entities.Create(
            new HealthComponent { Current = 0f, Max = 100f },
            new XpRewardComponent { Amount = 120f, Claimed = false });

        new ExperienceSystem().Update(world.Entities, xpMultiplier: 1f);

        var experience = world.Entities.Get<ExperienceComponent>(player);
        var attributes = world.Entities.Get<AttributesComponent>(player);
        var powers = world.Entities.Get<VampiricPowersComponent>(player);
        Assert.Equal(2, experience.Level);
        Assert.Equal(20f, experience.CurrentXp);
        Assert.Equal(ExperienceSystem.CalculateXpToNextLevel(2), experience.XpToNextLevel);
        Assert.Equal(1, attributes.UnspentPoints);
        Assert.Equal(1, powers.AvailableSkillPoints);
    }

    [Fact]
    public void Update_WhenXpSpansMultipleLevels_AppliesAllLevelUps()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        world.Entities.Create(
            new HealthComponent { Current = 0f, Max = 100f },
            new XpRewardComponent { Amount = 1000f, Claimed = false });

        new ExperienceSystem().Update(world.Entities, xpMultiplier: 1f);

        var experience = world.Entities.Get<ExperienceComponent>(player);
        var attributes = world.Entities.Get<AttributesComponent>(player);
        var powers = world.Entities.Get<VampiricPowersComponent>(player);
        Assert.True(experience.Level > 2);
        Assert.Equal(experience.Level - 1, attributes.UnspentPoints);
        Assert.Equal(experience.Level - 1, powers.AvailableSkillPoints);
        Assert.True(experience.CurrentXp >= 0f);
        Assert.True(experience.CurrentXp < experience.XpToNextLevel || experience.Level == ExperienceSystem.MaxLevel);
    }

    [Fact]
    public void Update_WhenRewardIsInvalid_ThrowsInvalidDataException()
    {
        using var world = new GameplayWorld();
        CreatePlayer(world);
        world.Entities.Create(
            new HealthComponent { Current = 0f, Max = 100f },
            new XpRewardComponent { Amount = -1f, Claimed = false });

        Assert.Throws<InvalidDataException>(() => new ExperienceSystem().Update(world.Entities, xpMultiplier: 1f));
    }

    private static Entity CreatePlayer(GameplayWorld world)
    {
        return world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new HealthComponent { Current = 100f, Max = 100f },
            new BloodPoolComponent { Current = 80f, Max = 100f, DecayRate = 1f },
            new FactionComponent { Value = Faction.Player },
            new AttributesComponent
            {
                Strength = 5,
                Dexterity = 4,
                Vitality = 5,
                BloodPotency = 4,
                Occultism = 3,
                UnspentPoints = 0
            },
            new CombatStatsComponent
            {
                BaseMaxHealth = 100f,
                BaseMaxBlood = 100f,
                BaseMeleeDamage = 20f,
                BaseMoveSpeed = 4f,
                BaseDashCooldownSeconds = 0.8f,
                BaseFeedBloodRestored = 35f
            },
            new ExperienceComponent
            {
                Level = 1,
                CurrentXp = 0f,
                XpToNextLevel = ExperienceSystem.CalculateXpToNextLevel(1),
                PendingXp = 0f
            },
            new VampiricPowersComponent
            {
                AvailableSkillPoints = 0,
                UnlockedPowers = VampiricPowerFlags.None
            });
    }
}
