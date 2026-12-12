using System.Numerics;
using System.Text.Json;
using BloodPact.Core.World;

namespace BloodPact.Core.Content;

public static class WorldMapJsonLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static WorldMapDefinition Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Deserialize(File.ReadAllText(path));
    }

    public static WorldMapDefinition Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var dto = JsonSerializer.Deserialize<WorldMapDto>(json, SerializerOptions)
            ?? throw new JsonException("World map JSON must contain an object.");
        return dto.ToDefinition();
    }

    private sealed class WorldMapDto
    {
        public string? WorldId { get; set; }
        public string? Name { get; set; }
        public int TileSize { get; set; }
        public int ChunkSize { get; set; }
        public PointDto? PlayerSpawn { get; set; }
        public List<ChunkDto>? Chunks { get; set; }
        public List<LocationDto>? Locations { get; set; }

        public WorldMapDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(WorldId))
            {
                throw new InvalidDataException("World id must not be empty.");
            }

            if (TileSize <= 0)
            {
                throw new InvalidDataException($"World '{WorldId}' tile size must be positive.");
            }

            if (ChunkSize <= 0)
            {
                throw new InvalidDataException($"World '{WorldId}' chunk size must be positive.");
            }

            var chunks = (Chunks ?? []).Select(chunk => chunk.ToEntry()).ToList();
            if (chunks.Count == 0)
            {
                throw new InvalidDataException($"World '{WorldId}' must contain at least one chunk.");
            }

            var seenChunks = new HashSet<(int X, int Y)>();
            foreach (var chunk in chunks)
            {
                if (!seenChunks.Add((chunk.ChunkX, chunk.ChunkY)))
                {
                    throw new InvalidDataException($"Duplicate world chunk ({chunk.ChunkX},{chunk.ChunkY}).");
                }
            }

            var locations = (Locations ?? []).Select(location => location.ToDefinition()).ToList();
            var seenLocations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var location in locations)
            {
                if (!seenLocations.Add(location.Id))
                {
                    throw new InvalidDataException($"Duplicate world location id '{location.Id}'.");
                }
            }

            if (PlayerSpawn is null)
            {
                throw new InvalidDataException($"World '{WorldId}' must define a player spawn.");
            }

            var spawn = PlayerSpawn.ToVector("Player spawn");
            var extent = (long)ChunkSize * TileSize;
            var minChunkX = chunks.Min(chunk => chunk.ChunkX);
            var minChunkY = chunks.Min(chunk => chunk.ChunkY);
            var maxChunkX = chunks.Max(chunk => chunk.ChunkX);
            var maxChunkY = chunks.Max(chunk => chunk.ChunkY);

            var minX = minChunkX * extent;
            var minY = minChunkY * extent;
            var maxX = (maxChunkX + 1) * extent;
            var maxY = (maxChunkY + 1) * extent;

            if (spawn.X < minX || spawn.Y < minY || spawn.X >= maxX || spawn.Y >= maxY)
            {
                throw new InvalidDataException(
                    $"Player spawn ({spawn.X},{spawn.Y}) must be inside the world chunk bounds.");
            }

            var name = string.IsNullOrWhiteSpace(Name) ? WorldId.Trim() : Name.Trim();
            return new WorldMapDefinition(WorldId.Trim(), name, TileSize, ChunkSize, spawn, chunks, locations);
        }
    }

    private sealed class ChunkDto
    {
        public int ChunkX { get; set; }
        public int ChunkY { get; set; }
        public string? ChunkFilePath { get; set; }

        public WorldChunkEntry ToEntry()
        {
            if (string.IsNullOrWhiteSpace(ChunkFilePath))
            {
                throw new InvalidDataException(
                    $"Chunk ({ChunkX},{ChunkY}) must declare a non-empty chunk file path.");
            }

            return new WorldChunkEntry(ChunkX, ChunkY, ChunkFilePath.Trim());
        }
    }

    private sealed class LocationDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public PointDto? Center { get; set; }
        public float DiscoveryRadius { get; set; }

        public WorldLocationDefinition ToDefinition()
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                throw new InvalidDataException("World location id must not be empty.");
            }

            if (Center is null)
            {
                throw new InvalidDataException($"World location '{Id}' must define a center.");
            }

            if (!float.IsFinite(DiscoveryRadius) || DiscoveryRadius <= 0f)
            {
                throw new InvalidDataException($"World location '{Id}' discovery radius must be positive.");
            }

            var name = string.IsNullOrWhiteSpace(Name) ? Id.Trim() : Name.Trim();
            return new WorldLocationDefinition(Id.Trim(), name, Center.ToVector($"World location '{Id}' center"), DiscoveryRadius);
        }
    }

    private sealed class PointDto
    {
        public float X { get; set; }
        public float Y { get; set; }

        public Vector2 ToVector(string label)
        {
            if (!float.IsFinite(X) || !float.IsFinite(Y))
            {
                throw new InvalidDataException($"{label} must be finite.");
            }

            return new Vector2(X, Y);
        }
    }
}
