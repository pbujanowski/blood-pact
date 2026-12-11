namespace BloodPact.Core.Content;

public sealed record AssetManifestDefinition(
    IReadOnlyDictionary<string, SpriteAssetEntry> Tiles,
    IReadOnlyDictionary<string, SpriteAssetEntry> Props,
    IReadOnlyDictionary<string, SpriteAssetEntry> Enemies,
    IReadOnlyDictionary<string, SpriteAssetEntry> Pickups,
    IReadOnlyDictionary<string, AudioAssetEntry> Sfx,
    IReadOnlyDictionary<string, AudioAssetEntry> Music);
