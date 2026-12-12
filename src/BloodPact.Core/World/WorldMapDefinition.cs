using System.Numerics;

namespace BloodPact.Core.World;

public sealed record WorldLocationDefinition(
    string Id,
    string Name,
    Vector2 Center,
    float DiscoveryRadius);

public sealed record WorldChunkEntry(
    int ChunkX,
    int ChunkY,
    string ChunkFilePath);

public sealed record WorldMapDefinition(
    string WorldId,
    string Name,
    int TileSize,
    int ChunkSize,
    Vector2 PlayerSpawn,
    IReadOnlyList<WorldChunkEntry> Chunks,
    IReadOnlyList<WorldLocationDefinition> Locations)
{
    public (float MinX, float MinY, float MaxX, float MaxY) GetWorldBounds()
    {
        if (Chunks.Count == 0 || TileSize <= 0 || ChunkSize <= 0)
        {
            return (0f, 0f, 0f, 0f);
        }

        var minChunkX = int.MaxValue;
        var minChunkY = int.MaxValue;
        var maxChunkX = int.MinValue;
        var maxChunkY = int.MinValue;
        for (var i = 0; i < Chunks.Count; i++)
        {
            var chunk = Chunks[i];
            if (chunk.ChunkX < minChunkX) minChunkX = chunk.ChunkX;
            if (chunk.ChunkY < minChunkY) minChunkY = chunk.ChunkY;
            if (chunk.ChunkX > maxChunkX) maxChunkX = chunk.ChunkX;
            if (chunk.ChunkY > maxChunkY) maxChunkY = chunk.ChunkY;
        }

        var extent = (long)ChunkSize * TileSize;
        return (
            minChunkX * extent,
            minChunkY * extent,
            (maxChunkX + 1) * extent,
            (maxChunkY + 1) * extent);
    }
}
