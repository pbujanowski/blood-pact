using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Content;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Events;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

/// <summary>
/// Tracks the vampiric masquerade. Overt feeding or blood/beast magic witnessed
/// by nearby mortal NPCs raises regional suspicion; suspicion decays while the
/// player is unseen and escalates into elite witch hunter ambushes at tier two.
/// </summary>
public sealed class SuspicionSystem
{
    public const float NpcSightRangeTiles = 8f;
    public const float OpenFeedSuspicionGain = 35f;
    public const float OvertPowerSuspicionGain = 20f;
    public const float DefaultDecayRatePerSecond = 1.5f;
    public const float RumorsThreshold = 30f;
    public const float HuntedThreshold = 70f;
    public const float MaxSuspicion = 100f;

    public const float HunterSpawnIntervalSeconds = 15f;
    public const int MaxAmbushHunters = 2;
    public const float AmbushMinSpawnDistanceTiles = 10f;
    public const float AmbushMaxSpawnDistanceTiles = 12f;

    public const float EliteHunterHealth = 140f;
    public const float EliteHunterDamage = 14f;
    public const float EliteHunterXpReward = 85f;

    private const int MaxReports = 32;
    private const int MaxNpcPositions = 64;
    private const string WitchHunterArchetype = "witch_hunter";

    private readonly QueryDescription _suspicionQuery =
        new QueryDescription().WithAll<PositionComponent, SuspicionComponent>();
    private readonly QueryDescription _npcQuery =
        new QueryDescription().WithAll<
            PositionComponent,
            HealthComponent,
            FactionComponent,
            NpcDialogueComponent>();
    private readonly QueryDescription _ambushQuery =
        new QueryDescription().WithAll<AmbushHunterComponent, HealthComponent>();
    private readonly ForEach _processSuspicion;
    private readonly ForEach _collectNpc;
    private readonly ForEach _countAmbushHunter;
    private readonly SuspicionReport[] _reports = new SuspicionReport[MaxReports];
    private readonly Vector2[] _npcPositions = new Vector2[MaxNpcPositions];
    private readonly Vector2[] _spawnRequests = new Vector2[MaxAmbushHunters];
    private readonly float _sightRangeSquared = NpcSightRangeTiles * NpcSightRangeTiles;

    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _reportCount;
    private int _npcCount;
    private int _ambushHunterCount;
    private int _spawnRequestCount;
    private int _spawnSequence;
    private int _updateInProgress;

    public SuspicionSystem()
    {
        _processSuspicion = ProcessSuspicion;
        _collectNpc = CollectNpc;
        _countAmbushHunter = CountAmbushHunter;
    }

    public GameplayEventBuffer? GameplayEvents { get; set; }

    /// <summary>Records an open feed witnessed at <paramref name="position"/>.</summary>
    public void ReportFeed(Vector2 position, int entityId)
    {
        EnqueueReport(SuspicionAction.OpenFeed, position, entityId);
    }

    /// <summary>Records an overt blood/beast power cast at <paramref name="position"/>.</summary>
    public void ReportOvertPowerCast(Vector2 position, int entityId)
    {
        EnqueueReport(SuspicionAction.OvertPower, position, entityId);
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
            throw new InvalidOperationException("Suspicion system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;
        _npcCount = 0;
        _ambushHunterCount = 0;
        _spawnRequestCount = 0;

        try
        {
            world.Query(in _npcQuery, _collectNpc);
            world.Query(in _ambushQuery, _countAmbushHunter);
            world.Query(in _suspicionQuery, _processSuspicion);

            for (var i = 0; i < _spawnRequestCount; i++)
            {
                SpawnAmbushHunter(world, _spawnRequests[i]);
            }
        }
        finally
        {
            _reportCount = 0;
            _npcCount = 0;
            _spawnRequestCount = 0;
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void CollectNpc(Entity entity)
    {
        if (_npcCount >= MaxNpcPositions)
        {
            return;
        }

        var world = GetActiveWorld();
        var health = world.Get<HealthComponent>(entity);
        if (health.Current <= 0f || world.Get<FactionComponent>(entity).Value != Faction.Neutral)
        {
            return;
        }

        var position = world.Get<PositionComponent>(entity).Value;
        if (!IsFinite(position))
        {
            return;
        }

        _npcPositions[_npcCount++] = position;
    }

    private void CountAmbushHunter(Entity entity)
    {
        if (GetActiveWorld().Get<HealthComponent>(entity).Current > 0f)
        {
            _ambushHunterCount++;
        }
    }

    private void ProcessSuspicion(Entity entity)
    {
        var world = GetActiveWorld();
        var position = world.Get<PositionComponent>(entity).Value;
        ref var suspicion = ref world.Get<SuspicionComponent>(entity);

        ValidateSuspicion(suspicion);
        if (!IsFinite(position))
        {
            throw new InvalidDataException("Suspicion actor position must be finite.");
        }

        var wasInSight = IsAnyNpcInSight(position);
        var gained = 0f;

        for (var i = 0; i < _reportCount; i++)
        {
            var report = _reports[i];
            if (report.EntityId != entity.Id || !wasInSight)
            {
                continue;
            }

            gained += report.Action == SuspicionAction.OpenFeed
                ? OpenFeedSuspicionGain
                : OvertPowerSuspicionGain;
        }

        if (gained > 0f)
        {
            var previous = suspicion.Current;
            suspicion.Current = MathF.Min(MaxSuspicion, suspicion.Current + gained);
            gained = suspicion.Current - previous;
            if (gained > 0f)
            {
                GameplayEvents?.Enqueue(
                    GameplayEventType.SuspicionIncreased,
                    position,
                    gained,
                    entity.Id);
            }
        }
        else if (!wasInSight)
        {
            var decayRate = suspicion.DecayRatePerSecond > 0f
                ? suspicion.DecayRatePerSecond
                : DefaultDecayRatePerSecond;
            suspicion.Current = MathF.Max(0f, suspicion.Current - decayRate * _elapsedSeconds);
        }

        suspicion.AlertTier = suspicion.Current >= HuntedThreshold
            ? 2
            : suspicion.Current >= RumorsThreshold
                ? 1
                : 0;

        if (suspicion.AlertTier < 2)
        {
            return;
        }

        suspicion.HunterSpawnCooldown = MathF.Max(
            0f,
            suspicion.HunterSpawnCooldown - _elapsedSeconds);

        if (suspicion.HunterSpawnCooldown > 0f ||
            _ambushHunterCount + _spawnRequestCount >= MaxAmbushHunters ||
            _spawnRequestCount >= _spawnRequests.Length)
        {
            return;
        }

        _spawnRequests[_spawnRequestCount++] = ResolveAmbushSpawnPosition(position);
        suspicion.HunterSpawnCooldown = HunterSpawnIntervalSeconds;
    }

    private Vector2 ResolveAmbushSpawnPosition(Vector2 playerPosition)
    {
        var distance = AmbushMinSpawnDistanceTiles +
            _spawnSequence % (int)(AmbushMaxSpawnDistanceTiles - AmbushMinSpawnDistanceTiles + 1f);
        var direction = (_spawnSequence & 1) == 0 ? 1f : -1f;
        _spawnSequence++;
        return new Vector2(playerPosition.X + direction * distance, playerPosition.Y);
    }

    private void SpawnAmbushHunter(ArchWorld world, Vector2 position)
    {
        world.Create(
            new PositionComponent { Value = position },
            new VelocityComponent(),
            new CircleColliderComponent { Radius = 0.35f },
            new SpriteComponent { TextureKey = EntityTextureKeys.ForEnemyArchetype(WitchHunterArchetype) },
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new AnimationClipComponent
            {
                IdleFrameCount = 1,
                WalkFrameCount = 4,
                FrameDuration = 0.16f
            },
            new HealthComponent { Current = EliteHunterHealth, Max = EliteHunterHealth },
            new PendingDamageComponent(),
            new FactionComponent { Value = Faction.Enemy },
            new QuestKillTargetComponent
            {
                Faction = Faction.Enemy,
                TargetId = WitchHunterArchetype,
                Archetype = WitchHunterArchetype,
                Counted = false
            },
            new MeleeAttackComponent
            {
                Damage = EliteHunterDamage,
                Range = 1.6f,
                HalfAngleRadians = MathF.PI / 3f,
                CooldownSeconds = 1.1f,
                WindupSeconds = 0.22f,
                ActiveSeconds = 0.12f,
                RecoverySeconds = 0.24f
            },
            new MeleeAttackRequestComponent { Direction = -Vector2.UnitX },
            new StaggerComponent
            {
                HealthThresholdFraction = 0.2f,
                DurationSeconds = 5f
            },
            new XpRewardComponent { Amount = EliteHunterXpReward },
            new AiStateComponent
            {
                State = AiState.Patrol,
                HomePosition = position,
                PatrolOffset = new Vector2(1.5f, 0f),
                PatrolSpeed = 1.7f,
                ChaseSpeed = 3.3f,
                AggroRange = 7f,
                LeashRange = 10f,
                AttackRange = 1.4f,
                PatrolForward = true
            },
            new CharacterIdentityComponent
            {
                Name = "Witch Hunter Ambusher",
                BloodlineIndex = 0,
                FlawIndex = -1,
                Gender = CharacterGender.Female,
                OutfitIndex = 4,
                FacialDetailIndex = 5,
                AccessoryIndex = 5
            },
            new AmbushHunterComponent { IsElite = true },
            new LightSourceComponent
            {
                Radius = 2.6f,
                Intensity = 0.5f,
                ColorRgba = 0xFFA63BFFu,
                IsActive = true
            });

        _ambushHunterCount++;
    }

    private bool IsAnyNpcInSight(Vector2 position)
    {
        for (var i = 0; i < _npcCount; i++)
        {
            var npc = _npcPositions[i];
            var dx = (double)npc.X - position.X;
            var dy = (double)npc.Y - position.Y;
            if (dx * dx + dy * dy <= _sightRangeSquared)
            {
                return true;
            }
        }

        return false;
    }

    private void EnqueueReport(SuspicionAction action, Vector2 position, int entityId)
    {
        if (!IsFinite(position) || _reportCount >= _reports.Length)
        {
            return;
        }

        _reports[_reportCount++] = new SuspicionReport(action, position, entityId);
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The suspicion query is not active.");
    }

    private static void ValidateSuspicion(in SuspicionComponent suspicion)
    {
        if (!float.IsFinite(suspicion.Current) ||
            !float.IsFinite(suspicion.DecayRatePerSecond) ||
            !float.IsFinite(suspicion.HunterSpawnCooldown) ||
            suspicion.Current < 0f ||
            suspicion.Current > MaxSuspicion ||
            suspicion.DecayRatePerSecond < 0f ||
            suspicion.HunterSpawnCooldown < 0f ||
            suspicion.AlertTier < 0 ||
            suspicion.AlertTier > 2)
        {
            throw new InvalidDataException("Suspicion state must be finite and within configured bounds.");
        }
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }

    private enum SuspicionAction : byte
    {
        OpenFeed,
        OvertPower
    }

    private readonly record struct SuspicionReport(SuspicionAction Action, Vector2 Position, int EntityId);
}
