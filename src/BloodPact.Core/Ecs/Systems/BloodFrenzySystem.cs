using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Events;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class BloodFrenzySystem
{
    private readonly QueryDescription _frenzyEntities =
        new QueryDescription().WithAll<BloodPoolComponent, HealthComponent, BloodFrenzyComponent>();
    private readonly ForEach _updateFrenzy;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public BloodFrenzySystem()
    {
        _updateFrenzy = UpdateFrenzy;
    }

    public AudioEventBuffer? AudioEvents { get; set; }

    public GameplayEventBuffer? GameplayEvents { get; set; }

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
            throw new InvalidOperationException("Blood frenzy system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            world.Query(in _frenzyEntities, _updateFrenzy);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void UpdateFrenzy(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The blood frenzy query is not active.");
        var bloodPool = world.Get<BloodPoolComponent>(entity);
        ref var health = ref world.Get<HealthComponent>(entity);
        ref var frenzy = ref world.Get<BloodFrenzyComponent>(entity);

        if (!float.IsFinite(bloodPool.Current) ||
            !float.IsFinite(bloodPool.Max) ||
            bloodPool.Max <= 0f ||
            bloodPool.Current < 0f ||
            bloodPool.Current > bloodPool.Max ||
            !float.IsFinite(health.Current) ||
            !float.IsFinite(health.Max) ||
            health.Max <= 0f ||
            health.Current < 0f ||
            health.Current > health.Max ||
            !float.IsFinite(frenzy.MeleeDamageMultiplier) ||
            !float.IsFinite(frenzy.HealthDrainPerSecond) ||
            !float.IsFinite(frenzy.MinimumHealth) ||
            frenzy.MeleeDamageMultiplier < 1f ||
            frenzy.HealthDrainPerSecond < 0f ||
            frenzy.MinimumHealth < 0f ||
            frenzy.MinimumHealth > health.Max)
        {
            throw new InvalidDataException("Blood frenzy, health, and blood pool values must be finite and within bounds.");
        }

        var wasActive = frenzy.IsActive;
        frenzy.IsActive = bloodPool.Current <= 0f && health.Current > 0f;
        if (!wasActive && frenzy.IsActive)
        {
            AudioEvents?.Enqueue(SfxKey.BloodFrenzy);
            var eventPosition = world.Has<PositionComponent>(entity)
                ? world.Get<PositionComponent>(entity).Value
                : Vector2.Zero;
            GameplayEvents?.Enqueue(
                GameplayEventType.BloodFrenzyTriggered,
                eventPosition,
                frenzy.MeleeDamageMultiplier,
                entity.Id);
        }

        if (!frenzy.IsActive || health.Current <= frenzy.MinimumHealth)
        {
            return;
        }

        var nextHealth = health.Current - (double)frenzy.HealthDrainPerSecond * _elapsedSeconds;
        health.Current = (float)Math.Max(frenzy.MinimumHealth, nextHealth);
    }
}
