namespace BloodPact.Core.Content;

public sealed record SpriteAssetEntry(
    string Key,
    int FrameWidth,
    int FrameHeight,
    int DirectionCount,
    int FramesPerDirection);
