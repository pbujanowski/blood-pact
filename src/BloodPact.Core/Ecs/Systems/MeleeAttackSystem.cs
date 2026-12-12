using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Events;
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
    private MoonPhaseModifiers _moonModifiers;
    private int _updateInProgress;

    public MeleeAttackSystem()
    {
        _collectTarget = CollectTarget;
        _processAttacker = ProcessAttacker;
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
            throw new InvalidOperationException("Melee attack system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;
        _moonModifiers = MoonCycleSystem.GetActiveModifiers(world);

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
        if (health.Current <= 0f)
        {
            request.IsRequested = false;
            attack.Phase = MeleeAttackPhase.Idle;
            attack.PhaseRemainingSeconds = 0f;
            return;
        }

        var directionLength = 0d;
        if (request.IsRequested)
        {
            if (!IsFinite(request.Direction))
            {
                throw new InvalidDataException("Melee attack direction must be finite.");
            }

            directionLength = Math.Sqrt(
                (double)request.Direction.X * request.Direction.X +
                (double)request.Direction.Y * request.Direction.Y);
            if (directionLength <= 0d)
            {
                throw new InvalidDataException("Melee attack direction must not be zero.");
            }
        }

        var damageMultiplier = GetDamageMultiplier(world, entity, faction);

        if (attack.Phase == MeleeAttackPhase.Idle &&
            request.IsRequested &&
            attack.CooldownRemaining <= 0f)
        {
            request.IsRequested = false;
            attack.CooldownRemaining = attack.CooldownSeconds;
            attack.ActiveDirection = new Vector2(
                (float)(request.Direction.X / directionLength),
                (float)(request.Direction.Y / directionLength));

            if (attack.WindupSeconds > 0f)
            {
                attack.Phase = MeleeAttackPhase.Windup;
                attack.PhaseRemainingSeconds = attack.WindupSeconds;
            }
            else
            {
                EnterActivePhase(entity, position, faction, ref attack, damageMultiplier);
            }
        }

        AdvanceAttack(entity, position, faction, ref attack, _elapsedSeconds, damageMultiplier);
    }

    private void AdvanceAttack(
        Entity entity,
        Vector2 position,
        Faction faction,
        ref MeleeAttackComponent attack,
        float elapsedSeconds,
        float damageMultiplier)
    {
        var remainingElapsed = elapsedSeconds;
        while (attack.Phase != MeleeAttackPhase.Idle)
        {
            if (attack.PhaseRemainingSeconds > remainingElapsed)
            {
                attack.PhaseRemainingSeconds -= remainingElapsed;
                return;
            }

            remainingElapsed -= attack.PhaseRemainingSeconds;
            switch (attack.Phase)
            {
                case MeleeAttackPhase.Windup:
                    EnterActivePhase(entity, position, faction, ref attack, damageMultiplier);
                    break;
                case MeleeAttackPhase.Active:
                    attack.Phase = MeleeAttackPhase.Recovery;
                    attack.PhaseRemainingSeconds = attack.RecoverySeconds;
                    break;
                case MeleeAttackPhase.Recovery:
                    attack.Phase = MeleeAttackPhase.Idle;
                    attack.PhaseRemainingSeconds = 0f;
                    return;
                default:
                    throw new InvalidDataException("Melee attack phase is invalid.");
            }

        }
    }

    private void EnterActivePhase(
        Entity entity,
        Vector2 position,
        Faction faction,
        ref MeleeAttackComponent attack,
        float damageMultiplier)
    {
        attack.Phase = MeleeAttackPhase.Active;
        attack.PhaseRemainingSeconds = attack.ActiveSeconds;
        AudioEvents?.Enqueue(SfxKey.MeleeSlash);
        GameplayEvents?.Enqueue(
            GameplayEventType.MeleeSlash,
            position,
            attack.Damage * damageMultiplier,
            entity.Id);
        ApplyStrike(entity, position, faction, attack, attack.ActiveDirection, directionLength: 1d, damageMultiplier);
    }

    private void ApplyStrike(
        Entity attacker,
        Vector2 attackerPosition,
        Faction attackerFaction,
        MeleeAttackComponent attack,
        Vector2 direction,
        double directionLength,
        float damageMultiplier)
    {
        var unitDirectionX = direction.X / directionLength;
        var unitDirectionY = direction.Y / directionLength;
        var maximumDistanceSquared = (double)attack.Range * attack.Range;
        var minimumDotProduct = Math.Cos(attack.HalfAngleRadians);
        var world = GetActiveWorld();
        var damageQueued = false;
        var totalDamageDealt = 0f;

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
            var totalDamage = (double)pendingDamage.Amount + (double)attack.Damage * damageMultiplier;
            if (totalDamage > float.MaxValue)
            {
                throw new InvalidDataException("Accumulated pending damage exceeds the supported range.");
            }

            pendingDamage.Amount = (float)totalDamage;
            totalDamageDealt += attack.Damage * damageMultiplier;
            damageQueued = true;
        }

        if (damageQueued)
        {
            AudioEvents?.Enqueue(SfxKey.MeleeHit);
            GameplayEvents?.Enqueue(
                GameplayEventType.MeleeHit,
                attackerPosition,
                totalDamageDealt,
                attacker.Id);
        }
    }

    private float GetDamageMultiplier(ArchWorld world, Entity entity, Faction faction)
    {
        var multiplier = faction == Faction.Enemy
            ? _moonModifiers.EnemyDamageMultiplier
            : 1f;

        if (world.Has<BloodFrenzyComponent>(entity))
        {
            var frenzy = world.Get<BloodFrenzyComponent>(entity);
            if (!float.IsFinite(frenzy.MeleeDamageMultiplier) || frenzy.MeleeDamageMultiplier < 1f)
            {
                throw new InvalidDataException("Blood frenzy damage multiplier must be finite and at least 1.");
            }

            if (frenzy.IsActive)
            {
                multiplier *= frenzy.MeleeDamageMultiplier;
            }
        }

        if (world.Has<ShadowStealthComponent>(entity))
        {
            var stealth = world.Get<ShadowStealthComponent>(entity);
            if (!float.IsFinite(stealth.StealthDamageMultiplier) || stealth.StealthDamageMultiplier < 1f)
            {
                throw new InvalidDataException("Shadow stealth damage multiplier must be finite and at least 1.");
            }

            if (stealth.IsInShadows)
            {
                multiplier *= stealth.StealthDamageMultiplier;
            }
        }

        return multiplier;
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
            !float.IsFinite(attack.WindupSeconds) ||
            !float.IsFinite(attack.ActiveSeconds) ||
            !float.IsFinite(attack.RecoverySeconds) ||
            !float.IsFinite(attack.PhaseRemainingSeconds) ||
            !IsFinite(attack.ActiveDirection) ||
            attack.Damage <= 0f ||
            attack.Range <= 0f ||
            attack.HalfAngleRadians <= 0f ||
            attack.HalfAngleRadians > MathF.PI ||
            attack.CooldownSeconds < 0f ||
            attack.CooldownRemaining < 0f ||
            attack.WindupSeconds < 0f ||
            attack.ActiveSeconds <= 0f ||
            attack.RecoverySeconds < 0f ||
            attack.PhaseRemainingSeconds < 0f ||
            !Enum.IsDefined(attack.Phase))
        {
            throw new InvalidDataException("Melee attack configuration and phase state must be valid.");
        }

        var activeDirectionLengthSquared =
            (double)attack.ActiveDirection.X * attack.ActiveDirection.X +
            (double)attack.ActiveDirection.Y * attack.ActiveDirection.Y;
        var phaseDuration = attack.Phase switch
        {
            MeleeAttackPhase.Idle => 0f,
            MeleeAttackPhase.Windup => attack.WindupSeconds,
            MeleeAttackPhase.Active => attack.ActiveSeconds,
            MeleeAttackPhase.Recovery => attack.RecoverySeconds,
            _ => throw new InvalidDataException("Melee attack phase is invalid.")
        };
        if (attack.PhaseRemainingSeconds > phaseDuration ||
            (attack.Phase != MeleeAttackPhase.Idle &&
             Math.Abs(activeDirectionLengthSquared - 1d) > 0.001d))
        {
            throw new InvalidDataException("Melee attack phase timer or direction is outside its configured bounds.");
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
