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
    WorldTileMap? World = null,
    IReadOnlyList<BuildingRoofZoneDefinition>? BuildingRoofZones = null,
    string? WorldFilePath = null);

public sealed record BuildingRoofZoneDefinition(
    int BuildingId,
    Vector2 Min,
    Vector2 Max,
    float RevealMargin = 1.25f);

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
    float AttackRange,
    CharacterGender Gender = CharacterGender.Male);

public sealed record NpcSpawnDefinition(
    string Id,
    string Name,
    string DialogueId,
    string GrantsQuestId,
    Vector2 Position,
    float InteractRadius,
    CharacterGender Gender = CharacterGender.Male);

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
