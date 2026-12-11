using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.CharacterCreation;

public static class CharacterCreatorConfigLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new RgbaHexColorConverter() }
    };

    public static CharacterCreatorConfig Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var dto = JsonSerializer.Deserialize<CharacterCreatorConfigDto>(json, SerializerOptions)
            ?? throw new JsonException("Character creator JSON must contain an object.");
        return dto.ToConfig();
    }

    public static CharacterCreatorConfig Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
            throw new FileNotFoundException("Character creator config file was not found.", path);
        return Deserialize(File.ReadAllText(path));
    }

    private sealed class CharacterCreatorConfigDto
    {
        public int BaseUnspentPoints { get; set; }
        public int MaxStartingAttribute { get; set; }
        public List<BloodlineDto>? Bloodlines { get; set; }
        public List<DarkFlawDto>? DarkFlaws { get; set; }
        public AppearanceOptionsDto? AppearanceOptions { get; set; }
        public List<string>? MaleNames { get; set; }
        public List<string>? FemaleNames { get; set; }
        public List<string>? RandomGothicNames { get; set; }

        public CharacterCreatorConfig ToConfig()
        {
            if (BaseUnspentPoints < 0)
                throw new InvalidDataException("BaseUnspentPoints must not be negative.");
            if (MaxStartingAttribute < 1)
                throw new InvalidDataException("MaxStartingAttribute must be at least 1.");

            var bloodlines = BuildBloodlines(Bloodlines);
            var flaws = BuildDarkFlaws(DarkFlaws);
            var appearance = (AppearanceOptions ?? throw new InvalidDataException("AppearanceOptions must be provided.")).ToOptions();
            var maleNames = TryBuildNames(MaleNames, "MaleNames");
            var femaleNames = TryBuildNames(FemaleNames, "FemaleNames");
            if (maleNames is null || femaleNames is null)
            {
                // Legacy configs only declare a combined list; reuse it for both genders.
                var legacy = BuildNames(RandomGothicNames);
                maleNames ??= legacy;
                femaleNames ??= legacy;
            }

            return new CharacterCreatorConfig(
                BaseUnspentPoints,
                MaxStartingAttribute,
                bloodlines,
                flaws,
                appearance,
                maleNames,
                femaleNames);
        }

        private static IReadOnlyList<BloodlineDefinition> BuildBloodlines(List<BloodlineDto>? source)
        {
            if (source is null || source.Count == 0)
                throw new InvalidDataException("At least one bloodline must be defined.");

            var result = new BloodlineDefinition[source.Count];
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < source.Count; i++)
            {
                var dto = source[i] ?? throw new InvalidDataException($"Bloodline at index {i} must not be null.");
                var id = RequireId(dto.Id, $"Bloodline at index {i}");
                if (!seen.Add(id))
                    throw new InvalidDataException($"Duplicate bloodline id '{id}'.");

                var nameKey = RequireKey(dto.NameKey, $"Bloodline '{id}' NameKey");
                var descriptionKey = RequireKey(dto.DescriptionKey, $"Bloodline '{id}' DescriptionKey");
                var branch = RequireBranch(dto.StartingPowerBranch, id);
                var startingPowerId = RequireId(dto.StartingPowerId, $"Bloodline '{id}' StartingPowerId");
                var passiveModifierId = RequireId(dto.PassiveModifierId, $"Bloodline '{id}' PassiveModifierId");
                var bonuses = dto.AttributeBonuses
                    ?? throw new InvalidDataException($"Bloodline '{id}' AttributeBonuses must be provided.");

                result[i] = new BloodlineDefinition(
                    i,
                    id,
                    nameKey,
                    descriptionKey,
                    branch,
                    startingPowerId,
                    new CharacterAttributeBonuses(
                        bonuses.Strength,
                        bonuses.Dexterity,
                        bonuses.Vitality,
                        bonuses.BloodPotency,
                        bonuses.Occultism),
                    passiveModifierId);
            }

            return result;
        }

        private static IReadOnlyList<DarkFlawDefinition> BuildDarkFlaws(List<DarkFlawDto>? source)
        {
            if (source is null || source.Count == 0)
                throw new InvalidDataException("At least one dark flaw must be defined.");

            var result = new DarkFlawDefinition[source.Count];
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < source.Count; i++)
            {
                var dto = source[i] ?? throw new InvalidDataException($"Dark flaw at index {i} must not be null.");
                var id = RequireId(dto.Id, $"Dark flaw at index {i}");
                if (!seen.Add(id))
                    throw new InvalidDataException($"Duplicate dark flaw id '{id}'.");
                var nameKey = RequireKey(dto.NameKey, $"Dark flaw '{id}' NameKey");
                var penaltyModifierId = RequireId(dto.PenaltyModifierId, $"Dark flaw '{id}' PenaltyModifierId");
                if (dto.BonusPoints < 0)
                    throw new InvalidDataException($"Dark flaw '{id}' BonusPoints must not be negative.");

                result[i] = new DarkFlawDefinition(i, id, nameKey, dto.BonusPoints, penaltyModifierId);
            }

            return result;
        }

        private static IReadOnlyList<string> BuildNames(List<string>? source)
        {
            if (source is null || source.Count == 0)
                throw new InvalidDataException("MaleNames and FemaleNames must each contain at least one name.");

            var result = new string[source.Count];
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < source.Count; i++)
            {
                var name = source[i];
                if (string.IsNullOrWhiteSpace(name))
                    throw new InvalidDataException($"Gender name entry at index {i} must not be empty.");
                name = name.Trim();
                if (!seen.Add(name))
                    throw new InvalidDataException($"Duplicate gothic name '{name}'.");
                result[i] = name;
            }

            return result;
        }

        private static IReadOnlyList<string>? TryBuildNames(List<string>? source, string label)
        {
            if (source is null || source.Count == 0)
                return null;

            var result = new string[source.Count];
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < source.Count; i++)
            {
                var name = source[i];
                if (string.IsNullOrWhiteSpace(name))
                    throw new InvalidDataException($"{label} entry at index {i} must not be empty.");
                name = name.Trim();
                if (!seen.Add(name))
                    throw new InvalidDataException($"Duplicate {label} gothic name '{name}'.");
                result[i] = name;
            }

            return result;
        }

        private static VampiricBranch RequireBranch(string? raw, string bloodlineId)
        {
            var value = raw?.Trim();
            if (string.IsNullOrEmpty(value))
                throw new InvalidDataException($"Bloodline '{bloodlineId}' StartingPowerBranch must not be empty.");

            foreach (var name in Enum.GetNames<VampiricBranch>())
            {
                if (string.Equals(name, value, StringComparison.OrdinalIgnoreCase))
                    return Enum.Parse<VampiricBranch>(name);
            }

            throw new InvalidDataException($"Bloodline '{bloodlineId}' has unknown StartingPowerBranch '{value}'.");
        }

        private static string RequireId(string? raw, string label)
        {
            var value = raw?.Trim();
            if (string.IsNullOrEmpty(value))
                throw new InvalidDataException($"{label} must have a non-empty id.");
            return value;
        }

        private static string RequireKey(string? raw, string label)
        {
            var value = raw?.Trim();
            if (string.IsNullOrEmpty(value))
                throw new InvalidDataException($"{label} must not be empty.");
            return value;
        }
    }

    private sealed class BloodlineDto
    {
        public string? Id { get; set; }
        public string? NameKey { get; set; }
        public string? DescriptionKey { get; set; }
        public string? StartingPowerBranch { get; set; }
        public string? StartingPowerId { get; set; }
        public CharacterAttributeBonusesDto? AttributeBonuses { get; set; }
        public string? PassiveModifierId { get; set; }
    }

    private sealed class CharacterAttributeBonusesDto
    {
        public int Strength { get; set; }
        public int Dexterity { get; set; }
        public int Vitality { get; set; }
        public int BloodPotency { get; set; }
        public int Occultism { get; set; }
    }

    private sealed class DarkFlawDto
    {
        public string? Id { get; set; }
        public string? NameKey { get; set; }
        public int BonusPoints { get; set; }
        public string? PenaltyModifierId { get; set; }
    }

    private sealed class AppearanceOptionsDto
    {
        public List<uint>? SkinTones { get; set; }
        public List<uint>? HairColors { get; set; }
        public List<uint>? EyeColors { get; set; }
        public List<uint>? CloakColors { get; set; }
        public List<string>? HairStyleKeys { get; set; }
        public List<string>? CloakStyleKeys { get; set; }
        public List<string>? OutfitStyleKeys { get; set; }
        public List<string>? FacialDetailKeys { get; set; }
        public List<string>? AccessoryKeys { get; set; }

        public AppearanceOptions ToOptions()
        {
            return new AppearanceOptions(
                RequirePalette(SkinTones, "SkinTones"),
                RequirePalette(HairColors, "HairColors"),
                RequirePalette(EyeColors, "EyeColors"),
                RequirePalette(CloakColors, "CloakColors"),
                RequireKeys(HairStyleKeys, "HairStyleKeys"),
                RequireKeys(CloakStyleKeys, "CloakStyleKeys"),
                RequireKeys(OutfitStyleKeys, "OutfitStyleKeys"),
                RequireKeys(FacialDetailKeys, "FacialDetailKeys"),
                RequireKeys(AccessoryKeys, "AccessoryKeys"));
        }

        private static IReadOnlyList<uint> RequirePalette(List<uint>? source, string label)
        {
            if (source is null || source.Count == 0)
                throw new InvalidDataException($"AppearanceOptions.{label} must contain at least one color.");
            return source.ToArray();
        }

        private static IReadOnlyList<string> RequireKeys(List<string>? source, string label)
        {
            if (source is null || source.Count == 0)
                throw new InvalidDataException($"AppearanceOptions.{label} must contain at least one key.");

            var result = new string[source.Count];
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < source.Count; i++)
            {
                var key = source[i]?.Trim();
                if (string.IsNullOrEmpty(key))
                    throw new InvalidDataException($"AppearanceOptions.{label} entry at index {i} must not be empty.");
                if (!seen.Add(key))
                    throw new InvalidDataException($"Duplicate AppearanceOptions.{label} key '{key}'.");
                result[i] = key;
            }

            return result;
        }
    }

    /// <summary>Parses "#RRGGBBAA" (or "#RRGGBB", alpha defaults to FF) into a packed RGBA uint.</summary>
    public sealed class RgbaHexColorConverter : JsonConverter<uint>
    {
        public override uint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number)
                return reader.GetUInt32();
            if (reader.TokenType != JsonTokenType.String)
                throw new JsonException("Color must be a hex string or an unsigned integer.");

            var text = reader.GetString();
            if (string.IsNullOrWhiteSpace(text))
                throw new JsonException("Color hex string must not be empty.");

            var hex = text.AsSpan().Trim();
            if (hex.Length > 0 && hex[0] == '#')
                hex = hex[1..];

            if (hex.Length == 6)
            {
                if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                    throw new JsonException($"Invalid RGB hex color '{text}'.");
                return (rgb << 8) | 0xFFu;
            }

            if (hex.Length == 8 &&
                uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgba))
            {
                return rgba;
            }

            throw new JsonException($"Invalid RGBA hex color '{text}'.");
        }

        public override void Write(Utf8JsonWriter writer, uint value, JsonSerializerOptions options)
        {
            writer.WriteStringValue($"#{value:X8}");
        }
    }
}
