using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class QuestSystemTests
{
    [Fact]
    public void Update_WhenEnemyKilled_CountsKillQuestAndGrantsRewardOnce()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        var quest = world.Entities.Create(new QuestComponent
        {
            QuestId = "q_kill",
            Title = "Cull the hunters",
            ObjectiveType = QuestObjectiveType.Kill,
            State = QuestState.Active,
            RequiredCount = 2,
            CurrentCount = 0,
            TargetFaction = Faction.Enemy,
            RewardXp = 50f
        });
        var enemy = world.Entities.Create(
            new HealthComponent { Current = 0f, Max = 100f },
            new QuestKillTargetComponent { Faction = Faction.Enemy, Counted = false });

        var system = new QuestSystem();
        system.Update(world.Entities, player);
        system.Update(world.Entities, player); // idempotent

        var q = world.Entities.Get<QuestComponent>(quest);
        Assert.Equal(1, q.CurrentCount);
        Assert.Equal(QuestState.Active, q.State);
        Assert.False(q.RewardGranted);
        Assert.True(world.Entities.Get<QuestKillTargetComponent>(enemy).Counted);

        // kill second enemy
        world.Entities.Create(
            new HealthComponent { Current = 0f, Max = 100f },
            new QuestKillTargetComponent { Faction = Faction.Enemy, Counted = false });
        system.Update(world.Entities, player);

        q = world.Entities.Get<QuestComponent>(quest);
        Assert.Equal(2, q.CurrentCount);
        Assert.Equal(QuestState.TurnedIn, q.State);
        Assert.True(q.RewardGranted);
        Assert.Equal(50f, world.Entities.Get<ExperienceComponent>(player).PendingXp);
    }

    [Fact]
    public void Update_WhenPlayerEntersExploreArea_CompletesExploreQuest()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        world.Entities.Get<PositionComponent>(player).Value = new Vector2(10f, 10f);
        var quest = world.Entities.Create(new QuestComponent
        {
            QuestId = "q_explore",
            Title = "Find shrine",
            ObjectiveType = QuestObjectiveType.Explore,
            State = QuestState.Active,
            RequiredCount = 1,
            CurrentCount = 0,
            TargetPosition = new Vector2(10.5f, 10f),
            TargetRadius = 1f,
            RewardXp = 25f
        });

        new QuestSystem().Update(world.Entities, player);

        var q = world.Entities.Get<QuestComponent>(quest);
        Assert.Equal(QuestState.TurnedIn, q.State);
        Assert.Equal(1, q.CurrentCount);
        Assert.True(q.RewardGranted);
    }

    [Fact]
    public void Update_WhenPlayerPicksUpFetchItem_CompletesFetchQuest()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        world.Entities.Get<PositionComponent>(player).Value = new Vector2(5f, 5f);
        var quest = world.Entities.Create(new QuestComponent
        {
            QuestId = "q_fetch",
            Title = "Gather relic",
            ObjectiveType = QuestObjectiveType.Fetch,
            State = QuestState.Active,
            RequiredCount = 1,
            CurrentCount = 0,
            TargetItemId = "relic",
            RewardXp = 10f
        });
        var pickup = world.Entities.Create(
            new PositionComponent { Value = new Vector2(5.2f, 5f) },
            new QuestItemPickupComponent { ItemId = "relic", Collected = false });

        new QuestSystem().Update(world.Entities, player);

        var q = world.Entities.Get<QuestComponent>(quest);
        Assert.Equal(QuestState.TurnedIn, q.State);
        Assert.True(world.Entities.Get<QuestItemPickupComponent>(pickup).Collected);
    }

    [Fact]
    public void ActivateById_WhenQuestExists_ActivatesOnlyNotStartedQuest()
    {
        using var world = new GameplayWorld();
        var quest = world.Entities.Create(new QuestComponent
        {
            QuestId = "q1",
            Title = "Q1",
            ObjectiveType = QuestObjectiveType.Kill,
            State = QuestState.NotStarted,
            RequiredCount = 1,
            TargetFaction = Faction.Enemy
        });

        QuestSystem.ActivateById(world.Entities, "q1");
        QuestSystem.ActivateById(world.Entities, "q1");

        Assert.Equal(QuestState.Active, world.Entities.Get<QuestComponent>(quest).State);
    }

    private static Entity CreatePlayer(GameplayWorld world)
    {
        return world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new FactionComponent { Value = Faction.Player },
            new ExperienceComponent
            {
                Level = 1,
                CurrentXp = 0f,
                XpToNextLevel = 100f,
                PendingXp = 0f
            });
    }
}
