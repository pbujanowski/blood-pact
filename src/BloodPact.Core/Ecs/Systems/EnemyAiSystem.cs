using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class EnemyAiSystem
{
    private const float PatrolArrivalRadius = 0.1f;
    private const float BarkCooldownSeconds = 6f;

    private readonly QueryDescription _targetQuery =
        new QueryDescription().WithAll<PositionComponent, HealthComponent, FactionComponent>();
    private readonly QueryDescription _aiQuery =
        new QueryDescription().WithAll<
            PositionComponent,
            VelocityComponent,
            HealthComponent,
            FactionComponent,
            AiStateComponent>();
    private readonly List<AiTarget> _targets = new();
    private readonly ForEach _collectTarget;
    private readonly ForEach _processAi;
    private ArchWorld? _world;
    private MoonPhaseModifiers _moonModifiers;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public EnemyAiSystem()
    {
        _collectTarget = CollectTarget;
        _processAi = ProcessAi;
    }

    public AudioEventBuffer? AudioEvents { get; set; }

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
            throw new InvalidOperationException("Enemy AI system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;
        _moonModifiers = MoonCycleSystem.GetActiveModifiers(world);

        try
        {
            _targets.Clear();
            world.Query(in _targetQuery, _collectTarget);
            world.Query(in _aiQuery, _processAi);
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

        var aggroRadiusMultiplier = 1f;
        if (world.Has<ShadowStealthComponent>(entity))
        {
            aggroRadiusMultiplier = world.Get<ShadowStealthComponent>(entity).AggroRadiusMultiplier;
            if (!float.IsFinite(aggroRadiusMultiplier) || aggroRadiusMultiplier <= 0f)
            {
                throw new InvalidDataException("Shadow stealth aggro radius multiplier must be finite and positive.");
            }
        }

        ValidateHealth(health);
        if (!IsFinite(position) || !Enum.IsDefined(faction))
        {
            throw new InvalidDataException("AI target position, health, and faction must be valid.");
        }

        if (health.Current > 0f && faction != Faction.Neutral)
        {
            _targets.Add(new AiTarget(entity, position, faction, aggroRadiusMultiplier));
        }
    }

    private void ProcessAi(Entity entity)
    {
        var world = GetActiveWorld();
        var position = world.Get<PositionComponent>(entity).Value;
        ref var velocity = ref world.Get<VelocityComponent>(entity);
        var health = world.Get<HealthComponent>(entity);
        var faction = world.Get<FactionComponent>(entity).Value;
        ref var ai = ref world.Get<AiStateComponent>(entity);

        ValidateHealth(health);
        ValidateAi(ai);
        ai.BarkCooldownRemaining = MathF.Max(0f, ai.BarkCooldownRemaining - _elapsedSeconds);
        if (!IsFinite(position) || !Enum.IsDefined(faction))
        {
            throw new InvalidDataException("AI entity position and faction must be valid.");
        }

        if (health.Current <= 0f)
        {
            velocity.Value = Vector2.Zero;
            ClearAttackRequest(world, entity);
            return;
        }

        if (world.Has<StaggerComponent>(entity))
        {
            var stagger = world.Get<StaggerComponent>(entity);
            if (!float.IsFinite(stagger.RemainingSeconds) || stagger.RemainingSeconds < 0f)
            {
                throw new InvalidDataException("Stagger remaining time must be finite and non-negative.");
            }

            if (stagger.RemainingSeconds > 0f)
            {
                ai.State = AiState.Staggered;
                velocity.Value = Vector2.Zero;
                ClearAttackRequest(world, entity);
                return;
            }
        }

        var speedScale = faction == Faction.Enemy ? _moonModifiers.EnemySpeedMultiplier : 1f;
        var aggroScale = faction == Faction.Enemy ? _moonModifiers.EnemyAggroMultiplier : 1f;

        if (world.Has<StatusEffectsComponent>(entity))
        {
            var effects = world.Get<StatusEffectsComponent>(entity);

            if (StatusEffectSystem.IsActive(effects, StatusEffectType.Stunned))
            {
                velocity.Value = Vector2.Zero;
                ClearAttackRequest(world, entity);
                return;
            }

            if (StatusEffectSystem.IsActive(effects, StatusEffectType.Fear))
            {
                ai.State = AiState.Flee;
                ClearAttackRequest(world, entity);

                var fleeFrom = ai.HomePosition;
                if (TryFindNearestHostile(
                        entity,
                        position,
                        faction,
                        out var hostilePosition,
                        out _,
                        out _))
                {
                    fleeFrom = hostilePosition;
                }

                var away = position - fleeFrom;
                velocity.Value = away.LengthSquared() > 0.0001f
                    ? Vector2.Normalize(away) * (ai.ChaseSpeed * speedScale)
                    : Vector2.Zero;
                return;
            }
        }
        var baseLeashRange = ai.LeashRange > 0f ? ai.LeashRange : ai.AggroRange;
        var isAlerted = ai.State == AiState.Chase || ai.State == AiState.Attack;
        var wasAlerted = isAlerted;
        var detectionRange = (isAlerted ? baseLeashRange : ai.AggroRange) * aggroScale;

        if (TryFindNearestHostile(
                entity,
                position,
                faction,
                out var targetPosition,
                out var distanceSquared,
                out var targetAggroMultiplier))
        {
            // Concealed players are only spotted once they cross the shrunken
            // shadow detection radius; alerted enemies keep their full leash.
            var stealthScale = isAlerted ? 1f : targetAggroMultiplier;
            var effectiveDetectionRange = detectionRange * stealthScale;
            var attackRangeSquared = (double)ai.AttackRange * ai.AttackRange;
            var detectionRangeSquared = (double)effectiveDetectionRange * effectiveDetectionRange;

            if (ai.AttackRange > 0f && distanceSquared <= attackRangeSquared)
            {
                ai.State = AiState.Attack;
                velocity.Value = Vector2.Zero;
                EmitAggroBarkIfNeeded(world, entity, ref ai, wasAlerted);
                RequestAttack(world, entity, targetPosition - position);
                return;
            }

            if (distanceSquared <= detectionRangeSquared)
            {
                ai.State = AiState.Chase;
                EmitAggroBarkIfNeeded(world, entity, ref ai, wasAlerted);
                ClearAttackRequest(world, entity);
                var toTarget = targetPosition - position;
                velocity.Value = toTarget.LengthSquared() > 0.0001f
                    ? Vector2.Normalize(toTarget) * (ai.ChaseSpeed * speedScale)
                    : Vector2.Zero;
                return;
            }
        }

        ClearAttackRequest(world, entity);
        UpdatePatrol(position, ref velocity, ref ai);
    }

    private bool TryFindNearestHostile(
        Entity self,
        Vector2 selfPosition,
        Faction selfFaction,
        out Vector2 nearestPosition,
        out double nearestDistanceSquared,
        out float nearestAggroRadiusMultiplier)
    {
        nearestPosition = default;
        nearestDistanceSquared = double.PositiveInfinity;
        nearestAggroRadiusMultiplier = 1f;

        if (selfFaction == Faction.Neutral)
        {
            return false;
        }

        var found = false;
        foreach (var target in _targets)
        {
            if (target.Entity == self || target.Faction == selfFaction)
            {
                continue;
            }

            var dx = (double)target.Position.X - selfPosition.X;
            var dy = (double)target.Position.Y - selfPosition.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared < nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                nearestPosition = target.Position;
                nearestAggroRadiusMultiplier = target.AggroRadiusMultiplier;
                found = true;
            }
        }

        return found;
    }

    private static void UpdatePatrol(Vector2 position, ref VelocityComponent velocity, ref AiStateComponent ai)
    {
        if (ai.PatrolOffset.LengthSquared() <= 0.0001f || ai.PatrolSpeed <= 0f)
        {
            ai.State = AiState.Idle;
            velocity.Value = Vector2.Zero;
            return;
        }

        ai.State = AiState.Patrol;
        var waypoint = GetWaypoint(ai);
        var toWaypoint = waypoint - position;
        if (toWaypoint.LengthSquared() <= PatrolArrivalRadius * PatrolArrivalRadius)
        {
            ai.PatrolForward = !ai.PatrolForward;
            waypoint = GetWaypoint(ai);
            toWaypoint = waypoint - position;
        }

        velocity.Value = toWaypoint.LengthSquared() > 0.0001f
            ? Vector2.Normalize(toWaypoint) * ai.PatrolSpeed
            : Vector2.Zero;
    }

    private static Vector2 GetWaypoint(AiStateComponent ai)
    {
        return ai.PatrolForward
            ? ai.HomePosition + ai.PatrolOffset
            : ai.HomePosition - ai.PatrolOffset;
    }

    private static void RequestAttack(ArchWorld world, Entity entity, Vector2 toTarget)
    {
        if (!world.Has<MeleeAttackRequestComponent>(entity))
        {
            return;
        }

        ref var request = ref world.Get<MeleeAttackRequestComponent>(entity);
        request.IsRequested = true;
        if (toTarget.LengthSquared() > 0.0001f)
        {
            request.Direction = Vector2.Normalize(toTarget);
        }
        else if (request.Direction.LengthSquared() <= 0.0001f)
        {
            request.Direction = Vector2.UnitX;
        }
    }

    private void EmitAggroBarkIfNeeded(ArchWorld world, Entity entity, ref AiStateComponent ai, bool wasAlerted)
    {
        if (wasAlerted || ai.BarkCooldownRemaining > 0f || AudioEvents is null)
        {
            return;
        }

        var key = SfxKey.GhoulGrowl;
        if (world.Has<QuestKillTargetComponent>(entity) &&
            world.Get<QuestKillTargetComponent>(entity).Archetype is { } archetype &&
            archetype.Contains("hunter", StringComparison.OrdinalIgnoreCase))
        {
            key = SfxKey.HunterShout;
        }

        if (key == SfxKey.HunterShout && world.Has<CharacterIdentityComponent>(entity))
        {
            AudioEvents.EnqueueVocal(key, world.Get<CharacterIdentityComponent>(entity).Gender);
        }
        else
        {
            AudioEvents.Enqueue(key);
        }

        ai.BarkCooldownRemaining = BarkCooldownSeconds;
    }

    private static void ClearAttackRequest(ArchWorld world, Entity entity)
    {
        if (world.Has<MeleeAttackRequestComponent>(entity))
        {
            world.Get<MeleeAttackRequestComponent>(entity).IsRequested = false;
        }
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The AI query is not active.");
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

    private static void ValidateAi(AiStateComponent ai)
    {
        if (!Enum.IsDefined(ai.State) ||
            !IsFinite(ai.HomePosition) ||
            !IsFinite(ai.PatrolOffset) ||
            !float.IsFinite(ai.PatrolSpeed) ||
            !float.IsFinite(ai.ChaseSpeed) ||
            !float.IsFinite(ai.AggroRange) ||
            !float.IsFinite(ai.LeashRange) ||
            !float.IsFinite(ai.AttackRange) ||
            ai.PatrolSpeed < 0f ||
            ai.ChaseSpeed < 0f ||
            ai.AggroRange < 0f ||
            ai.LeashRange < 0f ||
            ai.AttackRange < 0f ||
            !float.IsFinite(ai.BarkCooldownRemaining) ||
            ai.BarkCooldownRemaining < 0f ||
            ai.AttackRange > ai.AggroRange ||
            (ai.LeashRange > 0f && ai.LeashRange < ai.AggroRange))
        {
            throw new InvalidDataException("AI configuration must be finite and within valid bounds.");
        }
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }

    private readonly record struct AiTarget(
        Entity Entity,
        Vector2 Position,
        Faction Faction,
        float AggroRadiusMultiplier);
}
