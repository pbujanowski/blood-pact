using BloodPact.Core.World;
using BloodPact.Data;

namespace BloodPact.Core.Tests.World;

public sealed class JsonChunkStoreTests
{
    [Fact]
    public async Task SaveAsync_WhenChunkIsValid_WritesAndLoadsCoordinateNamedJson()
    {
        var directoryPath = Path.Combine(Path.GetTempPath(), $"blood-pact-{Guid.NewGuid():N}");
        var store = new JsonChunkStore(directoryPath);
        var chunk = new ChunkData(-2, 4, new int[ChunkData.TileCount]);

        try
        {
            await store.SaveAsync(chunk);
            var loaded = await store.LoadAsync(new ChunkCoordinate(-2, 4));

            Assert.True(File.Exists(Path.Combine(directoryPath, "chunk_-2_4.json")));
            Assert.Equal(chunk.X, loaded.X);
            Assert.Equal(chunk.Y, loaded.Y);
            Assert.Equal(chunk.TileIds, loaded.TileIds);
        }
        finally
        {
            if (Directory.Exists(directoryPath))
            {
                Directory.Delete(directoryPath, recursive: true);
            }
        }
    }

    [Fact]
    public async Task LoadAsync_WhenChunkCoordinatesDoNotMatchPath_ThrowsInvalidDataException()
    {
        var directoryPath = Path.Combine(Path.GetTempPath(), $"blood-pact-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directoryPath);
        var store = new JsonChunkStore(directoryPath);
        var chunk = new ChunkData(3, 5, new int[ChunkData.TileCount]);

        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(directoryPath, "chunk_3_4.json"),
                ChunkJsonSerializer.Serialize(chunk));

            await Assert.ThrowsAsync<InvalidDataException>(
                async () => await store.LoadAsync(new ChunkCoordinate(3, 4)));
        }
        finally
        {
            Directory.Delete(directoryPath, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_WhenCanceled_LeavesPreviouslySavedChunkIntact()
    {
        var directoryPath = Path.Combine(Path.GetTempPath(), $"blood-pact-{Guid.NewGuid():N}");
        var store = new JsonChunkStore(directoryPath);
        var coordinate = new ChunkCoordinate(1, 2);
        var originalTileIds = Enumerable.Repeat(1, ChunkData.TileCount).ToArray();
        var replacementTileIds = Enumerable.Repeat(2, ChunkData.TileCount).ToArray();

        try
        {
            await store.SaveAsync(new ChunkData(coordinate.X, coordinate.Y, originalTileIds));
            using var cancellationSource = new CancellationTokenSource();
            cancellationSource.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                async () => await store.SaveAsync(
                    new ChunkData(coordinate.X, coordinate.Y, replacementTileIds),
                    cancellationSource.Token));

            var loaded = await store.LoadAsync(coordinate);
            Assert.Equal(originalTileIds, loaded.TileIds);
            Assert.Empty(Directory.GetFiles(directoryPath, "*.tmp"));
        }
        finally
        {
            if (Directory.Exists(directoryPath))
            {
                Directory.Delete(directoryPath, recursive: true);
            }
        }
    }
}
