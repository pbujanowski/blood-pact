using System.Numerics;

namespace BloodPact.Core.TopDown;

public static class TopDownMath
{
    public static Vector2 WorldToScreen(Vector2 worldPosition, Vector2 tileSize)
    {
        ValidateTileSize(tileSize);
        return worldPosition * tileSize;
    }

    public static Vector2 ScreenToWorld(Vector2 screenPosition, Vector2 tileSize)
    {
        ValidateTileSize(tileSize);
        return screenPosition / tileSize;
    }

    public static float GetDepth(Vector2 worldPosition, float layerOffset = 0f)
    {
        return worldPosition.Y + layerOffset;
    }

    private static void ValidateTileSize(Vector2 tileSize)
    {
        if (!float.IsFinite(tileSize.X) || tileSize.X <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(tileSize), tileSize, "Tile width must be finite and greater than zero.");
        }

        if (!float.IsFinite(tileSize.Y) || tileSize.Y <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(tileSize), tileSize, "Tile height must be finite and greater than zero.");
        }
    }
}
