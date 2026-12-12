using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Events;

namespace BloodPact.Core.Tests;

public sealed class GameplayEventAndStatusTests
{
    [Fact]
    public void GameplayEventBuffer_EnqueueAcrossWrapAround_PreservesFifoOrder()
    {
        var buffer = new GameplayEventBuffer();
        for (var i = 0; i < 100; i++)
        {
            Assert.True(buffer.Enqueue(GameplayEventType.MeleeSlash, Vector2.Zero, i, i));
        }

        for (var i = 0; i < 100; i++)
        {
            Assert.True(buffer.TryDequeue(out var drained));
            Assert.Equal(i, drained.Magnitude);
            Assert.Equal(i, drained.EntityId);
        }

        Assert.True(buffer.IsEmpty);

        for (var i = 0; i < GameplayEventBuffer.Capacity; i++)
        {
            Assert.True(buffer.Enqueue(GameplayEventType.MistDash, new Vector2(i, 0f), 2f, 7));
        }

        for (var i = 0; i < GameplayEventBuffer.Capacity; i++)
        {
            Assert.True(buffer.TryDequeue(out var type, out var position, out var magnitude, out var entityId));
            Assert.Equal(GameplayEventType.MistDash, type);
            Assert.Equal(new Vector2(i, 0f), position);
            Assert.Equal(2f, magnitude);
            Assert.Equal(7, entityId);
        }

        Assert.True(buffer.IsEmpty);
    }

    [Fact]
    public void GameplayEventBuffer_WhenCapacityIsReached_RejectsNewestEvent()
    {
        var buffer = new GameplayEventBuffer();
        for (var i = 0; i < GameplayEventBuffer.Capacity; i++)
        {
            Assert.True(buffer.Enqueue(GameplayEventType.LevelUp, Vector2.Zero, i, 0));
        }

        Assert.False(buffer.Enqueue(GameplayEventType.LevelUp, Vector2.Zero, 999f, 0));
        Assert.Equal(GameplayEventBuffer.Capacity, buffer.Count);

        Assert.True(buffer.TryDequeue(out var first));
        Assert.Equal(0f, first.Magnitude);
    }

    [Fact]
    public void StatusEffectSystem_WhenDurationExpires_ClearsSlot()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(new StatusEffectsComponent());
        ref var effects = ref world.Entities.Get<StatusEffectsComponent>(entity);
        Assert.True(StatusEffectSystem.TryApply(ref effects, StatusEffectType.Fear, 0.5f, 1f));
        Assert.True(StatusEffectSystem.IsActive(effects, StatusEffectType.Fear));

        new StatusEffectSystem().Update(world.Entities, elapsedSeconds: 0.6f);

        var updated = world.Entities.Get<StatusEffectsComponent>(entity);
        Assert.False(StatusEffectSystem.IsActive(updated, StatusEffectType.Fear));
        Assert.Equal(StatusEffectType.None, updated.Slot0.Type);
        Assert.Equal(0f, updated.Slot0.RemainingDuration);
    }

    [Fact]
    public void StatusEffectSystem_WhenBleedIsActive_TicksHealthDown()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new HealthComponent { Current = 100f, Max = 100f },
            new StatusEffectsComponent());
        ref var effects = ref world.Entities.Get<StatusEffectsComponent>(entity);
        Assert.True(StatusEffectSystem.TryApply(ref effects, StatusEffectType.Bleed, 2f, 10f));

        var system = new StatusEffectSystem();
        system.Update(world.Entities, elapsedSeconds: 0.5f);

        Assert.Equal(95f, world.Entities.Get<HealthComponent>(entity).Current, precision: 5);

        system.Update(world.Entities, elapsedSeconds: 2f);

        Assert.Equal(75f, world.Entities.Get<HealthComponent>(entity).Current, precision: 5);
        var updated = world.Entities.Get<StatusEffectsComponent>(entity);
        Assert.False(StatusEffectSystem.IsActive(updated, StatusEffectType.Bleed));
    }

    [Fact]
    public void EnemyAiSystem_WhenFearIsActive_ForcesFleeAndMovesAway()
    {
        using var world = new GameplayWorld();
        var enemy = CreateEnemy(world);
        CreatePlayer(world, new Vector2(3f, 0f));
        ref var effects = ref world.Entities.Get<StatusEffectsComponent>(enemy);
        Assert.True(StatusEffectSystem.TryApply(ref effects, StatusEffectType.Fear, 2f, 1f));

        new StatusEffectSystem().Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.Equal(AiState.Flee, world.Entities.Get<AiStateComponent>(enemy).State);

        new EnemyAiSystem().Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.Equal(AiState.Flee, world.Entities.Get<AiStateComponent>(enemy).State);
        var velocity = world.Entities.Get<VelocityComponent>(enemy).Value;
        Assert.True(velocity.X < 0f);
        Assert.False(world.Entities.Get<MeleeAttackRequestComponent>(enemy).IsRequested);
    }

    [Fact]
    public void EnemyAiSystem_WhenStunned_PausesMovementAndAttacks()
    {
        using var world = new GameplayWorld();
        var enemy = CreateEnemy(world);
        CreatePlayer(world, new Vector2(1f, 0f));
        world.Entities.Set(enemy, new VelocityComponent { Value = new Vector2(2f, 0f) });
        world.Entities.Set(enemy, new MeleeAttackRequestComponent { IsRequested = true, Direction = Vector2.UnitX });
        ref var effects = ref world.Entities.Get<StatusEffectsComponent>(enemy);
        Assert.True(StatusEffectSystem.TryApply(ref effects, StatusEffectType.Stunned, 1f, 1f));

        new EnemyAiSystem().Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.Equal(Vector2.Zero, world.Entities.Get<VelocityComponent>(enemy).Value);
        Assert.False(world.Entities.Get<MeleeAttackRequestComponent>(enemy).IsRequested);
    }

    [Fact]
    public void MeleeAttackSystem_WhenActivePhaseStarts_EmitsRichSlashAndHitEvents()
    {
        using var world = new GameplayWorld();
        var attacker = world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Player },
            new PendingDamageComponent(),
            new MeleeAttackComponent
            {
                Damage = 12f,
                Range = 2f,
                HalfAngleRadians = MathF.PI / 4f,
                CooldownSeconds = 1f,
                ActiveSeconds = 0.1f,
                RecoverySeconds = 0.2f
            },
            new MeleeAttackRequestComponent { IsRequested = true, Direction = Vector2.UnitX });
        world.Entities.Create(
            new PositionComponent { Value = Vector2.UnitX },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Enemy },
            new PendingDamageComponent());
        var system = new MeleeAttackSystem { GameplayEvents = world.GameplayEvents };

        system.Update(world.Entities, elapsedSeconds: 0f);

        Assert.True(world.GameplayEvents.TryDequeue(out var slash));
        Assert.Equal(GameplayEventType.MeleeSlash, slash.Type);
        Assert.Equal(Vector2.Zero, slash.WorldPosition);
        Assert.Equal(12f, slash.Magnitude);
        Assert.Equal(attacker.Id, slash.EntityId);

        Assert.True(world.GameplayEvents.TryDequeue(out var hit));
        Assert.Equal(GameplayEventType.MeleeHit, hit.Type);
        Assert.Equal(Vector2.Zero, hit.WorldPosition);
        Assert.Equal(12f, hit.Magnitude);
        Assert.Equal(attacker.Id, hit.EntityId);
        Assert.True(world.GameplayEvents.IsEmpty);
    }

    private static Entity CreateEnemy(GameplayWorld world)
    {
        return world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new VelocityComponent(),
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Enemy },
            new MeleeAttackRequestComponent(),
            new StatusEffectsComponent(),
            new AiStateComponent
            {
                State = AiState.Patrol,
                HomePosition = Vector2.Zero,
                PatrolOffset = new Vector2(1f, 0f),
                PatrolSpeed = 1.5f,
                ChaseSpeed = 2.5f,
                AggroRange = 6f,
                LeashRange = 8f,
                AttackRange = 1f,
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
