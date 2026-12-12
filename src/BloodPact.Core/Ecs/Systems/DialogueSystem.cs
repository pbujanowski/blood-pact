using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Quests;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class DialogueSystem
{
    private const string RumorsFearLine =
        "They avert their eyes. \"Something walks in you. Keep your distance, stranger.\"";
    private const string HuntedFearLine =
        "They recoil behind a silver charm. \"A hunter! There is a hunter among us!\"";
    private const string FearDialogueId = "suspicion_fear";

    private readonly IReadOnlyDictionary<string, DialogueDefinition> _dialogues;
    private readonly QueryDescription _npcQuery =
        new QueryDescription().WithAll<PositionComponent, NpcDialogueComponent>();

    public DialogueSystem(IReadOnlyList<DialogueDefinition> dialogues)
    {
        ArgumentNullException.ThrowIfNull(dialogues);
        var dict = new Dictionary<string, DialogueDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in dialogues)
        {
            if (string.IsNullOrWhiteSpace(d.DialogueId) || d.Lines.Count == 0)
            {
                throw new InvalidDataException("Dialogue definitions must have id and lines.");
            }
            dict[d.DialogueId] = d;
        }
        _dialogues = dict;
    }

    public bool Update(ArchWorld world, Entity player)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.IsAlive(player) || !world.Has<DialogueSessionComponent>(player) || !world.Has<PositionComponent>(player))
        {
            return false;
        }

        ref var session = ref world.Get<DialogueSessionComponent>(player);

        if (session.CloseRequested)
        {
            session = default;
            return false;
        }

        if (session.IsActive)
        {
            if (!session.AdvanceRequested)
            {
                return true;
            }

            session.AdvanceRequested = false;
            session.LineIndex++;
            if (session.LineIndex >= session.LineCount)
            {
                var grant = session.GrantsQuestId;
                var turnIn = session.TurnInQuestId;
                session = default;
                if (!string.IsNullOrWhiteSpace(turnIn))
                {
                    QuestSystem.TryTurnInById(world, turnIn);
                }
                if (!string.IsNullOrWhiteSpace(grant))
                {
                    QuestSystem.ActivateById(world, grant);
                }
                return false;
            }

            if (!string.IsNullOrWhiteSpace(session.DialogueId) &&
                _dialogues.TryGetValue(session.DialogueId, out var dialogue) &&
                session.LineIndex >= 0 && session.LineIndex < dialogue.Lines.Count)
            {
                session.Line = dialogue.Lines[session.LineIndex];
            }

            return true;
        }

        if (!session.AdvanceRequested)
        {
            return false;
        }

        session.AdvanceRequested = false;
        TryStartDialogue(world, player, ref session);
        return world.Get<DialogueSessionComponent>(player).IsActive;
    }

    private void TryStartDialogue(ArchWorld world, Entity player, ref DialogueSessionComponent session)
    {
        var playerPos = world.Get<PositionComponent>(player).Value;
        Entity best = Entity.Null;
        var bestDist = double.PositiveInfinity;
        NpcDialogueComponent bestNpc = default;

        world.Query(in _npcQuery, (Entity entity, ref PositionComponent pos, ref NpcDialogueComponent npc) =>
        {
            if (string.IsNullOrWhiteSpace(npc.DialogueId) || npc.InteractRadius <= 0f)
            {
                return;
            }
            var dx = (double)pos.Value.X - playerPos.X;
            var dy = (double)pos.Value.Y - playerPos.Y;
            var dist = dx * dx + dy * dy;
            var radius = (double)npc.InteractRadius;
            if (dist <= radius * radius && dist < bestDist)
            {
                bestDist = dist;
                best = entity;
                bestNpc = npc;
            }
        });

        if (best == Entity.Null || string.IsNullOrWhiteSpace(bestNpc.DialogueId) ||
            !_dialogues.TryGetValue(bestNpc.DialogueId, out var dialogue))
        {
            return;
        }

        session.IsActive = true;
        session.DialogueId = dialogue.DialogueId;
        session.Speaker = dialogue.Speaker;
        session.Line = dialogue.Lines[0];
        session.LineIndex = 0;
        session.LineCount = dialogue.Lines.Count;
        session.GrantsQuestId = string.IsNullOrWhiteSpace(bestNpc.GrantsQuestId) ? dialogue.GrantsQuestId : bestNpc.GrantsQuestId;
        session.TurnInQuestId = dialogue.TurnInQuestId;
        session.AdvanceRequested = false;
        session.CloseRequested = false;

        var alertTier = world.Has<SuspicionComponent>(player)
            ? world.Get<SuspicionComponent>(player).AlertTier
            : 0;
        var isOptionalChatter = string.IsNullOrWhiteSpace(session.GrantsQuestId) &&
                                string.IsNullOrWhiteSpace(session.TurnInQuestId);
        if (alertTier >= 1 && isOptionalChatter)
        {
            session.DialogueId = FearDialogueId;
            session.Line = alertTier >= 2 ? HuntedFearLine : RumorsFearLine;
            session.LineCount = 1;
            session.GrantsQuestId = string.Empty;
            session.TurnInQuestId = string.Empty;
        }
    }
}
