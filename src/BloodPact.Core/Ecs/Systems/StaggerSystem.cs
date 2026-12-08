using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class StaggerSystem
{
    private readonly QueryDescription _staggerableQuery =
        new QueryDescription().WithAll<HealthComponent, StaggerComponent>();
    private readonly ForEach _updateStagger;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public StaggerSystem()
    {
        _updateStagger = UpdateStagger;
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
            throw new InvalidOperationException("Stagger system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            world.Query(in _staggerableQuery, _updateStagger);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void UpdateStagger(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The stagger query is not active.");
        var health = world.Get<HealthComponent>(entity);
        ref var stagger = ref world.Get<StaggerComponent>(entity);

        ValidateHealth(health);
        ValidateStagger(stagger);

        if (health.Current <= 0f)
        {
            stagger.RemainingSeconds = 0f;
            return;
        }

        var thresholdHealth = (double)health.Max * stagger.HealthThresholdFraction;
        if (health.Current > thresholdHealth)
        {
            stagger.HasTriggered = false;
            stagger.RemainingSeconds = 0f;
            return;
        }

        if (stagger.RemainingSeconds > 0f)
        {
            stagger.HasTriggered = true;
            stagger.RemainingSeconds = MathF.Max(0f, stagger.RemainingSeconds - _elapsedSeconds);
            return;
        }

        if (!stagger.HasTriggered)
        {
            stagger.HasTriggered = true;
            stagger.RemainingSeconds = stagger.DurationSeconds;
        }
    }

    private static void ValidateHealth(HealthComponent health)
    {
        if (!float.IsFinite(health.Current) ||
            !float.IsFinite(health.Max) ||
            health.Max <= 0f ||
            health.Current < 0f ||
            health.Current > health.Max)
        {
            throw new InvalidDataException("Health must have a finite maximum and a current value within its bounds.");
        }
    }

    private static void ValidateStagger(StaggerComponent stagger)
    {
        if (!float.IsFinite(stagger.HealthThresholdFraction) ||
            !float.IsFinite(stagger.DurationSeconds) ||
            !float.IsFinite(stagger.RemainingSeconds) ||
            stagger.HealthThresholdFraction <= 0f ||
            stagger.HealthThresholdFraction > 1f ||
            stagger.DurationSeconds <= 0f ||
            stagger.RemainingSeconds < 0f ||
            stagger.RemainingSeconds > stagger.DurationSeconds)
        {
            throw new InvalidDataException("Stagger configuration and timer must be finite and within bounds.");
        }
    }
}
