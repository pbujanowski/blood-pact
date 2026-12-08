using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class BloodPoolSystemTests
{
    [Fact]
    public void Update_WhenBloodPoolHasDecay_ReducesBloodByElapsedTime()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new BloodPoolComponent { Current = 80f, Max = 100f, DecayRate = 4f });

        new BloodPoolSystem().Update(world.Entities, elapsedSeconds: 2.5f);

        Assert.Equal(70f, world.Entities.Get<BloodPoolComponent>(entity).Current);
    }

    [Fact]
    public void Update_WhenBloodReachesZero_DoesNotGoNegative()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new BloodPoolComponent { Current = 2f, Max = 100f, DecayRate = 4f });

        new BloodPoolSystem().Update(world.Entities, elapsedSeconds: 1f);

        Assert.Equal(0f, world.Entities.Get<BloodPoolComponent>(entity).Current);
    }

    [Fact]
    public void Update_WhenDecayRateIsZero_PreservesBlood()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new BloodPoolComponent { Current = 80f, Max = 100f, DecayRate = 0f });

        new BloodPoolSystem().Update(world.Entities, elapsedSeconds: 10f);

        Assert.Equal(80f, world.Entities.Get<BloodPoolComponent>(entity).Current);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Update_WhenElapsedTimeIsInvalid_ThrowsArgumentOutOfRangeException(float elapsedSeconds)
    {
        using var world = new GameplayWorld();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BloodPoolSystem().Update(world.Entities, elapsedSeconds));
    }

    [Fact]
    public void Update_WhenBloodPoolIsOutsideItsBounds_ThrowsInvalidDataException()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(new BloodPoolComponent { Current = 101f, Max = 100f, DecayRate = 1f });

        Assert.Throws<InvalidDataException>(
            () => new BloodPoolSystem().Update(world.Entities, elapsedSeconds: 1f));
    }
}
