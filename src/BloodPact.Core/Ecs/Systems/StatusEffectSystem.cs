using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

/// <summary>
/// Ticks fixed-slot status effects, applies periodic damage, clears expired
/// slots, and pushes crowd-control results into the AI state.
/// </summary>
public sealed class StatusEffectSystem
{
    public const int SlotCount = 8;

    private readonly QueryDescription _statusQuery =
        new QueryDescription().WithAll<StatusEffectsComponent>();
    private readonly ForEach _tickStatusEffects;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public StatusEffectSystem()
    {
        _tickStatusEffects = TickStatusEffects;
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
            throw new InvalidOperationException("Status effect system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            world.Query(in _statusQuery, _tickStatusEffects);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    /// <summary>Returns the slot at <paramref name="index"/> by reference.</summary>
    public static ref StatusEffectSlot GetSlot(ref StatusEffectsComponent effects, int index)
    {
        switch (index)
        {
            case 0:
                return ref effects.Slot0;
            case 1:
                return ref effects.Slot1;
            case 2:
                return ref effects.Slot2;
            case 3:
                return ref effects.Slot3;
            case 4:
                return ref effects.Slot4;
            case 5:
                return ref effects.Slot5;
            case 6:
                return ref effects.Slot6;
            case 7:
                return ref effects.Slot7;
            default:
                throw new ArgumentOutOfRangeException(nameof(index), index, "Status effect slot index is out of range.");
        }
    }

    public static bool IsActive(in StatusEffectsComponent effects, StatusEffectType type)
    {
        if (type == StatusEffectType.None)
        {
            return false;
        }

        var copy = effects;
        for (var i = 0; i < SlotCount; i++)
        {
            ref var slot = ref GetSlot(ref copy, i);
            if (slot.Type == type && slot.RemainingDuration > 0f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Applies or refreshes an effect. Returns <see langword="false"/> when
    /// every slot is occupied by a different effect.
    /// </summary>
    public static bool TryApply(
        ref StatusEffectsComponent effects,
        StatusEffectType type,
        float durationSeconds,
        float magnitude)
    {
        if (type == StatusEffectType.None ||
            !float.IsFinite(durationSeconds) ||
            !float.IsFinite(magnitude) ||
            durationSeconds <= 0f ||
            magnitude < 0f)
        {
            return false;
        }

        var emptyIndex = -1;
        for (var i = 0; i < SlotCount; i++)
        {
            ref var slot = ref GetSlot(ref effects, i);
            if (slot.Type == type)
            {
                slot.RemainingDuration = MathF.Max(slot.RemainingDuration, durationSeconds);
                slot.Magnitude = magnitude;
                return true;
            }

            if (emptyIndex < 0 && (slot.Type == StatusEffectType.None || slot.RemainingDuration <= 0f))
            {
                emptyIndex = i;
            }
        }

        if (emptyIndex < 0)
        {
            return false;
        }

        ref var target = ref GetSlot(ref effects, emptyIndex);
        target.Type = type;
        target.RemainingDuration = durationSeconds;
        target.Magnitude = magnitude;
        return true;
    }

    private void TickStatusEffects(Entity entity)
    {
        var world = GetActiveWorld();
        ref var effects = ref world.Get<StatusEffectsComponent>(entity);

        var isFeared = false;
        var isStunned = false;

        for (var i = 0; i < SlotCount; i++)
        {
            ref var slot = ref GetSlot(ref effects, i);
            if (slot.Type == StatusEffectType.None)
            {
                slot.RemainingDuration = 0f;
                slot.Magnitude = 0f;
                continue;
            }

            if (!Enum.IsDefined(slot.Type) ||
                !float.IsFinite(slot.RemainingDuration) ||
                !float.IsFinite(slot.Magnitude) ||
                slot.RemainingDuration < 0f ||
                slot.Magnitude < 0f)
            {
                throw new InvalidDataException("Status effect slot values must be finite and non-negative.");
            }

            if (slot.RemainingDuration <= 0f)
            {
                slot = default;
                continue;
            }

            if (slot.Type == StatusEffectType.Bleed)
            {
                ApplyBleed(world, entity, slot.Magnitude * _elapsedSeconds);
                if (world.Has<HealthComponent>(entity) &&
                    world.Get<HealthComponent>(entity).Current <= 0f)
                {
                    return;
                }
            }

            slot.RemainingDuration = MathF.Max(0f, slot.RemainingDuration - _elapsedSeconds);
            if (slot.RemainingDuration <= 0f)
            {
                slot = default;
                continue;
            }

            isFeared |= slot.Type == StatusEffectType.Fear;
            isStunned |= slot.Type == StatusEffectType.Stunned;
        }

        ApplyCrowdControl(world, entity, isFeared, isStunned);
    }

    private static void ApplyBleed(ArchWorld world, Entity entity, float damage)
    {
        if (damage <= 0f || !world.Has<HealthComponent>(entity))
        {
            return;
        }

        ref var health = ref world.Get<HealthComponent>(entity);
        if (!float.IsFinite(damage) ||
            !float.IsFinite(health.Current) ||
            !float.IsFinite(health.Max) ||
            health.Max <= 0f ||
            health.Current < 0f ||
            health.Current > health.Max)
        {
            throw new InvalidDataException("Bleed damage and health values must be finite and within bounds.");
        }

        health.Current = (float)Math.Max(0d, (double)health.Current - damage);
    }

    private static void ApplyCrowdControl(ArchWorld world, Entity entity, bool isFeared, bool isStunned)
    {
        if (isFeared && world.Has<AiStateComponent>(entity))
        {
            world.Get<AiStateComponent>(entity).State = AiState.Flee;
        }

        if (!isStunned)
        {
            return;
        }

        if (world.Has<VelocityComponent>(entity))
        {
            world.Get<VelocityComponent>(entity).Value = Vector2.Zero;
        }

        if (world.Has<MeleeAttackRequestComponent>(entity))
        {
            world.Get<MeleeAttackRequestComponent>(entity).IsRequested = false;
        }
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The status effect query is not active.");
    }
}
