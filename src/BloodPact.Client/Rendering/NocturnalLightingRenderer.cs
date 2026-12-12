using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.TopDown;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ArchWorld = Arch.Core.World;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Nocturnal ambient lighting. A moon-phase-tinted darkness layer dims the
/// scene, while every active light source and the player's personal moonlight
/// glow additively on top. Only built-in blend states, cached query delegates
/// and pre-allocated buffers are used, so <see cref="Draw"/> never allocates
/// and the world always stays readable.
/// </summary>
public sealed class NocturnalLightingRenderer : IDisposable
{
    private const int MaskSize = 128;
    private const int TilePixels = 32;
    private const float DarknessAlpha = 0.5f;
    private const float PlayerMoonlightRadiusTiles = 2.0f;
    private const float PlayerMoonlightIntensity = 0.3f;

    private static readonly NumericsVector2 TileSize = new(TilePixels, TilePixels);

    private static readonly Color NewMoonTint = new(0x18, 0x20, 0x38);
    private static readonly Color SilverMoonTint = new(0x28, 0x34, 0x4C);
    private static readonly Color BloodMoonTint = new(0x3A, 0x16, 0x24);
    private static readonly Color PlayerMoonlightTint = new(0x9A, 0xC2, 0xF0);

    private readonly SpriteBatch _spriteBatch;
    private readonly Texture2D _lightMask;
    private readonly Texture2D _pixel;
    private readonly QueryDescription _lightQuery =
        new QueryDescription().WithAll<PositionComponent, LightSourceComponent>();
    private readonly List<LightSample> _lights = new();
    private readonly ForEach _collectLight;

    private ArchWorld? _activeWorld;
    private float _elapsedSeconds;

    public NocturnalLightingRenderer(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _spriteBatch = new SpriteBatch(graphicsDevice);
        _lightMask = CreateRadialMask(graphicsDevice);
        _pixel = new Texture2D(graphicsDevice, 1, 1);
        _pixel.SetData([Color.White]);
        _collectLight = CollectLight;
    }

    public int VisibleLightCount => _lights.Count;

    public void Draw(
        FollowCamera camera,
        ArchWorld world,
        Entity player,
        MoonPhase moonPhase,
        Viewport viewport,
        float totalSeconds)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(world);

        _elapsedSeconds = totalSeconds;
        _lights.Clear();
        _activeWorld = world;
        try
        {
            world.Query(in _lightQuery, _collectLight);
        }
        finally
        {
            _activeWorld = null;
        }

        var darkness = GetMoonDarkness(moonPhase);
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        _spriteBatch.Draw(
            _pixel,
            new Rectangle(0, 0, viewport.Width, viewport.Height),
            new Color(darkness.R, darkness.G, darkness.B, (byte)Math.Clamp(DarknessAlpha * 255f, 0f, 255f)));
        _spriteBatch.End();

        var transform = camera.CreateTransform(viewport);
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.Additive,
            SamplerState.LinearClamp,
            transformMatrix: transform);

        foreach (var light in _lights)
        {
            DrawPointLight(light);
        }

        DrawPlayerMoonlight(world, player);
        _spriteBatch.End();
    }

    public void Dispose()
    {
        _pixel.Dispose();
        _lightMask.Dispose();
        _spriteBatch.Dispose();
    }

    private static Texture2D CreateRadialMask(GraphicsDevice graphicsDevice)
    {
        var pixels = new Color[MaskSize * MaskSize];
        var center = (MaskSize - 1) * 0.5f;
        for (var y = 0; y < MaskSize; y++)
        {
            for (var x = 0; x < MaskSize; x++)
            {
                var dx = (x - center) / center;
                var dy = (y - center) / center;
                var distanceSquared = dx * dx + dy * dy;
                if (distanceSquared >= 1f)
                {
                    continue;
                }

                // Smooth quadratic falloff keeps the core warm and the rim soft.
                var falloff = 1f - distanceSquared;
                falloff *= falloff;
                var alpha = (byte)Math.Clamp(falloff * 255f, 0f, 255f);
                pixels[y * MaskSize + x] = new Color((byte)255, (byte)255, (byte)255, alpha);
            }
        }

        var texture = new Texture2D(graphicsDevice, MaskSize, MaskSize);
        texture.SetData(pixels);
        return texture;
    }

    private void CollectLight(Entity entity)
    {
        var world = _activeWorld;
        if (world is null)
        {
            return;
        }

        var light = world.Get<LightSourceComponent>(entity);
        if (!light.IsActive || light.Radius <= 0f || light.Intensity <= 0f)
        {
            return;
        }

        var position = world.Get<PositionComponent>(entity).Value;
        _lights.Add(new LightSample
        {
            Position = position,
            Radius = light.Radius,
            Intensity = Math.Clamp(light.Intensity, 0f, 1.5f),
            ColorRgba = light.ColorRgba,
            FlickerPhase = position.X * 12.9898f + position.Y * 78.233f
        });
    }

    private void DrawPointLight(in LightSample light)
    {
        var pulse = 0.9f + 0.1f * MathF.Sin(_elapsedSeconds * 7.3f + light.FlickerPhase);
        var color = DecodeColor(light.ColorRgba);
        color.A = (byte)Math.Clamp(light.Intensity * pulse * 255f, 0f, 255f);

        var center = TopDownMath.WorldToScreen(light.Position, TileSize) + TileSize * 0.5f;
        var diameter = (int)MathF.Round(light.Radius * TilePixels * 2f);
        if (diameter <= 0)
        {
            return;
        }

        _spriteBatch.Draw(
            _lightMask,
            new Rectangle(
                (int)MathF.Round(center.X) - diameter / 2,
                (int)MathF.Round(center.Y) - diameter / 2,
                diameter,
                diameter),
            color);
    }

    private void DrawPlayerMoonlight(ArchWorld world, Entity player)
    {
        if (player == Entity.Null ||
            !world.IsAlive(player) ||
            !world.Has<PositionComponent>(player))
        {
            return;
        }

        var position = world.Get<PositionComponent>(player).Value;
        var center = TopDownMath.WorldToScreen(position, TileSize) + TileSize * 0.5f;
        var diameter = (int)MathF.Round(PlayerMoonlightRadiusTiles * TilePixels * 2f);
        var color = new Color(
            PlayerMoonlightTint.R,
            PlayerMoonlightTint.G,
            PlayerMoonlightTint.B,
            (byte)Math.Clamp(PlayerMoonlightIntensity * 255f, 0f, 255f));

        _spriteBatch.Draw(
            _lightMask,
            new Rectangle(
                (int)MathF.Round(center.X) - diameter / 2,
                (int)MathF.Round(center.Y) - diameter / 2,
                diameter,
                diameter),
            color);
    }

    private static Color GetMoonDarkness(MoonPhase phase)
    {
        return phase switch
        {
            MoonPhase.NewMoon => NewMoonTint,
            MoonPhase.BloodMoon => BloodMoonTint,
            MoonPhase.Waxing or MoonPhase.Waning => SilverMoonTint,
            _ => SilverMoonTint
        };
    }

    private static Color DecodeColor(uint rgba)
    {
        return new Color(
            (byte)(rgba >> 24),
            (byte)(rgba >> 16),
            (byte)(rgba >> 8),
            (byte)rgba);
    }

    private struct LightSample
    {
        public NumericsVector2 Position;
        public float Radius;
        public float Intensity;
        public uint ColorRgba;
        public float FlickerPhase;
    }
}
