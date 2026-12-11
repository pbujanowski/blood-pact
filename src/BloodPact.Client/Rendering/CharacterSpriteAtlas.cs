using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

public sealed class CharacterSpriteAtlas : IDisposable
{
    public const int FrameWidth = 16;
    public const int FrameHeight = 20;
    public const int DirectionCount = 8;
    public const int IdleFrameCount = 1;
    public const int WalkFrameCount = 4;
    private const int ColumnsPerDirection = IdleFrameCount + WalkFrameCount;

    private static readonly Color OutlineColor = new(20, 16, 24);

    public Texture2D Texture { get; }

    private CharacterSpriteAtlas(Texture2D texture)
    {
        Texture = texture;
    }

    public static CharacterSpriteAtlas CreateProcedural(GraphicsDevice graphicsDevice, bool isEnemy)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        var atlasWidth = FrameWidth * ColumnsPerDirection;
        var atlasHeight = FrameHeight * DirectionCount;
        var pixels = new Color[atlasWidth * atlasHeight];

        var palette = isEnemy
            ? new ActorPalette(
                Skin: new Color(161, 179, 133),
                Cloak: new Color(46, 73, 48),
                Accent: new Color(113, 145, 66),
                Boots: new Color(48, 56, 43),
                Hair: new Color(34, 42, 36),
                Eyes: new Color(165, 224, 92))
            : new ActorPalette(
                Skin: new Color(204, 169, 147),
                Cloak: new Color(94, 24, 40),
                Accent: new Color(156, 37, 55),
                Boots: new Color(57, 48, 48),
                Hair: new Color(36, 24, 38),
                Eyes: new Color(225, 64, 82));

        for (var dirIndex = 0; dirIndex < DirectionCount; dirIndex++)
        {
            var direction = (Direction8)dirIndex;

            DrawFrame(pixels, atlasWidth, col: 0, row: dirIndex, direction, walkFrame: -1, palette);
            for (var walkFrame = 0; walkFrame < WalkFrameCount; walkFrame++)
            {
                DrawFrame(pixels, atlasWidth, col: IdleFrameCount + walkFrame, row: dirIndex, direction, walkFrame, palette);
            }
        }

        var texture = new Texture2D(graphicsDevice, atlasWidth, atlasHeight);
        texture.SetData(pixels);
        return new CharacterSpriteAtlas(texture);
    }

    public Rectangle GetSourceRectangle(AnimationComponent animation)
    {
        var row = Math.Clamp((int)animation.Direction, 0, DirectionCount - 1);
        // The fallback atlas only carries idle and walk clips, so action states reuse
        // the first walk frame instead of reading a missing cell.
        var column = animation.State == AnimationState.Walk
            ? IdleFrameCount + Math.Clamp(animation.FrameIndex, 0, WalkFrameCount - 1)
            : animation.State == AnimationState.Idle
                ? Math.Clamp(animation.FrameIndex, 0, IdleFrameCount - 1)
                : IdleFrameCount;

        return new Rectangle(
            column * FrameWidth,
            row * FrameHeight,
            FrameWidth,
            FrameHeight);
    }

    public void Dispose()
    {
        Texture.Dispose();
    }

    private static void DrawFrame(
        Color[] pixels,
        int atlasWidth,
        int col,
        int row,
        Direction8 direction,
        int walkFrame,
        ActorPalette palette)
    {
        var originX = col * FrameWidth;
        var originY = row * FrameHeight;

        var bobOffset = walkFrame is 1 or 3 ? -1 : 0;
        var facingVectorX = direction switch
        {
            Direction8.East or Direction8.NorthEast or Direction8.SouthEast => 1,
            Direction8.West or Direction8.NorthWest or Direction8.SouthWest => -1,
            _ => 0
        };
        var facingNorth = direction is Direction8.North or Direction8.NorthEast or Direction8.NorthWest;
        var facingProfile = direction is Direction8.East or Direction8.West;

        // Hair / crown + head
        FillRect(pixels, atlasWidth, originX + 5, originY + 2 + bobOffset, 6, 4, palette.Hair);
        if (facingNorth)
        {
            FillRect(pixels, atlasWidth, originX + 4, originY + 3 + bobOffset, 8, 4, palette.Hair);
        }
        else if (facingProfile)
        {
            var faceStartX = facingVectorX > 0 ? 7 : 5;
            FillRect(pixels, atlasWidth, originX + 5, originY + 3 + bobOffset, 6, 4, palette.Hair);
            FillRect(pixels, atlasWidth, originX + faceStartX, originY + 4 + bobOffset, 4, 3, palette.Skin);
            var eyeX = facingVectorX > 0 ? 9 : 6;
            SetPixel(pixels, atlasWidth, originX + eyeX, originY + 5 + bobOffset, palette.Eyes);
        }
        else
        {
            FillRect(pixels, atlasWidth, originX + 5, originY + 3 + bobOffset, 6, 4, palette.Skin);
            FillRect(pixels, atlasWidth, originX + 5, originY + 2 + bobOffset, 6, 2, palette.Hair);
            var leftEyeX = 6 + facingVectorX;
            var rightEyeX = 9 + facingVectorX;
            SetPixel(pixels, atlasWidth, originX + leftEyeX, originY + 5 + bobOffset, palette.Eyes);
            SetPixel(pixels, atlasWidth, originX + rightEyeX, originY + 5 + bobOffset, palette.Eyes);
        }

        // Torso & cloak
        var cloakOffsetX = facingProfile ? -facingVectorX : 0;
        FillRect(pixels, atlasWidth, originX + 4 + cloakOffsetX, originY + 7 + bobOffset, 8, 7, palette.Cloak);
        FillRect(pixels, atlasWidth, originX + 5, originY + 8 + bobOffset, 6, 5, palette.Accent);

        // Directional weapon / collar highlight to make 8-way facing unmistakable
        if (facingNorth)
        {
            FillRect(pixels, atlasWidth, originX + 5, originY + 7 + bobOffset, 6, 5, palette.Cloak);
            SetPixel(pixels, atlasWidth, originX + 7 + facingVectorX * 2, originY + 9 + bobOffset, palette.Accent);
        }
        else if (facingVectorX != 0)
        {
            var handX = facingVectorX > 0 ? 11 : 4;
            FillRect(pixels, atlasWidth, originX + handX, originY + 10 + bobOffset, 1, 3, palette.Skin);
        }

        // Legs / stride cycle
        var leftLegY = 14;
        var rightLegY = 14;
        var leftLegX = 5;
        var rightLegX = 9;
        if (walkFrame == 0)
        {
            leftLegY = 13;
            rightLegY = 15;
            leftLegX += facingVectorX;
        }
        else if (walkFrame == 2)
        {
            leftLegY = 15;
            rightLegY = 13;
            rightLegX += facingVectorX;
        }

        FillRect(pixels, atlasWidth, originX + leftLegX, originY + leftLegY, 2, 4, palette.Boots);
        FillRect(pixels, atlasWidth, originX + rightLegX, originY + rightLegY, 2, 4, palette.Boots);

        ApplyOutline(pixels, atlasWidth, originX, originY);
    }

    private static void ApplyOutline(Color[] pixels, int atlasWidth, int originX, int originY)
    {
        Span<bool> hasContent = stackalloc bool[FrameWidth * FrameHeight];
        for (var y = 0; y < FrameHeight; y++)
        {
            for (var x = 0; x < FrameWidth; x++)
            {
                hasContent[y * FrameWidth + x] = pixels[(originY + y) * atlasWidth + originX + x].A > 0;
            }
        }

        for (var y = 0; y < FrameHeight; y++)
        {
            for (var x = 0; x < FrameWidth; x++)
            {
                if (hasContent[y * FrameWidth + x])
                {
                    continue;
                }

                var touchesSprite =
                    (x > 0 && hasContent[y * FrameWidth + x - 1]) ||
                    (x + 1 < FrameWidth && hasContent[y * FrameWidth + x + 1]) ||
                    (y > 0 && hasContent[(y - 1) * FrameWidth + x]) ||
                    (y + 1 < FrameHeight && hasContent[(y + 1) * FrameWidth + x]);

                if (touchesSprite)
                {
                    pixels[(originY + y) * atlasWidth + originX + x] = OutlineColor;
                }
            }
        }
    }

    private static void FillRect(Color[] pixels, int atlasWidth, int x, int y, int width, int height, Color color)
    {
        for (var py = y; py < y + height; py++)
        {
            for (var px = x; px < x + width; px++)
            {
                SetPixel(pixels, atlasWidth, px, py, color);
            }
        }
    }

    private static void SetPixel(Color[] pixels, int atlasWidth, int x, int y, Color color)
    {
        if (x < 0 || y < 0)
        {
            return;
        }

        pixels[y * atlasWidth + x] = color;
    }

    private readonly record struct ActorPalette(
        Color Skin,
        Color Cloak,
        Color Accent,
        Color Boots,
        Color Hair,
        Color Eyes);
}
