using System.Collections.ObjectModel;
using System.Numerics;
using System.Threading;
using BloodPact.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class ChunkStreamingSystem
{
    private const int ActiveRadius = 1;

    private readonly IChunkStore _chunkStore;
    private readonly Dictionary<ChunkCoordinate, ChunkData> _activeChunks = new();
    private readonly ReadOnlyDictionary<ChunkCoordinate, ChunkData> _activeChunksView;
    private ChunkCoordinate? _centerCoordinate;
    private int _updateInProgress;

    public ChunkStreamingSystem(IChunkStore chunkStore)
    {
        ArgumentNullException.ThrowIfNull(chunkStore);
        _chunkStore = chunkStore;
        _activeChunksView = new ReadOnlyDictionary<ChunkCoordinate, ChunkData>(_activeChunks);
    }

    public IReadOnlyDictionary<ChunkCoordinate, ChunkData> ActiveChunks => _activeChunksView;

    public async ValueTask UpdateAsync(Vector2 worldPosition, CancellationToken cancellationToken = default)
    {
        var center = GetChunkCoordinate(worldPosition);
        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Chunk streaming updates cannot overlap.");
        }

        try
        {
            if (_centerCoordinate == center)
            {
                return;
            }

            await UpdateChunksAsync(center, cancellationToken).ConfigureAwait(false);
            _centerCoordinate = center;
        }
        finally
        {
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private async ValueTask UpdateChunksAsync(
        ChunkCoordinate center,
        CancellationToken cancellationToken)
    {
        var missingChunks = new List<ChunkCoordinate>(9);

        for (var offsetX = -ActiveRadius; offsetX <= ActiveRadius; offsetX++)
        {
            for (var offsetY = -ActiveRadius; offsetY <= ActiveRadius; offsetY++)
            {
                var x = center.X + offsetX;
                var y = center.Y + offsetY;
                var coordinate = new ChunkCoordinate(x, y);
                if (!_activeChunks.ContainsKey(coordinate))
                {
                    missingChunks.Add(coordinate);
                }
            }
        }

        var loadTasks = new Task<ChunkData>[missingChunks.Count];
        for (var index = 0; index < missingChunks.Count; index++)
        {
            loadTasks[index] = LoadChunkAsync(missingChunks[index], cancellationToken);
        }

        var loadedChunks = await Task.WhenAll(loadTasks).ConfigureAwait(false);
        for (var index = 0; index < loadedChunks.Length; index++)
        {
            var chunk = loadedChunks[index];
            var expectedCoordinate = missingChunks[index];
            if (chunk is null || chunk.X != expectedCoordinate.X || chunk.Y != expectedCoordinate.Y)
            {
                throw new InvalidDataException(
                    $"The chunk store returned incorrect data for ({expectedCoordinate.X}, {expectedCoordinate.Y}).");
            }
        }

        var chunksToUnload = new List<KeyValuePair<ChunkCoordinate, ChunkData>>();
        foreach (var activeChunk in _activeChunks)
        {
            if (!IsWithinActiveRadius(activeChunk.Key, center))
            {
                chunksToUnload.Add(activeChunk);
            }
        }

        foreach (var chunk in chunksToUnload)
        {
            await _chunkStore.SaveAsync(chunk.Value, cancellationToken).ConfigureAwait(false);
        }

        foreach (var chunk in chunksToUnload)
        {
            _activeChunks.Remove(chunk.Key);
        }

        for (var index = 0; index < loadedChunks.Length; index++)
        {
            _activeChunks.Add(missingChunks[index], loadedChunks[index]);
        }
    }

    private async Task<ChunkData> LoadChunkAsync(
        ChunkCoordinate coordinate,
        CancellationToken cancellationToken)
    {
        return await _chunkStore.LoadAsync(coordinate, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsWithinActiveRadius(ChunkCoordinate coordinate, ChunkCoordinate center)
    {
        return Math.Abs((long)coordinate.X - center.X) <= ActiveRadius &&
               Math.Abs((long)coordinate.Y - center.Y) <= ActiveRadius;
    }

    private static ChunkCoordinate GetChunkCoordinate(Vector2 worldPosition)
    {
        if (!float.IsFinite(worldPosition.X) || !float.IsFinite(worldPosition.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(worldPosition), "World coordinates must be finite.");
        }

        var chunkX = Math.Floor((double)worldPosition.X / ChunkData.Width);
        var chunkY = Math.Floor((double)worldPosition.Y / ChunkData.Height);
        if (chunkX < int.MinValue + ActiveRadius || chunkX > int.MaxValue - ActiveRadius ||
            chunkY < int.MinValue + ActiveRadius || chunkY > int.MaxValue - ActiveRadius)
        {
            throw new ArgumentOutOfRangeException(nameof(worldPosition), "World coordinates exceed the supported chunk range.");
        }

        return new ChunkCoordinate((int)chunkX, (int)chunkY);
    }
}
