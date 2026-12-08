using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class DamageSystem
{
    private readonly QueryDescription _damageableEntities =
        new QueryDescription().WithAll<HealthComponent, PendingDamageComponent>();
    private readonly ForEach _applyDamage;
    private ArchWorld? _world;
    private int _updateInProgress;

    public DamageSystem()
    {
        _applyDamage = ApplyDamage;
    }

    public void Update(ArchWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Damage system updates cannot overlap.");
        }

        _world = world;

        try
        {
            world.Query(in _damageableEntities, _applyDamage);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void ApplyDamage(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The damage query is not active.");
        ref var health = ref world.Get<HealthComponent>(entity);
        ref var pendingDamage = ref world.Get<PendingDamageComponent>(entity);

        ValidateHealth(health);
        if (!float.IsFinite(pendingDamage.Amount) || pendingDamage.Amount < 0f)
        {
            throw new InvalidDataException("Pending damage must be finite and non-negative.");
        }

        if (world.Has<InvulnerabilityComponent>(entity))
        {
            ref var invulnerability = ref world.Get<InvulnerabilityComponent>(entity);
            if (!float.IsFinite(invulnerability.RemainingSeconds) || invulnerability.RemainingSeconds < 0f)
            {
                throw new InvalidDataException("Invulnerability time must be finite and non-negative.");
            }

            if (invulnerability.RemainingSeconds > 0f)
            {
                pendingDamage.Amount = 0f;
                return;
            }
        }

        health.Current = (float)Math.Max(0d, (double)health.Current - pendingDamage.Amount);
        pendingDamage.Amount = 0f;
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
}
