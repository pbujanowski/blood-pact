using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

/// <summary>
/// Moves projectile entities, resolves opposing-faction circle hits into
/// pending damage, applies the caster's life steal, decrements pierce charges
/// and destroys projectiles that have spent their lifetime or pierce budget.
/// </summary>
public sealed class ProjectileSystem
{
    public const float ProjectileRadius = 0.18f;
    public const float DefaultTargetRadius = 0.35f;
    private const float HitNudgeTiles = 0.02f;

    private readonly QueryDescription _projectileQuery =
        new QueryDescription().WithAll<PositionComponent, ProjectileComponent>();
    private readonly QueryDescription _targetQuery =
        new QueryDescription().WithAll<
            PositionComponent,
            HealthComponent,
            FactionComponent,
            PendingDamageComponent>();
    private readonly List<ProjectileTarget> _targets = new(128);
    private readonly List<Entity> _expired = new(32);
    private readonly ForEach _collectTarget;
    private readonly ForEach _advanceProjectile;

    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public ProjectileSystem()
    {
        _collectTarget = CollectTarget;
        _advanceProjectile = AdvanceProjectile;
    }

    public bool Update(ArchWorld world, float elapsedSeconds)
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
            throw new InvalidOperationException("Projectile system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;
        _expired.Clear();

        try
        {
            _targets.Clear();
            world.Query(in _targetQuery, _collectTarget);
            world.Query(in _projectileQuery, _advanceProjectile);

            for (var i = 0; i < _expired.Count; i++)
            {
                if (world.IsAlive(_expired[i]))
                {
                    world.Destroy(_expired[i]);
                }
            }

            return _expired.Count > 0;
        }
        finally
        {
            _targets.Clear();
            _expired.Clear();
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void CollectTarget(Entity entity)
    {
        var world = GetActiveWorld();
        var health = world.Get<HealthComponent>(entity);
        if (!float.IsFinite(health.Current) || health.Current <= 0f)
        {
            return;
        }

        var radius = world.Has<CircleColliderComponent>(entity)
            ? world.Get<CircleColliderComponent>(entity).Radius
            : DefaultTargetRadius;
        if (!float.IsFinite(radius) || radius <= 0f)
        {
            radius = DefaultTargetRadius;
        }

        _targets.Add(new ProjectileTarget(
            entity,
            world.Get<PositionComponent>(entity).Value,
            world.Get<FactionComponent>(entity).Value,
            radius));
    }

    private void AdvanceProjectile(Entity entity)
    {
        var world = GetActiveWorld();
        ref var position = ref world.Get<PositionComponent>(entity);
        ref var projectile = ref world.Get<ProjectileComponent>(entity);

        ValidateProjectile(projectile);

        position.Value = Clamp(position.Value + projectile.Direction * (projectile.Speed * _elapsedSeconds));

        var deathTally = 0;
        var damageDealt = 0f;

        for (var i = 0; i < _targets.Count; i++)
        {
            var target = _targets[i];
            if (target.Faction == (Faction)projectile.OwnerFaction || target.Faction == Faction.Neutral)
            {
                continue;
            }

            var radiusSum = ProjectileRadius + target.Radius;
            var offsetX = (double)target.Position.X - position.Value.X;
            var offsetY = (double)target.Position.Y - position.Value.Y;
            if (offsetX * offsetX + offsetY * offsetY > (double)radiusSum * radiusSum)
            {
                continue;
            }

            ref var pendingDamage = ref world.Get<PendingDamageComponent>(target.Entity);
            var totalDamage = (double)pendingDamage.Amount + projectile.Damage;
            if (totalDamage > float.MaxValue)
            {
                throw new InvalidDataException("Accumulated pending damage exceeds the supported range.");
            }

            pendingDamage.Amount = (float)totalDamage;
            damageDealt += projectile.Damage;
            projectile.PierceRemaining--;

            // Push the bolt past the struck target so a piercing projectile
            // cannot apply damage to the same body on consecutive frames.
            position.Value = Clamp(
                target.Position + projectile.Direction * (radiusSum + HitNudgeTiles));

            if (projectile.PierceRemaining < 0)
            {
                deathTally++;
                break;
            }
        }

        if (damageDealt > 0f && projectile.LifeStealFraction > 0f)
        {
            HealOwner(world, projectile.Owner, damageDealt * projectile.LifeStealFraction);
        }

        projectile.RemainingLifetime = MathF.Max(0f, projectile.RemainingLifetime - _elapsedSeconds);
        if (projectile.RemainingLifetime <= 0f)
        {
            deathTally++;
        }

        if (deathTally > 0)
        {
            _expired.Add(entity);
        }
    }

    private static void HealOwner(ArchWorld world, Entity owner, float amount)
    {
        if (amount <= 0f || !world.IsAlive(owner) || !world.Has<HealthComponent>(owner))
        {
            return;
        }

        ref var health = ref world.Get<HealthComponent>(owner);
        if (!float.IsFinite(health.Current) || !float.IsFinite(health.Max) || health.Max <= 0f)
        {
            return;
        }

        health.Current = MathF.Min(health.Max, health.Current + amount);
    }

    private static Vector2 Clamp(Vector2 value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            throw new InvalidDataException("Projectile position exceeds the supported world range.");
        }

        return value;
    }

    private static void ValidateProjectile(in ProjectileComponent projectile)
    {
        var directionLengthSquared =
            (double)projectile.Direction.X * projectile.Direction.X +
            (double)projectile.Direction.Y * projectile.Direction.Y;

        if (!float.IsFinite(projectile.Direction.X) ||
            !float.IsFinite(projectile.Direction.Y) ||
            !float.IsFinite(projectile.Speed) ||
            !float.IsFinite(projectile.RemainingLifetime) ||
            !float.IsFinite(projectile.Damage) ||
            !float.IsFinite(projectile.LifeStealFraction) ||
            projectile.Speed <= 0f ||
            projectile.RemainingLifetime < 0f ||
            projectile.Damage < 0f ||
            projectile.LifeStealFraction < 0f ||
            projectile.LifeStealFraction > 1f ||
            Math.Abs(directionLengthSquared - 1d) > 0.001d)
        {
            throw new InvalidDataException("Projectile configuration must be finite and within its configured bounds.");
        }
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The projectile query is not active.");
    }

    private readonly record struct ProjectileTarget(Entity Entity, Vector2 Position, Faction Faction, float Radius);
}
