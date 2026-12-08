using BloodPact.Core.Isometric;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client.Rendering;

public sealed class IsometricMapRenderer : IDisposable
{
    private const int MapSize = 32;
    private static readonly NumericsVector2 TileSize = new(64f, 32f);
    private static readonly Color[] TilePalette =
    [
        new Color(65, 53, 67),
        new Color(76, 61, 72),
        new Color(58, 52, 68)
    ];

    private readonly SpriteBatch _spriteBatch;
    private readonly Texture2D _tileTexture;
    private readonly Texture2D _playerTexture;

    public IsometricMapRenderer(GraphicsDevice graphicsDevice)
    {
        _spriteBatch = new SpriteBatch(graphicsDevice);
        _tileTexture = CreateDiamondTexture(graphicsDevice, 64, 32);
        _playerTexture = CreateEllipseTexture(graphicsDevice, 20, 28);
    }

    public void Draw(IsoCamera camera, NumericsVector2 playerWorldPosition, Viewport viewport)
    {
        var transform = camera.CreateTransform(viewport);
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            transformMatrix: transform);

        for (var depth = 0; depth < MapSize * 2 - 1; depth++)
        {
            var minimumX = Math.Max(0, depth - (MapSize - 1));
            var maximumX = Math.Min(MapSize - 1, depth);

            for (var tileX = minimumX; tileX <= maximumX; tileX++)
            {
                var tileY = depth - tileX;
                var screenPosition = IsoMath.WorldToScreen(new NumericsVector2(tileX, tileY), TileSize);
                var tileColor = TilePalette[(tileX * 31 + tileY * 17) % TilePalette.Length];

                _spriteBatch.Draw(
                    _tileTexture,
                    new Vector2(screenPosition.X, screenPosition.Y),
                    null,
                    tileColor,
                    0f,
                    new Vector2(32f, 16f),
                    1f,
                    SpriteEffects.None,
                    0f);
            }
        }

        var playerPosition = IsoMath.WorldToScreen(playerWorldPosition, TileSize);
        _spriteBatch.Draw(
            _playerTexture,
            new Vector2(playerPosition.X - 10f, playerPosition.Y - 14f),
            Color.Crimson);

        _spriteBatch.End();
    }

    public void Dispose()
    {
        _playerTexture.Dispose();
        _tileTexture.Dispose();
        _spriteBatch.Dispose();
    }

    private static Texture2D CreateDiamondTexture(GraphicsDevice graphicsDevice, int width, int height)
    {
        var texture = new Texture2D(graphicsDevice, width, height);
        var pixels = new Color[width * height];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var horizontalDistance = MathF.Abs(x - (width - 1) * 0.5f) / (width * 0.5f);
                var verticalDistance = MathF.Abs(y - (height - 1) * 0.5f) / (height * 0.5f);
                if (horizontalDistance + verticalDistance <= 1f)
                {
                    pixels[y * width + x] = Color.White;
                }
            }
        }

        texture.SetData(pixels);
        return texture;
    }

    private static Texture2D CreateEllipseTexture(GraphicsDevice graphicsDevice, int width, int height)
    {
        var texture = new Texture2D(graphicsDevice, width, height);
        var pixels = new Color[width * height];
        var radiusX = width * 0.5f;
        var radiusY = height * 0.5f;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var normalizedX = (x + 0.5f - radiusX) / radiusX;
                var normalizedY = (y + 0.5f - radiusY) / radiusY;
                if (normalizedX * normalizedX + normalizedY * normalizedY <= 1f)
                {
                    pixels[y * width + x] = Color.White;
                }
            }
        }

        texture.SetData(pixels);
        return texture;
    }
}
