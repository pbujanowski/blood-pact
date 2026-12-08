using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class EnemyAiSystemTests
{
    [Fact]
    public void Update_WhenNoTargetIsInAggroRange_PatrolsBetweenHomeEndpoints()
    {
        using var world = new GameplayWorld();
        var enemy = CreateEnemy(world, Vector2.Zero, patrolOffset: new Vector2(2f, 0f));
        var system = new EnemyAiSystem();

        system.Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.Equal(AiState.Patrol, world.Entities.Get<AiStateComponent>(enemy).State);
        Assert.Equal(new Vector2(2f, 0f), world.Entities.Get<VelocityComponent>(enemy).Value);

        world.Entities.Set(enemy, new PositionComponent { Value = new Vector2(2f, 0f) });
        system.Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.False(world.Entities.Get<AiStateComponent>(enemy).PatrolForward);
        Assert.Equal(new Vector2(-2f, 0f), world.Entities.Get<VelocityComponent>(enemy).Value);
    }

    [Fact]
    public void Update_WhenTargetEntersAggroAttackAndLeashRanges_TransitionsStatesCorrectly()
    {
        using var world = new GameplayWorld();
        var enemy = CreateEnemy(world, Vector2.Zero, patrolOffset: new Vector2(2f, 0f));
        var player = CreatePlayer(world, new Vector2(5f, 0f));
        var system = new EnemyAiSystem();

        system.Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.Equal(AiState.Chase, world.Entities.Get<AiStateComponent>(enemy).State);
        Assert.Equal(new Vector2(4f, 0f), world.Entities.Get<VelocityComponent>(enemy).Value);
        Assert.False(world.Entities.Get<MeleeAttackRequestComponent>(enemy).IsRequested);

        world.Entities.Set(player, new PositionComponent { Value = new Vector2(1.5f, 0f) });
        system.Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.Equal(AiState.Attack, world.Entities.Get<AiStateComponent>(enemy).State);
        Assert.Equal(Vector2.Zero, world.Entities.Get<VelocityComponent>(enemy).Value);
        Assert.True(world.Entities.Get<MeleeAttackRequestComponent>(enemy).IsRequested);
        Assert.Equal(Vector2.UnitX, world.Entities.Get<MeleeAttackRequestComponent>(enemy).Direction);

        world.Entities.Set(player, new PositionComponent { Value = new Vector2(7f, 0f) });
        system.Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.Equal(AiState.Chase, world.Entities.Get<AiStateComponent>(enemy).State);
        Assert.False(world.Entities.Get<MeleeAttackRequestComponent>(enemy).IsRequested);

        world.Entities.Set(player, new PositionComponent { Value = new Vector2(12f, 0f) });
        system.Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.Equal(AiState.Patrol, world.Entities.Get<AiStateComponent>(enemy).State);
    }

    [Fact]
    public void Update_WhenEnemyIsStaggered_StopsMovingAndSuppressesAttacks()
    {
        using var world = new GameplayWorld();
        var enemy = CreateEnemy(world, Vector2.Zero, staggerRemaining: 2f);
        CreatePlayer(world, new Vector2(1f, 0f));

        new EnemyAiSystem().Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.Equal(AiState.Staggered, world.Entities.Get<AiStateComponent>(enemy).State);
        Assert.Equal(Vector2.Zero, world.Entities.Get<VelocityComponent>(enemy).Value);
        Assert.False(world.Entities.Get<MeleeAttackRequestComponent>(enemy).IsRequested);
    }

    [Fact]
    public void Update_WhenBloodMoonIsActive_ScalesChaseSpeedAndAggroRange()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(new MoonCycleComponent
        {
            Phase = MoonPhase.BloodMoon,
            PhaseDurationSeconds = 30f
        });
        var enemy = CreateEnemy(world, Vector2.Zero);
        CreatePlayer(world, new Vector2(7f, 0f));

        new EnemyAiSystem().Update(world.Entities, elapsedSeconds: 0.1f);

        var ai = world.Entities.Get<AiStateComponent>(enemy);
        var velocity = world.Entities.Get<VelocityComponent>(enemy).Value;
        Assert.Equal(AiState.Chase, ai.State);
        Assert.Equal(4f * MoonCycleSystem.GetModifiers(MoonPhase.BloodMoon).EnemySpeedMultiplier, velocity.X, precision: 5);
    }

    private static Entity CreateEnemy(
        GameplayWorld world,
        Vector2 position,
        Vector2 patrolOffset = default,
        float staggerRemaining = 0f)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new VelocityComponent(),
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Enemy },
            new MeleeAttackRequestComponent(),
            new StaggerComponent
            {
                HealthThresholdFraction = 0.2f,
                DurationSeconds = 4f,
                RemainingSeconds = staggerRemaining,
                HasTriggered = staggerRemaining > 0f
            },
            new AiStateComponent
            {
                State = AiState.Patrol,
                HomePosition = position,
                PatrolOffset = patrolOffset,
                PatrolSpeed = 2f,
                ChaseSpeed = 4f,
                AggroRange = 6f,
                LeashRange = 8f,
                AttackRange = 2f,
                PatrolForward = true
            });
    }

    private static Entity CreatePlayer(GameplayWorld world, Vector2 position)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Player });
    }
}
