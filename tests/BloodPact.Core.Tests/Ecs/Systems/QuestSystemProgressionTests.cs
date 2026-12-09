using Arch.Core;
using ArchWorld = Arch.Core.World;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using System.Numerics;

namespace BloodPact.Core.Tests.Ecs.Systems;

public sealed class QuestSystemProgressionTests
{
    [Fact]
    public void Update_WhenPrerequisiteQuestCompleted_ActivatesDependentQuest()
    {
        using var world = ArchWorld.Create();
        var player = world.Create(new PositionComponent { Value = Vector2.Zero }, new FactionComponent { Value = Faction.Player });
        world.Create(new QuestComponent
        {
            QuestId = "q1",
            Title = "First",
            ObjectiveType = QuestObjectiveType.Kill,
            State = QuestState.Completed,
            RequiredCount = 1,
            CurrentCount = 1,
            RewardXp = 10,
            RewardGranted = true
        });
        world.Create(new QuestComponent
        {
            QuestId = "q2",
            Title = "Second",
            ObjectiveType = QuestObjectiveType.Explore,
            State = QuestState.NotStarted,
            RequiredCount = 1,
            TargetPosition = new Vector2(5, 5),
            TargetRadius = 1f,
            PrerequisiteQuestId = "q1"
        });

        var system = new QuestSystem();
        system.Update(world, player);

        QuestComponent? q2 = null;
        var query = new QueryDescription().WithAll<QuestComponent>();
        world.Query(in query, (Entity _, ref QuestComponent quest) =>
        {
            if (quest.QuestId == "q2") q2 = quest;
        });

        Assert.NotNull(q2);
        Assert.Equal(QuestState.Active, q2.Value.State);
    }

    [Fact]
    public void TryTurnInById_WhenQuestCompleted_MarksTurnedIn()
    {
        using var world = ArchWorld.Create();
        world.Create(new QuestComponent
        {
            QuestId = "q1",
            Title = "First",
            ObjectiveType = QuestObjectiveType.Kill,
            State = QuestState.Completed,
            RequiredCount = 1,
            CurrentCount = 1,
            RewardGranted = true
        });

        QuestSystem.TryTurnInById(world, "q1");

        QuestComponent quest = default;
        var query = new QueryDescription().WithAll<QuestComponent>();
        world.Query(in query, (Entity _, ref QuestComponent q) => quest = q);

        Assert.Equal(QuestState.TurnedIn, quest.State);
    }
}
