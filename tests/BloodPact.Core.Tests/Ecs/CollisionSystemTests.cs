using System.Numerics;
using BloodPact.Core.Content;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.World;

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

    [Fact]
    public void Update_WhenTileIsBlocked_StopsCircleAtTileEdge()
    {
        using var world = new GameplayWorld();
        var map = CreateWorld((2, 0, TileCatalog.Wall));
        var player = world.Entities.Create(
            new PositionComponent { Value = new Vector2(0.5f, 0.5f) },
            new VelocityComponent { Value = new Vector2(4f, 0f) },
            new CircleColliderComponent { Radius = 0.5f });

        new CollisionSystem().Update(world.Entities, 0.5f, map, TileCatalog.IsBlocked);

        var result = world.Entities.Get<PositionComponent>(player).Value;
        Assert.Equal(1.5f, result.X, precision: 5);
        Assert.Equal(0.5f, result.Y, precision: 5);
    }

    [Fact]
    public void Update_WhenCircleSlidesAlongBlockedTile_PreservesPerpendicularMovement()
    {
        using var world = new GameplayWorld();
        var map = CreateWorld((2, 0, TileCatalog.Wall));
        var player = world.Entities.Create(
            new PositionComponent { Value = new Vector2(0.5f, 0.5f) },
            new VelocityComponent { Value = new Vector2(4f, 2f) },
            new CircleColliderComponent { Radius = 0.5f });

        new CollisionSystem().Update(world.Entities, 0.5f, map, TileCatalog.IsBlocked);

        var result = world.Entities.Get<PositionComponent>(player).Value;
        Assert.Equal(1.5f, result.X, precision: 5);
        Assert.Equal(1.5f, result.Y, precision: 5);
    }

    [Fact]
    public void Update_WhenBlockedTileIsInNegativeChunk_StopsCircleAtChunkBoundary()
    {
        using var world = new GameplayWorld();
        var positiveChunk = new ChunkData(0, 0, new int[ChunkData.TileCount]);
        var negativeChunkTiles = new int[ChunkData.TileCount];
        negativeChunkTiles[0 * ChunkData.Width + (ChunkData.Width - 1)] = TileCatalog.Wall;
        var map = new WorldMapDefinition(
            "Negative",
            ChunkData.Width,
            ChunkData.Height,
            [positiveChunk, new ChunkData(-1, 0, negativeChunkTiles)]);
        var player = world.Entities.Create(
            new PositionComponent { Value = new Vector2(-4f, 0.5f) },
            new VelocityComponent { Value = new Vector2(6f, 0f) },
            new CircleColliderComponent { Radius = 0.5f });

        new CollisionSystem().Update(world.Entities, 0.5f, map, TileCatalog.IsBlocked);

        var result = world.Entities.Get<PositionComponent>(player).Value;
        Assert.Equal(-1.5f, result.X, precision: 5);
        Assert.Equal(0.5f, result.Y, precision: 5);
    }

    [Fact]
    public void Update_WhenTileIsWalkable_AppliesFullMovement()
    {
        using var world = new GameplayWorld();
        var map = CreateWorld((2, 0, TileCatalog.Path));
        var player = world.Entities.Create(
            new PositionComponent { Value = new Vector2(0.5f, 0.5f) },
            new VelocityComponent { Value = new Vector2(4f, 0f) },
            new CircleColliderComponent { Radius = 0.5f });

        new CollisionSystem().Update(world.Entities, 0.5f, map, TileCatalog.IsBlocked);

        var result = world.Entities.Get<PositionComponent>(player).Value;
        Assert.Equal(2.5f, result.X, precision: 5);
    }

    [Fact]
    public void Update_WhenOnlyTileMapIsProvided_ThrowsArgumentException()
    {
        using var world = new GameplayWorld();
        var map = CreateWorld((2, 0, TileCatalog.Wall));

        Assert.Throws<ArgumentException>(
            () => new CollisionSystem().Update(world.Entities, 0.1f, map, null));
    }

    private static WorldMapDefinition CreateWorld(params (int X, int Y, int TileId)[] tiles)
    {
        var tileIds = new int[ChunkData.TileCount];
        foreach (var tile in tiles)
        {
            tileIds[tile.Y * ChunkData.Width + tile.X] = tile.TileId;
        }

        return new WorldMapDefinition("Test", ChunkData.Width, ChunkData.Height, [new ChunkData(0, 0, tileIds)]);
    }
}
