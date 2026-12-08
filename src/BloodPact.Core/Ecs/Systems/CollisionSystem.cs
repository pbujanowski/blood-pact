using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Collision;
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
    private readonly ForEach _collectObstacle;
    private readonly ForEach _resolveMovingCircle;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public CollisionSystem()
    {
        _collectObstacle = CollectObstacle;
        _resolveMovingCircle = ResolveMovingCircle;
    }

    public void Update(ArchWorld world, float elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elapsedSeconds),
                elapsedSeconds,
                "Elapsed time must be finite and non-negative.");
        }

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Collision system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            _obstacles.Clear();
            world.Query(in _obstacleQuery, _collectObstacle);
            world.Query(in _movingCircleQuery, _resolveMovingCircle);
        }
        finally
        {
            _world = null;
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

        position.Value = CircleAabbCollision.ResolveMovement(
            position.Value,
            radius,
            velocity * _elapsedSeconds,
            _obstacles);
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
