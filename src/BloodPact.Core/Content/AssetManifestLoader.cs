using System.Text.Json;

namespace BloodPact.Core.Content;

public static class AssetManifestLoader
{
    private static readonly (int Width, int Height)[] TileSizes = [(16, 16)];
    private static readonly (int Width, int Height)[] PropSizes = [(16, 16), (16, 24)];
    private static readonly (int Width, int Height)[] EnemySizes = [(16, 20), (16, 24)];
    private static readonly (int Width, int Height)[] PickupSizes = [(16, 16)];

    public static AssetManifestDefinition Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Deserialize(File.ReadAllText(path));
    }

    public static AssetManifestDefinition Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Asset manifest JSON must contain an object.");
        }

        var seenKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        var tiles = ReadSpriteSection(root, "Tiles", TileSizes, seenKeys);
        var props = ReadSpriteSection(root, "Props", PropSizes, seenKeys);
        var enemies = ReadSpriteSection(root, "Enemies", EnemySizes, seenKeys);
        var pickups = ReadSpriteSection(root, "Pickups", PickupSizes, seenKeys);
        var sfx = ReadAudioSection(root, "Sfx", seenKeys);
        var music = ReadAudioSection(root, "Music", seenKeys);

        return new AssetManifestDefinition(tiles, props, enemies, pickups, sfx, music);
    }

    private static Dictionary<string, SpriteAssetEntry> ReadSpriteSection(
        JsonElement root,
        string sectionName,
        (int Width, int Height)[] allowedSizes,
        Dictionary<string, string> seenKeys)
    {
        var section = ReadSection(root, sectionName);
        var entries = new Dictionary<string, SpriteAssetEntry>(StringComparer.Ordinal);

        foreach (var property in section.EnumerateObject())
        {
            var key = property.Name;
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidDataException($"Section '{sectionName}' contains an empty asset key.");
            }

            if (property.Value.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException($"Asset '{key}' in section '{sectionName}' must be an object.");
            }

            var frameWidth = ReadRequiredPositiveInt(property.Value, "frameWidth", key, sectionName);
            var frameHeight = ReadRequiredPositiveInt(property.Value, "frameHeight", key, sectionName);
            if (!Array.Exists(allowedSizes, size => size.Width == frameWidth && size.Height == frameHeight))
            {
                throw new InvalidDataException(
                    $"Asset '{key}' in section '{sectionName}' has unsupported frame size {frameWidth}x{frameHeight}.");
            }

            var directionCount = ReadOptionalPositiveInt(property.Value, "directionCount", 1, key, sectionName);
            var framesPerDirection = ReadOptionalPositiveInt(property.Value, "framesPerDirection", 1, key, sectionName);

            var entry = new SpriteAssetEntry(key, frameWidth, frameHeight, directionCount, framesPerDirection);
            if (!entries.TryAdd(key, entry))
            {
                throw new InvalidDataException($"Duplicate asset key '{key}' in section '{sectionName}'.");
            }

            RegisterKey(key, sectionName, seenKeys);
        }

        if (entries.Count == 0)
        {
            throw new InvalidDataException($"Section '{sectionName}' must contain at least one asset.");
        }

        return entries;
    }

    private static Dictionary<string, AudioAssetEntry> ReadAudioSection(
        JsonElement root,
        string sectionName,
        Dictionary<string, string> seenKeys)
    {
        var section = ReadSection(root, sectionName);
        var entries = new Dictionary<string, AudioAssetEntry>(StringComparer.Ordinal);

        foreach (var property in section.EnumerateObject())
        {
            var key = property.Name;
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidDataException($"Section '{sectionName}' contains an empty asset key.");
            }

            if (property.Value.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException($"Asset '{key}' in section '{sectionName}' must be an object.");
            }

            var loop = false;
            if (property.Value.TryGetProperty("loop", out var loopElement))
            {
                if (loopElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    throw new InvalidDataException($"Asset '{key}' in section '{sectionName}' has a non-boolean 'loop'.");
                }

                loop = loopElement.GetBoolean();
            }

            var entry = new AudioAssetEntry(key, loop);
            if (!entries.TryAdd(key, entry))
            {
                throw new InvalidDataException($"Duplicate asset key '{key}' in section '{sectionName}'.");
            }

            RegisterKey(key, sectionName, seenKeys);
        }

        if (entries.Count == 0)
        {
            throw new InvalidDataException($"Section '{sectionName}' must contain at least one asset.");
        }

        return entries;
    }

    private static JsonElement ReadSection(JsonElement root, string sectionName)
    {
        if (!root.TryGetProperty(sectionName, out var section))
        {
            throw new InvalidDataException($"Asset manifest is missing required section '{sectionName}'.");
        }

        if (section.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"Asset manifest section '{sectionName}' must be an object.");
        }

        return section;
    }

    private static void RegisterKey(string key, string sectionName, Dictionary<string, string> seenKeys)
    {
        if (seenKeys.TryGetValue(key, out var existingSection))
        {
            throw new InvalidDataException(
                $"Duplicate asset key '{key}' in section '{sectionName}'; already declared in section '{existingSection}'.");
        }

        seenKeys.Add(key, sectionName);
    }

    private static int ReadRequiredPositiveInt(
        JsonElement element,
        string propertyName,
        string assetKey,
        string sectionName)
    {
        if (!element.TryGetProperty(propertyName, out var property) || !property.TryGetInt32(out var value))
        {
            throw new InvalidDataException(
                $"Asset '{assetKey}' in section '{sectionName}' is missing integer '{propertyName}'.");
        }

        if (value <= 0)
        {
            throw new InvalidDataException(
                $"Asset '{assetKey}' in section '{sectionName}' has non-positive {propertyName} ({value}).");
        }

        return value;
    }

    private static int ReadOptionalPositiveInt(
        JsonElement element,
        string propertyName,
        int fallback,
        string assetKey,
        string sectionName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return fallback;
        }

        if (!property.TryGetInt32(out var value) || value <= 0)
        {
            throw new InvalidDataException(
                $"Asset '{assetKey}' in section '{sectionName}' has an invalid {propertyName}.");
        }

        return value;
    }
}
