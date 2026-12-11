using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Generates crescent slash arcs whose angular span matches
/// <c>MeleeAttackComponent.HalfAngleRadians</c>. Textures are white so the caller
/// tints them silver for steel weapons or crimson for vampire claws. The arc is
/// centred on the local +X axis so a rotation equal to the aim angle aligns it
/// with <c>MeleeAttackComponent.ActiveDirection</c>.
/// </summary>
public sealed class ProceduralSlashArc : IDisposable
{
    public const int BucketCount = 12;
    public const int TextureSize = 128;
    public const float OuterRadius = 60f;
    private const float ArcBandWidth = 12f;
    private const float BucketRadians = MathF.PI / BucketCount;

    private readonly Texture2D[] _arcs = new Texture2D[BucketCount];

    public ProceduralSlashArc(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        for (var bucket = 0; bucket < BucketCount; bucket++)
        {
            _arcs[bucket] = CreateArc(graphicsDevice, (bucket + 1) * BucketRadians);
        }
    }

    /// <summary>Returns the cached arc whose span is the closest match to the half angle.</summary>
    public Texture2D GetArc(float halfAngleRadians)
    {
        var bucket = (int)MathF.Ceiling(halfAngleRadians / BucketRadians);
        return _arcs[Math.Clamp(bucket, 1, BucketCount) - 1];
    }

    public void Dispose()
    {
        foreach (var arc in _arcs)
        {
            arc.Dispose();
        }
    }

    private static Texture2D CreateArc(GraphicsDevice graphicsDevice, float halfAngleRadians)
    {
        var pixels = new Color[TextureSize * TextureSize];
        var center = (TextureSize - 1) * 0.5f;
        var innerRadius = OuterRadius - ArcBandWidth;

        for (var y = 0; y < TextureSize; y++)
        {
            for (var x = 0; x < TextureSize; x++)
            {
                var dx = x - center;
                var dy = y - center;
                var radius = MathF.Sqrt(dx * dx + dy * dy);
                if (radius < innerRadius || radius > OuterRadius)
                {
                    continue;
                }

                var angle = MathF.Atan2(dy, dx);
                var normalized = MathF.Abs(angle) / halfAngleRadians;
                if (normalized > 1f)
                {
                    continue;
                }

                // Taper the crescent towards its tips and fade the inner edge.
                var tipFade = MathF.Pow(1f - normalized, 0.45f);
                var bandFade = 1f - MathF.Abs(radius - OuterRadius) / ArcBandWidth;
                var alpha = (byte)Math.Clamp(255f * tipFade * Math.Clamp(bandFade * 1.8f, 0f, 1f), 0f, 255f);
                if (alpha == 0)
                {
                    continue;
                }

                var brightness = (byte)Math.Clamp(140f + 115f * tipFade, 0f, 255f);
                pixels[y * TextureSize + x] = new Color(brightness, brightness, brightness, alpha);
            }
        }

        var texture = new Texture2D(graphicsDevice, TextureSize, TextureSize);
        texture.SetData(pixels);
        return texture;
    }
}
