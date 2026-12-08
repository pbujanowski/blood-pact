using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class MeleeAttackSystem
{
    private readonly QueryDescription _targetQuery =
        new QueryDescription().WithAll<PositionComponent, HealthComponent, FactionComponent, PendingDamageComponent>();
    private readonly QueryDescription _attackerQuery =
        new QueryDescription().WithAll<
            PositionComponent,
            HealthComponent,
            FactionComponent,
            MeleeAttackComponent,
            MeleeAttackRequestComponent>();
    private readonly List<CombatTarget> _targets = new();
    private readonly ForEach _collectTarget;
    private readonly ForEach _processAttacker;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public MeleeAttackSystem()
    {
        _collectTarget = CollectTarget;
        _processAttacker = ProcessAttacker;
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
            throw new InvalidOperationException("Melee attack system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            _targets.Clear();
            world.Query(in _targetQuery, _collectTarget);
            world.Query(in _attackerQuery, _processAttacker);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void CollectTarget(Entity entity)
    {
        var world = GetActiveWorld();
        var position = world.Get<PositionComponent>(entity).Value;
        var health = world.Get<HealthComponent>(entity);
        var faction = world.Get<FactionComponent>(entity).Value;
        var pendingDamage = world.Get<PendingDamageComponent>(entity).Amount;

        ValidateHealth(health);
        if (!IsFinite(position) ||
            !Enum.IsDefined(faction) ||
            !float.IsFinite(pendingDamage) ||
            pendingDamage < 0f)
        {
            throw new InvalidDataException("Melee target position, faction, health, and pending damage must be valid.");
        }

        _targets.Add(new CombatTarget(entity, position, health.Current > 0f, faction));
    }

    private void ProcessAttacker(Entity entity)
    {
        var world = GetActiveWorld();
        var position = world.Get<PositionComponent>(entity).Value;
        var health = world.Get<HealthComponent>(entity);
        var faction = world.Get<FactionComponent>(entity).Value;
        ref var attack = ref world.Get<MeleeAttackComponent>(entity);
        ref var request = ref world.Get<MeleeAttackRequestComponent>(entity);

        ValidateHealth(health);
        ValidateAttack(attack);
        if (!IsFinite(position) || !Enum.IsDefined(faction))
        {
            throw new InvalidDataException("Melee attacker position and faction must be valid.");
        }

        attack.CooldownRemaining = MathF.Max(0f, attack.CooldownRemaining - _elapsedSeconds);
        if (!request.IsRequested)
        {
            return;
        }

        if (health.Current <= 0f)
        {
            request.IsRequested = false;
            return;
        }

        if (!IsFinite(request.Direction))
        {
            throw new InvalidDataException("Melee attack direction must be finite.");
        }

        var directionLength = Math.Sqrt(
            (double)request.Direction.X * request.Direction.X +
            (double)request.Direction.Y * request.Direction.Y);
        if (directionLength <= 0d)
        {
            throw new InvalidDataException("Melee attack direction must not be zero.");
        }

        if (attack.CooldownRemaining > 0f)
        {
            return;
        }

        request.IsRequested = false;
        attack.CooldownRemaining = attack.CooldownSeconds;
        ApplyStrike(entity, position, faction, attack, request.Direction, directionLength);
    }

    private void ApplyStrike(
        Entity attacker,
        Vector2 attackerPosition,
        Faction attackerFaction,
        MeleeAttackComponent attack,
        Vector2 direction,
        double directionLength)
    {
        var unitDirectionX = direction.X / directionLength;
        var unitDirectionY = direction.Y / directionLength;
        var maximumDistanceSquared = (double)attack.Range * attack.Range;
        var minimumDotProduct = Math.Cos(attack.HalfAngleRadians);
        var world = GetActiveWorld();

        foreach (var target in _targets)
        {
            if (target.Entity == attacker ||
                !target.IsAlive ||
                target.Faction == attackerFaction ||
                target.Faction == Faction.Neutral ||
                attackerFaction == Faction.Neutral)
            {
                continue;
            }

            var offsetX = (double)target.Position.X - attackerPosition.X;
            var offsetY = (double)target.Position.Y - attackerPosition.Y;
            var distanceSquared = offsetX * offsetX + offsetY * offsetY;
            if (distanceSquared > maximumDistanceSquared)
            {
                continue;
            }

            if (distanceSquared > 0d)
            {
                var distance = Math.Sqrt(distanceSquared);
                var dotProduct = (offsetX * unitDirectionX + offsetY * unitDirectionY) / distance;
                if (dotProduct < minimumDotProduct)
                {
                    continue;
                }
            }

            ref var pendingDamage = ref world.Get<PendingDamageComponent>(target.Entity);
            var totalDamage = (double)pendingDamage.Amount + attack.Damage;
            if (totalDamage > float.MaxValue)
            {
                throw new InvalidDataException("Accumulated pending damage exceeds the supported range.");
            }

            pendingDamage.Amount = (float)totalDamage;
        }
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The melee attack query is not active.");
    }

    private static void ValidateAttack(MeleeAttackComponent attack)
    {
        if (!float.IsFinite(attack.Damage) ||
            !float.IsFinite(attack.Range) ||
            !float.IsFinite(attack.HalfAngleRadians) ||
            !float.IsFinite(attack.CooldownSeconds) ||
            !float.IsFinite(attack.CooldownRemaining) ||
            attack.Damage <= 0f ||
            attack.Range <= 0f ||
            attack.HalfAngleRadians <= 0f ||
            attack.HalfAngleRadians > MathF.PI ||
            attack.CooldownSeconds < 0f ||
            attack.CooldownRemaining < 0f)
        {
            throw new InvalidDataException("Melee attack configuration must contain valid damage, range, arc, and cooldown values.");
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

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }

    private readonly record struct CombatTarget(Entity Entity, Vector2 Position, bool IsAlive, Faction Faction);
}
