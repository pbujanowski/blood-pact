using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class BloodFrenzySystemTests
{
    [Fact]
    public void Update_WhenBloodPoolIsEmpty_ActivatesFrenzyAndDrainsHealthToMinimum()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new BloodPoolComponent { Current = 0f, Max = 100f, DecayRate = 1f },
            new HealthComponent { Current = 5f, Max = 100f },
            new BloodFrenzyComponent
            {
                MeleeDamageMultiplier = 1.35f,
                HealthDrainPerSecond = 3f,
                MinimumHealth = 1f
            });

        var system = new BloodFrenzySystem();
        system.Update(world.Entities, elapsedSeconds: 1f);
        Assert.True(world.Entities.Get<BloodFrenzyComponent>(entity).IsActive);
        Assert.Equal(2f, world.Entities.Get<HealthComponent>(entity).Current);

        system.Update(world.Entities, elapsedSeconds: 2f);
        Assert.Equal(1f, world.Entities.Get<HealthComponent>(entity).Current);
    }

    [Fact]
    public void Update_WhenBloodPoolIsPositive_DeactivatesFrenzyWithoutDrainingHealth()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new BloodPoolComponent { Current = 10f, Max = 100f, DecayRate = 1f },
            new HealthComponent { Current = 80f, Max = 100f },
            new BloodFrenzyComponent
            {
                IsActive = true,
                MeleeDamageMultiplier = 1.35f,
                HealthDrainPerSecond = 5f,
                MinimumHealth = 1f
            });

        new BloodFrenzySystem().Update(world.Entities, elapsedSeconds: 2f);

        Assert.False(world.Entities.Get<BloodFrenzyComponent>(entity).IsActive);
        Assert.Equal(80f, world.Entities.Get<HealthComponent>(entity).Current);
    }
}
