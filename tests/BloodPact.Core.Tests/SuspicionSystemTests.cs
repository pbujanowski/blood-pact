using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Events;
using BloodPact.Core.Input;

namespace BloodPact.Core.Tests;

public sealed class SuspicionSystemTests
{
    [Fact]
    public void Update_OpenFeedNearNpc_RaisesSuspicionAndEmitsEvent()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, Vector2.Zero, suspicion: 0f);
        CreateStaggeredEnemy(world, new Vector2(1f, 0f));
        CreateNpc(world, new Vector2(3f, 0f));

        var suspicionSystem = new SuspicionSystem
        {
            GameplayEvents = world.GameplayEvents
        };
        var feedSystem = new FeedSystem { Suspicion = suspicionSystem };

        feedSystem.Update(world.Entities, 0f);
        suspicionSystem.Update(world.Entities, 0f);

        Assert.Equal(SuspicionSystem.OpenFeedSuspicionGain, world.Entities.Get<SuspicionComponent>(player).Current, precision: 4);
        Assert.Equal(1, world.Entities.Get<SuspicionComponent>(player).AlertTier);
        Assert.True(world.GameplayEvents.TryDequeue(out var eventType, out _, out var magnitude, out var entityId));
        Assert.Equal(GameplayEventType.SuspicionIncreased, eventType);
        Assert.Equal(SuspicionSystem.OpenFeedSuspicionGain, magnitude, precision: 4);
        Assert.Equal(player.Id, entityId);
    }

    [Fact]
    public void Update_OpenFeedInSecludedArea_AddsNoSuspicion()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, Vector2.Zero, suspicion: 0f);
        CreateStaggeredEnemy(world, new Vector2(1f, 0f));
        CreateNpc(world, new Vector2(30f, 0f));

        var suspicionSystem = new SuspicionSystem
        {
            GameplayEvents = world.GameplayEvents
        };
        var feedSystem = new FeedSystem { Suspicion = suspicionSystem };

        feedSystem.Update(world.Entities, 0f);
        suspicionSystem.Update(world.Entities, 0f);

        var suspicion = world.Entities.Get<SuspicionComponent>(player);
        Assert.Equal(0f, suspicion.Current);
        Assert.Equal(0, suspicion.AlertTier);
        Assert.True(world.GameplayEvents.IsEmpty);
    }

    [Fact]
    public void Update_OutOfSight_DecaysSuspicionAndClampsAtZero()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, Vector2.Zero, suspicion: 10f);
        CreateNpc(world, new Vector2(40f, 0f));

        var suspicionSystem = new SuspicionSystem();
        suspicionSystem.Update(world.Entities, 2f);

        Assert.Equal(7f, world.Entities.Get<SuspicionComponent>(player).Current, precision: 4);

        suspicionSystem.Update(world.Entities, 10f);

        var suspicion = world.Entities.Get<SuspicionComponent>(player);
        Assert.Equal(0f, suspicion.Current);
        Assert.Equal(0, suspicion.AlertTier);
    }

    [Fact]
    public void Update_TierTwo_SpawnsCappedEliteWitchHunterAmbushPatrol()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, Vector2.Zero, suspicion: 90f);
        CreateNpc(world, new Vector2(2f, 0f));
        world.Entities.Get<SuspicionComponent>(player).HunterSpawnCooldown = 0f;

        var suspicionSystem = new SuspicionSystem();
        suspicionSystem.Update(world.Entities, 0f);

        var hunters = CollectAmbushHunters(world);
        Assert.Single(hunters);
        var firstDistance = Vector2.Distance(Vector2.Zero, hunters[0].Position);
        Assert.InRange(firstDistance, SuspicionSystem.AmbushMinSpawnDistanceTiles, SuspicionSystem.AmbushMaxSpawnDistanceTiles);
        var hunter = hunters[0].Entity;
        Assert.Equal("witch_hunter", world.Entities.Get<QuestKillTargetComponent>(hunter).Archetype);
        Assert.Equal(EliteHealth(), world.Entities.Get<HealthComponent>(hunter).Current);

        suspicionSystem.Update(world.Entities, SuspicionSystem.HunterSpawnIntervalSeconds);
        suspicionSystem.Update(world.Entities, 60f);

        Assert.Equal(SuspicionSystem.MaxAmbushHunters, CollectAmbushHunters(world).Count);
    }

    [Fact]
    public void Update_OvertPowerCastNearNpc_RaisesSuspicionByOvertGain()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, Vector2.Zero, suspicion: 0f);
        world.Entities.Add(player, new EquippedPowerComponent
        {
            ActivePower = VampiricPowerId.BloodLance,
            CooldownRemaining = 0f,
            BaseCooldown = 6f,
            BloodCost = 20f
        });
        world.Entities.Add(player, new AttributesComponent { BloodPotency = 2, Occultism = 0 });
        CreateNpc(world, new Vector2(2f, 0f));

        var suspicionSystem = new SuspicionSystem
        {
            GameplayEvents = world.GameplayEvents
        };
        var powerSystem = new VampiricPowerSystem { Suspicion = suspicionSystem };

        powerSystem.Update(
            world.Entities,
            0f,
            new InputFrame(
                Vector2.Zero,
                Vector2.UnitX,
                Vector2.Zero,
                0f,
                0f,
                GameAction.None,
                GameAction.VampiricPower));
        suspicionSystem.Update(world.Entities, 0f);

        var suspicion = world.Entities.Get<SuspicionComponent>(player);
        Assert.Equal(SuspicionSystem.OvertPowerSuspicionGain, suspicion.Current, precision: 4);
        Assert.Equal(0, suspicion.AlertTier);
    }

    private static float EliteHealth()
    {
        return SuspicionSystem.EliteHunterHealth;
    }

    private static Entity CreatePlayer(GameplayWorld world, Vector2 position, float suspicion)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new BloodPoolComponent { Current = 80f, Max = 100f, DecayRate = 0f },
            new FactionComponent { Value = Faction.Player },
            new FeedComponent
            {
                Range = 2.2f,
                BloodRestored = 35f,
                HealthRestored = 20f,
                InvulnerabilitySeconds = 0.4f,
                RecoverySeconds = 0.35f
            },
            new FeedRequestComponent { IsRequested = true },
            new SuspicionComponent
            {
                Current = suspicion,
                DecayRatePerSecond = SuspicionSystem.DefaultDecayRatePerSecond,
                HunterSpawnCooldown = SuspicionSystem.HunterSpawnIntervalSeconds,
                AlertTier = 0
            });
    }

    private static void CreateStaggeredEnemy(GameplayWorld world, Vector2 position)
    {
        world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 15f, Max = 55f },
            new FactionComponent { Value = Faction.Enemy },
            new StaggerComponent
            {
                HealthThresholdFraction = 0.2f,
                DurationSeconds = 4f,
                RemainingSeconds = 2f
            });
    }

    private static void CreateNpc(GameplayWorld world, Vector2 position)
    {
        world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Neutral },
            new NpcDialogueComponent
            {
                DialogueId = "test_npc",
                Name = "Test Villager",
                InteractRadius = 2f
            });
    }

    private static List<AmbushHunterSnapshot> CollectAmbushHunters(GameplayWorld world)
    {
        var hunters = new List<AmbushHunterSnapshot>();
        var query = new QueryDescription().WithAll<AmbushHunterComponent, PositionComponent, HealthComponent>();
        world.Entities.Query(in query, (Entity entity, ref PositionComponent position, ref HealthComponent health) =>
        {
            if (health.Current > 0f)
            {
                hunters.Add(new AmbushHunterSnapshot(entity, position.Value));
            }
        });
        return hunters;
    }

    private readonly record struct AmbushHunterSnapshot(Entity Entity, Vector2 Position);
}
