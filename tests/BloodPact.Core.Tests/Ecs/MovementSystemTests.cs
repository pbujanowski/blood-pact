using System.Numerics;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class MovementSystemTests
{
    [Fact]
    public void Update_WhenEntityHasPositionAndVelocity_AdvancesPositionByElapsedTime()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new PositionComponent { Value = new Vector2(2f, -1f) },
            new VelocityComponent { Value = new Vector2(4f, 2f) });

        new MovementSystem().Update(world.Entities, elapsedSeconds: 0.5f);

        Assert.Equal(new Vector2(4f, 0f), world.Entities.Get<PositionComponent>(entity).Value);
    }

    [Fact]
    public void Update_WhenEntityHasNoVelocity_LeavesItsPositionUnchanged()
    {
        using var world = new GameplayWorld();
        var initialPosition = new Vector2(2f, -1f);
        var entity = world.Entities.Create(new PositionComponent { Value = initialPosition });

        new MovementSystem().Update(world.Entities, elapsedSeconds: 0.5f);

        Assert.Equal(initialPosition, world.Entities.Get<PositionComponent>(entity).Value);
    }

    [Fact]
    public void Update_WhenEntityHasCircleCollider_LeavesPositionToCollisionSystem()
    {
        using var world = new GameplayWorld();
        var initialPosition = new Vector2(1f, 2f);
        var entity = world.Entities.Create(
            new PositionComponent { Value = initialPosition },
            new VelocityComponent { Value = new Vector2(4f, 0f) },
            new CircleColliderComponent { Radius = 0.5f });

        new MovementSystem().Update(world.Entities, elapsedSeconds: 0.5f);

        Assert.Equal(initialPosition, world.Entities.Get<PositionComponent>(entity).Value);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Update_WhenElapsedTimeIsInvalid_ThrowsArgumentOutOfRangeException(float elapsedSeconds)
    {
        using var world = new GameplayWorld();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new MovementSystem().Update(world.Entities, elapsedSeconds));
    }
}
