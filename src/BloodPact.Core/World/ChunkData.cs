namespace BloodPact.Core.World;

public sealed record ChunkData(int X, int Y, int[] TileIds)
{
    public const int Width = 32;
    public const int Height = 32;
    public const int TileCount = Width * Height;
}
