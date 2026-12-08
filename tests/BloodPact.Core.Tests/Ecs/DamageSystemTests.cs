using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class DamageSystemTests
{
    [Fact]
    public void Update_WhenDamageIsPending_ReducesHealthAndConsumesDamage()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new HealthComponent { Current = 75f, Max = 100f },
            new PendingDamageComponent { Amount = 20f });

        new DamageSystem().Update(world.Entities);

        Assert.Equal(55f, world.Entities.Get<HealthComponent>(entity).Current);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(entity).Amount);
    }

    [Fact]
    public void Update_WhenDamageExceedsHealth_ClampsHealthAtZero()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new HealthComponent { Current = 10f, Max = 100f },
            new PendingDamageComponent { Amount = 15f });

        new DamageSystem().Update(world.Entities);

        Assert.Equal(0f, world.Entities.Get<HealthComponent>(entity).Current);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(entity).Amount);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Update_WhenPendingDamageIsInvalid_ThrowsAndPreservesHealth(float amount)
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new HealthComponent { Current = 75f, Max = 100f },
            new PendingDamageComponent { Amount = amount });

        Assert.Throws<InvalidDataException>(() => new DamageSystem().Update(world.Entities));

        Assert.Equal(75f, world.Entities.Get<HealthComponent>(entity).Current);
        Assert.Equal(amount, world.Entities.Get<PendingDamageComponent>(entity).Amount);
    }

    [Fact]
    public void Update_WhenHealthIsOutsideItsBounds_ThrowsInvalidDataException()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(
            new HealthComponent { Current = 101f, Max = 100f },
            new PendingDamageComponent { Amount = 1f });

        Assert.Throws<InvalidDataException>(() => new DamageSystem().Update(world.Entities));
    }

    [Fact]
    public void Update_WhenEntityIsInvulnerable_DiscardsPendingDamage()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new HealthComponent { Current = 75f, Max = 100f },
            new PendingDamageComponent { Amount = 20f },
            new InvulnerabilityComponent { RemainingSeconds = 0.5f });

        new DamageSystem().Update(world.Entities);

        Assert.Equal(75f, world.Entities.Get<HealthComponent>(entity).Current);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(entity).Amount);
    }
}
