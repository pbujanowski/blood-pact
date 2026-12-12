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

    [Theory]
    [InlineData(0, CharacterGender.Female, "lyra_noble_lady")]
    [InlineData(0, CharacterGender.Male, "lyra_noble_lord")]
    [InlineData(2, CharacterGender.Female, "lyra_feral")]
    [InlineData(1, CharacterGender.Female, "lyra_side")]
    public void Update_WhenIdentityMatchesConditionalNode_PrefersMostSpecificVariant(
        int bloodlineIndex,
        CharacterGender gender,
        string expectedDialogueId)
    {
        using var world = new GameplayWorld();
        var player = CreateIdentityPlayer(world, bloodlineIndex, gender);
        world.Entities.Create(
            new PositionComponent { Value = new Vector2(1f, 0f) },
            new NpcDialogueComponent
            {
                DialogueId = "lyra_side",
                Name = "Sister Lyra",
                InteractRadius = 2f,
                GrantsQuestId = "last_rites"
            });

        var system = new DialogueSystem(DialogueJsonLoader.Deserialize(ConditionalDialogueJson));

        ref var session = ref world.Entities.Get<DialogueSessionComponent>(player);
        session.AdvanceRequested = true;
        system.Update(world.Entities, player);

        session = world.Entities.Get<DialogueSessionComponent>(player);
        Assert.True(session.IsActive);
        Assert.Equal(expectedDialogueId, session.DialogueId);
    }

    [Fact]
    public void Update_WhenConditionalNodeRequiresOtherBloodline_FallsBackToGenericNode()
    {
        using var world = new GameplayWorld();
        var player = CreateIdentityPlayer(world, bloodlineIndex: 1, CharacterGender.Male);
        world.Entities.Create(
            new PositionComponent { Value = new Vector2(1f, 0f) },
            new NpcDialogueComponent
            {
                DialogueId = "lyra_side",
                Name = "Sister Lyra",
                InteractRadius = 2f,
                GrantsQuestId = "last_rites"
            });

        var genderOnly = DialogueJsonLoader.Deserialize(ConditionalDialogueJson)
            .Where(d => d.RequiredBloodlineId.Length == 0)
            .ToArray();
        var system = new DialogueSystem(genderOnly);

        ref var session = ref world.Entities.Get<DialogueSessionComponent>(player);
        session.AdvanceRequested = true;
        system.Update(world.Entities, player);

        session = world.Entities.Get<DialogueSessionComponent>(player);
        Assert.Equal("lyra_side", session.DialogueId);
        Assert.Equal("I should run from you.", session.Line);
    }

    private static Arch.Core.Entity CreateIdentityPlayer(
        GameplayWorld world,
        int bloodlineIndex,
        CharacterGender gender)
    {
        return world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new FactionComponent { Value = Faction.Player },
            new CharacterIdentityComponent
            {
                Name = "Fledgling",
                BloodlineIndex = bloodlineIndex,
                FlawIndex = -1,
                Gender = gender
            },
            new DialogueSessionComponent());
    }

    private const string ConditionalDialogueJson = """
        [
          {
            "dialogueId": "lyra_side",
            "speaker": "Sister Lyra",
            "lines": ["I should run from you."],
            "grantsQuestId": "last_rites"
          },
          {
            "dialogueId": "lyra_noble_lady",
            "speaker": "Sister Lyra",
            "lines": ["A noble lady, out here in the ash."],
            "grantsQuestId": "last_rites",
            "requiredBloodlineId": "aristocrat",
            "requiredGender": "Female"
          },
          {
            "dialogueId": "lyra_noble_lord",
            "speaker": "Sister Lyra",
            "lines": ["A noble lord. You wear your hunger like a signet ring."],
            "grantsQuestId": "last_rites",
            "requiredBloodlineId": "aristocrat",
            "requiredGender": "Male"
          },
          {
            "dialogueId": "lyra_feral",
            "speaker": "Sister Lyra",
            "lines": ["Stay back, predator."],
            "grantsQuestId": "last_rites",
            "requiredBloodlineId": "feral"
          },
          {
            "dialogueId": "lyra_noble_lady_turnin",
            "speaker": "Sister Lyra",
            "lines": ["Different quest slot."],
            "grantsQuestId": "other_quest",
            "requiredBloodlineId": "aristocrat"
          }
        ]
        """;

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
