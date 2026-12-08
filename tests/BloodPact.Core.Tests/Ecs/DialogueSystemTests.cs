using System.Numerics;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Quests;

namespace BloodPact.Core.Tests.Ecs;

public sealed class DialogueSystemTests
{
    [Fact]
    public void Update_WhenAdvanceRequestedNearNpc_StartsDialogueAndGrantsQuestOnLastLine()
    {
        using var world = new GameplayWorld();
        var player = world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new FactionComponent { Value = Faction.Player },
            new DialogueSessionComponent());
        world.Entities.Create(
            new PositionComponent { Value = new Vector2(1f, 0f) },
            new NpcDialogueComponent
            {
                DialogueId = "elder_intro",
                Name = "Elder",
                InteractRadius = 2f,
                GrantsQuestId = "q_kill"
            });
        var quest = world.Entities.Create(new QuestComponent
        {
            QuestId = "q_kill",
            Title = "Cull",
            ObjectiveType = QuestObjectiveType.Kill,
            State = QuestState.NotStarted,
            RequiredCount = 1,
            TargetFaction = Faction.Enemy
        });

        var dialogues = DialogueJsonLoader.Deserialize("""
            [
              {
                "dialogueId": "elder_intro",
                "speaker": "Elder",
                "lines": ["The night is hungry.", "Bring me peace."],
                "grantsQuestId": "q_kill"
              }
            ]
            """);
        var system = new DialogueSystem(dialogues);

        // start
        ref var session = ref world.Entities.Get<DialogueSessionComponent>(player);
        session.AdvanceRequested = true;
        system.Update(world.Entities, player);

        session = world.Entities.Get<DialogueSessionComponent>(player);
        Assert.True(session.IsActive);
        Assert.Equal("Elder", session.Speaker);
        Assert.Equal("The night is hungry.", session.Line);

        // advance to line 2
        session.AdvanceRequested = true;
        system.Update(world.Entities, player);
        session = world.Entities.Get<DialogueSessionComponent>(player);
        Assert.True(session.IsActive);
        Assert.Equal("Bring me peace.", session.Line);

        // finish -> grants quest
        session.AdvanceRequested = true;
        system.Update(world.Entities, player);
        session = world.Entities.Get<DialogueSessionComponent>(player);
        Assert.False(session.IsActive);
        Assert.Equal(QuestState.Active, world.Entities.Get<QuestComponent>(quest).State);
    }

    [Fact]
    public void DialogueJsonLoader_WhenDuplicateId_ThrowsInvalidDataException()
    {
        var json = """
            [
              {"dialogueId":"d1","speaker":"A","lines":["hi"]},
              {"dialogueId":"d1","speaker":"B","lines":["yo"]}
            ]
            """;

        Assert.Throws<InvalidDataException>(() => DialogueJsonLoader.Deserialize(json));
    }
}
