using System.Text.Json;
using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Quests;

public static class DialogueJsonLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static IReadOnlyList<DialogueDefinition> Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var dtos = JsonSerializer.Deserialize<List<DialogueDto>>(json, SerializerOptions)
            ?? throw new JsonException("Dialogue JSON must contain an array.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<DialogueDefinition>(dtos.Count);
        foreach (var dto in dtos)
        {
            var def = dto.ToDefinition();
            if (!seen.Add(def.DialogueId))
            {
                throw new InvalidDataException($"Dialogue '{def.DialogueId}' is duplicated.");
            }
            result.Add(def);
        }

        return result;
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
            if (string.IsNullOrWhiteSpace(DialogueId))
                throw new InvalidDataException("Dialogue id must not be empty.");
            if (string.IsNullOrWhiteSpace(Speaker))
                throw new InvalidDataException($"Dialogue '{DialogueId}' must have a speaker.");
            if (Lines is null || Lines.Count == 0 || Lines.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Dialogue '{DialogueId}' must contain at least one non-empty line.");

            return new DialogueDefinition(
                DialogueId.Trim(),
                Speaker.Trim(),
                Lines.Select(line => line.Trim()).ToArray(),
                GrantsQuestId?.Trim() ?? string.Empty,
                TurnInQuestId?.Trim() ?? string.Empty,
                RequiredBloodlineId?.Trim().ToLowerInvariant() ?? string.Empty,
                ParseGender(RequiredGender, DialogueId));
        }

        private static CharacterGender? ParseGender(string? raw, string dialogueId)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var value = raw.Trim();
            if (string.Equals(value, nameof(CharacterGender.Male), StringComparison.OrdinalIgnoreCase))
            {
                return CharacterGender.Male;
            }

            if (string.Equals(value, nameof(CharacterGender.Female), StringComparison.OrdinalIgnoreCase))
            {
                return CharacterGender.Female;
            }

            throw new InvalidDataException($"Dialogue '{dialogueId}' has unknown required gender '{value}'.");
        }
    }
}
