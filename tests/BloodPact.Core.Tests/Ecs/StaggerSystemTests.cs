using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class StaggerSystemTests
{
    [Fact]
    public void Update_WhenHealthDropsToThreshold_TriggersStaggerForConfiguredDuration()
    {
        using var world = new GameplayWorld();
        var entity = CreateStaggerable(world, currentHealth: 20f, maxHealth: 100f);

        new StaggerSystem().Update(world.Entities, elapsedSeconds: 0.1f);

        var stagger = world.Entities.Get<StaggerComponent>(entity);
        Assert.True(stagger.HasTriggered);
        Assert.Equal(4f, stagger.RemainingSeconds);
    }

    [Fact]
    public void Update_WhenHealthIsAboveThreshold_DoesNotTriggerStagger()
    {
        using var world = new GameplayWorld();
        var entity = CreateStaggerable(world, currentHealth: 21f, maxHealth: 100f);

        new StaggerSystem().Update(world.Entities, elapsedSeconds: 0.5f);

        var stagger = world.Entities.Get<StaggerComponent>(entity);
        Assert.False(stagger.HasTriggered);
        Assert.Equal(0f, stagger.RemainingSeconds);
    }

    [Fact]
    public void Update_WhenStaggerExpires_DoesNotReTriggerWhileBelowThreshold()
    {
        using var world = new GameplayWorld();
        var entity = CreateStaggerable(world, currentHealth: 15f, maxHealth: 100f);
        var system = new StaggerSystem();

        system.Update(world.Entities, elapsedSeconds: 0f);
        system.Update(world.Entities, elapsedSeconds: 4.5f);
        system.Update(world.Entities, elapsedSeconds: 1f);

        var stagger = world.Entities.Get<StaggerComponent>(entity);
        Assert.True(stagger.HasTriggered);
        Assert.Equal(0f, stagger.RemainingSeconds);
    }

    [Fact]
    public void Update_WhenHealedAboveThresholdAndDamagedAgain_CanStaggerAgain()
    {
        using var world = new GameplayWorld();
        var entity = CreateStaggerable(world, currentHealth: 15f, maxHealth: 100f);
        var system = new StaggerSystem();

        system.Update(world.Entities, elapsedSeconds: 0f);
        system.Update(world.Entities, elapsedSeconds: 5f);

        world.Entities.Set(entity, new HealthComponent { Current = 60f, Max = 100f });
        system.Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.False(world.Entities.Get<StaggerComponent>(entity).HasTriggered);

        world.Entities.Set(entity, new HealthComponent { Current = 15f, Max = 100f });
        system.Update(world.Entities, elapsedSeconds: 0.1f);

        var stagger = world.Entities.Get<StaggerComponent>(entity);
        Assert.True(stagger.HasTriggered);
        Assert.Equal(4f, stagger.RemainingSeconds);
    }

    [Fact]
    public void Update_WhenEntityDies_ClearsRemainingStagger()
    {
        using var world = new GameplayWorld();
        var entity = CreateStaggerable(world, currentHealth: 15f, maxHealth: 100f);
        var system = new StaggerSystem();

        system.Update(world.Entities, elapsedSeconds: 0f);
        world.Entities.Set(entity, new HealthComponent { Current = 0f, Max = 100f });
        system.Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.Equal(0f, world.Entities.Get<StaggerComponent>(entity).RemainingSeconds);
    }

    [Theory]
    [InlineData(0f, 4f)]
    [InlineData(1.2f, 4f)]
    [InlineData(0.2f, 0f)]
    public void Update_WhenStaggerConfigIsInvalid_ThrowsInvalidDataException(
        float thresholdFraction,
        float durationSeconds)
    {
        using var world = new GameplayWorld();
        world.Entities.Create(
            new HealthComponent { Current = 50f, Max = 100f },
            new StaggerComponent
            {
                HealthThresholdFraction = thresholdFraction,
                DurationSeconds = durationSeconds
            });

        Assert.Throws<InvalidDataException>(
            () => new StaggerSystem().Update(world.Entities, elapsedSeconds: 0.1f));
    }

    private static Entity CreateStaggerable(GameplayWorld world, float currentHealth, float maxHealth)
    {
        return world.Entities.Create(
            new HealthComponent { Current = currentHealth, Max = maxHealth },
            new StaggerComponent
            {
                HealthThresholdFraction = 0.2f,
                DurationSeconds = 4f
            });
    }
}
