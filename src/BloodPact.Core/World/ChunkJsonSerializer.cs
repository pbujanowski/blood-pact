using System.IO;
using System.Text.Json;

namespace BloodPact.Core.World;

public static class ChunkJsonSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string Serialize(ChunkData chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        Validate(chunk);

        return JsonSerializer.Serialize(chunk, SerializerOptions);
    }

    public static ChunkData Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        var chunk = JsonSerializer.Deserialize<ChunkData>(json, SerializerOptions)
            ?? throw new JsonException("Chunk JSON must contain a chunk object.");

        try
        {
            Validate(chunk);
        }
        catch (InvalidDataException exception)
        {
            throw new JsonException("Chunk JSON contains invalid chunk data.", exception);
        }

        return chunk;
    }

    private static void Validate(ChunkData chunk)
    {
        if (chunk.TileIds is null || chunk.TileIds.Length != ChunkData.TileCount)
        {
            throw new InvalidDataException(
                $"A chunk must contain exactly {ChunkData.TileCount} tile IDs.");
        }

        for (var index = 0; index < chunk.TileIds.Length; index++)
        {
            if (!TileCatalog.IsDefined(chunk.TileIds[index]))
            {
                throw new InvalidDataException($"Tile ID {chunk.TileIds[index]} is not defined.");
            }
        }
    }
}
