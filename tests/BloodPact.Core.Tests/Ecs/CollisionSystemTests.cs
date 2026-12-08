using System.Numerics;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class CollisionSystemTests
{
    [Fact]
    public void Update_WhenCircleHitsAabb_StopsAndSlidesTheEntity()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new AabbColliderComponent { HalfExtents = new Vector2(1f, 1f) });
        var player = world.Entities.Create(
            new PositionComponent { Value = new Vector2(-2f, 0f) },
            new VelocityComponent { Value = new Vector2(4f, 2f) },
            new CircleColliderComponent { Radius = 0.5f });

        new CollisionSystem().Update(world.Entities, elapsedSeconds: 0.5f);

        var result = world.Entities.Get<PositionComponent>(player).Value;
        Assert.Equal(-1.5f, result.X, precision: 5);
        Assert.Equal(1f, result.Y, precision: 5);
    }

    [Fact]
    public void Update_WhenCircleHasNoAabbObstacles_AppliesFullMovement()
    {
        using var world = new GameplayWorld();
        var player = world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new VelocityComponent { Value = new Vector2(2f, -4f) },
            new CircleColliderComponent { Radius = 0.5f });

        new CollisionSystem().Update(world.Entities, elapsedSeconds: 0.25f);

        Assert.Equal(new Vector2(0.5f, -1f), world.Entities.Get<PositionComponent>(player).Value);
    }

    [Fact]
    public void Update_WhenAabbHalfExtentsAreInvalid_ThrowsInvalidDataException()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new AabbColliderComponent { HalfExtents = new Vector2(-1f, 1f) });

        Assert.Throws<InvalidDataException>(
            () => new CollisionSystem().Update(world.Entities, elapsedSeconds: 0.1f));
    }

    [Fact]
    public void Update_WhenElapsedTimeIsInvalid_ThrowsArgumentOutOfRangeException()
    {
        using var world = new GameplayWorld();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CollisionSystem().Update(world.Entities, float.NaN));
    }
}
