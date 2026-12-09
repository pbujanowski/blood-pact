using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Quests;

public static class QuestJsonLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static IReadOnlyList<QuestDefinition> Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var dtos = JsonSerializer.Deserialize<List<QuestDefinitionDto>>(json, SerializerOptions)
            ?? throw new JsonException("Quest JSON must contain an array.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<QuestDefinition>(dtos.Count);
        foreach (var dto in dtos)
        {
            var definition = dto.ToDefinition();
            if (!seen.Add(definition.QuestId))
            {
                throw new InvalidDataException($"Quest '{definition.QuestId}' is duplicated.");
            }
            result.Add(definition);
        }

        return result;
    }

    private sealed class QuestDefinitionDto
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
            if (string.IsNullOrWhiteSpace(QuestId))
                throw new InvalidDataException("Quest id must not be empty.");
            if (string.IsNullOrWhiteSpace(Title))
                throw new InvalidDataException($"Quest '{QuestId}' must have a title.");
            if (!Enum.IsDefined(ObjectiveType))
                throw new InvalidDataException($"Quest '{QuestId}' has invalid objective type.");
            if (RequiredCount <= 0)
                throw new InvalidDataException($"Quest '{QuestId}' required count must be positive.");
            if (!float.IsFinite(TargetX) || !float.IsFinite(TargetY) || !float.IsFinite(TargetRadius) || TargetRadius < 0f)
                throw new InvalidDataException($"Quest '{QuestId}' target area must be finite.");
            if (!Enum.IsDefined(TargetFaction))
                throw new InvalidDataException($"Quest '{QuestId}' target faction is invalid.");
            if (!float.IsFinite(RewardXp) || RewardXp < 0f)
                throw new InvalidDataException($"Quest '{QuestId}' reward XP must be finite and non-negative.");
            if (ObjectiveType == QuestObjectiveType.Explore && TargetRadius <= 0f)
                throw new InvalidDataException($"Quest '{QuestId}' explore objective requires a positive radius.");
            if (ObjectiveType == QuestObjectiveType.Fetch && string.IsNullOrWhiteSpace(TargetId))
                throw new InvalidDataException($"Quest '{QuestId}' fetch objective requires a target id.");

            return new QuestDefinition(
                QuestId.Trim(),
                Title.Trim(),
                Description?.Trim() ?? string.Empty,
                ObjectiveType,
                RequiredCount,
                new Vector2(TargetX, TargetY),
                TargetRadius,
                TargetFaction,
                TargetId?.Trim() ?? string.Empty,
                RewardXp,
                PrerequisiteQuestId?.Trim() ?? string.Empty,
                AutoActivate);
        }
    }
}
