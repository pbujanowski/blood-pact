using System.Text.Json;
using BloodPact.Core.World;

namespace BloodPact.Core.Content;

public static class WorldMapJsonLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static WorldMapDefinition Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var dto = JsonSerializer.Deserialize<WorldMapDto>(json, SerializerOptions)
            ?? throw new JsonException("World map JSON must contain an object.");
        return dto.ToDefinition();
    }

    private sealed class WorldMapDto
    {
        public string? Name { get; set; }
        public int ChunkWidth { get; set; } = ChunkData.Width;
        public int ChunkHeight { get; set; } = ChunkData.Height;
        public List<ChunkDto>? Chunks { get; set; }

        public WorldMapDefinition ToDefinition()
        {
            if (ChunkWidth != ChunkData.Width || ChunkHeight != ChunkData.Height)
            {
                throw new InvalidDataException($"Only {ChunkData.Width}x{ChunkData.Height} chunks are supported.");
            }

            var chunks = (Chunks ?? []).Select(c => c.ToDefinition(ChunkWidth, ChunkHeight)).ToList();
            if (chunks.Count == 0)
            {
                throw new InvalidDataException("World map must contain at least one chunk.");
            }

            var seen = new HashSet<(int X, int Y)>();
            foreach (var chunk in chunks)
            {
                if (!seen.Add((chunk.X, chunk.Y)))
                {
                    throw new InvalidDataException($"Duplicate world chunk ({chunk.X},{chunk.Y}).");
                }
            }

            return new WorldMapDefinition(string.IsNullOrWhiteSpace(Name) ? "Unnamed World" : Name.Trim(), ChunkWidth, ChunkHeight, chunks);
        }
    }

    private sealed class ChunkDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int[]? TileIds { get; set; }

        public ChunkData ToDefinition(int width, int height)
        {
            var expected = width * height;
            if (TileIds is null || TileIds.Length != expected)
            {
                throw new InvalidDataException($"Chunk ({X},{Y}) must contain exactly {expected} tile IDs.");
            }

            for (var i = 0; i < TileIds.Length; i++)
            {
                if (!TileCatalog.IsDefined(TileIds[i]))
                {
                    throw new InvalidDataException($"Chunk ({X},{Y}) contains invalid tile ID {TileIds[i]}.");
                }
            }

            return new ChunkData(X, Y, TileIds.ToArray());
        }
    }
}
