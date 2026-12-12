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
    private const float ActorSpriteScale = 1f;
    private const float FallbackSpriteScale = 2f;
    private const int ShadowWidth = 28;
    private const int ShadowHeight = 12;

    private static readonly NumericsVector2 TileSize = new(TilePixels, TilePixels);

    private readonly QueryDescription _obstacleQuery =
        new QueryDescription().WithAll<PositionComponent, AabbColliderComponent>();
    private readonly QueryDescription _actorQuery =
        new QueryDescription().WithAll<PositionComponent, HealthComponent, FactionComponent, AnimationComponent>();
    private readonly QueryDescription _pickupQuery =
        new QueryDescription().WithAll<PositionComponent, QuestItemPickupComponent>();
    private readonly QueryDescription _propQuery =
        new QueryDescription().WithAll<PositionComponent, PropComponent>();
    private readonly QueryDescription _roofQuery =
        new QueryDescription().WithAll<BuildingRoofZoneComponent>();
    private readonly QueryDescription _projectileQuery =
        new QueryDescription().WithAll<PositionComponent, ProjectileComponent>();
    private readonly List<RenderProxy> _renderQueue = new();
    private readonly List<RoofProxy> _roofZones = new();
    private readonly List<ProjectileProxy> _projectiles = new();
    private WorldMapDefinition? _worldMap;
    private readonly Comparison<RenderProxy> _depthComparison = (left, right) => left.Depth.CompareTo(right.Depth);
    private readonly ForEach _collectObstacle;
    private readonly ForEach _collectActor;
    private readonly ForEach _collectPickup;
    private readonly ForEach _collectProp;
    private readonly ForEach _collectRoof;
    private readonly ForEach _collectProjectile;

    private readonly SpriteBatch _spriteBatch;
    private readonly ProceduralEnvironmentAtlas _environmentAtlas;
    private readonly ProceduralEntityTextures _entityTextures;
    private readonly CharacterSpriteAtlas _playerAtlas;
    private readonly CharacterSpriteAtlas _enemyAtlas;
    private readonly LayeredCharacterRenderer _layeredCharacterRenderer;
    private readonly Texture2D _solidTexture;
    private readonly Texture2D _shadowTexture;

    private ArchWorld? _activeWorld;
    private float _elapsedTotalSeconds;
    private Color _atmosphereTint = GothicPalette.MoonlightTint;

    public TopDownMapRenderer(
        GraphicsDevice graphicsDevice,
        LayeredCharacterRenderer layeredCharacterRenderer,
        ProceduralEnvironmentAtlas environmentAtlas,
        ProceduralEntityTextures entityTextures)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _layeredCharacterRenderer = layeredCharacterRenderer ?? throw new ArgumentNullException(nameof(layeredCharacterRenderer));
        _environmentAtlas = environmentAtlas ?? throw new ArgumentNullException(nameof(environmentAtlas));
        _entityTextures = entityTextures ?? throw new ArgumentNullException(nameof(entityTextures));

        _spriteBatch = new SpriteBatch(graphicsDevice);
        _playerAtlas = CharacterSpriteAtlas.CreateProcedural(graphicsDevice, isEnemy: false);
        _enemyAtlas = CharacterSpriteAtlas.CreateProcedural(graphicsDevice, isEnemy: true);
        _solidTexture = new Texture2D(graphicsDevice, 1, 1);
        _solidTexture.SetData([Color.White]);
        _shadowTexture = CreateShadowTexture(graphicsDevice);

        _collectObstacle = CollectObstacle;
        _collectActor = CollectActor;
        _collectPickup = CollectPickup;
        _collectProp = CollectProp;
        _collectRoof = CollectRoof;
        _collectProjectile = CollectProjectile;
    }

    public void SetWorldMap(WorldMapDefinition? worldMap)
    {
        _worldMap = worldMap;
    }

    /// <summary>
    /// Ground blood decals and droplets drawn directly above the floor tiles but
    /// below every depth-sorted actor and prop.
    /// </summary>
    public BloodEffectsRenderer? BloodEffects { get; set; }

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
        _roofZones.Clear();
        _projectiles.Clear();

        _atmosphereTint = MoonCycleSystem.TryGetActivePhase(world, out var moonPhase) &&
                          moonPhase == MoonPhase.BloodMoon
            ? GothicPalette.BloodMoonTint
            : GothicPalette.MoonlightTint;

        try
        {
            world.Query(in _obstacleQuery, _collectObstacle);
            world.Query(in _propQuery, _collectProp);
            world.Query(in _pickupQuery, _collectPickup);
            world.Query(in _actorQuery, _collectActor);
            world.Query(in _roofQuery, _collectRoof);
            world.Query(in _projectileQuery, _collectProjectile);
        }
        finally
        {
            _activeWorld = null;
        }

        _renderQueue.Sort(_depthComparison);

        var transform = camera.CreateTransform(viewport);

        // Pass 1: ground and floor tiles never occlude actors because they are
        // drawn in their own batch and no layer depth is used here.
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            transformMatrix: transform);
        DrawGroundTiles(camera, viewport);
        BloodEffects?.Draw(_spriteBatch);
        _spriteBatch.End();

        // Pass 2: props, obstacles, pickups, player, NPCs and enemies, sorted by
        // world Y into the normalised [0.1, 0.8] depth band and drawn in full alpha.
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            transformMatrix: transform);
        foreach (var item in _renderQueue)
        {
            if (item.IsProp)
            {
                DrawProp(item);
            }
            else if (item.IsObstacle)
            {
                DrawObstacle(item.Position, item.HalfExtents);
            }
            else if (item.IsPickup)
            {
                DrawPickup(item);
            }
            else
            {
                DrawActor(item);
            }
        }

        DrawProjectiles();
        _spriteBatch.End();

        // Pass 3: building roof overlay, after every standing entity.
        if (_roofZones.Count > 0)
        {
            _spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                transformMatrix: transform);
            DrawRoofOverlays();
            _spriteBatch.End();
        }
    }

    public void Dispose()
    {
        _shadowTexture.Dispose();
        _solidTexture.Dispose();
        _enemyAtlas.Dispose();
        _playerAtlas.Dispose();
        _spriteBatch.Dispose();
    }

    private static Texture2D CreateShadowTexture(GraphicsDevice graphicsDevice)
    {
        var pixels = new Color[ShadowWidth * ShadowHeight];
        var centerX = (ShadowWidth - 1) * 0.5f;
        var centerY = (ShadowHeight - 1) * 0.5f;
        for (var y = 0; y < ShadowHeight; y++)
        {
            for (var x = 0; x < ShadowWidth; x++)
            {
                var dx = (x - centerX) / centerX;
                var dy = (y - centerY) / centerY;
                var distance = dx * dx + dy * dy;
                if (distance > 1f)
                {
                    continue;
                }

                var alpha = (byte)Math.Clamp(0x73 * (1f - distance * 0.65f), 0f, 255f);
                pixels[y * ShadowWidth + x] = new Color(
                    GothicPalette.ContactShadow.R,
                    GothicPalette.ContactShadow.G,
                    GothicPalette.ContactShadow.B,
                    alpha);
            }
        }

        var texture = new Texture2D(graphicsDevice, ShadowWidth, ShadowHeight);
        texture.SetData(pixels);
        return texture;
    }

    private void DrawContactShadow(Vector2 groundAnchor)
    {
        _spriteBatch.Draw(
            _shadowTexture,
            new Rectangle(
                (int)MathF.Round(groundAnchor.X) - ShadowWidth / 2,
                (int)MathF.Round(groundAnchor.Y) - ShadowHeight / 2 - 1,
                ShadowWidth,
                ShadowHeight),
            Color.White);
    }

    private void DrawContactShadow(int centerX, int bottomY)
    {
        _spriteBatch.Draw(
            _shadowTexture,
            new Rectangle(
                centerX - ShadowWidth / 2,
                bottomY - ShadowHeight / 2,
                ShadowWidth,
                ShadowHeight),
            Color.White);
    }

    private void CollectObstacle(Entity entity)
    {
        var world = _activeWorld!;
        if (world.Has<PropComponent>(entity))
        {
            return;
        }

        var position = world.Get<PositionComponent>(entity).Value;
        var halfExtents = world.Get<AabbColliderComponent>(entity).HalfExtents;
        _renderQueue.Add(new RenderProxy
        {
            IsObstacle = true,
            Position = position,
            HalfExtents = halfExtents,
            Depth = NormalizeDepth(position.Y + halfExtents.Y)
        });
    }

    private void CollectProp(Entity entity)
    {
        var world = _activeWorld!;
        var position = world.Get<PositionComponent>(entity).Value;
        var kind = world.Get<PropComponent>(entity).Kind;
        var hasSprite = false;
        Rectangle source = default;
        if (!string.IsNullOrWhiteSpace(kind))
        {
            hasSprite = _environmentAtlas.TryGetSource(kind, out source);
        }

        _renderQueue.Add(new RenderProxy
        {
            IsProp = true,
            HasPropSprite = hasSprite,
            PropTexture = hasSprite ? _environmentAtlas.Texture : null,
            PropSource = source,
            Position = position,
            Depth = NormalizeDepth(position.Y) + 0.01f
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
        EntitySpriteSheet? sheet = null;
        var hasSprite = world.Has<SpriteComponent>(entity) &&
                        _entityTextures.TryGetSheet(world.Get<SpriteComponent>(entity).TextureKey, out sheet);

        _renderQueue.Add(new RenderProxy
        {
            IsPickup = true,
            HasSprite = hasSprite,
            SpriteTexture = hasSprite ? sheet!.Texture : null,
            SpriteSource = hasSprite ? sheet!.SourceRectangle : default,
            Position = position,
            Depth = NormalizeDepth(position.Y) - 0.05f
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
        EntitySpriteSheet? sheet = null;
        var hasSprite = world.Has<SpriteComponent>(entity) &&
                        _entityTextures.TryGetSheet(world.Get<SpriteComponent>(entity).TextureKey, out sheet);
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

        var hasAttack = world.Has<MeleeAttackComponent>(entity);
        var attack = hasAttack ? world.Get<MeleeAttackComponent>(entity) : default;
        var dashDirection = world.Has<DashComponent>(entity)
            ? world.Get<DashComponent>(entity).Direction
            : NumericsVector2.Zero;

        var hasAppearance = world.Has<CharacterAppearanceComponent>(entity);
        var identity = world.Has<CharacterIdentityComponent>(entity)
            ? world.Get<CharacterIdentityComponent>(entity)
            : default;
        var gender = world.Has<CharacterIdentityComponent>(entity)
            ? identity.Gender
            : CharacterGender.Male;

        // Humanoid actors use the proportional 32x48 layer system instead of a
        // blocky monster sprite, even when they also carry a sprite component.
        hasSprite = hasSprite && !hasAppearance;

        _renderQueue.Add(new RenderProxy
        {
            IsObstacle = false,
            IsEnemy = faction == Faction.Enemy,
            HasSprite = hasSprite,
            SpriteTexture = hasSprite ? sheet!.Texture : null,
            SpriteSource = hasSprite ? sheet!.GetSourceRectangle(animation) : default,
            Position = position,
            Animation = animation,
            HasAppearance = hasAppearance,
            Appearance = hasAppearance ? world.Get<CharacterAppearanceComponent>(entity) : default,
            Identity = hasAppearance ? identity : default,
            Gender = gender,
            Health = health.Current,
            MaxHealth = health.Max,
            IsDashing = isDashing,
            DashDirection = dashDirection,
            IsStaggered = isStaggered,
            StaggerRatio = staggerRatio,
            HasAttack = hasAttack,
            Attack = attack,
            UsesSilverWeapon = hasSprite && IsSilverWeaponKey(sheet?.TextureKey),
            Depth = NormalizeDepth(position.Y)
        });
    }

    private void CollectProjectile(Entity entity)
    {
        var world = _activeWorld!;
        var projectile = world.Get<ProjectileComponent>(entity);
        var direction = projectile.Direction;
        var lengthSquared = direction.X * direction.X + direction.Y * direction.Y;
        if (lengthSquared > 0.0001f)
        {
            var length = MathF.Sqrt(lengthSquared);
            direction = new NumericsVector2(direction.X / length, direction.Y / length);
        }
        else
        {
            direction = NumericsVector2.UnitX;
        }

        _projectiles.Add(new ProjectileProxy
        {
            Position = world.Get<PositionComponent>(entity).Value,
            Direction = direction,
            IsCrimson = projectile.OwnerFaction == (int)Faction.Player
        });
    }

    private void DrawProjectiles()
    {
        foreach (var projectile in _projectiles)
        {
            var center = TopDownMath.WorldToScreen(projectile.Position, TileSize) + TileSize * 0.5f;
            var pixelX = (int)MathF.Round(center.X);
            var pixelY = (int)MathF.Round(center.Y);

            var glowColor = projectile.IsCrimson
                ? Multiply(new Color(196, 26, 54, 128), _atmosphereTint)
                : Multiply(new Color(96, 44, 168, 128), _atmosphereTint);
            var coreColor = projectile.IsCrimson
                ? new Color(255, 96, 116)
                : new Color(196, 138, 255);
            var trailColor = projectile.IsCrimson
                ? new Color(150, 18, 44)
                : new Color(72, 30, 132);

            _spriteBatch.Draw(_solidTexture, new Rectangle(pixelX - 4, pixelY - 4, 8, 8), glowColor);
            _spriteBatch.Draw(
                _solidTexture,
                new Rectangle(
                    pixelX - (int)MathF.Round(projectile.Direction.X * 7f) - 1,
                    pixelY - (int)MathF.Round(projectile.Direction.Y * 7f) - 1,
                    2,
                    2),
                trailColor);
            _spriteBatch.Draw(_solidTexture, new Rectangle(pixelX - 2, pixelY - 2, 4, 4), coreColor);
        }
    }

    private void CollectRoof(Entity entity)
    {
        var zone = _activeWorld!.Get<BuildingRoofZoneComponent>(entity);
        _roofZones.Add(new RoofProxy
        {
            BuildingId = zone.BuildingId,
            MinX = zone.MinX,
            MinY = zone.MinY,
            MaxX = zone.MaxX,
            MaxY = zone.MaxY,
            Alpha = Math.Clamp(zone.CurrentAlpha, 0f, 1f)
        });
    }

    private float NormalizeDepth(float worldY)
    {
        var bounds = GetWorldBounds();
        var span = MathF.Max(1f, bounds.MaxY - bounds.MinY);
        var normalized = Math.Clamp((worldY - bounds.MinY) / span, 0f, 1f);
        return 0.1f + 0.7f * normalized;
    }

    private void DrawRoofOverlays()
    {
        foreach (var roof in _roofZones)
        {
            var alpha = (byte)Math.Clamp(roof.Alpha * 255f, 0f, 255f);
            if (alpha == 0)
            {
                continue;
            }

            var roofKey = (roof.BuildingId & 1) == 0 ? "tile_roof_thatch" : "tile_roof_slate";
            if (!_environmentAtlas.TryGetSource(roofKey, out var source))
            {
                continue;
            }

            var tint = new Color(_atmosphereTint.R, _atmosphereTint.G, _atmosphereTint.B, alpha);
            var minX = (int)MathF.Floor(roof.MinX);
            var minY = (int)MathF.Floor(roof.MinY);
            var maxX = (int)MathF.Ceiling(roof.MaxX);
            var maxY = (int)MathF.Ceiling(roof.MaxY);
            for (var tileY = minY; tileY < maxY; tileY++)
            {
                for (var tileX = minX; tileX < maxX; tileX++)
                {
                    var screenPosition = TopDownMath.WorldToScreen(new NumericsVector2(tileX, tileY), TileSize);
                    _spriteBatch.Draw(
                        _environmentAtlas.Texture,
                        new Rectangle((int)screenPosition.X, (int)screenPosition.Y, TilePixels, TilePixels),
                        source,
                        tint,
                        0f,
                        Vector2.Zero,
                        SpriteEffects.None,
                        0.9f);
                }
            }
        }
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

                    var source = _environmentAtlas.GetTileSource(tileId);
                    var screenPosition = TopDownMath.WorldToScreen(new NumericsVector2(tileX, tileY), TileSize);
                    _spriteBatch.Draw(
                        _environmentAtlas.Texture,
                        new Rectangle((int)screenPosition.X, (int)screenPosition.Y, TilePixels, TilePixels),
                        source,
                        _atmosphereTint);
                }
            }
            return;
        }

        const int mapSize = 32;
        for (var tileY = 0; tileY < mapSize; tileY++)
        {
            for (var tileX = 0; tileX < mapSize; tileX++)
            {
                var tileId = IsPathTile(tileX, tileY) ? TileCatalog.Path : TileCatalog.Grass;
                var source = _environmentAtlas.GetTileSource(tileId);
                var worldPosition = new NumericsVector2(tileX, tileY);
                var screenPosition = TopDownMath.WorldToScreen(worldPosition, TileSize);
                _spriteBatch.Draw(
                    _environmentAtlas.Texture,
                    new Rectangle((int)screenPosition.X, (int)screenPosition.Y, TilePixels, TilePixels),
                    source,
                    _atmosphereTint);
            }
        }
    }

    private void DrawPickup(RenderProxy pickup)
    {
        var center = TopDownMath.WorldToScreen(pickup.Position, TileSize) + TileSize * 0.5f;
        DrawContactShadow(new Vector2(center.X, center.Y));

        if (pickup.HasSprite && pickup.SpriteTexture is not null)
        {
            _spriteBatch.Draw(
                pickup.SpriteTexture,
                center,
                pickup.SpriteSource,
                _atmosphereTint,
                0f,
                new Vector2(pickup.SpriteSource.Width * 0.5f, pickup.SpriteSource.Height - 1f),
                ActorSpriteScale,
                SpriteEffects.None,
                0f);
            return;
        }

        var bounds = new Rectangle((int)MathF.Round(center.X - 6f), (int)MathF.Round(center.Y - 10f), 12, 16);
        _spriteBatch.Draw(_solidTexture, bounds, Multiply(new Color(110, 30, 38), _atmosphereTint));
        _spriteBatch.Draw(
            _solidTexture,
            new Rectangle(bounds.X + 2, bounds.Y + 2, 8, 10),
            Multiply(new Color(180, 60, 72), _atmosphereTint));
        _spriteBatch.Draw(
            _solidTexture,
            new Rectangle(bounds.X + 4, bounds.Y + 4, 4, 3),
            Multiply(new Color(220, 180, 190), _atmosphereTint));
    }

    private void DrawProp(RenderProxy prop)
    {
        var basePoint = TopDownMath.WorldToScreen(prop.Position, TileSize) +
            new NumericsVector2(TilePixels * 0.5f, TilePixels);
        var anchor = new Vector2(MathF.Round(basePoint.X), MathF.Round(basePoint.Y));
        DrawContactShadow(new Vector2(anchor.X, anchor.Y - 2f));

        if (prop.HasPropSprite && prop.PropTexture is not null)
        {
            _spriteBatch.Draw(
                prop.PropTexture,
                anchor,
                prop.PropSource,
                _atmosphereTint,
                0f,
                new Vector2(prop.PropSource.Width * 0.5f, prop.PropSource.Height - 1f),
                1f,
                SpriteEffects.None,
                0f);
            return;
        }

        var bounds = new Rectangle((int)anchor.X - 12, (int)anchor.Y - 24, 24, 24);
        _spriteBatch.Draw(_solidTexture, bounds, Multiply(new Color(64, 60, 74), _atmosphereTint));
    }

    private void DrawObstacle(NumericsVector2 worldPosition, NumericsVector2 halfExtents)
    {
        var center = TopDownMath.WorldToScreen(worldPosition, TileSize) + TileSize * 0.5f;
        var width = (int)MathF.Round(halfExtents.X * 2f * TilePixels);
        var height = (int)MathF.Round(halfExtents.Y * 2f * TilePixels);
        var left = (int)MathF.Round(center.X - width * 0.5f);
        var top = (int)MathF.Round(center.Y - height * 0.5f);

        DrawContactShadow((int)MathF.Round(center.X), top + height);
        _spriteBatch.Draw(
            _solidTexture,
            new Rectangle(left, top, width, height),
            Multiply(new Color(36, 33, 44), _atmosphereTint));
        _spriteBatch.Draw(
            _solidTexture,
            new Rectangle(left + 2, top + 2, Math.Max(1, width - 4), Math.Max(1, height - 6)),
            Multiply(new Color(64, 60, 74), _atmosphereTint));
        _spriteBatch.Draw(
            _solidTexture,
            new Rectangle(left + 4, top + 4, Math.Max(1, width - 8), Math.Max(1, height / 3)),
            Multiply(new Color(86, 81, 98), _atmosphereTint));
    }

    private void DrawActor(RenderProxy actor)
    {
        var groundAnchor = GetGroundAnchor(actor.Position);
        DrawContactShadow(groundAnchor);

        var tint = _atmosphereTint;
        if (actor.IsDashing)
        {
            tint = Multiply(new Color(170, 220, 255), _atmosphereTint);
        }
        else if (actor.IsStaggered)
        {
            var pulse = 0.65f + 0.35f * MathF.Sin(_elapsedTotalSeconds * 14f);
            tint = Multiply(new Color(255, (byte)(120 * pulse), (byte)(120 * pulse)), _atmosphereTint);
        }

        var slashColor = actor.UsesSilverWeapon
            ? new Color((byte)214, (byte)236, (byte)255, (byte)230)
            : new Color((byte)255, (byte)66, (byte)88, (byte)230);

        if (actor.IsDashing && actor.HasSprite && actor.SpriteTexture is not null)
        {
            // Two trailing mist afterimages behind the stretched dash silhouette.
            var origin = new Vector2(actor.SpriteSource.Width * 0.5f, actor.SpriteSource.Height - 1f);
            for (var ghostIndex = 2; ghostIndex >= 1; ghostIndex--)
            {
                var offset = actor.DashDirection * (-ghostIndex * 6f);
                var ghostTint = Multiply(tint, new Color((byte)255, (byte)255, (byte)255, (byte)(40 + ghostIndex * 35)));
                _spriteBatch.Draw(
                    actor.SpriteTexture,
                    groundAnchor + new Vector2(offset.X, offset.Y),
                    actor.SpriteSource,
                    ghostTint,
                    0f,
                    origin,
                    ActorSpriteScale,
                    SpriteEffects.None,
                    0f);
            }
        }

        if (actor.HasSprite && actor.SpriteTexture is not null)
        {
            _spriteBatch.Draw(
                actor.SpriteTexture,
                groundAnchor,
                actor.SpriteSource,
                tint,
                0f,
                new Vector2(actor.SpriteSource.Width * 0.5f, actor.SpriteSource.Height - 1f),
                ActorSpriteScale,
                SpriteEffects.None,
                0f);

            if (actor.HasAttack && actor.Attack.Phase == MeleeAttackPhase.Active)
            {
                _layeredCharacterRenderer.DrawSlashArc(
                    _spriteBatch,
                    groundAnchor,
                    actor.Attack.ActiveDirection,
                    actor.Attack.Range,
                    actor.Attack.HalfAngleRadians,
                    slashColor,
                    ActorSpriteScale);
            }
        }
        else if (actor.HasAppearance)
        {
            _layeredCharacterRenderer.Draw(
                _spriteBatch,
                actor.Animation,
                actor.Appearance,
                actor.Identity,
                actor.Gender,
                groundAnchor,
                ActorSpriteScale,
                actor.Depth,
                tint,
                actor.Attack,
                slashColor);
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
                FallbackSpriteScale,
                SpriteEffects.None,
                0f);

            if (actor.HasAttack && actor.Attack.Phase == MeleeAttackPhase.Active)
            {
                _layeredCharacterRenderer.DrawSlashArc(
                    _spriteBatch,
                    groundAnchor,
                    actor.Attack.ActiveDirection,
                    actor.Attack.Range,
                    actor.Attack.HalfAngleRadians,
                    slashColor,
                    FallbackSpriteScale);
            }
        }

        if (actor.IsEnemy)
        {
            DrawEnemyBars(groundAnchor, actor.Health, actor.MaxHealth, actor.IsStaggered, actor.StaggerRatio);
        }

    }

    private static bool IsSilverWeaponKey(string? textureKey)
    {
        return textureKey is not null &&
               (textureKey.StartsWith("enemy_witch_hunter", StringComparison.Ordinal) ||
                textureKey.StartsWith("enemy_huntmaster", StringComparison.Ordinal));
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
            (int)groundAnchor.Y - 55,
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

    private static Vector2 GetGroundAnchor(NumericsVector2 worldPosition)
    {
        var position = TopDownMath.WorldToScreen(worldPosition, TileSize) + TileSize * 0.5f;
        return new Vector2(MathF.Round(position.X), MathF.Round(position.Y));
    }

    private static Color Multiply(Color color, Color tint)
    {
        return new Color(
            (byte)(color.R * tint.R / 255),
            (byte)(color.G * tint.G / 255),
            (byte)(color.B * tint.B / 255),
            (byte)(color.A * tint.A / 255));
    }

    private static bool IsPathTile(int tileX, int tileY)
    {
        const int mapSize = 32;
        var verticalPath = tileY < mapSize / 2 && Math.Abs(tileX - mapSize / 2) <= 1;
        var horizontalPath = tileX >= mapSize / 2 && Math.Abs(tileY - mapSize / 2) <= 1;
        return verticalPath || horizontalPath;
    }

    private struct RoofProxy
    {
        public int BuildingId;
        public float MinX;
        public float MinY;
        public float MaxX;
        public float MaxY;
        public float Alpha;
    }

    private struct ProjectileProxy
    {
        public NumericsVector2 Position;
        public NumericsVector2 Direction;
        public bool IsCrimson;
    }

    private struct RenderProxy
    {
        public bool IsObstacle;
        public bool IsProp;
        public bool IsPickup;
        public bool HasPropSprite;
        public Texture2D? PropTexture;
        public Rectangle PropSource;
        public bool IsEnemy;
        public bool HasSprite;
        public Texture2D? SpriteTexture;
        public Rectangle SpriteSource;
        public NumericsVector2 Position;
        public NumericsVector2 HalfExtents;
        public AnimationComponent Animation;
        public bool HasAppearance;
        public CharacterAppearanceComponent Appearance;
        public CharacterIdentityComponent Identity;
        public CharacterGender Gender;
        public float Health;
        public float MaxHealth;
        public bool IsDashing;
        public bool IsStaggered;
        public float StaggerRatio;
        public bool HasAttack;
        public MeleeAttackComponent Attack;
        public bool UsesSilverWeapon;
        public NumericsVector2 DashDirection;
        public float Depth;
    }
}
