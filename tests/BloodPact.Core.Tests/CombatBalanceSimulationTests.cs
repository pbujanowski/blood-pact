using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Events;
using BloodPact.Core.Input;
using BloodPact.Core.Determinism;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Tests;

/// <summary>
/// Headless balance simulator. Every scenario runs the real combat systems on a
/// <see cref="GameplayWorld"/> at a fixed 60 Hz step with a seeded
/// <see cref="IRandomProvider"/>.
/// </summary>
public sealed class CombatBalanceSimulationTests
{
    private const float PlayerMaxHealth = 100f;

    [Fact]
    public void CombatBalanceSimulation_FodderAndFeedLoop_PlayerStaggersFeedsAndKeepsResources()
    {
        using var arena = new CombatArena();
        var random = new SeededRandomProvider(0xB100DUL);
        arena.CreatePlayer(Vector2.Zero, meleeDamage: 18f, attackCooldownSeconds: 0.45f, level: 1);

        arena.CreateEnemy(FeralGhoul(new Vector2(2.6f + random.NextSingle() * 0.2f, 0.4f)));
        arena.CreateEnemy(FeralGhoul(new Vector2(-2.6f - random.NextSingle() * 0.2f, -0.4f)));

        var result = arena.Run(
            maxSeconds: 30f,
            new ControllerSettings(
                AttackRange: 2.4f,
                PreferredDistance: 2.0f,
                MoveSpeed: 4f,
                FeedStaggered: true,
                UsePower: false,
                DashOnClose: false));

        Assert.True(result.EnemiesRemaining == 0, "Both feral ghouls should die to melee and feed.");
        Assert.True(result.PlayerAlive);
        Assert.True(result.PlayerHealth > 0f, $"Player health was {result.PlayerHealth}.");
        Assert.True(result.PlayerBlood > 0f, $"Blood pool was {result.PlayerBlood}.");
        Assert.True(result.AnyStagger, "At least one ghoul must be staggered below its health threshold.");
        Assert.True(result.FeedExecuted, "The fed ghoul must die to a feed execution.");
    }

    [Fact]
    public void CombatBalanceSimulation_HunterDuel_TimeToKillStaysInsideBalancedWindow()
    {
        using var arena = new CombatArena();
        arena.CreatePlayer(
            Vector2.Zero,
            meleeDamage: 16f,
            attackCooldownSeconds: 0.45f,
            level: 1,
            power: VampiricPowerId.BeastHowl);
        arena.CreateEnemy(WitchHunter(new Vector2(5f, 0f)));

        var result = arena.Run(
            maxSeconds: 30f,
            new ControllerSettings(
                AttackRange: 2.4f,
                PreferredDistance: 1.4f,
                MoveSpeed: 4f,
                FeedStaggered: false,
                UsePower: true,
                DashOnClose: true));

        Assert.True(result.PlayerAlive, "The level 1 player must survive the witch hunter.");
        Assert.True(result.TimeToKill >= 3f, $"Time to kill was {result.TimeToKill:0.00}s (too fast).");
        Assert.True(result.TimeToKill <= 20f, $"Time to kill was {result.TimeToKill:0.00}s (too slow).");
        Assert.True(result.MaxSingleHit < PlayerMaxHealth * 0.5f, "The hunter must not nearly one-shot the player.");
    }

    [Fact]
    public void CombatBalanceSimulation_BossEncounter_BossTakesAtLeastEightSecondsAndCannotOneShot()
    {
        using var arena = new CombatArena();
        arena.CreatePlayer(
            Vector2.Zero,
            meleeDamage: 12f,
            attackCooldownSeconds: 0.5f,
            level: 2,
            power: VampiricPowerId.BloodLance);
        arena.CreateEnemy(HuntmasterVarr(new Vector2(1.5f, 0f)));

        var result = arena.Run(
            maxSeconds: 40f,
            new ControllerSettings(
                AttackRange: 2.4f,
                PreferredDistance: 2.2f,
                MoveSpeed: 4f,
                FeedStaggered: false,
                UsePower: false,
                DashOnClose: false));

        Assert.True(result.PlayerAlive, "The level 2 player must survive Huntmaster Varr.");
        Assert.True(result.EnemiesRemaining == 0, "Huntmaster Varr must be defeated.");
        Assert.True(result.TimeToKill >= 8f, $"Boss time to kill was {result.TimeToKill:0.00}s (too fast).");
        Assert.True(result.MaxSingleHit < PlayerMaxHealth * 0.5f, $"Largest boss hit was {result.MaxSingleHit}.");
    }

    // Stats mirror src/BloodPact.Data/Content/prologue/enemies.json.
    private static EnemyProfile FeralGhoul(Vector2 position) => new(
        position,
        MaxHealth: 55f,
        MeleeDamage: 7f,
        MeleeRange: 1.3f,
        MeleeHalfAngleRadians: 1.0f,
        MeleeCooldownSeconds: 0.9f,
        WindupSeconds: 0.18f,
        ActiveSeconds: 0.1f,
        RecoverySeconds: 0.2f,
        StaggerHealthThresholdFraction: 0.25f,
        StaggerDurationSeconds: 4f,
        PatrolSpeed: 1.8f,
        ChaseSpeed: 2.6f,
        AggroRange: 5f,
        LeashRange: 8f,
        AttackRange: 1.1f);

    private static EnemyProfile WitchHunter(Vector2 position) => new(
        position,
        MaxHealth: 100f,
        MeleeDamage: 10f,
        MeleeRange: 1.6f,
        MeleeHalfAngleRadians: 1.0471976f,
        MeleeCooldownSeconds: 1.2f,
        WindupSeconds: 0.25f,
        ActiveSeconds: 0.12f,
        RecoverySeconds: 0.25f,
        StaggerHealthThresholdFraction: 0.2f,
        StaggerDurationSeconds: 5f,
        PatrolSpeed: 1.6f,
        ChaseSpeed: 3.1f,
        AggroRange: 6f,
        LeashRange: 9f,
        AttackRange: 1.3f);

    private static EnemyProfile HuntmasterVarr(Vector2 position) => new(
        position,
        MaxHealth: 220f,
        MeleeDamage: 18f,
        MeleeRange: 1.8f,
        MeleeHalfAngleRadians: 1.0471976f,
        MeleeCooldownSeconds: 1f,
        WindupSeconds: 0.22f,
        ActiveSeconds: 0.14f,
        RecoverySeconds: 0.24f,
        StaggerHealthThresholdFraction: 0.15f,
        StaggerDurationSeconds: 5f,
        PatrolSpeed: 1.8f,
        ChaseSpeed: 3.4f,
        AggroRange: 8f,
        LeashRange: 12f,
        AttackRange: 1.5f);

    private readonly record struct EnemyProfile(
        Vector2 Position,
        float MaxHealth,
        float MeleeDamage,
        float MeleeRange,
        float MeleeHalfAngleRadians,
        float MeleeCooldownSeconds,
        float WindupSeconds,
        float ActiveSeconds,
        float RecoverySeconds,
        float StaggerHealthThresholdFraction,
        float StaggerDurationSeconds,
        float PatrolSpeed,
        float ChaseSpeed,
        float AggroRange,
        float LeashRange,
        float AttackRange);

    private readonly record struct ControllerSettings(
        float AttackRange,
        float PreferredDistance,
        float MoveSpeed,
        bool FeedStaggered,
        bool UsePower,
        bool DashOnClose);

    private sealed record SimulationResult(
        float TimeToKill,
        float PlayerHealth,
        float PlayerBlood,
        bool PlayerAlive,
        bool AnyStagger,
        bool FeedExecuted,
        int EnemiesRemaining,
        float MaxSingleHit);

    private sealed class CombatArena : IDisposable
    {
        private const float DeltaSeconds = 1f / 60f;
        private const float FeedRange = 2.5f;

        private readonly GameplayWorld _world = new();
        private readonly MovementSystem _movement = new();
        private readonly CollisionSystem _collision = new();
        private readonly EnemyAiSystem _enemyAi;
        private readonly MeleeAttackSystem _melee;
        private readonly DamageSystem _damage = new();
        private readonly StaggerSystem _stagger = new();
        private readonly FeedSystem _feed;
        private readonly BloodPoolSystem _bloodPool = new();
        private readonly StatusEffectSystem _statusEffects = new();
        private readonly DashSystem _dash;
        private readonly VampiricPowerSystem _powers;
        private readonly QueryDescription _enemyQuery =
            new QueryDescription().WithAll<PositionComponent, HealthComponent, FactionComponent>();
        private readonly List<Entity> _enemies = new();
        private readonly ForEach _collectEnemies;
        private Entity _player;

        public CombatArena()
        {
            _collectEnemies = CollectEnemy;
            _enemyAi = new EnemyAiSystem { AudioEvents = _world.AudioEvents };
            _melee = new MeleeAttackSystem
            {
                AudioEvents = _world.AudioEvents,
                GameplayEvents = _world.GameplayEvents
            };
            _feed = new FeedSystem
            {
                AudioEvents = _world.AudioEvents,
                GameplayEvents = _world.GameplayEvents
            };
            _dash = new DashSystem
            {
                AudioEvents = _world.AudioEvents,
                GameplayEvents = _world.GameplayEvents
            };
            _powers = new VampiricPowerSystem
            {
                AudioEvents = _world.AudioEvents,
                GameplayEvents = _world.GameplayEvents
            };
        }

        public Entity CreatePlayer(
            Vector2 position,
            float meleeDamage,
            float attackCooldownSeconds,
            int level,
            VampiricPowerId power = VampiricPowerId.None)
        {
            var allocatedAttributes = level - 1;
            _player = _world.Entities.Create(
                new PositionComponent { Value = position },
                new VelocityComponent(),
                new CircleColliderComponent { Radius = 0.35f },
                new HealthComponent { Current = PlayerMaxHealth, Max = PlayerMaxHealth },
                new PendingDamageComponent(),
                new FactionComponent { Value = Faction.Player },
                new CharacterIdentityComponent
                {
                    Name = "Fledgling",
                    BloodlineIndex = 2,
                    FlawIndex = -1,
                    Gender = CharacterGender.Female
                },
                new AttributesComponent
                {
                    Strength = 5 + allocatedAttributes,
                    Dexterity = 4,
                    Vitality = 5,
                    BloodPotency = 4,
                    Occultism = 3,
                    UnspentPoints = 0
                },
                new BloodPoolComponent { Current = 80f, Max = 100f, DecayRate = 0.75f },
                new EquippedPowerComponent
                {
                    ActivePower = power,
                    CooldownRemaining = 0f,
                    BaseCooldown = 6f,
                    BloodCost = 20f
                },
                new MeleeAttackComponent
                {
                    Damage = meleeDamage,
                    Range = 2.4f,
                    HalfAngleRadians = MathF.PI / 4f,
                    CooldownSeconds = attackCooldownSeconds,
                    WindupSeconds = 0.08f,
                    ActiveSeconds = 0.12f,
                    RecoverySeconds = 0.18f
                },
                new MeleeAttackRequestComponent { Direction = Vector2.UnitX },
                new DashComponent
                {
                    Direction = Vector2.UnitX,
                    Speed = 18f,
                    DurationSeconds = 0.16f,
                    CooldownSeconds = 0.8f,
                    InvulnerabilitySeconds = 0.16f
                },
                new InvulnerabilityComponent(),
                new FeedComponent
                {
                    Range = FeedRange,
                    BloodRestored = 35f,
                    HealthRestored = 20f,
                    InvulnerabilitySeconds = 0.4f,
                    RecoverySeconds = 0.35f
                },
                new FeedRequestComponent(),
                new StatusEffectsComponent());

            return _player;
        }

        public Entity CreateEnemy(EnemyProfile profile)
        {
            var entity = _world.Entities.Create(
                new PositionComponent { Value = profile.Position },
                new VelocityComponent(),
                new CircleColliderComponent { Radius = 0.35f },
                new HealthComponent { Current = profile.MaxHealth, Max = profile.MaxHealth },
                new PendingDamageComponent(),
                new FactionComponent { Value = Faction.Enemy },
                new MeleeAttackComponent
                {
                    Damage = profile.MeleeDamage,
                    Range = profile.MeleeRange,
                    HalfAngleRadians = profile.MeleeHalfAngleRadians,
                    CooldownSeconds = profile.MeleeCooldownSeconds,
                    WindupSeconds = profile.WindupSeconds,
                    ActiveSeconds = profile.ActiveSeconds,
                    RecoverySeconds = profile.RecoverySeconds
                },
                new MeleeAttackRequestComponent { Direction = Vector2.UnitX },
                new StaggerComponent
                {
                    HealthThresholdFraction = profile.StaggerHealthThresholdFraction,
                    DurationSeconds = profile.StaggerDurationSeconds
                },
                new AiStateComponent
                {
                    State = AiState.Patrol,
                    HomePosition = profile.Position,
                    PatrolOffset = Vector2.Zero,
                    PatrolSpeed = profile.PatrolSpeed,
                    ChaseSpeed = profile.ChaseSpeed,
                    AggroRange = profile.AggroRange,
                    LeashRange = profile.LeashRange,
                    AttackRange = profile.AttackRange,
                    PatrolForward = true
                },
                new StatusEffectsComponent());

            return entity;
        }

        public SimulationResult Run(float maxSeconds, ControllerSettings settings)
        {
            var anyStagger = false;
            var feedExecuted = false;
            var maxSingleHit = 0f;
            var playerAlive = true;
            var timeToKill = float.NaN;
            var powerRequested = settings.UsePower;
            var steps = (int)(maxSeconds / DeltaSeconds);

            for (var step = 0; step < steps; step++)
            {
                var entities = _world.Entities;
                var playerHealthBefore = entities.Get<HealthComponent>(_player).Current;
                if (playerHealthBefore <= 0f)
                {
                    playerAlive = false;
                    break;
                }

                var enemiesRemaining = CollectLivingEnemies();
                if (enemiesRemaining == 0)
                {
                    playerAlive = true;
                    break;
                }

                DrivePlayer(entities, settings);

                var input = new InputFrame(
                    Movement: entities.Get<VelocityComponent>(_player).Value,
                    AimDirection: entities.Get<MeleeAttackRequestComponent>(_player).Direction,
                    PointerPosition: Vector2.Zero,
                    ZoomAxis: 0f,
                    ZoomSteps: 0f,
                    HeldActions: GameAction.None,
                    PressedActions: powerRequested ? GameAction.VampiricPower : GameAction.None);
                powerRequested = false;

                _powers.Update(entities, DeltaSeconds, input);
                _dash.Update(entities, DeltaSeconds);
                _enemyAi.Update(entities, DeltaSeconds);
                _collision.Update(entities, DeltaSeconds);
                _melee.Update(entities, DeltaSeconds);
                _damage.Update(entities);
                _stagger.Update(entities, DeltaSeconds);
                _feed.Update(entities, DeltaSeconds);
                _statusEffects.Update(entities, DeltaSeconds);
                _bloodPool.Update(entities, DeltaSeconds);

                var playerHealthAfter = entities.Get<HealthComponent>(_player).Current;
                maxSingleHit = MathF.Max(maxSingleHit, playerHealthBefore - playerHealthAfter);

                foreach (var enemy in _enemies)
                {
                    if (entities.Get<StaggerComponent>(enemy).RemainingSeconds > 0f)
                    {
                        anyStagger = true;
                    }
                }

                DrainEvents(ref feedExecuted);

                if (float.IsNaN(timeToKill) && CollectLivingEnemies() == 0)
                {
                    timeToKill = (step + 1) * DeltaSeconds;
                }
            }

            var player = _world.Entities.Get<HealthComponent>(_player);
            var blood = _world.Entities.Get<BloodPoolComponent>(_player);
            return new SimulationResult(
                timeToKill,
                player.Current,
                blood.Current,
                playerAlive && player.Current > 0f,
                anyStagger,
                feedExecuted,
                CollectLivingEnemies(),
                maxSingleHit);
        }

        private void DrivePlayer(ArchWorld entities, ControllerSettings settings)
        {
            var position = entities.Get<PositionComponent>(_player).Value;
            var target = FindNearestEnemy(entities, position, out var targetPosition, out var distance);
            var direction = target
                ? Normalize(targetPosition - position)
                : Vector2.UnitX;

            var velocity = Vector2.Zero;
            if (target)
            {
                if (distance > settings.PreferredDistance + 0.1f)
                {
                    velocity = direction * settings.MoveSpeed;
                }
                else if (distance < settings.PreferredDistance - 0.1f)
                {
                    velocity = -direction * settings.MoveSpeed;
                }
            }

            entities.Get<VelocityComponent>(_player).Value = velocity;

            ref var request = ref entities.Get<MeleeAttackRequestComponent>(_player);
            request.Direction = direction;

            var canAttack = target && distance <= settings.AttackRange;
            ref var feedRequest = ref entities.Get<FeedRequestComponent>(_player);
            feedRequest.IsRequested = false;

            if (settings.FeedStaggered && TryFindStaggeredEnemy(entities, position, out _))
            {
                feedRequest.IsRequested = true;
                request.IsRequested = false;
                entities.Get<VelocityComponent>(_player).Value = Vector2.Zero;
            }
            else
            {
                request.IsRequested = canAttack;
            }

            ref var dash = ref entities.Get<DashComponent>(_player);
            dash.IsRequested = settings.DashOnClose && target && distance < 3f;
            if (dash.IsRequested)
            {
                dash.Direction = direction;
            }
        }

        private bool FindNearestEnemy(
            ArchWorld entities,
            Vector2 from,
            out Vector2 position,
            out float distance)
        {
            var found = false;
            position = default;
            distance = float.MaxValue;

            foreach (var enemy in _enemies)
            {
                if (entities.Get<HealthComponent>(enemy).Current <= 0f)
                {
                    continue;
                }

                var candidate = entities.Get<PositionComponent>(enemy).Value;
                var candidateDistance = (candidate - from).Length();
                if (candidateDistance < distance)
                {
                    distance = candidateDistance;
                    position = candidate;
                    found = true;
                }
            }

            return found;
        }

        private bool TryFindStaggeredEnemy(ArchWorld entities, Vector2 from, out Entity staggered)
        {
            staggered = Entity.Null;
            foreach (var enemy in _enemies)
            {
                if (entities.Get<HealthComponent>(enemy).Current <= 0f ||
                    entities.Get<StaggerComponent>(enemy).RemainingSeconds <= 0f)
                {
                    continue;
                }

                if ((entities.Get<PositionComponent>(enemy).Value - from).Length() <= FeedRange)
                {
                    staggered = enemy;
                    return true;
                }
            }

            return false;
        }

        private int CollectLivingEnemies()
        {
            _enemies.Clear();
            _world.Entities.Query(in _enemyQuery, _collectEnemies);
            return _enemies.Count;
        }

        private void CollectEnemy(Entity entity)
        {
            var entities = _world.Entities;
            if (entities.Get<FactionComponent>(entity).Value != Faction.Enemy)
            {
                return;
            }

            if (entities.Get<HealthComponent>(entity).Current > 0f)
            {
                _enemies.Add(entity);
            }
        }

        private void DrainEvents(ref bool feedExecuted)
        {
            while (_world.AudioEvents.TryDequeue(out _))
            {
            }

            while (_world.GameplayEvents.TryDequeue(out var type, out _, out _, out _))
            {
                if (type == GameplayEventType.FeedExecuted)
                {
                    feedExecuted = true;
                }
            }
        }

        private static Vector2 Normalize(Vector2 value)
        {
            return value.LengthSquared() > 0.0001f ? Vector2.Normalize(value) : Vector2.UnitX;
        }

        public void Dispose()
        {
            _world.Dispose();
        }
    }
}
