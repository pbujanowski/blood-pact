using BloodPact.Core.Events;
using BloodPact.Core.TopDown;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Fixed-capacity blood effect pool: airborne crimson droplets that arc briefly and
/// settle into persistent ground decals. All storage is pre-allocated and the same
/// arrays are recycled, so spawning and drawing never allocates.
/// </summary>
public sealed class BloodEffectsRenderer : IDisposable
{
    public const int DecalCapacity = 128;
    public const int DropletCapacity = 256;

    private const int MeleeDropletCount = 14;
    private const int FeedDropletCount = 24;
    private const float DropletGravity = 7.5f;
    private const float TilePixels = 32f;
    private const float MinimumDropletSeconds = 0.24f;
    private const float MaximumDropletSeconds = 0.52f;

    private static readonly NumericsVector2 TileSize = new(TilePixels, TilePixels);

    private static readonly Color[] BloodPalette =
    [
        new Color(0x9E, 0x1B, 0x24),
        new Color(0xD9, 0x26, 0x38),
        new Color(0x5E, 0x0B, 0x15)
    ];

    private readonly Texture2D _solidTexture;
    private readonly BloodDecal[] _decals = new BloodDecal[DecalCapacity];
    private readonly BloodDroplet[] _droplets = new BloodDroplet[DropletCapacity];
    private int _decalCursor;
    private int _dropletCursor;
    private NumericsVector2 _focus;
    private uint _randomState = 0x9E3779B9u;

    public BloodEffectsRenderer(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _solidTexture = new Texture2D(graphicsDevice, 1, 1);
        _solidTexture.SetData([Color.White]);
    }

    public int ActiveDecalCount
    {
        get
        {
            var count = 0;
            for (var i = 0; i < _decals.Length; i++)
            {
                if (_decals[i].Active)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public int ActiveDropletCount
    {
        get
        {
            var count = 0;
            for (var i = 0; i < _droplets.Length; i++)
            {
                if (_droplets[i].Active)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public void SetFocus(NumericsVector2 focus)
    {
        _focus = focus;
    }

    public void HandleEvent(in GameplayEvent gameplayEvent)
    {
        switch (gameplayEvent.Type)
        {
            case GameplayEventType.MeleeHit:
                SpawnBurst(gameplayEvent.WorldPosition, MeleeDropletCount, 1.55f);
                break;

            case GameplayEventType.FeedExecuted:
                SpawnBurst(gameplayEvent.WorldPosition, FeedDropletCount, 2.25f);
                break;

            default:
                break;
        }
    }

    public void Update(float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0f)
        {
            return;
        }

        for (var i = 0; i < _droplets.Length; i++)
        {
            ref var droplet = ref _droplets[i];
            if (!droplet.Active)
            {
                continue;
            }

            droplet.Velocity.Y += DropletGravity * elapsedSeconds;
            droplet.Position += droplet.Velocity * elapsedSeconds;
            droplet.RemainingSeconds -= elapsedSeconds;
            if (droplet.RemainingSeconds <= 0f)
            {
                AddDecal(droplet.Position, droplet.ColorIndex);
                droplet.Active = false;
            }
        }
    }

    /// <summary>
    /// Draws ground decals and airborne droplets. Must be called inside the map's
    /// world-space sprite batch, between the floor pass and the actor pass.
    /// </summary>
    public void Draw(SpriteBatch spriteBatch)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);

        for (var i = 0; i < _decals.Length; i++)
        {
            ref var decal = ref _decals[i];
            if (!decal.Active)
            {
                continue;
            }

            var screen = TopDownMath.WorldToScreen(decal.Position, TileSize);
            var x = (int)MathF.Round(screen.X);
            var y = (int)MathF.Round(screen.Y);
            var size = decal.Size;
            var color = BloodPalette[decal.ColorIndex];
            spriteBatch.Draw(
                _solidTexture,
                new Rectangle(x - (size >> 1), y - (size >> 1), size, size),
                color);

            var satellite = Math.Max(1, size - 2);
            var offsetX = decal.Variant switch
            {
                0 => 2,
                1 => -3,
                2 => 3,
                _ => -2
            };
            var offsetY = decal.Variant switch
            {
                0 => -2,
                1 => 2,
                2 => 2,
                _ => -3
            };
            spriteBatch.Draw(
                _solidTexture,
                new Rectangle(
                    x + offsetX - (satellite >> 1),
                    y + offsetY - (satellite >> 1),
                    satellite,
                    satellite),
                color);
        }

        for (var i = 0; i < _droplets.Length; i++)
        {
            ref var droplet = ref _droplets[i];
            if (!droplet.Active)
            {
                continue;
            }

            var screen = TopDownMath.WorldToScreen(droplet.Position, TileSize);
            var size = droplet.ColorIndex == 1 ? 3 : 2;
            spriteBatch.Draw(
                _solidTexture,
                new Rectangle(
                    (int)MathF.Round(screen.X),
                    (int)MathF.Round(screen.Y),
                    size,
                    size),
                BloodPalette[droplet.ColorIndex]);
        }
    }

    public void Clear()
    {
        Array.Clear(_decals);
        Array.Clear(_droplets);
        _decalCursor = 0;
        _dropletCursor = 0;
        _randomState = 0x9E3779B9u;
    }

    public void Dispose()
    {
        _solidTexture.Dispose();
    }

    private void SpawnBurst(NumericsVector2 origin, int count, float speed)
    {
        var direction = origin - _focus;
        if (direction.LengthSquared() < 0.0001f)
        {
            direction = new NumericsVector2(0f, -1f);
        }

        direction = NumericsVector2.Normalize(direction);
        var baseAngle = MathF.Atan2(direction.Y, direction.X);

        for (var i = 0; i < count; i++)
        {
            var spread = (NextFloat() - 0.5f) * 2.1f;
            var angle = baseAngle + spread;
            var launchSpeed = speed * (0.55f + NextFloat() * 0.85f);
            var velocity = new NumericsVector2(
                MathF.Cos(angle) * launchSpeed,
                MathF.Sin(angle) * launchSpeed - (1.2f + NextFloat() * 1.6f));

            var lifetime = MinimumDropletSeconds +
                           NextFloat() * (MaximumDropletSeconds - MinimumDropletSeconds);

            AddDroplet(new BloodDroplet
            {
                Active = true,
                Position = origin + new NumericsVector2(
                    (NextFloat() - 0.5f) * 0.18f,
                    (NextFloat() - 0.5f) * 0.18f),
                Velocity = velocity,
                RemainingSeconds = lifetime,
                ColorIndex = (byte)(NextFloat() < 0.32f ? 1 : NextFloat() < 0.55f ? 0 : 2)
            });
        }
    }

    private void AddDroplet(in BloodDroplet droplet)
    {
        _droplets[_dropletCursor] = droplet;
        _dropletCursor = (_dropletCursor + 1) % DropletCapacity;
    }

    private void AddDecal(NumericsVector2 position, byte colorIndex)
    {
        var size = (byte)(3 + (int)(NextFloat() * 5f));
        _decals[_decalCursor] = new BloodDecal
        {
            Active = true,
            Position = position,
            ColorIndex = colorIndex < BloodPalette.Length ? colorIndex : (byte)0,
            Size = size,
            Variant = (byte)(NextFloat() * 4f)
        };
        _decalCursor = (_decalCursor + 1) % DecalCapacity;
    }

    private float NextFloat()
    {
        _randomState ^= _randomState << 13;
        _randomState ^= _randomState >> 17;
        _randomState ^= _randomState << 5;
        return (_randomState & 0xFFFFFFu) / 16777216f;
    }

    private struct BloodDecal
    {
        public bool Active;
        public NumericsVector2 Position;
        public byte ColorIndex;
        public byte Size;
        public byte Variant;
    }

    private struct BloodDroplet
    {
        public bool Active;
        public NumericsVector2 Position;
        public NumericsVector2 Velocity;
        public float RemainingSeconds;
        public byte ColorIndex;
    }
}
