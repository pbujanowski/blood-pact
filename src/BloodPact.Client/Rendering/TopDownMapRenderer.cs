using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.TopDown;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ArchWorld = Arch.Core.World;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client.Rendering;

public sealed class TopDownMapRenderer : IDisposable
{
    private const int MapSize = 32;
    private const int TilePixels = 32;
    private const float ActorSpriteScale = 2f;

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

    private readonly QueryDescription _obstacleQuery =
        new QueryDescription().WithAll<PositionComponent, AabbColliderComponent>();
    private readonly QueryDescription _actorQuery =
        new QueryDescription().WithAll<PositionComponent, HealthComponent, FactionComponent, AnimationComponent>();
    private readonly List<RenderProxy> _renderQueue = new();
    private readonly Comparison<RenderProxy> _depthComparison = (left, right) => left.Depth.CompareTo(right.Depth);
    private readonly ForEach _collectObstacle;
    private readonly ForEach _collectActor;

    private readonly SpriteBatch _spriteBatch;
    private readonly Texture2D[] _grassTextures;
    private readonly Texture2D[] _pathTextures;
    private readonly CharacterSpriteAtlas _playerAtlas;
    private readonly CharacterSpriteAtlas _enemyAtlas;
    private readonly Texture2D _solidTexture;

    private ArchWorld? _activeWorld;
    private float _elapsedTotalSeconds;

    public TopDownMapRenderer(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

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
        _playerAtlas = CharacterSpriteAtlas.CreateProcedural(graphicsDevice, isEnemy: false);
        _enemyAtlas = CharacterSpriteAtlas.CreateProcedural(graphicsDevice, isEnemy: true);
        _solidTexture = new Texture2D(graphicsDevice, 1, 1);
        _solidTexture.SetData([Color.White]);

        _collectObstacle = CollectObstacle;
        _collectActor = CollectActor;
    }

    public void Draw(
        FollowCamera camera,
        ArchWorld world,
        Entity player,
        Viewport viewport,
        float totalSeconds)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(world);

        _elapsedTotalSeconds = totalSeconds;
        _activeWorld = world;
        _renderQueue.Clear();

        try
        {
            world.Query(in _obstacleQuery, _collectObstacle);
            world.Query(in _actorQuery, _collectActor);
        }
        finally
        {
            _activeWorld = null;
        }

        _renderQueue.Sort(_depthComparison);

        var transform = camera.CreateTransform(viewport);
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            transformMatrix: transform);

        DrawGroundTiles();

        foreach (var item in _renderQueue)
        {
            if (item.IsObstacle)
            {
                DrawObstacle(item.Position, item.HalfExtents);
            }
            else
            {
                DrawActor(item);
            }
        }

        _spriteBatch.End();

        DrawHudOverlay(world, player, viewport);
    }

    public void Dispose()
    {
        _solidTexture.Dispose();
        _enemyAtlas.Dispose();
        _playerAtlas.Dispose();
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

    private void CollectObstacle(Entity entity)
    {
        var world = _activeWorld!;
        var position = world.Get<PositionComponent>(entity).Value;
        var halfExtents = world.Get<AabbColliderComponent>(entity).HalfExtents;
        _renderQueue.Add(new RenderProxy
        {
            IsObstacle = true,
            Position = position,
            HalfExtents = halfExtents,
            Depth = TopDownMath.GetDepth(position + new NumericsVector2(0f, halfExtents.Y))
        });
    }

    private void CollectActor(Entity entity)
    {
        var world = _activeWorld!;
        var health = world.Get<HealthComponent>(entity);
        if (health.Current <= 0f)
        {
            return;
        }

        var position = world.Get<PositionComponent>(entity).Value;
        var faction = world.Get<FactionComponent>(entity).Value;
        var animation = world.Get<AnimationComponent>(entity);
        var isDashing = world.Has<DashComponent>(entity) &&
                        world.Get<DashComponent>(entity).RemainingSeconds > 0f;
        var isStaggered = world.Has<StaggerComponent>(entity) &&
                          world.Get<StaggerComponent>(entity).RemainingSeconds > 0f;
        var staggerRatio = 0f;
        if (isStaggered)
        {
            var stagger = world.Get<StaggerComponent>(entity);
            staggerRatio = Math.Clamp(stagger.RemainingSeconds / stagger.DurationSeconds, 0f, 1f);
        }

        var hasActiveSlash = false;
        var slashDirection = NumericsVector2.UnitX;
        if (world.Has<MeleeAttackComponent>(entity))
        {
            var attack = world.Get<MeleeAttackComponent>(entity);
            if (attack.Phase == MeleeAttackPhase.Active)
            {
                hasActiveSlash = true;
                slashDirection = attack.ActiveDirection;
            }
        }

        _renderQueue.Add(new RenderProxy
        {
            IsObstacle = false,
            IsEnemy = faction == Faction.Enemy,
            Position = position,
            Animation = animation,
            Health = health.Current,
            MaxHealth = health.Max,
            IsDashing = isDashing,
            IsStaggered = isStaggered,
            StaggerRatio = staggerRatio,
            HasActiveSlash = hasActiveSlash,
            SlashDirection = slashDirection,
            Depth = TopDownMath.GetDepth(position)
        });
    }

    private void DrawGroundTiles()
    {
        for (var tileY = 0; tileY < MapSize; tileY++)
        {
            for (var tileX = 0; tileX < MapSize; tileX++)
            {
                var isPath = IsPathTile(tileX, tileY);
                var tileIndex = tileX * 31 + tileY * 17;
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
    }

    private void DrawObstacle(NumericsVector2 worldPosition, NumericsVector2 halfExtents)
    {
        var center = TopDownMath.WorldToScreen(worldPosition, TileSize) + TileSize * 0.5f;
        var width = (int)MathF.Round(halfExtents.X * 2f * TilePixels);
        var height = (int)MathF.Round(halfExtents.Y * 2f * TilePixels);
        var left = (int)MathF.Round(center.X - width * 0.5f);
        var top = (int)MathF.Round(center.Y - height * 0.5f);

        _spriteBatch.Draw(_solidTexture, new Rectangle(left, top, width, height), new Color(36, 33, 44));
        _spriteBatch.Draw(_solidTexture, new Rectangle(left + 2, top + 2, Math.Max(1, width - 4), Math.Max(1, height - 6)), new Color(64, 60, 74));
        _spriteBatch.Draw(_solidTexture, new Rectangle(left + 4, top + 4, Math.Max(1, width - 8), Math.Max(1, height / 3)), new Color(86, 81, 98));
    }

    private void DrawActor(RenderProxy actor)
    {
        var atlas = actor.IsEnemy ? _enemyAtlas : _playerAtlas;
        var sourceRectangle = atlas.GetSourceRectangle(actor.Animation);
        var groundAnchor = GetGroundAnchor(actor.Position);

        var tint = Color.White;
        if (actor.IsDashing)
        {
            tint = new Color(170, 220, 255);
        }
        else if (actor.IsStaggered)
        {
            var pulse = 0.65f + 0.35f * MathF.Sin(_elapsedTotalSeconds * 14f);
            tint = new Color(255, (byte)(120 * pulse), (byte)(120 * pulse));
        }

        _spriteBatch.Draw(
            atlas.Texture,
            groundAnchor,
            sourceRectangle,
            tint,
            0f,
            new Vector2(CharacterSpriteAtlas.FrameWidth * 0.5f, CharacterSpriteAtlas.FrameHeight - 1f),
            ActorSpriteScale,
            SpriteEffects.None,
            0f);

        if (actor.IsEnemy)
        {
            DrawEnemyBars(groundAnchor, actor.Health, actor.MaxHealth, actor.IsStaggered, actor.StaggerRatio);
        }

        if (actor.HasActiveSlash)
        {
            var slashColor = actor.IsEnemy
                ? new Color(190, 240, 140, 220)
                : new Color(255, 205, 184, 230);
            DrawSlash(groundAnchor, actor.SlashDirection, slashColor);
        }
    }

    private void DrawEnemyBars(
        Vector2 groundAnchor,
        float currentHealth,
        float maxHealth,
        bool isStaggered,
        float staggerRatio)
    {
        var barBounds = new Rectangle(
            (int)groundAnchor.X - 12,
            (int)groundAnchor.Y - 47,
            24,
            4);
        _spriteBatch.Draw(_solidTexture, barBounds, new Color(32, 24, 28));
        var healthRatio = Math.Clamp(currentHealth / maxHealth, 0f, 1f);
        var healthWidth = (int)MathF.Round(22f * healthRatio);
        if (healthWidth > 0)
        {
            var healthColor = isStaggered ? new Color(242, 165, 65) : new Color(190, 46, 58);
            _spriteBatch.Draw(_solidTexture, new Rectangle(barBounds.X + 1, barBounds.Y + 1, healthWidth, 2), healthColor);
        }

        if (isStaggered)
        {
            var staggerBarBounds = new Rectangle(barBounds.X, barBounds.Y - 4, 24, 3);
            _spriteBatch.Draw(_solidTexture, staggerBarBounds, new Color(28, 16, 20));
            var staggerWidth = (int)MathF.Round(22f * staggerRatio);
            if (staggerWidth > 0)
            {
                _spriteBatch.Draw(
                    _solidTexture,
                    new Rectangle(staggerBarBounds.X + 1, staggerBarBounds.Y + 1, staggerWidth, 1),
                    new Color(230, 62, 88));
            }
        }
    }

    private void DrawSlash(Vector2 groundAnchor, NumericsVector2 direction, Color color)
    {
        var center = groundAnchor + new Vector2(direction.X * 6f, direction.Y * 6f - 20f);
        _spriteBatch.Draw(
            _solidTexture,
            center,
            null,
            color,
            MathF.Atan2(direction.Y, direction.X),
            new Vector2(0f, 0.5f),
            new Vector2(18f, 4f),
            SpriteEffects.None,
            0f);
    }

    private void DrawHudOverlay(ArchWorld world, Entity player, Viewport viewport)
    {
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        if (world.IsAlive(player))
        {
            if (world.Has<HealthComponent>(player))
            {
                var health = world.Get<HealthComponent>(player);
                DrawStatusBar(new Rectangle(16, 16, 180, 14), health.Current / health.Max, new Color(186, 44, 56));
            }

            if (world.Has<BloodPoolComponent>(player))
            {
                var blood = world.Get<BloodPoolComponent>(player);
                var frenzyActive = world.Has<BloodFrenzyComponent>(player) &&
                                   world.Get<BloodFrenzyComponent>(player).IsActive;
                var fillColor = frenzyActive
                    ? new Color(255, 72, 92)
                    : new Color(128, 22, 46);
                DrawStatusBar(new Rectangle(16, 36, 180, 12), blood.Current / blood.Max, fillColor);
            }
        }

        if (MoonCycleSystem.TryGetActivePhase(world, out var phase))
        {
            var moonColor = phase switch
            {
                MoonPhase.NewMoon => new Color(56, 62, 82),
                MoonPhase.Waxing => new Color(178, 188, 212),
                MoonPhase.BloodMoon => new Color(214, 42, 58),
                MoonPhase.Waning => new Color(114, 134, 174),
                _ => Color.White
            };

            var moonBounds = new Rectangle(viewport.Width - 40, 16, 24, 24);
            _spriteBatch.Draw(_solidTexture, moonBounds, new Color(24, 18, 26));
            _spriteBatch.Draw(
                _solidTexture,
                new Rectangle(moonBounds.X + 3, moonBounds.Y + 3, moonBounds.Width - 6, moonBounds.Height - 6),
                moonColor);
        }

        _spriteBatch.End();
    }

    private void DrawStatusBar(Rectangle bounds, float ratio, Color fillColor)
    {
        _spriteBatch.Draw(_solidTexture, bounds, new Color(20, 16, 24, 230));
        var innerWidth = Math.Max(0, (int)MathF.Round((bounds.Width - 4) * Math.Clamp(ratio, 0f, 1f)));
        if (innerWidth > 0)
        {
            _spriteBatch.Draw(
                _solidTexture,
                new Rectangle(bounds.X + 2, bounds.Y + 2, innerWidth, bounds.Height - 4),
                fillColor);
        }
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

    private struct RenderProxy
    {
        public bool IsObstacle;
        public bool IsEnemy;
        public NumericsVector2 Position;
        public NumericsVector2 HalfExtents;
        public AnimationComponent Animation;
        public float Health;
        public float MaxHealth;
        public bool IsDashing;
        public bool IsStaggered;
        public float StaggerRatio;
        public bool HasActiveSlash;
        public NumericsVector2 SlashDirection;
        public float Depth;
    }
}
