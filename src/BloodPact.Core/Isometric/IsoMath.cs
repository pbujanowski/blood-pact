using System.Numerics;

namespace BloodPact.Core.Isometric;

public static class IsoMath
{
    public static Vector2 WorldToScreen(Vector2 worldPosition, Vector2 tileSize)
    {
        ValidateTileSize(tileSize);

        return new Vector2(
            (worldPosition.X - worldPosition.Y) * (tileSize.X * 0.5f),
            (worldPosition.X + worldPosition.Y) * (tileSize.Y * 0.5f));
    }

    public static Vector2 ScreenToWorld(Vector2 screenPosition, Vector2 tileSize)
    {
        ValidateTileSize(tileSize);

        var scaledX = screenPosition.X / tileSize.X;
        var scaledY = screenPosition.Y / tileSize.Y;

        return new Vector2(scaledX + scaledY, scaledY - scaledX);
    }

    public static float GetDepth(Vector2 worldPosition, float layerOffset = 0f)
    {
        return worldPosition.X + worldPosition.Y + layerOffset;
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
