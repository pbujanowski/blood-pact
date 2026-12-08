using System.Numerics;
using BloodPact.Core.Collision;

namespace BloodPact.Core.Tests.Collision;

public sealed class CircleAabbCollisionTests
{
    private static readonly Aabb Wall = new(Vector2.Zero, new Vector2(1f, 1f));

    [Fact]
    public void ResolveMovement_WhenNoObstacles_AppliesFullDisplacement()
    {
        var result = CircleAabbCollision.ResolveMovement(
            new Vector2(2f, 3f),
            radius: 0.5f,
            new Vector2(-1f, 2f),
            Array.Empty<Aabb>());

        Assert.Equal(new Vector2(1f, 5f), result);
    }

    [Fact]
    public void ResolveMovement_WhenMovingIntoWall_StopsAtContactAndSlidesAlongIt()
    {
        var result = CircleAabbCollision.ResolveMovement(
            new Vector2(-2f, 0f),
            radius: 0.5f,
            new Vector2(2f, 1f),
            new[] { Wall });

        Assert.Equal(-1.5f, result.X, precision: 5);
        Assert.Equal(1f, result.Y, precision: 5);
    }

    [Fact]
    public void ResolveMovement_WhenCircleStartsInsideWall_PushesItOutside()
    {
        var result = CircleAabbCollision.ResolveMovement(
            Vector2.Zero,
            radius: 0.5f,
            Vector2.Zero,
            new[] { Wall });

        Assert.Equal(-1.5f, result.X, precision: 5);
        Assert.Equal(0f, result.Y, precision: 5);
    }

    [Fact]
    public void ResolveMovement_WhenApproachingFromOppositeSide_StopsAtContact()
    {
        var result = CircleAabbCollision.ResolveMovement(
            new Vector2(2f, 0f),
            radius: 0.5f,
            new Vector2(-2f, 0f),
            new[] { Wall });

        Assert.Equal(1.5f, result.X, precision: 5);
    }

    [Fact]
    public void ResolveMovement_WhenRadiusIsInvalid_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CircleAabbCollision.ResolveMovement(
                Vector2.Zero,
                radius: 0f,
                Vector2.Zero,
                Array.Empty<Aabb>()));
    }

    [Fact]
    public void ResolveMovement_WhenMovementWouldOverflow_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CircleAabbCollision.ResolveMovement(
                new Vector2(float.MaxValue, 0f),
                radius: 0.5f,
                new Vector2(float.MaxValue, 0f),
                Array.Empty<Aabb>()));
    }
}
