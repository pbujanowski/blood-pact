using System.Numerics;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests;

public sealed class AudioEventBufferTests
{
    [Fact]
    public void EnqueueAndTryDequeue_PreservesFifoOrder()
    {
        var buffer = new AudioEventBuffer();

        Assert.True(buffer.Enqueue(SfxKey.MeleeSlash));
        Assert.True(buffer.Enqueue(SfxKey.MeleeHit));
        Assert.True(buffer.Enqueue(SfxKey.QuestComplete));
        Assert.Equal(3, buffer.Count);

        Assert.True(buffer.TryDequeue(out var first));
        Assert.Equal(SfxKey.MeleeSlash, first);
        Assert.True(buffer.TryDequeue(out var second));
        Assert.Equal(SfxKey.MeleeHit, second);
        Assert.True(buffer.TryDequeue(out var third));
        Assert.Equal(SfxKey.QuestComplete, third);
        Assert.False(buffer.TryDequeue(out _));
        Assert.True(buffer.IsEmpty);
    }

    [Fact]
    public void Enqueue_WhenCapacityIsReached_DropsNewestWithoutCorruptingRing()
    {
        var buffer = new AudioEventBuffer();
        for (var i = 0; i < AudioEventBuffer.Capacity; i++)
        {
            Assert.True(buffer.Enqueue(SfxKey.UiClick));
        }

        Assert.False(buffer.Enqueue(SfxKey.MeleeHit));
        Assert.Equal(AudioEventBuffer.Capacity, buffer.Count);

        for (var i = 0; i < AudioEventBuffer.Capacity; i++)
        {
            Assert.True(buffer.TryDequeue(out var key));
            Assert.Equal(SfxKey.UiClick, key);
        }

        Assert.False(buffer.TryDequeue(out _));
    }

    [Fact]
    public void EnqueueAfterDrain_WrapsIndicesSafely()
    {
        var buffer = new AudioEventBuffer();
        for (var i = 0; i < 40; i++)
        {
            buffer.Enqueue(SfxKey.MeleeSlash);
        }

        for (var i = 0; i < 40; i++)
        {
            Assert.True(buffer.TryDequeue(out _));
        }

        for (var i = 0; i < 64; i++)
        {
            Assert.True(buffer.Enqueue(SfxKey.MistDash));
        }

        for (var i = 0; i < 64; i++)
        {
            Assert.True(buffer.TryDequeue(out var key));
            Assert.Equal(SfxKey.MistDash, key);
        }

        Assert.True(buffer.IsEmpty);
    }

    [Fact]
    public void MeleeAttackSystem_WhenActivePhaseStarts_EmitsSlashAndHit()
    {
        using var world = new GameplayWorld();
        CreateCombatEntity(
            world,
            Vector2.Zero,
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: Vector2.UnitX);
        CreateCombatEntity(world, Vector2.UnitX, Faction.Enemy);
        var system = new MeleeAttackSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0f);

        Assert.True(world.AudioEvents.TryDequeue(out var slash));
        Assert.Equal(SfxKey.MeleeSlash, slash);
        Assert.True(world.AudioEvents.TryDequeue(out var hit));
        Assert.Equal(SfxKey.MeleeHit, hit);
        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void MeleeAttackSystem_WhenStrikeMisses_EmitsSlashOnly()
    {
        using var world = new GameplayWorld();
        CreateCombatEntity(
            world,
            Vector2.Zero,
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: Vector2.UnitX);
        var system = new MeleeAttackSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0f);

        Assert.True(world.AudioEvents.TryDequeue(out var slash));
        Assert.Equal(SfxKey.MeleeSlash, slash);
        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void DashSystem_WhenDashIsTriggered_EmitsMistDash()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(
            new PositionComponent(),
            new InvulnerabilityComponent(),
            new DashComponent
            {
                IsRequested = true,
                Direction = Vector2.UnitX,
                Speed = 10f,
                DurationSeconds = 0.25f,
                CooldownSeconds = 1f,
                InvulnerabilitySeconds = 0.2f
            });
        var system = new DashSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.True(world.AudioEvents.TryDequeue(out var key));
        Assert.Equal(SfxKey.MistDash, key);
        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void DashSystem_WhenRequestedDuringCooldown_DoesNotEmit()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(
            new PositionComponent(),
            new InvulnerabilityComponent(),
            new DashComponent
            {
                IsRequested = true,
                Direction = Vector2.UnitX,
                Speed = 10f,
                DurationSeconds = 0.25f,
                CooldownSeconds = 1f,
                CooldownRemaining = 0.5f,
                InvulnerabilitySeconds = 0.2f
            });
        var system = new DashSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void FeedSystem_WhenFeedIsExecuted_EmitsFeedBite()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(
            new PositionComponent(),
            new HealthComponent { Current = 70f, Max = 100f },
            new BloodPoolComponent { Current = 40f, Max = 100f, DecayRate = 1f },
            new FactionComponent { Value = Faction.Player },
            new InvulnerabilityComponent(),
            new FeedComponent
            {
                Range = 2f,
                BloodRestored = 35f,
                HealthRestored = 20f,
                InvulnerabilitySeconds = 0.4f,
                RecoverySeconds = 0.5f
            },
            new FeedRequestComponent { IsRequested = true });
        world.Entities.Create(
            new PositionComponent { Value = new Vector2(1f, 0f) },
            new VelocityComponent(),
            new HealthComponent { Current = 15f, Max = 100f },
            new PendingDamageComponent { Amount = 5f },
            new FactionComponent { Value = Faction.Enemy },
            new StaggerComponent
            {
                HealthThresholdFraction = 0.2f,
                DurationSeconds = 4f,
                RemainingSeconds = 2f,
                HasTriggered = true
            });
        var system = new FeedSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0f);

        Assert.True(world.AudioEvents.TryDequeue(out var key));
        Assert.Equal(SfxKey.FeedBite, key);
        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void FeedSystem_WhenNoValidTarget_DoesNotEmit()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(
            new PositionComponent(),
            new HealthComponent { Current = 70f, Max = 100f },
            new BloodPoolComponent { Current = 40f, Max = 100f, DecayRate = 1f },
            new FactionComponent { Value = Faction.Player },
            new InvulnerabilityComponent(),
            new FeedComponent
            {
                Range = 2f,
                BloodRestored = 35f,
                HealthRestored = 20f,
                InvulnerabilitySeconds = 0.4f,
                RecoverySeconds = 0.5f
            },
            new FeedRequestComponent { IsRequested = true });
        var system = new FeedSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0f);

        Assert.True(world.AudioEvents.IsEmpty);
    }

    private static Entity CreateCombatEntity(
        GameplayWorld world,
        Vector2 position,
        Faction faction,
        bool addAttack = false,
        bool requested = false,
        Vector2 direction = default)
    {
        var entity = world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = faction },
            new PendingDamageComponent());

        if (addAttack)
        {
            world.Entities.Add(
                entity,
                new MeleeAttackComponent
                {
                    Damage = 12f,
                    Range = 2f,
                    HalfAngleRadians = MathF.PI / 4f,
                    CooldownSeconds = 1f,
                    ActiveSeconds = 0.1f,
                    RecoverySeconds = 0.2f
                });
            world.Entities.Add(
                entity,
                new MeleeAttackRequestComponent { IsRequested = requested, Direction = direction });
        }

        return entity;
    }
}
