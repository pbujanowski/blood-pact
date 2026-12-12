using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Quests;
using BloodPact.Core.World;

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
        public List<PropDto>? Props { get; set; }
        public List<RoofZoneDto>? BuildingRoofZones { get; set; }
        public List<QuestDto>? Quests { get; set; }
        public List<DialogueDto>? Dialogues { get; set; }
        public WorldDto? World { get; set; }
        public string? WorldFilePath { get; set; }

        public ScenarioDefinition ToDefinition()
        {
            var name = string.IsNullOrWhiteSpace(Name) ? "Unnamed Scenario" : Name.Trim();
            var spawn = (PlayerSpawn ?? new PointDto { X = 16f, Y = 16f }).ToVector("Player spawn");
            var moon = (Moon ?? new MoonDto()).ToMoon();

            var obstacles = (Obstacles ?? []).Select(o => o.ToDefinition()).ToList();
            var enemies = (Enemies ?? []).Select(e => e.ToDefinition()).ToList();
            var npcs = (Npcs ?? []).Select(n => n.ToDefinition()).ToList();
            var pickups = (Pickups ?? []).Select(p => p.ToDefinition()).ToList();
            var props = (Props ?? []).Select(p => p.ToDefinition()).ToList();
            var buildingRoofZones = (BuildingRoofZones ?? []).Select(z => z.ToDefinition()).ToList();
            var quests = (Quests ?? []).Select(q => q.ToDefinition()).ToList();
            var dialogues = (Dialogues ?? []).Select(d => d.ToDefinition()).ToList();
            var world = World?.ToDefinition();
            var worldFilePath = string.IsNullOrWhiteSpace(WorldFilePath) ? null : WorldFilePath.Trim();

            EnsureUnique(enemies.Select(e => e.Id), "enemy");
            EnsureUnique(npcs.Select(n => n.Id), "npc");
            EnsureUnique(pickups.Select(p => p.Id), "pickup");
            EnsureUnique(props.Select(p => p.Id), "prop");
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

            if (world is not null)
            {
                var bounds = world.GetWorldBounds();
                if (spawn.X < bounds.MinX || spawn.Y < bounds.MinY || spawn.X >= bounds.MaxX || spawn.Y >= bounds.MaxY)
                {
                    throw new InvalidDataException("Player spawn must be inside world bounds.");
                }

                EnsureInsideWorld(enemies.Select(e => (e.Position, $"Enemy '{e.Id}'")), bounds);
                EnsureInsideWorld(npcs.Select(n => (n.Position, $"NPC '{n.Id}'")), bounds);
                EnsureInsideWorld(pickups.Select(p => (p.Position, $"Pickup '{p.Id}'")), bounds);
                EnsureInsideWorld(props.Select(p => (p.Position, $"Prop '{p.Id}'")), bounds);
                EnsureWalkable(world, spawn, "Player spawn");
                EnsureWalkable(world, npcs.Select(n => (n.Position, $"NPC '{n.Id}'")));
                EnsureWalkable(world, pickups.Select(p => (p.Position, $"Pickup '{p.Id}'")));
                EnsureWalkable(world, enemies.Select(e => (e.Position, $"Enemy '{e.Id}'")));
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
                props,
                quests,
                dialogues,
                world,
                buildingRoofZones,
                worldFilePath);
        }

        private static void EnsureInsideWorld(
            IEnumerable<(Vector2 Position, string Label)> placements,
            (float MinX, float MinY, float MaxX, float MaxY) bounds)
        {
            foreach (var (position, label) in placements)
            {
                if (position.X < bounds.MinX || position.Y < bounds.MinY ||
                    position.X >= bounds.MaxX || position.Y >= bounds.MaxY)
                {
                    throw new InvalidDataException($"{label} must be inside world bounds.");
                }
            }
        }

        private static void EnsureWalkable(
            WorldTileMap world,
            IEnumerable<(Vector2 Position, string Label)> placements)
        {
            foreach (var (position, label) in placements)
            {
                var tileX = (int)MathF.Floor(position.X);
                var tileY = (int)MathF.Floor(position.Y);
                if (world.TryGetTile(tileX, tileY, out var tileId) && BloodPact.Core.World.TileCatalog.IsBlocked(tileId))
                {
                    throw new InvalidDataException($"{label} cannot be placed on a blocked tile.");
                }
            }
        }

        private static void EnsureWalkable(WorldTileMap world, Vector2 position, string label)
        {
            EnsureWalkable(world, [(position, label)]);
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
        public string? Gender { get; set; }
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
                StaggerHealthThresholdFraction, StaggerDurationSeconds, XpReward, PatrolSpeed, ChaseSpeed, AggroRange, LeashRange, AttackRange,
                ResolveGender(Gender, Id));
        }
    }

    private sealed class NpcDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? DialogueId { get; set; }
        public string? GrantsQuestId { get; set; }
        public string? Gender { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float InteractRadius { get; set; } = 2f;

        public NpcSpawnDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new InvalidDataException("NPC id must not be empty.");
            if (string.IsNullOrWhiteSpace(Name)) throw new InvalidDataException($"NPC '{Id}' name must not be empty.");
            if (string.IsNullOrWhiteSpace(DialogueId)) throw new InvalidDataException($"NPC '{Id}' dialogue id must not be empty.");
            if (!Finite(X) || !Finite(Y) || !Positive(InteractRadius)) throw new InvalidDataException($"NPC '{Id}' has invalid position/radius.");
            return new NpcSpawnDefinition(Id.Trim(), Name.Trim(), DialogueId.Trim(), GrantsQuestId?.Trim() ?? string.Empty, new Vector2(X, Y), InteractRadius,
                ResolveGender(Gender, Id));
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
        public string? RequiredBloodlineId { get; set; }
        public string? RequiredGender { get; set; }

        public DialogueDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(DialogueId)) throw new InvalidDataException("Dialogue id must not be empty.");
            if (string.IsNullOrWhiteSpace(Speaker)) throw new InvalidDataException($"Dialogue '{DialogueId}' must have a speaker.");
            if (Lines is null || Lines.Count == 0 || Lines.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Dialogue '{DialogueId}' must contain at least one non-empty line.");
            if (!string.IsNullOrWhiteSpace(RequiredGender) &&
                !string.Equals(RequiredGender.Trim(), nameof(CharacterGender.Male), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(RequiredGender.Trim(), nameof(CharacterGender.Female), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Dialogue '{DialogueId}' has unknown required gender '{RequiredGender}'.");

            var gender = string.IsNullOrWhiteSpace(RequiredGender)
                ? (CharacterGender?)null
                : string.Equals(RequiredGender.Trim(), nameof(CharacterGender.Male), StringComparison.OrdinalIgnoreCase)
                    ? CharacterGender.Male
                    : CharacterGender.Female;

            return new DialogueDefinition(DialogueId.Trim(), Speaker.Trim(), Lines.Select(line => line.Trim()).ToArray(),
                GrantsQuestId?.Trim() ?? string.Empty, TurnInQuestId?.Trim() ?? string.Empty,
                RequiredBloodlineId?.Trim().ToLowerInvariant() ?? string.Empty, gender);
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

    private sealed class WorldDto
    {
        public string? Name { get; set; }
        public int ChunkWidth { get; set; } = BloodPact.Core.World.ChunkData.Width;
        public int ChunkHeight { get; set; } = BloodPact.Core.World.ChunkData.Height;
        public List<WorldChunkDto>? Chunks { get; set; }

        public WorldTileMap ToDefinition()
        {
            if (ChunkWidth != BloodPact.Core.World.ChunkData.Width || ChunkHeight != BloodPact.Core.World.ChunkData.Height)
                throw new InvalidDataException($"Only {BloodPact.Core.World.ChunkData.Width}x{BloodPact.Core.World.ChunkData.Height} chunks are supported.");
            var chunks = (Chunks ?? []).Select(c => c.ToDefinition(ChunkWidth, ChunkHeight)).ToList();
            if (chunks.Count == 0)
                throw new InvalidDataException("World map must contain at least one chunk.");
            var seen = new HashSet<(int X, int Y)>();
            foreach (var chunk in chunks)
            {
                if (!seen.Add((chunk.X, chunk.Y)))
                    throw new InvalidDataException($"Duplicate world chunk ({chunk.X},{chunk.Y}).");
            }
            return new WorldTileMap(string.IsNullOrWhiteSpace(Name) ? "Unnamed World" : Name.Trim(), ChunkWidth, ChunkHeight, chunks);
        }
    }

    private sealed class WorldChunkDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int[]? TileIds { get; set; }

        public BloodPact.Core.World.ChunkData ToDefinition(int width, int height)
        {
            var expected = width * height;
            if (TileIds is null || TileIds.Length != expected)
                throw new InvalidDataException($"Chunk ({X},{Y}) must contain exactly {expected} tile IDs.");
            for (var i = 0; i < TileIds.Length; i++)
            {
                if (!BloodPact.Core.World.TileCatalog.IsDefined(TileIds[i]))
                    throw new InvalidDataException($"Chunk ({X},{Y}) contains invalid tile ID {TileIds[i]}.");
            }
            return new BloodPact.Core.World.ChunkData(X, Y, TileIds.ToArray());
        }
    }

    private sealed class RoofZoneDto
    {
        public int BuildingId { get; set; }
        public float MinX { get; set; }
        public float MinY { get; set; }
        public float MaxX { get; set; }
        public float MaxY { get; set; }
        public float RevealMargin { get; set; } = 1.25f;

        public BuildingRoofZoneDefinition ToDefinition()
        {
            if (!Finite(MinX) || !Finite(MinY) || !Finite(MaxX) || !Finite(MaxY) || !Finite(RevealMargin) || RevealMargin < 0f)
                throw new InvalidDataException($"Roof zone {BuildingId} has invalid bounds or margin.");
            if (MinX == MaxX || MinY == MaxY)
                throw new InvalidDataException($"Roof zone {BuildingId} must have a non-zero footprint.");
            return new BuildingRoofZoneDefinition(BuildingId, new Vector2(MinX, MinY), new Vector2(MaxX, MaxY), RevealMargin);
        }
    }

    private sealed class PropDto
    {
        public string? Id { get; set; }
        public string? Kind { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float HalfWidth { get; set; } = 0.5f;
        public float HalfHeight { get; set; } = 0.5f;
        public bool BlocksMovement { get; set; } = true;

        public PropDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new InvalidDataException("Prop id must not be empty.");
            if (!Finite(X) || !Finite(Y) || !Finite(HalfWidth) || !Finite(HalfHeight) || HalfWidth <= 0f || HalfHeight <= 0f)
                throw new InvalidDataException($"Prop '{Id}' has invalid position/size.");
            return new PropDefinition(Id.Trim(), (Kind ?? "prop").Trim(), new Vector2(X, Y), new Vector2(HalfWidth, HalfHeight), BlocksMovement);
        }
    }

    private static bool Finite(float value) => float.IsFinite(value);
    private static bool Positive(float value) => float.IsFinite(value) && value > 0f;

    /// <summary>Parses an optional gender string, falling back to a deterministic id-based choice.</summary>
    private static CharacterGender ResolveGender(string? raw, string id)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var value = raw.Trim();
            if (string.Equals(value, nameof(CharacterGender.Male), StringComparison.OrdinalIgnoreCase))
                return CharacterGender.Male;
            if (string.Equals(value, nameof(CharacterGender.Female), StringComparison.OrdinalIgnoreCase))
                return CharacterGender.Female;
            throw new InvalidDataException($"Spawn '{id}' has unknown gender '{value}'.");
        }

        // FNV-1a keeps the fallback stable across runs and platforms.
        var hash = 2166136261u;
        foreach (var character in id)
        {
            hash ^= character;
            hash *= 16777619u;
        }

        return (hash & 1u) == 0u ? CharacterGender.Male : CharacterGender.Female;
    }
}
