using Arch.Core;
using BloodPact.Core.Content;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.TopDown;
using BloodPact.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ArchWorld = Arch.Core.World;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client.Rendering;

public sealed class TopDownMapRenderer : IDisposable
{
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
    private readonly QueryDescription _pickupQuery =
        new QueryDescription().WithAll<PositionComponent, QuestItemPickupComponent>();
    private readonly List<RenderProxy> _renderQueue = new();
    private WorldMapDefinition? _worldMap;
    private readonly Comparison<RenderProxy> _depthComparison = (left, right) => left.Depth.CompareTo(right.Depth);
    private readonly ForEach _collectObstacle;
    private readonly ForEach _collectActor;
    private readonly ForEach _collectPickup;

    private readonly SpriteBatch _spriteBatch;
    private readonly Texture2D[] _grassTextures;
    private readonly Texture2D[] _pathTextures;
    private readonly CharacterSpriteAtlas _playerAtlas;
    private readonly CharacterSpriteAtlas _enemyAtlas;
    private readonly LayeredCharacterRenderer _layeredCharacterRenderer;
    private readonly Texture2D _solidTexture;

    private ArchWorld? _activeWorld;
    private float _elapsedTotalSeconds;

    public TopDownMapRenderer(GraphicsDevice graphicsDevice, LayeredCharacterRenderer layeredCharacterRenderer)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _layeredCharacterRenderer = layeredCharacterRenderer ?? throw new ArgumentNullException(nameof(layeredCharacterRenderer));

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
        _collectPickup = CollectPickup;
    }

    public void SetWorldMap(WorldMapDefinition? worldMap)
    {
        _worldMap = worldMap;
    }

    public (float MinX, float MinY, float MaxX, float MaxY) GetWorldBounds()
    {
        return _worldMap?.GetWorldBounds() ?? (0f, 0f, ChunkData.Width, ChunkData.Height);
    }

    public void Draw(
        FollowCamera camera,
        ArchWorld world,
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
            world.Query(in _pickupQuery, _collectPickup);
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

        DrawGroundTiles(camera, viewport);

        foreach (var item in _renderQueue)
        {
            if (item.IsObstacle)
            {
                DrawObstacle(item.Position, item.HalfExtents);
            }
            else if (item.IsPickup)
            {
                DrawPickup(item.Position);
            }
            else
            {
                DrawActor(item);
            }
        }

        _spriteBatch.End();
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

    private void CollectPickup(Entity entity)
    {
        var world = _activeWorld!;
        var pickup = world.Get<QuestItemPickupComponent>(entity);
        if (pickup.Collected)
        {
            return;
        }

        var position = world.Get<PositionComponent>(entity).Value;
        _renderQueue.Add(new RenderProxy
        {
            IsPickup = true,
            Position = position,
            Depth = TopDownMath.GetDepth(position) - 0.05f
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

        var hasAppearance = world.Has<CharacterAppearanceComponent>(entity);
        var gender = world.Has<CharacterIdentityComponent>(entity)
            ? world.Get<CharacterIdentityComponent>(entity).Gender
            : CharacterGender.Male;

        _renderQueue.Add(new RenderProxy
        {
            IsObstacle = false,
            IsEnemy = faction == Faction.Enemy,
            Position = position,
            Animation = animation,
            HasAppearance = hasAppearance,
            Appearance = hasAppearance ? world.Get<CharacterAppearanceComponent>(entity) : default,
            Gender = gender,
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

    private void DrawGroundTiles(FollowCamera camera, Viewport viewport)
    {
        if (_worldMap is not null)
        {
            var bounds = _worldMap.GetWorldBounds();
            var topLeft = camera.ScreenToWorld(Vector2.Zero, viewport);
            var bottomRight = camera.ScreenToWorld(new Vector2(viewport.Width, viewport.Height), viewport);
            var visibleMinX = (int)MathF.Floor(MathF.Min(topLeft.X, bottomRight.X) / TilePixels) - 1;
            var visibleMaxX = (int)MathF.Ceiling(MathF.Max(topLeft.X, bottomRight.X) / TilePixels) + 1;
            var visibleMinY = (int)MathF.Floor(MathF.Min(topLeft.Y, bottomRight.Y) / TilePixels) - 1;
            var visibleMaxY = (int)MathF.Ceiling(MathF.Max(topLeft.Y, bottomRight.Y) / TilePixels) + 1;

            var minX = Math.Max((int)bounds.MinX, visibleMinX);
            var minY = Math.Max((int)bounds.MinY, visibleMinY);
            var maxX = Math.Min((int)bounds.MaxX, visibleMaxX);
            var maxY = Math.Min((int)bounds.MaxY, visibleMaxY);
            for (var tileY = minY; tileY < maxY; tileY++)
            {
                for (var tileX = minX; tileX < maxX; tileX++)
                {
                    if (!_worldMap.TryGetTile(tileX, tileY, out var tileId))
                    {
                        continue;
                    }

                    var isWall = tileId == TileCatalog.Wall;
                    var isPath = tileId == TileCatalog.Path;
                    var isStone = tileId == TileCatalog.StoneFloor || tileId == TileCatalog.ChapelFloor;
                    var palette = isStone ? PathPalette : (isPath ? PathPalette : GrassPalette);
                    var textureSet = isStone || isWall ? _pathTextures : (isPath ? _pathTextures : _grassTextures);
                    var variationIndex = Math.Abs(tileX * 7 + tileY * 11) % palette.Length;
                    var color = isStone ? new Color(96, 92, 102) : palette[variationIndex];
                    if (tileId == TileCatalog.GraveSoil) color = new Color(78, 58, 52);
                    if (tileId == TileCatalog.ChapelFloor) color = new Color(90, 84, 96);
                    if (isWall) color = new Color(30, 27, 36);
                    var texture = textureSet[Math.Abs(tileX * 3 + tileY * 5) % textureSet.Length];
                    var screenPosition = TopDownMath.WorldToScreen(new NumericsVector2(tileX, tileY), TileSize);
                    _spriteBatch.Draw(texture, new Rectangle((int)screenPosition.X, (int)screenPosition.Y, TilePixels, TilePixels), color);
                }
            }
            return;
        }

        const int mapSize = 32;
        for (var tileY = 0; tileY < mapSize; tileY++)
        {
            for (var tileX = 0; tileX < mapSize; tileX++)
            {
                var isPath = IsPathTile(tileX, tileY);
                var palette = isPath ? PathPalette : GrassPalette;
                var textureSet = isPath ? _pathTextures : _grassTextures;
                var variationIndex = (tileX * 7 + tileY * 11) % palette.Length;
                var color = palette[variationIndex];
                var texture = textureSet[(tileX * 3 + tileY * 5) % textureSet.Length];
                var worldPosition = new NumericsVector2(tileX, tileY);
                var screenPosition = TopDownMath.WorldToScreen(worldPosition, TileSize);
                _spriteBatch.Draw(texture, new Rectangle((int)screenPosition.X, (int)screenPosition.Y, TilePixels, TilePixels), color);
            }
        }
    }

    private void DrawPickup(NumericsVector2 worldPosition)
    {
        var center = TopDownMath.WorldToScreen(worldPosition, TileSize) + TileSize * 0.5f;
        var bounds = new Rectangle((int)MathF.Round(center.X - 6f), (int)MathF.Round(center.Y - 10f), 12, 16);
        _spriteBatch.Draw(_solidTexture, bounds, new Color(110, 30, 38));
        _spriteBatch.Draw(_solidTexture, new Rectangle(bounds.X + 2, bounds.Y + 2, 8, 10), new Color(180, 60, 72));
        _spriteBatch.Draw(_solidTexture, new Rectangle(bounds.X + 4, bounds.Y + 4, 4, 3), new Color(220, 180, 190));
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

        if (actor.HasAppearance)
        {
            _layeredCharacterRenderer.Draw(
                _spriteBatch,
                actor.Animation,
                actor.Appearance,
                actor.Gender,
                groundAnchor,
                ActorSpriteScale,
                actor.Depth,
                tint);
        }
        else
        {
            var atlas = actor.IsEnemy ? _enemyAtlas : _playerAtlas;
            var sourceRectangle = atlas.GetSourceRectangle(actor.Animation);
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
        }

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

    private static Vector2 GetGroundAnchor(NumericsVector2 worldPosition)
    {
        var position = TopDownMath.WorldToScreen(worldPosition, TileSize) + TileSize * 0.5f;
        return new Vector2(MathF.Round(position.X), MathF.Round(position.Y));
    }

    private static bool IsPathTile(int tileX, int tileY)
    {
        const int mapSize = 32;
        var verticalPath = tileY < mapSize / 2 && Math.Abs(tileX - mapSize / 2) <= 1;
        var horizontalPath = tileX >= mapSize / 2 && Math.Abs(tileY - mapSize / 2) <= 1;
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
        public bool IsPickup;
        public bool IsEnemy;
        public NumericsVector2 Position;
        public NumericsVector2 HalfExtents;
        public AnimationComponent Animation;
        public bool HasAppearance;
        public CharacterAppearanceComponent Appearance;
        public CharacterGender Gender;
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
