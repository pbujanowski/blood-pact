using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class BloodPoolSystem
{
    private readonly QueryDescription _bloodPools =
        new QueryDescription().WithAll<BloodPoolComponent>();
    private readonly ForEach _decayBloodPool;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public BloodPoolSystem()
    {
        _decayBloodPool = DecayBloodPool;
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
            throw new InvalidOperationException("Blood pool system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            world.Query(in _bloodPools, _decayBloodPool);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void DecayBloodPool(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The blood pool query is not active.");
        ref var bloodPool = ref world.Get<BloodPoolComponent>(entity);

        if (!float.IsFinite(bloodPool.Current) ||
            !float.IsFinite(bloodPool.Max) ||
            !float.IsFinite(bloodPool.DecayRate) ||
            bloodPool.Max <= 0f ||
            bloodPool.DecayRate < 0f ||
            bloodPool.Current < 0f ||
            bloodPool.Current > bloodPool.Max)
        {
            throw new InvalidDataException("Blood pool values must be finite and within their configured bounds.");
        }

        var remainingBlood = bloodPool.Current - (double)bloodPool.DecayRate * _elapsedSeconds;
        bloodPool.Current = (float)Math.Max(0d, remainingBlood);
    }
}
