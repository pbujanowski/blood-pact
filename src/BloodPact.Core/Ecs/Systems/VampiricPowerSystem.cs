using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Events;
using BloodPact.Core.Input;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

/// <summary>
/// Executes the slotted active bloodline power when the player presses the
/// vampiric power action, scaling damage and durations with Blood Potency and
/// Occultism and spending the configured blood cost.
/// </summary>
public sealed class VampiricPowerSystem
{
    public const float BloodLanceDamageBase = 22f;
    public const float BloodLanceDamagePerPotency = 3f;
    public const float BloodLanceLifeStealFraction = 0.25f;
    public const int BloodLanceMaxTargets = 2;
    public const float BloodLanceSpeed = 18f;
    public const float BloodLanceSpawnOffsetTiles = 0.4f;
    public const float BloodLanceLifetimeSeconds = 1.4f;
    public const float BloodLanceLifetimePerOccultism = 0.05f;

    public const float ShadowStepRangeTiles = 6f;
    public const float ShadowStepHalfAngleRadians = MathF.PI / 3f;
    public const float ShadowStepBehindOffsetTiles = 0.75f;
    public const float ShadowStepStunSeconds = 1.2f;
    public const float ShadowStepInvulnerabilitySeconds = 0.4f;

    public const float BeastHowlRadiusTiles = 4.5f;
    public const float BeastHowlFearSeconds = 3f;
    public const float BeastHowlAttackSpeedMagnitude = 0.35f;
    public const float BeastHowlAttackSpeedSeconds = 4f;
    public const float BeastHowlDurationPerOccultism = 0.1f;

    public const float CooldownReductionPerOccultism = 0.02f;
    public const float MinimumCooldownScale = 0.5f;

    private const float DefaultStateMagnitude = 1f;

    private readonly QueryDescription _casterQuery =
        new QueryDescription().WithAll<
            PositionComponent,
            EquippedPowerComponent,
            AttributesComponent,
            BloodPoolComponent,
            FactionComponent>();
    private readonly QueryDescription _enemyQuery =
        new QueryDescription().WithAll<PositionComponent, FactionComponent, HealthComponent, CircleColliderComponent>();
    private readonly List<Entity> _castRequests = new(8);
    private readonly List<PowerTarget> _targets = new(64);
    private readonly ForEach _tickCaster;
    private readonly ForEach _collectTarget;

    private ArchWorld? _world;
    private float _elapsedSeconds;
    private Vector2 _aimDirection;
    private Vector2 _inputAim;
    private Vector2 _inputMovement;
    private bool _wantsCast;
    private Faction _casterFaction;
    private Vector2 _casterPosition;
    private int _updateInProgress;

    public VampiricPowerSystem()
    {
        _tickCaster = TickCaster;
        _collectTarget = CollectTarget;
    }

    public AudioEventBuffer? AudioEvents { get; set; }

    public GameplayEventBuffer? GameplayEvents { get; set; }

    public SuspicionSystem? Suspicion { get; set; }

    /// <summary>Ticks power cooldowns and executes requested casts.</summary>
    public void Update(ArchWorld world, float elapsedSeconds, in InputFrame input)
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
            throw new InvalidOperationException("Vampiric power system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;
        _castRequests.Clear();
        _wantsCast = (input.PressedActions & GameAction.VampiricPower) != 0;
        _inputAim = input.AimDirection;
        _inputMovement = input.Movement;

        try
        {
            world.Query(in _casterQuery, _tickCaster);

            for (var i = 0; i < _castRequests.Count; i++)
            {
                ExecuteCast(_castRequests[i]);
            }
        }
        finally
        {
            _castRequests.Clear();
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void TickCaster(Entity entity)
    {
        var world = GetActiveWorld();
        ref var equipped = ref world.Get<EquippedPowerComponent>(entity);

        ValidatePower(equipped);
        equipped.CooldownRemaining = MathF.Max(0f, equipped.CooldownRemaining - _elapsedSeconds);

        if (_wantsCast &&
            equipped.ActivePower != VampiricPowerId.None &&
            equipped.CooldownRemaining <= 0f)
        {
            _castRequests.Add(entity);
        }
    }

    private void ExecuteCast(Entity entity)
    {
        var world = GetActiveWorld();
        if (!world.IsAlive(entity) ||
            !world.Has<PositionComponent>(entity) ||
            !world.Has<BloodPoolComponent>(entity) ||
            !world.Has<EquippedPowerComponent>(entity))
        {
            return;
        }

        var equipped = world.Get<EquippedPowerComponent>(entity);
        ValidatePower(equipped);
        if (equipped.ActivePower == VampiricPowerId.None || equipped.CooldownRemaining > 0f)
        {
            return;
        }

        var bloodPool = world.Get<BloodPoolComponent>(entity);
        var bloodCost = MathF.Max(0f, equipped.BloodCost);
        if (bloodPool.Current < bloodCost)
        {
            return;
        }

        var attributes = world.Has<AttributesComponent>(entity)
            ? world.Get<AttributesComponent>(entity)
            : default;
        var faction = world.Has<FactionComponent>(entity)
            ? world.Get<FactionComponent>(entity).Value
            : Faction.Neutral;
        var position = world.Get<PositionComponent>(entity).Value;

        _casterFaction = faction;
        _casterPosition = position;
        _aimDirection = ResolveAimDirection(world, entity);

        var castSucceeded = equipped.ActivePower switch
        {
            VampiricPowerId.BloodLance => CastBloodLance(world, entity, position, faction, attributes),
            VampiricPowerId.ShadowStep => CastShadowStep(world, entity),
            VampiricPowerId.BeastHowl => CastBeastHowl(world, entity, position, attributes),
            _ => false
        };

        if (!castSucceeded)
        {
            return;
        }

        // Structural changes above may have moved the caster, so resolve the
        // components again before writing the cost and cooldown back.
        ref var pool = ref world.Get<BloodPoolComponent>(entity);
        pool.Current = MathF.Max(0f, pool.Current - bloodCost);

        ref var power = ref world.Get<EquippedPowerComponent>(entity);
        power.CooldownRemaining = GetEffectiveCooldown(equipped, attributes.Occultism);

        AudioEvents?.Enqueue(GetSfxKey(equipped.ActivePower));
        var eventType = equipped.ActivePower == VampiricPowerId.BeastHowl
            ? GameplayEventType.BeastHowl
            : GameplayEventType.PowerCast;
        GameplayEvents?.Enqueue(
            eventType,
            position,
            GetEventMagnitude(equipped.ActivePower, attributes),
            entity.Id);

        if (IsOvertPower(equipped.ActivePower))
        {
            Suspicion?.ReportOvertPowerCast(position, entity.Id);
        }
    }

    private bool CastBloodLance(
        ArchWorld world,
        Entity caster,
        Vector2 position,
        Faction faction,
        in AttributesComponent attributes)
    {
        var damage = (BloodLanceDamageBase + attributes.BloodPotency * BloodLanceDamagePerPotency) *
            GetStealthDamageMultiplier(world, caster, faction);
        var lifetime = BloodLanceLifetimeSeconds + attributes.Occultism * BloodLanceLifetimePerOccultism;
        var spawn = Clamp(position + _aimDirection * BloodLanceSpawnOffsetTiles);

        world.Create(
            new PositionComponent { Value = spawn },
            new ProjectileComponent
            {
                Direction = _aimDirection,
                Speed = BloodLanceSpeed,
                RemainingLifetime = lifetime,
                Damage = damage,
                LifeStealFraction = BloodLanceLifeStealFraction,
                OwnerFaction = (int)faction,
                PierceRemaining = BloodLanceMaxTargets - 1,
                Owner = caster
            });

        return true;
    }

    private bool CastShadowStep(ArchWorld world, Entity caster)
    {
        if (!TryFindShadowStepTarget(out var target))
        {
            return false;
        }

        world.Get<PositionComponent>(caster).Value = Clamp(
            target.Position + _aimDirection * ShadowStepBehindOffsetTiles);

        ApplyStatusEffect(world, target.Entity, StatusEffectType.Stunned, ShadowStepStunSeconds, DefaultStateMagnitude);
        SetInvulnerability(world, caster, ShadowStepInvulnerabilitySeconds);
        return true;
    }

    private bool CastBeastHowl(ArchWorld world, Entity caster, Vector2 position, in AttributesComponent attributes)
    {
        _targets.Clear();
        world.Query(in _enemyQuery, _collectTarget);

        var fearDuration = BeastHowlFearSeconds + attributes.Occultism * BeastHowlDurationPerOccultism;
        var radiusSquared = (double)BeastHowlRadiusTiles * BeastHowlRadiusTiles;

        for (var i = 0; i < _targets.Count; i++)
        {
            var target = _targets[i];
            if (!IsOpposing(target))
            {
                continue;
            }

            var offsetX = (double)target.Position.X - position.X;
            var offsetY = (double)target.Position.Y - position.Y;
            if (offsetX * offsetX + offsetY * offsetY > radiusSquared)
            {
                continue;
            }

            ApplyStatusEffect(world, target.Entity, StatusEffectType.Fear, fearDuration, DefaultStateMagnitude);
        }

        var boostDuration = BeastHowlAttackSpeedSeconds + attributes.Occultism * BeastHowlDurationPerOccultism;
        ApplyStatusEffect(
            world,
            caster,
            StatusEffectType.AttackSpeedBoost,
            boostDuration,
            BeastHowlAttackSpeedMagnitude);
        return true;
    }

    private bool TryFindShadowStepTarget(out PowerTarget target)
    {
        target = default;
        _targets.Clear();
        GetActiveWorld().Query(in _enemyQuery, _collectTarget);

        var rangeSquared = (double)ShadowStepRangeTiles * ShadowStepRangeTiles;
        var minimumDot = Math.Cos(ShadowStepHalfAngleRadians);
        var bestDistance = double.MaxValue;
        var bestIndex = -1;

        for (var i = 0; i < _targets.Count; i++)
        {
            var candidate = _targets[i];
            if (!IsOpposing(candidate))
            {
                continue;
            }

            var offsetX = (double)candidate.Position.X - _casterPosition.X;
            var offsetY = (double)candidate.Position.Y - _casterPosition.Y;
            var distanceSquared = offsetX * offsetX + offsetY * offsetY;
            if (distanceSquared > rangeSquared || distanceSquared >= bestDistance)
            {
                continue;
            }

            if (distanceSquared > 0d)
            {
                var distance = Math.Sqrt(distanceSquared);
                var dotProduct = (offsetX * _aimDirection.X + offsetY * _aimDirection.Y) / distance;
                if (dotProduct < minimumDot)
                {
                    continue;
                }
            }

            bestDistance = distanceSquared;
            bestIndex = i;
        }

        if (bestIndex < 0)
        {
            return false;
        }

        target = _targets[bestIndex];
        return true;
    }

    private void CollectTarget(Entity entity)
    {
        var world = GetActiveWorld();
        if (entity == Entity.Null || !world.IsAlive(entity))
        {
            return;
        }

        var health = world.Get<HealthComponent>(entity);
        if (!float.IsFinite(health.Current) || health.Current <= 0f)
        {
            return;
        }

        var radius = world.Get<CircleColliderComponent>(entity).Radius;
        if (!float.IsFinite(radius) || radius <= 0f)
        {
            radius = ProjectileSystem.DefaultTargetRadius;
        }

        _targets.Add(new PowerTarget(
            entity,
            world.Get<PositionComponent>(entity).Value,
            world.Get<FactionComponent>(entity).Value,
            radius));
    }

    private bool IsOpposing(in PowerTarget target)
    {
        return target.Faction != _casterFaction && target.Faction != Faction.Neutral;
    }

    private static void ApplyStatusEffect(
        ArchWorld world,
        Entity entity,
        StatusEffectType type,
        float durationSeconds,
        float magnitude)
    {
        if (!world.IsAlive(entity))
        {
            return;
        }

        if (!world.Has<StatusEffectsComponent>(entity))
        {
            world.Add(entity, new StatusEffectsComponent());
        }

        ref var effects = ref world.Get<StatusEffectsComponent>(entity);
        StatusEffectSystem.TryApply(ref effects, type, durationSeconds, magnitude);
    }

    private static void SetInvulnerability(ArchWorld world, Entity entity, float seconds)
    {
        if (!world.IsAlive(entity))
        {
            return;
        }

        if (!world.Has<InvulnerabilityComponent>(entity))
        {
            world.Add(entity, new InvulnerabilityComponent { RemainingSeconds = seconds });
            return;
        }

        ref var invulnerability = ref world.Get<InvulnerabilityComponent>(entity);
        invulnerability.RemainingSeconds = MathF.Max(invulnerability.RemainingSeconds, seconds);
    }

    private static float GetEffectiveCooldown(in EquippedPowerComponent equipped, int occultism)
    {
        var scale = Math.Clamp(1f - occultism * CooldownReductionPerOccultism, MinimumCooldownScale, 1f);
        return MathF.Max(0f, equipped.BaseCooldown * scale);
    }

    private static SfxKey GetSfxKey(VampiricPowerId power)
    {
        return power switch
        {
            VampiricPowerId.BloodLance => SfxKey.CrimsonLance,
            VampiricPowerId.ShadowStep => SfxKey.ShadowStep,
            VampiricPowerId.BeastHowl => SfxKey.BeastHowl,
            _ => SfxKey.CrimsonLance
        };
    }

    private static bool IsOvertPower(VampiricPowerId power)
    {
        return power is VampiricPowerId.BloodLance or VampiricPowerId.BeastHowl;
    }

    /// <summary>
    /// Concealed players open with a boosted power strike; lit or non-player
    /// casters deal baseline damage.
    /// </summary>
    private static float GetStealthDamageMultiplier(ArchWorld world, Entity caster, Faction faction)
    {
        if (faction != Faction.Player || !world.Has<ShadowStealthComponent>(caster))
        {
            return 1f;
        }

        var stealth = world.Get<ShadowStealthComponent>(caster);
        if (!float.IsFinite(stealth.StealthDamageMultiplier) || stealth.StealthDamageMultiplier < 1f)
        {
            throw new InvalidDataException("Shadow stealth damage multiplier must be finite and at least 1.");
        }

        return stealth.IsInShadows ? stealth.StealthDamageMultiplier : 1f;
    }

    private static float GetEventMagnitude(VampiricPowerId power, in AttributesComponent attributes)
    {
        return power switch
        {
            VampiricPowerId.BloodLance =>
                BloodLanceDamageBase + attributes.BloodPotency * BloodLanceDamagePerPotency,
            VampiricPowerId.ShadowStep => ShadowStepRangeTiles,
            VampiricPowerId.BeastHowl =>
                BeastHowlFearSeconds + attributes.Occultism * BeastHowlDurationPerOccultism,
            _ => 0f
        };
    }

    /// <summary>
    /// Resolves the cast direction from the most specific signal available:
    /// explicit aim, movement intent, then the caster's facing. A missing aim
    /// never aborts a cast.
    /// </summary>
    private Vector2 ResolveAimDirection(ArchWorld world, Entity caster)
    {
        if (TryNormalize(_inputAim, out var resolved) ||
            TryNormalize(_inputMovement, out resolved))
        {
            return resolved;
        }

        if (world.Has<AnimationComponent>(caster))
        {
            var facing = world.Get<AnimationComponent>(caster).Direction;
            if (Enum.IsDefined(facing))
            {
                var angle = (byte)facing * (MathF.PI / 4f);
                return new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            }
        }

        return Vector2.UnitX;
    }

    private static bool TryNormalize(Vector2 value, out Vector2 normalized)
    {
        normalized = default;
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            return false;
        }

        var lengthSquared = (double)value.X * value.X + (double)value.Y * value.Y;
        if (lengthSquared <= 0.0001d)
        {
            return false;
        }

        var length = (float)Math.Sqrt(lengthSquared);
        normalized = new Vector2(value.X / length, value.Y / length);
        return true;
    }

    private static Vector2 Clamp(Vector2 value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            throw new InvalidDataException("Power cast position exceeds the supported world range.");
        }

        return value;
    }

    private static void ValidatePower(in EquippedPowerComponent equipped)
    {
        if (!Enum.IsDefined(equipped.ActivePower) ||
            !float.IsFinite(equipped.CooldownRemaining) ||
            !float.IsFinite(equipped.BaseCooldown) ||
            !float.IsFinite(equipped.BloodCost) ||
            equipped.CooldownRemaining < 0f ||
            equipped.BaseCooldown < 0f ||
            equipped.BloodCost < 0f)
        {
            throw new InvalidDataException("Equipped power state must be finite and non-negative.");
        }
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The vampiric power query is not active.");
    }

    private readonly record struct PowerTarget(Entity Entity, Vector2 Position, Faction Faction, float Radius);
}
