namespace BloodPact.Core.World;

public sealed record TileDefinition(int Id, string Name, bool IsBlocked);

public static class TileCatalog
{
    public const int Grass = 0;
    public const int Path = 1;
    public const int StoneFloor = 2;
    public const int GraveSoil = 3;
    public const int ChapelFloor = 4;
    public const int Wall = 5;

    public static readonly Func<int, bool> IsBlockedPredicate = IsBlocked;

    private static readonly TileDefinition[] Definitions =
    [
        new(Grass, "grass", false),
        new(Path, "path", false),
        new(StoneFloor, "stone-floor", false),
        new(GraveSoil, "grave-soil", false),
        new(ChapelFloor, "chapel-floor", false),
        new(Wall, "wall", true)
    ];

    public static IReadOnlyList<TileDefinition> All => Definitions;

    public static bool IsDefined(int tileId)
    {
        return TryGet(tileId, out _);
    }

    public static bool IsBlocked(int tileId)
    {
        return TryGet(tileId, out var definition) && definition.IsBlocked;
    }

    public static bool TryGet(int tileId, out TileDefinition definition)
    {
        if (tileId >= 0 && tileId < Definitions.Length && Definitions[tileId].Id == tileId)
        {
            definition = Definitions[tileId];
            return true;
        }

        definition = default!;
        return false;
    }
}
