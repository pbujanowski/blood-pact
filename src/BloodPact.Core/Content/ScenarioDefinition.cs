using System.Numerics;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Quests;

namespace BloodPact.Core.Content;

public sealed record ScenarioDefinition(
    string Name,
    Vector2 PlayerSpawn,
    MoonPhase MoonPhase,
    float MoonPhaseDurationSeconds,
    float MoonElapsedInPhaseSeconds,
    IReadOnlyList<ObstacleDefinition> Obstacles,
    IReadOnlyList<EnemySpawnDefinition> Enemies,
    IReadOnlyList<NpcSpawnDefinition> Npcs,
    IReadOnlyList<PickupDefinition> Pickups,
    IReadOnlyList<PropDefinition> Props,
    IReadOnlyList<QuestDefinition> Quests,
    IReadOnlyList<DialogueDefinition> Dialogues,
    WorldMapDefinition? World = null);

public sealed record ObstacleDefinition(
    Vector2 Position,
    Vector2 HalfExtents);

public sealed record EnemySpawnDefinition(
    string Id,
    string Archetype,
    Faction Faction,
    Vector2 Position,
    Vector2 PatrolOffset,
    float MaxHealth,
    float MeleeDamage,
    float MeleeRange,
    float MeleeHalfAngleRadians,
    float MeleeCooldownSeconds,
    float MeleeWindupSeconds,
    float MeleeActiveSeconds,
    float MeleeRecoverySeconds,
    float StaggerHealthThresholdFraction,
    float StaggerDurationSeconds,
    float XpReward,
    float PatrolSpeed,
    float ChaseSpeed,
    float AggroRange,
    float LeashRange,
    float AttackRange);

public sealed record NpcSpawnDefinition(
    string Id,
    string Name,
    string DialogueId,
    string GrantsQuestId,
    Vector2 Position,
    float InteractRadius);

public sealed record PickupDefinition(
    string Id,
    string ItemId,
    Vector2 Position);

public sealed record PropDefinition(
    string Id,
    string Kind,
    Vector2 Position,
    Vector2 HalfExtents,
    bool BlocksMovement);
