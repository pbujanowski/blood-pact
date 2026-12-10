using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Collision;
using BloodPact.Core.Content;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class CollisionSystem
{
    private readonly QueryDescription _obstacleQuery =
        new QueryDescription().WithAll<PositionComponent, AabbColliderComponent>();
    private readonly QueryDescription _movingCircleQuery =
        new QueryDescription().WithAll<PositionComponent, VelocityComponent, CircleColliderComponent>();
    private readonly List<Aabb> _obstacles = new();
    private readonly List<Aabb> _scratchObstacles = new();
    private readonly ForEach _collectObstacle;
    private readonly ForEach _resolveMovingCircle;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private WorldMapDefinition? _tileMap;
    private Func<int, bool>? _isTileBlocked;
    private int _updateInProgress;

    public CollisionSystem()
    {
        _collectObstacle = CollectObstacle;
        _resolveMovingCircle = ResolveMovingCircle;
    }

    public void Update(ArchWorld world, float elapsedSeconds)
    {
        Update(world, elapsedSeconds, null, null);
    }

    public void Update(
        ArchWorld world,
        float elapsedSeconds,
        WorldMapDefinition? tileMap,
        Func<int, bool>? isTileBlocked)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elapsedSeconds),
                elapsedSeconds,
                "Elapsed time must be finite and non-negative.");
        }

        if ((tileMap is null) != (isTileBlocked is null))
        {
            throw new ArgumentException("Tile map and tile-block predicate must both be provided or both be null.");
        }

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Collision system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;
        _tileMap = tileMap;
        _isTileBlocked = isTileBlocked;

        try
        {
            _obstacles.Clear();
            world.Query(in _obstacleQuery, _collectObstacle);
            world.Query(in _movingCircleQuery, _resolveMovingCircle);
        }
        finally
        {
            _world = null;
            _tileMap = null;
            _isTileBlocked = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void CollectObstacle(Entity entity)
    {
        var world = GetActiveWorld();
        var position = world.Get<PositionComponent>(entity).Value;
        var halfExtents = world.Get<AabbColliderComponent>(entity).HalfExtents;
        var minimum = position - halfExtents;
        var maximum = position + halfExtents;

        if (!IsFinite(position) ||
            !IsFinite(halfExtents) ||
            !IsFinite(minimum) ||
            !IsFinite(maximum) ||
            halfExtents.X <= 0f ||
            halfExtents.Y <= 0f)
        {
            throw new InvalidDataException("AABB collider position and half-extents must be finite and positive.");
        }

        _obstacles.Add(new Aabb(position, halfExtents));
    }

    private void ResolveMovingCircle(Entity entity)
    {
        var world = GetActiveWorld();
        ref var position = ref world.Get<PositionComponent>(entity);
        var velocity = world.Get<VelocityComponent>(entity).Value;
        var radius = world.Get<CircleColliderComponent>(entity).Radius;

        if (!IsFinite(velocity))
        {
            throw new InvalidDataException("Circle collider velocity must be finite.");
        }

        var displacement = velocity * _elapsedSeconds;
        IReadOnlyList<Aabb> obstacles = _obstacles;
        if (_tileMap is not null && _isTileBlocked is not null)
        {
            _scratchObstacles.Clear();
            _scratchObstacles.AddRange(_obstacles);
            AppendBlockedTileObstacles(_scratchObstacles, position.Value, radius, displacement, _tileMap, _isTileBlocked);
            obstacles = _scratchObstacles;
        }

        position.Value = CircleAabbCollision.ResolveMovement(
            position.Value,
            radius,
            displacement,
            obstacles);
    }

    private static void AppendBlockedTileObstacles(
        List<Aabb> target,
        Vector2 position,
        float radius,
        Vector2 displacement,
        WorldMapDefinition map,
        Func<int, bool> isTileBlocked)
    {
        var end = position + displacement;
        var minX = MathF.Min(position.X, end.X) - radius - 1f;
        var maxX = MathF.Max(position.X, end.X) + radius + 1f;
        var minY = MathF.Min(position.Y, end.Y) - radius - 1f;
        var maxY = MathF.Max(position.Y, end.Y) + radius + 1f;

        var tileMinX = (int)MathF.Floor(minX);
        var tileMaxX = (int)MathF.Floor(maxX);
        var tileMinY = (int)MathF.Floor(minY);
        var tileMaxY = (int)MathF.Floor(maxY);

        for (var tileY = tileMinY; tileY <= tileMaxY; tileY++)
        {
            for (var tileX = tileMinX; tileX <= tileMaxX; tileX++)
            {
                if (!map.TryGetTile(tileX, tileY, out var tileId) || !isTileBlocked(tileId))
                {
                    continue;
                }

                target.Add(new Aabb(new Vector2(tileX + 0.5f, tileY + 0.5f), new Vector2(0.5f, 0.5f)));
            }
        }
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The collision query is not active.");
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }
}
