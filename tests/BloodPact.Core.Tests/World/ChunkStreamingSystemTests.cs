using System.Collections.Concurrent;
using System.Numerics;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.World;

namespace BloodPact.Core.Tests.World;

public sealed class ChunkStreamingSystemTests
{
    [Fact]
    public async Task UpdateAsync_WhenStarting_LoadsTheNineChunksAroundThePlayer()
    {
        var store = new InMemoryChunkStore();
        var system = new ChunkStreamingSystem(store);

        await system.UpdateAsync(new Vector2(1f, 1f));

        var expected = from x in Enumerable.Range(-1, 3)
                       from y in Enumerable.Range(-1, 3)
                       select new ChunkCoordinate(x, y);
        Assert.Equal(9, system.ActiveChunks.Count);
        Assert.Equal(
            Order(expected),
            Order(system.ActiveChunks.Keys));
        Assert.Equal(9, store.LoadedCoordinates.Count);
    }

    [Fact]
    public async Task UpdateAsync_WhenPlayerMovesWithinSameChunk_DoesNotLoadAgain()
    {
        var store = new InMemoryChunkStore();
        var system = new ChunkStreamingSystem(store);
        await system.UpdateAsync(new Vector2(1f, 1f));

        await system.UpdateAsync(new Vector2(31.9f, 31.9f));

        Assert.Equal(9, system.ActiveChunks.Count);
        Assert.Equal(9, store.LoadedCoordinates.Count);
        Assert.Empty(store.SavedChunks);
    }

    [Fact]
    public async Task UpdateAsync_WhenPlayerCrossesChunkBoundary_LoadsAndSavesOnlyTheLeavingColumn()
    {
        var store = new InMemoryChunkStore();
        var system = new ChunkStreamingSystem(store);
        await system.UpdateAsync(new Vector2(1f, 1f));
        var leavingCoordinate = new ChunkCoordinate(-1, 0);
        system.ActiveChunks[leavingCoordinate].TileIds[0] = 7;

        await system.UpdateAsync(new Vector2(32f, 1f));

        Assert.Equal(9, system.ActiveChunks.Count);
        Assert.Equal(12, store.LoadedCoordinates.Count);
        Assert.Equal(3, store.SavedChunks.Count);
        Assert.DoesNotContain(leavingCoordinate, system.ActiveChunks.Keys);
        Assert.Contains(
            store.SavedChunks,
            chunk => chunk.X == leavingCoordinate.X &&
                     chunk.Y == leavingCoordinate.Y &&
                     chunk.TileIds[0] == 7);
    }

    [Fact]
    public async Task UpdateAsync_WhenLoadingFails_KeepsThePreviouslyActiveChunks()
    {
        var store = new InMemoryChunkStore();
        var system = new ChunkStreamingSystem(store);
        await system.UpdateAsync(new Vector2(1f, 1f));
        store.FailingLoad = new ChunkCoordinate(2, -1);

        await Assert.ThrowsAsync<IOException>(
            async () => await system.UpdateAsync(new Vector2(32f, 1f)));

        Assert.Equal(9, system.ActiveChunks.Count);
        Assert.Contains(new ChunkCoordinate(-1, 0), system.ActiveChunks.Keys);
        Assert.Empty(store.SavedChunks);
    }

    [Fact]
    public async Task UpdateAsync_WhenSavingFails_KeepsThePreviouslyActiveChunks()
    {
        var store = new InMemoryChunkStore();
        var system = new ChunkStreamingSystem(store);
        await system.UpdateAsync(new Vector2(1f, 1f));
        store.FailingSave = new ChunkCoordinate(-1, -1);

        await Assert.ThrowsAsync<IOException>(
            async () => await system.UpdateAsync(new Vector2(32f, 1f)));

        Assert.Equal(9, system.ActiveChunks.Count);
        Assert.Contains(new ChunkCoordinate(-1, -1), system.ActiveChunks.Keys);
    }

    [Fact]
    public async Task UpdateAsync_WhenWorldPositionIsNegative_UsesFloorForChunkCoordinates()
    {
        var store = new InMemoryChunkStore();
        var system = new ChunkStreamingSystem(store);

        await system.UpdateAsync(new Vector2(-0.1f, -32f));

        Assert.Contains(new ChunkCoordinate(-2, -2), system.ActiveChunks.Keys);
        Assert.Contains(new ChunkCoordinate(0, 0), system.ActiveChunks.Keys);
    }

    [Fact]
    public async Task UpdateAsync_WhenWorldPositionExceedsChunkRange_ThrowsWithoutLoading()
    {
        var store = new InMemoryChunkStore();
        var system = new ChunkStreamingSystem(store);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await system.UpdateAsync(new Vector2(float.MaxValue, 0f)));

        Assert.Empty(store.LoadedCoordinates);
        Assert.Empty(system.ActiveChunks);
    }

    [Fact]
    public async Task UpdateAsync_WhenCanceled_DoesNotChangeActiveChunks()
    {
        var store = new InMemoryChunkStore();
        var system = new ChunkStreamingSystem(store);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await system.UpdateAsync(new Vector2(1f, 1f), cancellationSource.Token));

        Assert.Empty(system.ActiveChunks);
    }

    private static ChunkCoordinate[] Order(IEnumerable<ChunkCoordinate> coordinates)
    {
        return coordinates
            .OrderBy(coordinate => coordinate.X)
            .ThenBy(coordinate => coordinate.Y)
            .ToArray();
    }

    private sealed class InMemoryChunkStore : IChunkStore
    {
        private readonly ConcurrentDictionary<ChunkCoordinate, ChunkData> _chunks = new();

        public ConcurrentBag<ChunkCoordinate> LoadedCoordinates { get; } = new();
        public ConcurrentBag<ChunkData> SavedChunks { get; } = new();
        public ChunkCoordinate? FailingLoad { get; set; }
        public ChunkCoordinate? FailingSave { get; set; }

        public ValueTask<ChunkData> LoadAsync(
            ChunkCoordinate coordinate,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadedCoordinates.Add(coordinate);

            if (FailingLoad == coordinate)
            {
                return ValueTask.FromException<ChunkData>(new IOException("Simulated chunk load failure."));
            }

            return ValueTask.FromResult(
                _chunks.GetOrAdd(
                    coordinate,
                    static key => new ChunkData(key.X, key.Y, new int[ChunkData.TileCount])));
        }

        public ValueTask SaveAsync(ChunkData chunk, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (FailingSave == new ChunkCoordinate(chunk.X, chunk.Y))
            {
                return ValueTask.FromException(new IOException("Simulated chunk save failure."));
            }

            SavedChunks.Add(chunk);
            _chunks[new ChunkCoordinate(chunk.X, chunk.Y)] = chunk;
            return ValueTask.CompletedTask;
        }
    }
}
