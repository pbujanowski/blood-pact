namespace BloodPact.Core.World;

public interface IChunkStore
{
    ValueTask<ChunkData> LoadAsync(
        ChunkCoordinate coordinate,
        CancellationToken cancellationToken = default);

    ValueTask SaveAsync(
        ChunkData chunk,
        CancellationToken cancellationToken = default);
}
