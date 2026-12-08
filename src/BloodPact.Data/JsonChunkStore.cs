using System.IO;
using BloodPact.Core.World;

namespace BloodPact.Data;

public sealed class JsonChunkStore : IChunkStore
{
    private readonly string _directoryPath;

    public JsonChunkStore(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        _directoryPath = Path.GetFullPath(directoryPath);
    }

    public async ValueTask<ChunkData> LoadAsync(
        ChunkCoordinate coordinate,
        CancellationToken cancellationToken = default)
    {
        var path = GetPath(coordinate);
        var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var chunk = ChunkJsonSerializer.Deserialize(json);

        if (chunk.X != coordinate.X || chunk.Y != coordinate.Y)
        {
            throw new InvalidDataException(
                $"Chunk file '{path}' contains coordinates ({chunk.X}, {chunk.Y}) instead of ({coordinate.X}, {coordinate.Y}).");
        }

        return chunk;
    }

    public async ValueTask SaveAsync(
        ChunkData chunk,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        var json = ChunkJsonSerializer.Serialize(chunk);
        Directory.CreateDirectory(_directoryPath);
        var path = GetPath(new ChunkCoordinate(chunk.X, chunk.Y));
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            await File.WriteAllTextAsync(temporaryPath, json, cancellationToken).ConfigureAwait(false);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private string GetPath(ChunkCoordinate coordinate)
    {
        return Path.Combine(_directoryPath, $"chunk_{coordinate.X}_{coordinate.Y}.json");
    }
}
