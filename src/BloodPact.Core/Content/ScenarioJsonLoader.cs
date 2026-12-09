using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Quests;

namespace BloodPact.Core.Content;

public static class ScenarioJsonLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static ScenarioDefinition Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var dto = JsonSerializer.Deserialize<ScenarioDto>(json, SerializerOptions)
            ?? throw new JsonException("Scenario JSON must contain an object.");
        return dto.ToDefinition();
    }

    private sealed class ScenarioDto
    {
        public string? Name { get; set; }
        public PointDto? PlayerSpawn { get; set; }
        public MoonDto? Moon { get; set; }
        public List<ObstacleDto>? Obstacles { get; set; }
        public List<EnemyDto>? Enemies { get; set; }
        public List<NpcDto>? Npcs { get; set; }
        public List<PickupDto>? Pickups { get; set; }
        public List<QuestDto>? Quests { get; set; }
        public List<DialogueDto>? Dialogues { get; set; }

        public ScenarioDefinition ToDefinition()
        {
            var name = string.IsNullOrWhiteSpace(Name) ? "Unnamed Scenario" : Name.Trim();
            var spawn = (PlayerSpawn ?? new PointDto { X = 16f, Y = 16f }).ToVector("Player spawn");
            var moon = (Moon ?? new MoonDto()).ToMoon();

            var obstacles = (Obstacles ?? []).Select(o => o.ToDefinition()).ToList();
            var enemies = (Enemies ?? []).Select(e => e.ToDefinition()).ToList();
            var npcs = (Npcs ?? []).Select(n => n.ToDefinition()).ToList();
            var pickups = (Pickups ?? []).Select(p => p.ToDefinition()).ToList();
            var quests = (Quests ?? []).Select(q => q.ToDefinition()).ToList();
            var dialogues = (Dialogues ?? []).Select(d => d.ToDefinition()).ToList();

            EnsureUnique(enemies.Select(e => e.Id), "enemy");
            EnsureUnique(npcs.Select(n => n.Id), "npc");
            EnsureUnique(pickups.Select(p => p.Id), "pickup");
            EnsureUnique(quests.Select(q => q.QuestId), "quest");
            EnsureUnique(dialogues.Select(d => d.DialogueId), "dialogue");

            var questIds = new HashSet<string>(quests.Select(q => q.QuestId), StringComparer.OrdinalIgnoreCase);
            var dialogueIds = new HashSet<string>(dialogues.Select(d => d.DialogueId), StringComparer.OrdinalIgnoreCase);

            foreach (var quest in quests)
            {
                if (!string.IsNullOrWhiteSpace(quest.PrerequisiteQuestId) && !questIds.Contains(quest.PrerequisiteQuestId))
                    throw new InvalidDataException($"Quest '{quest.QuestId}' references missing prerequisite quest '{quest.PrerequisiteQuestId}'.");
            }

            foreach (var npc in npcs)
            {
                if (!dialogueIds.Contains(npc.DialogueId))
                    throw new InvalidDataException($"NPC '{npc.Id}' references missing dialogue '{npc.DialogueId}'.");
                if (!string.IsNullOrWhiteSpace(npc.GrantsQuestId) && !questIds.Contains(npc.GrantsQuestId))
                    throw new InvalidDataException($"NPC '{npc.Id}' references missing quest '{npc.GrantsQuestId}'.");
            }

            foreach (var dialogue in dialogues)
            {
                if (!string.IsNullOrWhiteSpace(dialogue.GrantsQuestId) && !questIds.Contains(dialogue.GrantsQuestId))
                    throw new InvalidDataException($"Dialogue '{dialogue.DialogueId}' references missing quest '{dialogue.GrantsQuestId}'.");
                if (!string.IsNullOrWhiteSpace(dialogue.TurnInQuestId) && !questIds.Contains(dialogue.TurnInQuestId))
                    throw new InvalidDataException($"Dialogue '{dialogue.DialogueId}' references missing turn-in quest '{dialogue.TurnInQuestId}'.");
            }

            return new ScenarioDefinition(
                name,
                spawn,
                moon.Phase,
                moon.PhaseDurationSeconds,
                moon.ElapsedInPhaseSeconds,
                obstacles,
                enemies,
                npcs,
                pickups,
                quests,
                dialogues);
        }

        private static void EnsureUnique(IEnumerable<string> ids, string kind)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in ids)
            {
                if (!seen.Add(id))
                {
                    throw new InvalidDataException($"Duplicate {kind} id '{id}'.");
                }
            }
        }
    }

    private sealed class MoonDto
    {
        public MoonPhase Phase { get; set; } = MoonPhase.Waxing;
        public float PhaseDurationSeconds { get; set; } = 30f;
        public float ElapsedInPhaseSeconds { get; set; }

        public (MoonPhase Phase, float PhaseDurationSeconds, float ElapsedInPhaseSeconds) ToMoon()
        {
            if (!Enum.IsDefined(Phase))
                throw new InvalidDataException("Moon phase is invalid.");
            if (!float.IsFinite(PhaseDurationSeconds) || PhaseDurationSeconds <= 0f)
                throw new InvalidDataException("Moon phase duration must be positive.");
            if (!float.IsFinite(ElapsedInPhaseSeconds) || ElapsedInPhaseSeconds < 0f || ElapsedInPhaseSeconds >= PhaseDurationSeconds)
                throw new InvalidDataException("Moon phase elapsed time must be within phase duration.");
            return (Phase, PhaseDurationSeconds, ElapsedInPhaseSeconds);
        }
    }

    private sealed class PointDto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public Vector2 ToVector(string label)
        {
            if (!float.IsFinite(X) || !float.IsFinite(Y))
                throw new InvalidDataException($"{label} must be finite.");
            return new Vector2(X, Y);
        }
    }

    private sealed class ObstacleDto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float HalfWidth { get; set; } = 0.5f;
        public float HalfHeight { get; set; } = 0.5f;

        public ObstacleDefinition ToDefinition()
        {
            if (!float.IsFinite(X) || !float.IsFinite(Y) || !float.IsFinite(HalfWidth) || !float.IsFinite(HalfHeight) || HalfWidth <= 0f || HalfHeight <= 0f)
                throw new InvalidDataException("Obstacle position/size must be finite and positive.");
            return new ObstacleDefinition(new Vector2(X, Y), new Vector2(HalfWidth, HalfHeight));
        }
    }

    private sealed class EnemyDto
    {
        public string? Id { get; set; }
        public string? Archetype { get; set; }
        public Faction Faction { get; set; } = Faction.Enemy;
        public float X { get; set; }
        public float Y { get; set; }
        public float PatrolOffsetX { get; set; }
        public float PatrolOffsetY { get; set; }
        public float MaxHealth { get; set; } = 100f;
        public float MeleeDamage { get; set; } = 10f;
        public float MeleeRange { get; set; } = 1.6f;
        public float MeleeHalfAngleRadians { get; set; } = 1.0471976f;
        public float MeleeCooldownSeconds { get; set; } = 1.2f;
        public float MeleeWindupSeconds { get; set; } = 0.25f;
        public float MeleeActiveSeconds { get; set; } = 0.12f;
        public float MeleeRecoverySeconds { get; set; } = 0.25f;
        public float StaggerHealthThresholdFraction { get; set; } = 0.2f;
        public float StaggerDurationSeconds { get; set; } = 5f;
        public float XpReward { get; set; } = 60f;
        public float PatrolSpeed { get; set; } = 1.6f;
        public float ChaseSpeed { get; set; } = 3.1f;
        public float AggroRange { get; set; } = 6f;
        public float LeashRange { get; set; } = 9f;
        public float AttackRange { get; set; } = 1.3f;

        public EnemySpawnDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new InvalidDataException("Enemy id must not be empty.");
            if (!Enum.IsDefined(Faction)) throw new InvalidDataException($"Enemy '{Id}' faction is invalid.");
            if (!Finite(X) || !Finite(Y) || !Finite(PatrolOffsetX) || !Finite(PatrolOffsetY)) throw new InvalidDataException($"Enemy '{Id}' position is invalid.");
            if (!Positive(MaxHealth) || MeleeDamage < 0f || !Finite(MeleeDamage) || !Positive(MeleeRange) || !Positive(MeleeHalfAngleRadians) ||
                MeleeCooldownSeconds < 0f || !Finite(MeleeCooldownSeconds) || MeleeWindupSeconds < 0f || !Finite(MeleeWindupSeconds) ||
                !Positive(MeleeActiveSeconds) || MeleeRecoverySeconds < 0f || !Finite(MeleeRecoverySeconds) ||
                !Finite(StaggerHealthThresholdFraction) || StaggerHealthThresholdFraction < 0f || StaggerHealthThresholdFraction > 1f ||
                StaggerDurationSeconds < 0f || !Finite(StaggerDurationSeconds) || XpReward < 0f || !Finite(XpReward) ||
                !Positive(PatrolSpeed) || !Positive(ChaseSpeed) || !Positive(AggroRange) || !Positive(LeashRange) || !Positive(AttackRange))
                throw new InvalidDataException($"Enemy '{Id}' has invalid numeric values.");

            return new EnemySpawnDefinition(
                Id.Trim(), (Archetype ?? "unknown").Trim(), Faction, new Vector2(X, Y), new Vector2(PatrolOffsetX, PatrolOffsetY),
                MaxHealth, MeleeDamage, MeleeRange, MeleeHalfAngleRadians, MeleeCooldownSeconds, MeleeWindupSeconds, MeleeActiveSeconds, MeleeRecoverySeconds,
                StaggerHealthThresholdFraction, StaggerDurationSeconds, XpReward, PatrolSpeed, ChaseSpeed, AggroRange, LeashRange, AttackRange);
        }
    }

    private sealed class NpcDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? DialogueId { get; set; }
        public string? GrantsQuestId { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float InteractRadius { get; set; } = 2f;

        public NpcSpawnDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new InvalidDataException("NPC id must not be empty.");
            if (string.IsNullOrWhiteSpace(Name)) throw new InvalidDataException($"NPC '{Id}' name must not be empty.");
            if (string.IsNullOrWhiteSpace(DialogueId)) throw new InvalidDataException($"NPC '{Id}' dialogue id must not be empty.");
            if (!Finite(X) || !Finite(Y) || !Positive(InteractRadius)) throw new InvalidDataException($"NPC '{Id}' has invalid position/radius.");
            return new NpcSpawnDefinition(Id.Trim(), Name.Trim(), DialogueId.Trim(), GrantsQuestId?.Trim() ?? string.Empty, new Vector2(X, Y), InteractRadius);
        }
    }

    private sealed class QuestDto
    {
        public string? QuestId { get; set; }
        public string? Title { get; set; }
        public string? Description { get; set; }
        public QuestObjectiveType ObjectiveType { get; set; }
        public int RequiredCount { get; set; }
        public float TargetX { get; set; }
        public float TargetY { get; set; }
        public float TargetRadius { get; set; }
        public Faction TargetFaction { get; set; }
        public string? TargetId { get; set; }
        public float RewardXp { get; set; }
        public string? PrerequisiteQuestId { get; set; }
        public bool AutoActivate { get; set; }

        public QuestDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(QuestId)) throw new InvalidDataException("Quest id must not be empty.");
            if (string.IsNullOrWhiteSpace(Title)) throw new InvalidDataException($"Quest '{QuestId}' must have a title.");
            if (!Enum.IsDefined(ObjectiveType)) throw new InvalidDataException($"Quest '{QuestId}' has invalid objective type.");
            if (RequiredCount <= 0) throw new InvalidDataException($"Quest '{QuestId}' required count must be positive.");
            if (!Finite(TargetX) || !Finite(TargetY) || !Finite(TargetRadius) || TargetRadius < 0f) throw new InvalidDataException($"Quest '{QuestId}' target area must be finite.");
            if (!Enum.IsDefined(TargetFaction)) throw new InvalidDataException($"Quest '{QuestId}' target faction is invalid.");
            if (!Finite(RewardXp) || RewardXp < 0f) throw new InvalidDataException($"Quest '{QuestId}' reward XP must be finite and non-negative.");
            if (ObjectiveType == QuestObjectiveType.Explore && TargetRadius <= 0f) throw new InvalidDataException($"Quest '{QuestId}' explore objective requires a positive radius.");
            if (ObjectiveType == QuestObjectiveType.Fetch && string.IsNullOrWhiteSpace(TargetId)) throw new InvalidDataException($"Quest '{QuestId}' fetch objective requires a target id.");

            return new QuestDefinition(QuestId.Trim(), Title.Trim(), Description?.Trim() ?? string.Empty, ObjectiveType, RequiredCount,
                new Vector2(TargetX, TargetY), TargetRadius, TargetFaction, TargetId?.Trim() ?? string.Empty, RewardXp,
                PrerequisiteQuestId?.Trim() ?? string.Empty, AutoActivate);
        }
    }

    private sealed class DialogueDto
    {
        public string? DialogueId { get; set; }
        public string? Speaker { get; set; }
        public List<string>? Lines { get; set; }
        public string? GrantsQuestId { get; set; }
        public string? TurnInQuestId { get; set; }

        public DialogueDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(DialogueId)) throw new InvalidDataException("Dialogue id must not be empty.");
            if (string.IsNullOrWhiteSpace(Speaker)) throw new InvalidDataException($"Dialogue '{DialogueId}' must have a speaker.");
            if (Lines is null || Lines.Count == 0 || Lines.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Dialogue '{DialogueId}' must contain at least one non-empty line.");
            return new DialogueDefinition(DialogueId.Trim(), Speaker.Trim(), Lines.Select(line => line.Trim()).ToArray(),
                GrantsQuestId?.Trim() ?? string.Empty, TurnInQuestId?.Trim() ?? string.Empty);
        }
    }

    private sealed class PickupDto
    {
        public string? Id { get; set; }
        public string? ItemId { get; set; }
        public float X { get; set; }
        public float Y { get; set; }

        public PickupDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new InvalidDataException("Pickup id must not be empty.");
            if (string.IsNullOrWhiteSpace(ItemId)) throw new InvalidDataException($"Pickup '{Id}' item id must not be empty.");
            if (!Finite(X) || !Finite(Y)) throw new InvalidDataException($"Pickup '{Id}' position must be finite.");
            return new PickupDefinition(Id.Trim(), ItemId.Trim(), new Vector2(X, Y));
        }
    }

    private static bool Finite(float value) => float.IsFinite(value);
    private static bool Positive(float value) => float.IsFinite(value) && value > 0f;
}
