using BloodPact.Core.World;

namespace BloodPact.Core.Content;

public sealed record WorldMapDefinition(
    string Name,
    int ChunkWidth,
    int ChunkHeight,
    IReadOnlyList<ChunkData> Chunks)
{
    public bool TryGetTile(int worldTileX, int worldTileY, out int tileId)
    {
        tileId = 0;
        if (ChunkWidth <= 0 || ChunkHeight <= 0)
        {
            return false;
        }

        var chunkX = FloorDiv(worldTileX, ChunkWidth);
        var chunkY = FloorDiv(worldTileY, ChunkHeight);
        var localX = Mod(worldTileX, ChunkWidth);
        var localY = Mod(worldTileY, ChunkHeight);

        for (var i = 0; i < Chunks.Count; i++)
        {
            var chunk = Chunks[i];
            if (chunk.X != chunkX || chunk.Y != chunkY)
            {
                continue;
            }

            var index = localY * ChunkWidth + localX;
            if ((uint)index >= (uint)chunk.TileIds.Length)
            {
                return false;
            }

            tileId = chunk.TileIds[index];
            return true;
        }

        return false;
    }

    public bool IsInsideBounds(float worldX, float worldY)
    {
        if (Chunks.Count == 0 || ChunkWidth <= 0 || ChunkHeight <= 0)
        {
            return false;
        }

        var minChunkX = int.MaxValue;
        var minChunkY = int.MaxValue;
        var maxChunkX = int.MinValue;
        var maxChunkY = int.MinValue;
        foreach (var chunk in Chunks)
        {
            if (chunk.X < minChunkX) minChunkX = chunk.X;
            if (chunk.Y < minChunkY) minChunkY = chunk.Y;
            if (chunk.X > maxChunkX) maxChunkX = chunk.X;
            if (chunk.Y > maxChunkY) maxChunkY = chunk.Y;
        }

        var minX = minChunkX * ChunkWidth;
        var minY = minChunkY * ChunkHeight;
        var maxX = (maxChunkX + 1) * ChunkWidth;
        var maxY = (maxChunkY + 1) * ChunkHeight;
        return worldX >= minX && worldX < maxX && worldY >= minY && worldY < maxY;
    }

    public (float MinX, float MinY, float MaxX, float MaxY) GetWorldBounds()
    {
        if (Chunks.Count == 0 || ChunkWidth <= 0 || ChunkHeight <= 0)
        {
            return (0f, 0f, ChunkWidth, ChunkHeight);
        }

        var minChunkX = int.MaxValue;
        var minChunkY = int.MaxValue;
        var maxChunkX = int.MinValue;
        var maxChunkY = int.MinValue;
        foreach (var chunk in Chunks)
        {
            if (chunk.X < minChunkX) minChunkX = chunk.X;
            if (chunk.Y < minChunkY) minChunkY = chunk.Y;
            if (chunk.X > maxChunkX) maxChunkX = chunk.X;
            if (chunk.Y > maxChunkY) maxChunkY = chunk.Y;
        }

        return (minChunkX * ChunkWidth, minChunkY * ChunkHeight, (maxChunkX + 1) * ChunkWidth, (maxChunkY + 1) * ChunkHeight);
    }

    private static int FloorDiv(int value, int divisor)
    {
        var q = value / divisor;
        var r = value % divisor;
        return r < 0 ? q - 1 : q;
    }

    private static int Mod(int value, int divisor)
    {
        var r = value % divisor;
        return r < 0 ? r + divisor : r;
    }
}
