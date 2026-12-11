namespace BloodPact.Core.Content;

/// <summary>
/// Maps scenario archetypes and item ids onto the texture keys declared in
/// <c>assets_manifest.json</c>.
/// </summary>
public static class EntityTextureKeys
{
    private const string EnemyPrefix = "enemy_";
    private const string ItemPrefix = "item_";

    public static string ForEnemyArchetype(string archetype)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archetype);

        var normalized = archetype.Trim().ToLowerInvariant();
        return normalized.StartsWith(EnemyPrefix, StringComparison.Ordinal)
            ? normalized
            : EnemyPrefix + normalized;
    }

    public static string ForPickupItem(string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);

        var normalized = itemId.Trim().ToLowerInvariant();
        return normalized.StartsWith(ItemPrefix, StringComparison.Ordinal)
            ? normalized
            : ItemPrefix + normalized;
    }
}
