using BloodPact.Core.Events;
using BloodPact.Core.TopDown;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Fixed pool of floating combat numbers. Text is formatted into a pre-allocated
/// character buffer on spawn, so update and draw never allocate strings.
/// </summary>
public sealed class FloatingCombatTextRenderer : IDisposable
{
    public const int SlotCapacity = 32;
    public const int MaxCharacters = 16;

    private const float LifetimeSeconds = 0.9f;
    private const float RiseSpeed = 0.55f;
    private const float TilePixels = 32f;
    private const float Scale = 2f;

    private static readonly NumericsVector2 TileSize = new(TilePixels, TilePixels);
    private static readonly Color MeleeOutline = new(158, 27, 36);
    private static readonly Color MeleeFill = new(255, 255, 255);
    private static readonly Color FeedFill = new(255, 72, 92);
    private static readonly Color FeedOutline = new(94, 11, 21);

    private readonly SpriteBatch _spriteBatch;
    private readonly PixelBitmapFont _font;
    private readonly FloatingText[] _slots = new FloatingText[SlotCapacity];
    private readonly char[] _characters = new char[SlotCapacity * MaxCharacters];
    private int _cursor;
    private int _spawnCounter;

    public FloatingCombatTextRenderer(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _spriteBatch = new SpriteBatch(graphicsDevice);
        _font = new PixelBitmapFont(graphicsDevice);
    }

    public int ActiveTextCount
    {
        get
        {
            var count = 0;
            for (var i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Active)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public void HandleEvent(in GameplayEvent gameplayEvent)
    {
        switch (gameplayEvent.Type)
        {
            case GameplayEventType.MeleeHit:
                Spawn(gameplayEvent.WorldPosition, style: 0, prefix: "-", magnitude: gameplayEvent.Magnitude);
                break;

            case GameplayEventType.FeedExecuted:
                var isHealth = (_spawnCounter & 1) == 0;
                var prefix = isHealth ? "+HP" : "+BLOOD";
                Spawn(gameplayEvent.WorldPosition, style: 1, prefix: prefix, magnitude: gameplayEvent.Magnitude);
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

        for (var i = 0; i < _slots.Length; i++)
        {
            ref var slot = ref _slots[i];
            if (!slot.Active)
            {
                continue;
            }

            slot.RemainingSeconds -= elapsedSeconds;
            slot.Position.Y -= RiseSpeed * elapsedSeconds;
            if (slot.RemainingSeconds <= 0f)
            {
                slot.Active = false;
            }
        }
    }

    public void Draw(FollowCamera camera, Viewport viewport)
    {
        ArgumentNullException.ThrowIfNull(camera);

        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            transformMatrix: camera.CreateTransform(viewport));

        for (var i = 0; i < _slots.Length; i++)
        {
            ref var slot = ref _slots[i];
            if (!slot.Active)
            {
                continue;
            }

            var screen = TopDownMath.WorldToScreen(slot.Position, TileSize);
            var text = new ReadOnlySpan<char>(_characters, slot.BufferOffset, slot.Length);
            var width = (slot.Length * PixelBitmapFont.AdvanceX - 1) * (int)Scale;
            var position = new Vector2(
                MathF.Round(screen.X) - width * 0.5f,
                MathF.Round(screen.Y) - 28f);

            var fade = Math.Clamp(slot.RemainingSeconds / (LifetimeSeconds * 0.4f), 0f, 1f);
            var alpha = (byte)(255f * fade);

            if (slot.Style == 0)
            {
                _font.DrawString(
                    _spriteBatch,
                    text,
                    position + new Vector2(1f, 1f),
                    new Color(MeleeOutline.R, MeleeOutline.G, MeleeOutline.B, alpha),
                    Scale);
                _font.DrawString(
                    _spriteBatch,
                    text,
                    position,
                    new Color(MeleeFill.R, MeleeFill.G, MeleeFill.B, alpha),
                    Scale);
            }
            else
            {
                _font.DrawString(
                    _spriteBatch,
                    text,
                    position + new Vector2(1f, 1f),
                    new Color(FeedOutline.R, FeedOutline.G, FeedOutline.B, alpha),
                    Scale);
                _font.DrawString(
                    _spriteBatch,
                    text,
                    position,
                    new Color(FeedFill.R, FeedFill.G, FeedFill.B, alpha),
                    Scale);
            }
        }

        _spriteBatch.End();
    }

    public void Clear()
    {
        Array.Clear(_slots);
        _cursor = 0;
        _spawnCounter = 0;
    }

    public void Dispose()
    {
        _font.Dispose();
        _spriteBatch.Dispose();
    }

    private void Spawn(NumericsVector2 worldPosition, byte style, ReadOnlySpan<char> prefix, float magnitude)
    {
        var index = _cursor;
        _cursor = (_cursor + 1) % SlotCapacity;
        _spawnCounter++;

        var bufferOffset = index * MaxCharacters;
        var buffer = _characters.AsSpan(bufferOffset, MaxCharacters);
        var length = Format(buffer, prefix, magnitude);

        ref var slot = ref _slots[index];
        slot.Active = true;
        slot.Position = worldPosition + new NumericsVector2(0f, -0.15f);
        slot.RemainingSeconds = LifetimeSeconds;
        slot.BufferOffset = bufferOffset;
        slot.Length = length;
        slot.Style = style;
    }

    private static int Format(Span<char> destination, ReadOnlySpan<char> prefix, float magnitude)
    {
        var length = 0;
        for (var i = 0; i < prefix.Length && length < destination.Length; i++)
        {
            destination[length++] = char.ToUpperInvariant(prefix[i]);
        }

        if (length < destination.Length && prefix.Length > 0 && prefix[0] == '+')
        {
            destination[length++] = ' ';
        }

        var value = MathF.Abs(magnitude);
        if (!float.IsFinite(value))
        {
            value = 0f;
        }

        var rounded = (int)MathF.Min(value, 99999f);
        Span<char> digits = stackalloc char[5];
        var digitCount = 0;
        do
        {
            digits[digitCount++] = (char)('0' + rounded % 10);
            rounded /= 10;
        }
        while (rounded > 0 && digitCount < digits.Length);

        while (digitCount > 0 && length < destination.Length)
        {
            destination[length++] = digits[--digitCount];
        }

        return length;
    }

    private struct FloatingText
    {
        public bool Active;
        public NumericsVector2 Position;
        public float RemainingSeconds;
        public int BufferOffset;
        public int Length;
        public byte Style;
    }
}
