using System.Numerics;
using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Quests;

public sealed record QuestDefinition(
    string QuestId,
    string Title,
    string Description,
    QuestObjectiveType ObjectiveType,
    int RequiredCount,
    Vector2 TargetPosition,
    float TargetRadius,
    Faction TargetFaction,
    string TargetId,
    float RewardXp,
    string PrerequisiteQuestId = "",
    bool AutoActivate = false);
