using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// A generated sprite sheet plus the metadata required to select animation frames.
/// </summary>
public sealed class EntitySpriteSheet
{
    public EntitySpriteSheet(
        string textureKey,
        Texture2D texture,
        int frameWidth,
        int frameHeight,
        int directionCount,
        int idleFrameCount,
        int walkFrameCount,
        bool hasActionFrames = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(textureKey);
        ArgumentNullException.ThrowIfNull(texture);

        TextureKey = textureKey;
        Texture = texture;
        FrameWidth = frameWidth;
        FrameHeight = frameHeight;
        DirectionCount = directionCount;
        IdleFrameCount = idleFrameCount;
        WalkFrameCount = walkFrameCount;
        HasActionFrames = hasActionFrames;
    }

    public string TextureKey { get; }

    public Texture2D Texture { get; }

    public int FrameWidth { get; }

    public int FrameHeight { get; }

    public int DirectionCount { get; }

    public int IdleFrameCount { get; }

    public int WalkFrameCount { get; }

    public bool HasActionFrames { get; }

    public Rectangle SourceRectangle => new(0, 0, FrameWidth, FrameHeight);

    public Rectangle GetSourceRectangle(AnimationComponent animation)
    {
        if (WalkFrameCount <= 0)
        {
            return SourceRectangle;
        }

        var row = Math.Clamp((int)animation.Direction, 0, DirectionCount - 1);
        var column = HasActionFrames
            ? AnimationStateLayout.GetColumn(animation.State, animation.FrameIndex)
            : animation.State == AnimationState.Walk
                ? IdleFrameCount + Math.Clamp(animation.FrameIndex, 0, WalkFrameCount - 1)
                : Math.Clamp(animation.FrameIndex, 0, IdleFrameCount - 1);

        return new Rectangle(column * FrameWidth, row * FrameHeight, FrameWidth, FrameHeight);
    }
}

/// <summary>
/// Client-side lookup from manifest <c>TextureKey</c> values to generated textures.
/// </summary>
public sealed class ClientTextureRegistry : IDisposable
{
    private readonly Dictionary<string, EntitySpriteSheet> _sheets = new(StringComparer.Ordinal);
    private bool _disposed;

    public int Count => _sheets.Count;

    public void Register(EntitySpriteSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(ClientTextureRegistry));
        }

        _sheets[sheet.TextureKey] = sheet;
    }

    public bool TryGetSheet(string? textureKey, out EntitySpriteSheet? sheet)
    {
        if (string.IsNullOrWhiteSpace(textureKey))
        {
            sheet = null;
            return false;
        }

        return _sheets.TryGetValue(textureKey, out sheet);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var sheet in _sheets.Values)
        {
            sheet.Texture.Dispose();
        }

        _sheets.Clear();
    }
}
