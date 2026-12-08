using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class MovementSystem
{
    private readonly QueryDescription _movingEntities =
        new QueryDescription().WithAll<PositionComponent, VelocityComponent>().WithNone<CircleColliderComponent>();
    private readonly ForEach _applyMovement;
    private ArchWorld? _world;
    private float _elapsedSeconds;

    public MovementSystem()
    {
        _applyMovement = ApplyMovement;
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

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            world.Query(in _movingEntities, _applyMovement);
        }
        finally
        {
            _world = null;
        }
    }

    private void ApplyMovement(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The movement query is not active.");
        ref var position = ref world.Get<PositionComponent>(entity);
        ref var velocity = ref world.Get<VelocityComponent>(entity);

        position.Value += velocity.Value * _elapsedSeconds;
    }
}
