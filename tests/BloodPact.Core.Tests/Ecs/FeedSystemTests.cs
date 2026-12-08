using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class FeedSystemTests
{
    [Fact]
    public void Update_WhenStaggeredEnemyIsInRange_KillsTargetAndRestoresResourcesAndInvulnerability()
    {
        using var world = new GameplayWorld();
        var player = CreateFeeder(
            world,
            Vector2.Zero,
            health: 70f,
            blood: 40f,
            requested: true);
        var enemy = CreateTarget(
            world,
            new Vector2(1.5f, 0f),
            Faction.Enemy,
            staggerRemaining: 2f);

        new FeedSystem().Update(world.Entities, elapsedSeconds: 0f);

        var playerHealth = world.Entities.Get<HealthComponent>(player);
        var playerBlood = world.Entities.Get<BloodPoolComponent>(player);
        var feed = world.Entities.Get<FeedComponent>(player);
        var request = world.Entities.Get<FeedRequestComponent>(player);
        var invulnerability = world.Entities.Get<InvulnerabilityComponent>(player);

        Assert.Equal(90f, playerHealth.Current);
        Assert.Equal(75f, playerBlood.Current);
        Assert.Equal(0.4f, invulnerability.RemainingSeconds, precision: 5);
        Assert.Equal(0.5f, feed.RecoveryRemainingSeconds, precision: 5);
        Assert.False(request.IsRequested);
        Assert.Equal(0f, world.Entities.Get<HealthComponent>(enemy).Current);
        Assert.Equal(0f, world.Entities.Get<StaggerComponent>(enemy).RemainingSeconds);
    }

    [Fact]
    public void Update_WhenMultipleStaggeredEnemiesAreInRange_FeedsOnClosestTargetOnly()
    {
        using var world = new GameplayWorld();
        CreateFeeder(world, Vector2.Zero, health: 50f, blood: 50f, requested: true);
        var farther = CreateTarget(world, new Vector2(1.8f, 0f), Faction.Enemy, staggerRemaining: 2f);
        var closer = CreateTarget(world, new Vector2(0.8f, 0f), Faction.Enemy, staggerRemaining: 2f);

        new FeedSystem().Update(world.Entities, elapsedSeconds: 0f);

        Assert.Equal(0f, world.Entities.Get<HealthComponent>(closer).Current);
        Assert.Equal(15f, world.Entities.Get<HealthComponent>(farther).Current);
    }

    [Fact]
    public void Update_WhenTargetsAreNotStaggeredOrOutOfRangeOrNotHostile_LeavesThemAlive()
    {
        using var world = new GameplayWorld();
        var player = CreateFeeder(world, Vector2.Zero, health: 50f, blood: 50f, requested: true);
        var unstaggered = CreateTarget(world, new Vector2(1f, 0f), Faction.Enemy, staggerRemaining: 0f);
        var outOfRange = CreateTarget(world, new Vector2(3f, 0f), Faction.Enemy, staggerRemaining: 2f);
        var ally = CreateTarget(world, new Vector2(1f, 0f), Faction.Player, staggerRemaining: 2f);
        var neutral = CreateTarget(world, new Vector2(1f, 0f), Faction.Neutral, staggerRemaining: 2f);

        new FeedSystem().Update(world.Entities, elapsedSeconds: 0f);

        Assert.Equal(15f, world.Entities.Get<HealthComponent>(unstaggered).Current);
        Assert.Equal(15f, world.Entities.Get<HealthComponent>(outOfRange).Current);
        Assert.Equal(15f, world.Entities.Get<HealthComponent>(ally).Current);
        Assert.Equal(15f, world.Entities.Get<HealthComponent>(neutral).Current);
        Assert.Equal(50f, world.Entities.Get<BloodPoolComponent>(player).Current);
    }

    [Fact]
    public void Update_WhenFeederIsInRecovery_DiscardsRequestAndDecrementsRecovery()
    {
        using var world = new GameplayWorld();
        var player = CreateFeeder(
            world,
            Vector2.Zero,
            health: 50f,
            blood: 50f,
            requested: true,
            recoveryRemaining: 0.4f);
        var enemy = CreateTarget(world, new Vector2(1f, 0f), Faction.Enemy, staggerRemaining: 2f);

        new FeedSystem().Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.Equal(0.3f, world.Entities.Get<FeedComponent>(player).RecoveryRemainingSeconds, precision: 5);
        Assert.False(world.Entities.Get<FeedRequestComponent>(player).IsRequested);
        Assert.Equal(15f, world.Entities.Get<HealthComponent>(enemy).Current);
    }

    [Fact]
    public void Update_WhenFeedingRestoresResourcesAboveMax_ClampsToMaxAndClearsBloodFrenzy()
    {
        using var world = new GameplayWorld();
        var player = CreateFeeder(world, Vector2.Zero, health: 95f, blood: 0f, requested: true);
        world.Entities.Add(
            player,
            new BloodFrenzyComponent
            {
                IsActive = true,
                MeleeDamageMultiplier = 1.35f,
                HealthDrainPerSecond = 2f,
                MinimumHealth = 1f
            });
        CreateTarget(world, new Vector2(1f, 0f), Faction.Enemy, staggerRemaining: 2f);

        new FeedSystem().Update(world.Entities, elapsedSeconds: 0f);

        Assert.Equal(100f, world.Entities.Get<HealthComponent>(player).Current);
        Assert.Equal(35f, world.Entities.Get<BloodPoolComponent>(player).Current);
        Assert.False(world.Entities.Get<BloodFrenzyComponent>(player).IsActive);
    }

    private static Entity CreateFeeder(
        GameplayWorld world,
        Vector2 position,
        float health,
        float blood,
        bool requested,
        float recoveryRemaining = 0f)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = health, Max = 100f },
            new BloodPoolComponent { Current = blood, Max = 100f, DecayRate = 1f },
            new FactionComponent { Value = Faction.Player },
            new InvulnerabilityComponent(),
            new FeedComponent
            {
                Range = 2f,
                BloodRestored = 35f,
                HealthRestored = 20f,
                InvulnerabilitySeconds = 0.4f,
                RecoverySeconds = 0.5f,
                RecoveryRemainingSeconds = recoveryRemaining
            },
            new FeedRequestComponent { IsRequested = requested });
    }

    private static Entity CreateTarget(
        GameplayWorld world,
        Vector2 position,
        Faction faction,
        float staggerRemaining)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new VelocityComponent { Value = Vector2.UnitX },
            new HealthComponent { Current = 15f, Max = 100f },
            new PendingDamageComponent { Amount = 5f },
            new FactionComponent { Value = faction },
            new StaggerComponent
            {
                HealthThresholdFraction = 0.2f,
                DurationSeconds = 4f,
                RemainingSeconds = staggerRemaining,
                HasTriggered = staggerRemaining > 0f
            });
    }
}
