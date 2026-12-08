using BloodPact.Core.TopDown;
using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client.Rendering;

public sealed class TopDownMapRenderer : IDisposable
{
    private const int MapSize = 32;
    private const int TilePixels = 32;
    private const int PlayerSpriteWidth = 16;
    private const int PlayerSpriteHeight = 20;
    private const float PlayerSpriteScale = 2f;
    private static readonly NumericsVector2 TileSize = new(TilePixels, TilePixels);
    private static readonly Color[] GrassPalette =
    [
        new Color(58, 69, 43),
        new Color(65, 75, 47),
        new Color(53, 65, 42),
        new Color(69, 76, 48)
    ];
    private static readonly Color[] PathPalette =
    [
        new Color(91, 67, 53),
        new Color(101, 74, 56),
        new Color(83, 63, 53)
    ];
    private static readonly string[] PlayerSprite =
    [
        "......XXXX......",
        ".....XXXXXX.....",
        "....XXSSSSXX....",
        "...XXSSSSSSXX...",
        "...XXSXXSSSXX...",
        "....XXSSXX......",
        "...XRRRRRRRRX...",
        "..XRRRRRRRRRRX..",
        "..XRRCRRRCRRRX..",
        "..XRRRRRRRRRRX..",
        "..XRRRRRRRRRRX..",
        "...XRRRRRRRRX...",
        "....XRRRRRRX....",
        "....XRGGGGRX....",
        "....XRGGGGRX....",
        ".....XGGGGX.....",
        ".....XG..GX.....",
        ".....XG..GX.....",
        ".....XGGGGX.....",
        ".....XXXXXX....."
    ];

    private readonly SpriteBatch _spriteBatch;
    private readonly Texture2D[] _grassTextures;
    private readonly Texture2D[] _pathTextures;
    private readonly Texture2D _playerTexture;
    private readonly Texture2D _enemyTexture;
    private readonly Texture2D _solidTexture;

    public TopDownMapRenderer(GraphicsDevice graphicsDevice)
    {
        _spriteBatch = new SpriteBatch(graphicsDevice);
        _grassTextures =
        [
            CreateSurfaceTexture(graphicsDevice, seed: 1, isPath: false),
            CreateSurfaceTexture(graphicsDevice, seed: 2, isPath: false),
            CreateSurfaceTexture(graphicsDevice, seed: 3, isPath: false)
        ];
        _pathTextures =
        [
            CreateSurfaceTexture(graphicsDevice, seed: 4, isPath: true),
            CreateSurfaceTexture(graphicsDevice, seed: 5, isPath: true)
        ];
        _playerTexture = CreateActorTexture(graphicsDevice, isEnemy: false);
        _enemyTexture = CreateActorTexture(graphicsDevice, isEnemy: true);
        _solidTexture = new Texture2D(graphicsDevice, 1, 1);
        _solidTexture.SetData([Color.White]);
    }

    public void Draw(
        FollowCamera camera,
        NumericsVector2 playerWorldPosition,
        NumericsVector2 enemyWorldPosition,
        float enemyHealth,
        float enemyMaxHealth,
        bool playerIsDashing,
        MeleeAttackComponent playerAttack,
        Viewport viewport)
    {
        var transform = camera.CreateTransform(viewport);
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            transformMatrix: transform);

        for (var tileY = 0; tileY < MapSize; tileY++)
        {
            for (var tileX = 0; tileX < MapSize; tileX++)
            {
                var isPath = IsPathTile(tileX, tileY);
                var tileIndex = (tileX * 31 + tileY * 17);
                var texture = isPath
                    ? _pathTextures[tileIndex % _pathTextures.Length]
                    : _grassTextures[tileIndex % _grassTextures.Length];
                var palette = isPath ? PathPalette : GrassPalette;
                var tileColor = palette[(tileX * 7 + tileY * 13) % palette.Length];
                var destination = new Rectangle(
                    tileX * TilePixels,
                    tileY * TilePixels,
                    TilePixels,
                    TilePixels);

                _spriteBatch.Draw(texture, destination, tileColor);
            }
        }

        if (enemyWorldPosition.Y < playerWorldPosition.Y)
        {
            DrawEnemy(enemyWorldPosition, enemyHealth, enemyMaxHealth);
            DrawPlayer(playerWorldPosition, playerIsDashing);
        }
        else
        {
            DrawPlayer(playerWorldPosition, playerIsDashing);
            DrawEnemy(enemyWorldPosition, enemyHealth, enemyMaxHealth);
        }

        if (playerAttack.Phase == MeleeAttackPhase.Active)
        {
            DrawSlash(playerWorldPosition, playerAttack.ActiveDirection);
        }

        _spriteBatch.End();
    }

    public void Dispose()
    {
        _solidTexture.Dispose();
        _enemyTexture.Dispose();
        _playerTexture.Dispose();
        foreach (var texture in _grassTextures)
        {
            texture.Dispose();
        }

        foreach (var texture in _pathTextures)
        {
            texture.Dispose();
        }

        _spriteBatch.Dispose();
    }

    private void DrawPlayer(NumericsVector2 playerWorldPosition, bool isDashing)
    {
        var playerPosition = GetGroundAnchor(playerWorldPosition);
        _spriteBatch.Draw(
            _playerTexture,
            playerPosition,
            null,
            isDashing ? new Color(170, 220, 255) : Color.White,
            0f,
            new Vector2(PlayerSpriteWidth * 0.5f, PlayerSpriteHeight - 1f),
            PlayerSpriteScale,
            SpriteEffects.None,
            0f);
    }

    private void DrawEnemy(NumericsVector2 enemyWorldPosition, float currentHealth, float maxHealth)
    {
        var enemyPosition = GetGroundAnchor(enemyWorldPosition);
        _spriteBatch.Draw(
            _enemyTexture,
            enemyPosition,
            null,
            Color.White,
            0f,
            new Vector2(PlayerSpriteWidth * 0.5f, PlayerSpriteHeight - 1f),
            PlayerSpriteScale,
            SpriteEffects.None,
            0f);

        var barBounds = new Rectangle(
            (int)enemyPosition.X - 12,
            (int)enemyPosition.Y - 47,
            24,
            4);
        _spriteBatch.Draw(_solidTexture, barBounds, new Color(32, 24, 28));
        var healthRatio = Math.Clamp(currentHealth / maxHealth, 0f, 1f);
        var healthWidth = (int)MathF.Round(22f * healthRatio);
        if (healthWidth > 0)
        {
            var healthBounds = new Rectangle(barBounds.X + 1, barBounds.Y + 1, healthWidth, 2);
            _spriteBatch.Draw(_solidTexture, healthBounds, new Color(190, 46, 58));
        }
    }

    private void DrawSlash(NumericsVector2 playerWorldPosition, NumericsVector2 direction)
    {
        var groundAnchor = GetGroundAnchor(playerWorldPosition);
        var center = groundAnchor + new Vector2(direction.X * 6f, direction.Y * 6f - 20f);
        _spriteBatch.Draw(
            _solidTexture,
            center,
            null,
            new Color(255, 205, 184, 230),
            MathF.Atan2(direction.Y, direction.X),
            new Vector2(0f, 0.5f),
            new Vector2(18f, 4f),
            SpriteEffects.None,
            0f);
    }

    private static Vector2 GetGroundAnchor(NumericsVector2 worldPosition)
    {
        var position = TopDownMath.WorldToScreen(worldPosition, TileSize) + TileSize * 0.5f;
        return new Vector2(MathF.Round(position.X), MathF.Round(position.Y));
    }

    private static bool IsPathTile(int tileX, int tileY)
    {
        var verticalPath = tileY < MapSize / 2 && Math.Abs(tileX - MapSize / 2) <= 1;
        var horizontalPath = tileX >= MapSize / 2 && Math.Abs(tileY - MapSize / 2) <= 1;
        return verticalPath || horizontalPath;
    }

    private static Texture2D CreateSurfaceTexture(GraphicsDevice graphicsDevice, int seed, bool isPath)
    {
        const int textureSize = 16;
        var texture = new Texture2D(graphicsDevice, textureSize, textureSize);
        var pixels = new Color[textureSize * textureSize];

        for (var y = 0; y < textureSize; y++)
        {
            for (var x = 0; x < textureSize; x++)
            {
                var pattern = (x * 17 + y * 31 + seed * 13) % 37;
                var color = isPath
                    ? GetPathPixelColor(x, y, pattern)
                    : GetGrassPixelColor(pattern);
                pixels[y * textureSize + x] = color;
            }
        }

        texture.SetData(pixels);
        return texture;
    }

    private static Color GetGrassPixelColor(int pattern)
    {
        return pattern switch
        {
            0 or 1 => new Color(185, 204, 157),
            2 or 3 or 4 => new Color(220, 224, 185),
            5 => new Color(155, 181, 133),
            _ => Color.White
        };
    }

    private static Color GetPathPixelColor(int x, int y, int pattern)
    {
        var rowOffset = (y / 8 % 2) * 4;
        if (y % 8 == 0 || (x + rowOffset) % 8 == 0)
        {
            return new Color(166, 157, 139);
        }

        return pattern switch
        {
            0 or 1 => new Color(208, 190, 161),
            2 or 3 => new Color(226, 205, 174),
            _ => Color.White
        };
    }

    private static Texture2D CreateActorTexture(GraphicsDevice graphicsDevice, bool isEnemy)
    {
        var texture = new Texture2D(graphicsDevice, PlayerSpriteWidth, PlayerSpriteHeight);
        var pixels = new Color[PlayerSpriteWidth * PlayerSpriteHeight];

        for (var y = 0; y < PlayerSprite.Length; y++)
        {
            for (var x = 0; x < PlayerSprite[y].Length; x++)
            {
                pixels[y * PlayerSpriteWidth + x] = PlayerSprite[y][x] switch
                {
                    'X' => new Color(24, 18, 26),
                    'S' => isEnemy ? new Color(161, 179, 133) : new Color(204, 169, 147),
                    'R' => isEnemy ? new Color(46, 73, 48) : new Color(94, 24, 40),
                    'C' => isEnemy ? new Color(113, 145, 66) : new Color(156, 37, 55),
                    'G' => isEnemy ? new Color(48, 56, 43) : new Color(57, 48, 48),
                    _ => Color.Transparent
                };
            }
        }

        texture.SetData(pixels);
        return texture;
    }
}
