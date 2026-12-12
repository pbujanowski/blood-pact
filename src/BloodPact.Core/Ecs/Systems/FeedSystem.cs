using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Events;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class FeedSystem
{
    private readonly QueryDescription _targetQuery =
        new QueryDescription().WithAll<PositionComponent, HealthComponent, FactionComponent, StaggerComponent>();
    private readonly QueryDescription _feederQuery =
        new QueryDescription().WithAll<
            PositionComponent,
            HealthComponent,
            BloodPoolComponent,
            FactionComponent,
            FeedComponent,
            FeedRequestComponent>();
    private readonly List<FeedTarget> _targets = new();
    private readonly ForEach _collectTarget;
    private readonly ForEach _processFeeder;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public FeedSystem()
    {
        _collectTarget = CollectTarget;
        _processFeeder = ProcessFeeder;
    }

    public AudioEventBuffer? AudioEvents { get; set; }

    public GameplayEventBuffer? GameplayEvents { get; set; }

    public SuspicionSystem? Suspicion { get; set; }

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
            throw new InvalidOperationException("Feed system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            _targets.Clear();
            world.Query(in _targetQuery, _collectTarget);
            world.Query(in _feederQuery, _processFeeder);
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
        var stagger = world.Get<StaggerComponent>(entity);

        ValidateHealth(health);
        if (!IsFinite(position) ||
            !Enum.IsDefined(faction) ||
            !float.IsFinite(stagger.DurationSeconds) ||
            !float.IsFinite(stagger.RemainingSeconds) ||
            stagger.DurationSeconds <= 0f ||
            stagger.RemainingSeconds < 0f ||
            stagger.RemainingSeconds > stagger.DurationSeconds)
        {
            throw new InvalidDataException("Feed target position, faction, health, and stagger state must be valid.");
        }

        _targets.Add(new FeedTarget(entity, position, faction, stagger.RemainingSeconds > 0f));
    }

    private void ProcessFeeder(Entity entity)
    {
        var world = GetActiveWorld();
        var position = world.Get<PositionComponent>(entity).Value;
        ref var health = ref world.Get<HealthComponent>(entity);
        ref var bloodPool = ref world.Get<BloodPoolComponent>(entity);
        var faction = world.Get<FactionComponent>(entity).Value;
        ref var feed = ref world.Get<FeedComponent>(entity);
        ref var request = ref world.Get<FeedRequestComponent>(entity);

        ValidateHealth(health);
        ValidateBloodPool(bloodPool);
        ValidateFeed(feed);
        if (!IsFinite(position) || !Enum.IsDefined(faction))
        {
            throw new InvalidDataException("Feeder position and faction must be valid.");
        }

        feed.RecoveryRemainingSeconds = MathF.Max(0f, feed.RecoveryRemainingSeconds - _elapsedSeconds);

        if (!request.IsRequested)
        {
            return;
        }

        request.IsRequested = false;

        if (health.Current <= 0f || feed.RecoveryRemainingSeconds > 0f)
        {
            return;
        }

        if (!TryFindClosestTarget(world, entity, position, faction, feed.Range, out var target))
        {
            return;
        }

        ref var targetHealth = ref world.Get<HealthComponent>(target);
        targetHealth.Current = 0f;

        ref var targetStagger = ref world.Get<StaggerComponent>(target);
        targetStagger.RemainingSeconds = 0f;

        if (world.Has<PendingDamageComponent>(target))
        {
            world.Get<PendingDamageComponent>(target).Amount = 0f;
        }

        if (world.Has<VelocityComponent>(target))
        {
            world.Get<VelocityComponent>(target).Value = Vector2.Zero;
        }

        bloodPool.Current = (float)Math.Min(bloodPool.Max, (double)bloodPool.Current + feed.BloodRestored);
        health.Current = (float)Math.Min(health.Max, (double)health.Current + feed.HealthRestored);

        if (world.Has<BloodFrenzyComponent>(entity) && bloodPool.Current > 0f)
        {
            world.Get<BloodFrenzyComponent>(entity).IsActive = false;
        }

        if (world.Has<InvulnerabilityComponent>(entity))
        {
            ref var invulnerability = ref world.Get<InvulnerabilityComponent>(entity);
            if (!float.IsFinite(invulnerability.RemainingSeconds) || invulnerability.RemainingSeconds < 0f)
            {
                throw new InvalidDataException("Invulnerability time must be finite and non-negative.");
            }

            invulnerability.RemainingSeconds = MathF.Max(
                invulnerability.RemainingSeconds,
                feed.InvulnerabilitySeconds);
        }

        feed.RecoveryRemainingSeconds = feed.RecoverySeconds;
        GameplayEvents?.Enqueue(
            GameplayEventType.FeedExecuted,
            position,
            feed.BloodRestored,
            entity.Id);
        Suspicion?.ReportFeed(position, entity.Id);

        if (AudioEvents is not null)
        {
            if (world.Has<CharacterIdentityComponent>(entity))
            {
                AudioEvents.EnqueueVocal(
                    SfxKey.FeedBite,
                    world.Get<CharacterIdentityComponent>(entity).Gender);
            }
            else
            {
                AudioEvents.Enqueue(SfxKey.FeedBite);
            }
        }
    }

    private bool TryFindClosestTarget(
        ArchWorld world,
        Entity feeder,
        Vector2 feederPosition,
        Faction feederFaction,
        float range,
        out Entity closestTarget)
    {
        closestTarget = default;
        if (feederFaction == Faction.Neutral)
        {
            return false;
        }

        var maxDistanceSquared = (double)range * range;
        var bestDistanceSquared = double.PositiveInfinity;
        var found = false;

        foreach (var candidate in _targets)
        {
            if (candidate.Entity == feeder ||
                !candidate.IsStaggered ||
                candidate.Faction == feederFaction ||
                candidate.Faction == Faction.Neutral)
            {
                continue;
            }

            var liveHealth = world.Get<HealthComponent>(candidate.Entity).Current;
            var liveStagger = world.Get<StaggerComponent>(candidate.Entity).RemainingSeconds;
            if (liveHealth <= 0f || liveStagger <= 0f)
            {
                continue;
            }

            var dx = (double)candidate.Position.X - feederPosition.X;
            var dy = (double)candidate.Position.Y - feederPosition.Y;
            var distanceSquared = dx * dx + dy * dy;
            if (distanceSquared <= maxDistanceSquared && distanceSquared < bestDistanceSquared)
            {
                bestDistanceSquared = distanceSquared;
                closestTarget = candidate.Entity;
                found = true;
            }
        }

        return found;
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The feed query is not active.");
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

    private static void ValidateBloodPool(BloodPoolComponent bloodPool)
    {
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
    }

    private static void ValidateFeed(FeedComponent feed)
    {
        if (!float.IsFinite(feed.Range) ||
            !float.IsFinite(feed.BloodRestored) ||
            !float.IsFinite(feed.HealthRestored) ||
            !float.IsFinite(feed.InvulnerabilitySeconds) ||
            !float.IsFinite(feed.RecoverySeconds) ||
            !float.IsFinite(feed.RecoveryRemainingSeconds) ||
            feed.Range <= 0f ||
            feed.BloodRestored < 0f ||
            feed.HealthRestored < 0f ||
            feed.InvulnerabilitySeconds < 0f ||
            feed.RecoverySeconds < 0f ||
            feed.RecoveryRemainingSeconds < 0f ||
            feed.RecoveryRemainingSeconds > feed.RecoverySeconds)
        {
            throw new InvalidDataException("Feed configuration and timers must be finite and within bounds.");
        }
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }

    private readonly record struct FeedTarget(Entity Entity, Vector2 Position, Faction Faction, bool IsStaggered);
}
