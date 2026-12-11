using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Generates the layered pixel-art sheets used by <see cref="LayeredCharacterRenderer"/>.
/// Every pixel is stored as white/grey so the layers can be tinted with the
/// player's configured skin, hair, eye and cloak colours at draw time.
/// Male and female actors receive distinct silhouettes while keeping the same
/// <c>#141018</c> dark outlines and 45-degree top-left lighting.
/// Layout: one row per facing direction, then idle frames followed by walk frames.
/// </summary>
public sealed class ProceduralCharacterTextures : IDisposable
{
    public const int FrameSize = 16;
    public const int DirectionCount = 8;
    public const int IdleFrameCount = 2;
    public const int WalkFrameCount = 4;
    public const int ColumnsPerDirection = IdleFrameCount + WalkFrameCount;
    public const int SheetWidth = FrameSize * ColumnsPerDirection;
    public const int SheetHeight = FrameSize * DirectionCount;

    private const byte Outline = 18;
    private const byte Deep = 58;
    private const byte Dark = 96;
    private const byte Mid = 148;
    private const byte Light = 200;
    private const byte Bright = 255;

    private readonly Texture2D[] _bodySheets = new Texture2D[2];
    private readonly Texture2D[] _eyesSheets = new Texture2D[2];
    private readonly Dictionary<string, Texture2D>[] _hairSheets =
    [
        new(StringComparer.OrdinalIgnoreCase),
        new(StringComparer.OrdinalIgnoreCase)
    ];
    private readonly Dictionary<string, Texture2D>[] _cloakSheets =
    [
        new(StringComparer.OrdinalIgnoreCase),
        new(StringComparer.OrdinalIgnoreCase)
    ];

    public ProceduralCharacterTextures(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        foreach (var gender in new[] { CharacterGender.Male, CharacterGender.Female })
        {
            var index = GetGenderIndex(gender);
            _bodySheets[index] = CreateSheet(graphicsDevice, LayerKind.Body, styleKey: null, gender);
            _eyesSheets[index] = CreateSheet(graphicsDevice, LayerKind.Eyes, styleKey: null, gender);

            foreach (var key in new[] { "hair_none", "hair_long", "hair_hood" })
            {
                _hairSheets[index][key] = CreateSheet(graphicsDevice, LayerKind.Hair, key, gender);
            }

            foreach (var key in new[] { "cloak_tattered", "cloak_noble", "cloak_mantle" })
            {
                _cloakSheets[index][key] = CreateSheet(graphicsDevice, LayerKind.Cloak, key, gender);
            }
        }
    }

    public Texture2D GetBodySheet(CharacterGender gender) => _bodySheets[GetGenderIndex(gender)];

    public Texture2D GetEyesSheet(CharacterGender gender) => _eyesSheets[GetGenderIndex(gender)];

    public Texture2D? GetHairSheet(CharacterGender gender, string? styleKey)
    {
        return styleKey is not null && _hairSheets[GetGenderIndex(gender)].TryGetValue(styleKey, out var texture)
            ? texture
            : null;
    }

    public Texture2D? GetCloakSheet(CharacterGender gender, string? styleKey)
    {
        return styleKey is not null && _cloakSheets[GetGenderIndex(gender)].TryGetValue(styleKey, out var texture)
            ? texture
            : null;
    }

    public static Rectangle GetSourceRectangle(AnimationComponent animation)
    {
        var row = Math.Clamp((int)animation.Direction, 0, DirectionCount - 1);
        var column = animation.State == AnimationState.Walk
            ? IdleFrameCount + Math.Clamp(animation.FrameIndex, 0, WalkFrameCount - 1)
            : Math.Clamp(animation.FrameIndex, 0, IdleFrameCount - 1);

        return new Rectangle(column * FrameSize, row * FrameSize, FrameSize, FrameSize);
    }

    public void Dispose()
    {
        foreach (var sheet in _bodySheets)
        {
            sheet.Dispose();
        }

        foreach (var sheet in _eyesSheets)
        {
            sheet.Dispose();
        }

        foreach (var sheets in _hairSheets)
        {
            foreach (var texture in sheets.Values)
            {
                texture.Dispose();
            }

            sheets.Clear();
        }

        foreach (var sheets in _cloakSheets)
        {
            foreach (var texture in sheets.Values)
            {
                texture.Dispose();
            }

            sheets.Clear();
        }
    }

    private static int GetGenderIndex(CharacterGender gender)
    {
        return gender == CharacterGender.Female ? 1 : 0;
    }

    private enum LayerKind
    {
        Body,
        Eyes,
        Hair,
        Cloak
    }

    private static Texture2D CreateSheet(
        GraphicsDevice graphicsDevice,
        LayerKind kind,
        string? styleKey,
        CharacterGender gender)
    {
        var pixels = new Color[SheetWidth * SheetHeight];

        for (var directionIndex = 0; directionIndex < DirectionCount; directionIndex++)
        {
            var direction = (Direction8)directionIndex;
            for (var column = 0; column < ColumnsPerDirection; column++)
            {
                var walking = column >= IdleFrameCount;
                var frameIndex = walking ? column - IdleFrameCount : column;
                var upperBob = GetUpperBob(walking, frameIndex);
                var originX = column * FrameSize;
                var originY = directionIndex * FrameSize;

                switch (kind)
                {
                    case LayerKind.Body:
                        DrawBody(pixels, originX, originY, direction, walking, frameIndex, upperBob, gender);
                        ApplyOutline(pixels, originX, originY);
                        break;
                    case LayerKind.Eyes:
                        DrawEyes(pixels, originX, originY, direction, upperBob, gender);
                        break;
                    case LayerKind.Hair:
                        DrawHair(pixels, originX, originY, direction, upperBob, styleKey, gender);
                        break;
                    case LayerKind.Cloak:
                        DrawCloak(pixels, originX, originY, direction, upperBob, styleKey, gender);
                        break;
                }
            }
        }

        var texture = new Texture2D(graphicsDevice, SheetWidth, SheetHeight);
        texture.SetData(pixels);
        return texture;
    }

    private static int GetUpperBob(bool walking, int frameIndex)
    {
        if (walking)
        {
            return frameIndex is 1 or 3 ? -1 : 0;
        }

        // Two idle frames: the second one sinks by one pixel for a breathing bob.
        return frameIndex == 1 ? 1 : 0;
    }

    private static int GetHipSway(bool walking, int frameIndex)
    {
        if (!walking)
        {
            return 0;
        }

        // Subtle female hip sway: lead with one hip on the passing frames.
        return frameIndex switch
        {
            1 => 1,
            3 => -1,
            _ => 0
        };
    }

    private static void DrawBody(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int upperBob,
        CharacterGender gender)
    {
        var facingX = GetFacingX(direction);
        var profile = IsProfile(direction);
        var headX = 5 + (profile ? facingX : 0);
        var headY = 3 + upperBob;
        var torsoY = 7 + upperBob;

        if (gender == CharacterGender.Female)
        {
            DrawFemaleBody(pixels, originX, originY, direction, walking, frameIndex, upperBob, headX, headY, torsoY);
            return;
        }

        // Male silhouette: broad square shoulders and a straight waist/hip line.
        FillRect(pixels, originX, originY, headX, headY, 6, 4, Bright);
        FillRect(pixels, originX, originY, 7, headY + 4, 2, 1, Mid);

        FillRect(pixels, originX, originY, 3, torsoY, 10, 2, Dark);
        FillRect(pixels, originX, originY, 3, torsoY, 10, 1, Mid);
        FillRect(pixels, originX, originY, 2, torsoY + 1, 1, 4, Light);
        FillRect(pixels, originX, originY, 13, torsoY + 1, 1, 4, Light);
        FillRect(pixels, originX, originY, 4, torsoY + 2, 8, 4, Dark);
        FillRect(pixels, originX, originY, 4, torsoY + 2, 8, 1, Mid);
        FillRect(pixels, originX, originY, 6, torsoY + 2, 4, 1, Light);

        if (!IsBackFacing(direction))
        {
            FillRect(pixels, originX, originY, 2, torsoY + 4, 1, 1, Bright);
            FillRect(pixels, originX, originY, 13, torsoY + 4, 1, 1, Bright);
        }

        // Sturdy male stride with a wider stance.
        var leftLegX = 5;
        var rightLegX = 9;
        var leftLegY = 13;
        var rightLegY = 13;
        if (walking)
        {
            if (frameIndex == 0)
            {
                leftLegY = 12;
                rightLegY = 14;
                leftLegX += facingX;
            }
            else if (frameIndex == 2)
            {
                leftLegY = 14;
                rightLegY = 12;
                rightLegX += facingX;
            }
        }

        FillRect(pixels, originX, originY, leftLegX, leftLegY, 2, 3, Deep);
        FillRect(pixels, originX, originY, rightLegX, rightLegY, 2, 3, Deep);
        FillRect(pixels, originX, originY, leftLegX, leftLegY + 2, 2, 1, Outline);
        FillRect(pixels, originX, originY, rightLegX, rightLegY + 2, 2, 1, Outline);
    }

    private static void DrawFemaleBody(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int upperBob,
        int headX,
        int headY,
        int torsoY)
    {
        var sway = GetHipSway(walking, frameIndex);
        var facingX = GetFacingX(direction);
        var shouldersX = 5 + sway;
        var waistX = 6 + sway;
        var hipsX = 4 + sway;
        headX += sway;

        FillRect(pixels, originX, originY, headX, headY, 6, 4, Bright);
        FillRect(pixels, originX, originY, headX + 2, headY + 4, 2, 1, Mid);

        // Narrower upper torso (6px) with a fitted gothic neckline.
        FillRect(pixels, originX, originY, shouldersX, torsoY, 6, 2, Dark);
        FillRect(pixels, originX, originY, shouldersX, torsoY, 6, 1, Mid);
        FillRect(pixels, originX, originY, shouldersX + 2, torsoY, 3, 1, Light);
        FillRect(pixels, originX, originY, shouldersX - 1, torsoY + 1, 1, 3, Light);
        FillRect(pixels, originX, originY, shouldersX + 6, torsoY + 1, 1, 3, Light);

        // Pinched waist (4px midsection) then a flared skirt/coat hem.
        FillRect(pixels, originX, originY, waistX, torsoY + 2, 4, 2, Dark);
        FillRect(pixels, originX, originY, waistX, torsoY + 2, 4, 1, Mid);
        FillRect(pixels, originX, originY, hipsX, torsoY + 4, 8, 3, Dark);
        FillRect(pixels, originX, originY, hipsX + 1, torsoY + 4, 6, 1, Mid);
        FillRect(pixels, originX, originY, hipsX, torsoY + 6, 8, 1, Deep);

        // Small hips/feet peeking below the hem, following the sway.
        var leftLegX = 6 + sway;
        var rightLegX = 9 + sway;
        if (walking)
        {
            if (frameIndex == 0)
            {
                leftLegX += facingX;
            }
            else if (frameIndex == 2)
            {
                rightLegX += facingX;
            }
        }

        FillRect(pixels, originX, originY, leftLegX, 15, 1, 1, Deep);
        FillRect(pixels, originX, originY, rightLegX, 15, 1, 1, Deep);
    }

    private static void DrawEyes(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        int upperBob,
        CharacterGender gender)
    {
        if (IsBackFacing(direction))
        {
            return;
        }

        var facingX = GetFacingX(direction);
        var profile = IsProfile(direction);
        var eyeY = 5 + upperBob;
        var eyeHeight = gender == CharacterGender.Female ? 1 : 2;

        if (profile)
        {
            var eyeX = facingX > 0 ? 9 : 6;
            FillRect(pixels, originX, originY, eyeX, eyeY, 1, eyeHeight, Bright);
            return;
        }

        var shift = facingX;
        FillRect(pixels, originX, originY, 6 + shift, eyeY, 1, eyeHeight, Bright);
        FillRect(pixels, originX, originY, 9 + shift, eyeY, 1, eyeHeight, Bright);
    }

    private static void DrawHair(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        int upperBob,
        string? styleKey,
        CharacterGender gender)
    {
        if (string.Equals(styleKey, "hair_none", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var female = gender == CharacterGender.Female;
        var facingX = GetFacingX(direction);
        var profile = IsProfile(direction);
        var headX = 5 + (profile ? facingX : 0);
        var headY = 3 + upperBob;

        if (string.Equals(styleKey, "hair_hood", StringComparison.OrdinalIgnoreCase))
        {
            // A heavy hood with a pointed crown and a shadowed brow.
            FillRect(pixels, originX, originY, headX - 2, headY - 2, 10, 3, Light);
            FillRect(pixels, originX, originY, headX - 2, headY - 1, 2, female ? 7 : 6, Mid);
            FillRect(pixels, originX, originY, headX + 6, headY - 1, 2, female ? 7 : 6, Mid);
            FillRect(pixels, originX, originY, headX + 2, headY - 3, 2, 1, Bright);

            if (IsBackFacing(direction))
            {
                FillRect(pixels, originX, originY, headX - 1, headY + 1, 8, female ? 7 : 5, Mid);
                FillRect(pixels, originX, originY, headX, headY + 3, 6, female ? 4 : 3, Dark);
            }
            else
            {
                FillRect(pixels, originX, originY, headX, headY + 2, 6, 1, Deep);
            }

            return;
        }

        // Default to long hair for unknown keys. Male locks frame a sharper jaw;
        // female locks fall further down the back and sides.
        FillRect(pixels, originX, originY, headX - 1, headY - 1, 8, 2, Bright);
        FillRect(pixels, originX, originY, headX - 1, headY + 1, 1, female ? 6 : 4, Mid);
        FillRect(pixels, originX, originY, headX + 6, headY + 1, 1, female ? 6 : 4, Mid);

        if (IsBackFacing(direction))
        {
            FillRect(pixels, originX, originY, headX, headY + 1, 6, female ? 6 : 5, Bright);
            FillRect(pixels, originX, originY, headX - 1, headY + (female ? 6 : 5), 8, female ? 7 : 6, Light);
            FillRect(pixels, originX, originY, headX, headY + (female ? 8 : 7), 6, female ? 5 : 4, Mid);
        }
        else
        {
            FillRect(pixels, originX, originY, headX - 1, headY + 5, 1, female ? 6 : 5, Light);
            FillRect(pixels, originX, originY, headX + 6, headY + 5, 1, female ? 6 : 5, Light);
            FillRect(pixels, originX, originY, headX + 1, headY + 2, 4, 1, Mid);

            if (female)
            {
                FillRect(pixels, originX, originY, headX + 1, headY + 5, 1, 2, Mid);
                FillRect(pixels, originX, originY, headX + 4, headY + 5, 1, 2, Mid);
            }
        }
    }

    private static void DrawCloak(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        int upperBob,
        string? styleKey,
        CharacterGender gender)
    {
        var shoulderY = 7 + upperBob;
        var backFacing = IsBackFacing(direction);
        var female = gender == CharacterGender.Female;

        if (string.Equals(styleKey, "cloak_noble", StringComparison.OrdinalIgnoreCase))
        {
            if (female)
            {
                // Fitted bodice neckline with a flared noble hem.
                FillRect(pixels, originX, originY, 5, shoulderY - 1, 6, 2, Bright);
                FillRect(pixels, originX, originY, 4, shoulderY + 1, 8, 2, Light);
                FillRect(pixels, originX, originY, 4, shoulderY + 3, 8, 2, Mid);
                FillRect(pixels, originX, originY, 3, shoulderY + 5, 10, 1, Light);
                FillRect(pixels, originX, originY, 3, shoulderY + 6, 10, 1, Deep);
                FillRect(pixels, originX, originY, 6, shoulderY + 2, 1, 3, Dark);
                FillRect(pixels, originX, originY, 9, shoulderY + 2, 1, 3, Dark);
            }
            else
            {
                // High collar, smooth hem and restrained vertical folds.
                FillRect(pixels, originX, originY, 4, shoulderY - 1, 8, 2, Bright);
                FillRect(pixels, originX, originY, 3, shoulderY + 1, 10, 2, Light);
                FillRect(pixels, originX, originY, 4, shoulderY + 2, 8, 4, Mid);
                FillRect(pixels, originX, originY, 4, shoulderY + 2, 1, 4, Dark);
                FillRect(pixels, originX, originY, 11, shoulderY + 2, 1, 4, Dark);
                FillRect(pixels, originX, originY, 6, shoulderY + 3, 1, 3, Dark);
                FillRect(pixels, originX, originY, 9, shoulderY + 3, 1, 3, Dark);
                FillRect(pixels, originX, originY, 4, shoulderY + 5, 8, 1, Deep);
            }

            if (backFacing)
            {
                FillRect(pixels, originX, originY, female ? 5 : 4, shoulderY + 1, female ? 8 : 8, female ? 5 : 5, Light);
                FillRect(pixels, originX, originY, 5, shoulderY + 2, female ? 6 : 6, female ? 3 : 3, Mid);
            }

            return;
        }

        if (string.Equals(styleKey, "cloak_mantle", StringComparison.OrdinalIgnoreCase))
        {
            if (female)
            {
                // Draped mantle that narrows at the shoulders and points at the hem.
                FillRect(pixels, originX, originY, 3, shoulderY, 10, 2, Bright);
                FillRect(pixels, originX, originY, 4, shoulderY + 2, 8, 2, Light);
                FillRect(pixels, originX, originY, 5, shoulderY + 4, 6, 1, Mid);
                FillRect(pixels, originX, originY, 3, shoulderY, 1, 4, Mid);
                FillRect(pixels, originX, originY, 12, shoulderY, 1, 4, Mid);
                FillRect(pixels, originX, originY, 5, shoulderY + 3, 2, 1, Dark);
                FillRect(pixels, originX, originY, 9, shoulderY + 3, 2, 1, Dark);
                return;
            }

            // A wide shoulder mantle that stops above the waist.
            FillRect(pixels, originX, originY, 2, shoulderY, 12, 2, Bright);
            FillRect(pixels, originX, originY, 3, shoulderY + 2, 10, 2, Light);
            FillRect(pixels, originX, originY, 4, shoulderY + 4, 8, 1, Mid);
            FillRect(pixels, originX, originY, 2, shoulderY, 1, 4, Mid);
            FillRect(pixels, originX, originY, 13, shoulderY, 1, 4, Mid);
            FillRect(pixels, originX, originY, 5, shoulderY + 3, 2, 1, Dark);
            FillRect(pixels, originX, originY, 9, shoulderY + 3, 2, 1, Dark);
            return;
        }

        if (female)
        {
            // Tattered cloak with a pinched shoulder line and flared, ragged hem.
            FillRect(pixels, originX, originY, 4, shoulderY, 8, 2, Light);
            FillRect(pixels, originX, originY, 4, shoulderY + 2, 6, 3, Mid);
            FillRect(pixels, originX, originY, 3, shoulderY + 5, 10, 2, Mid);
            FillRect(pixels, originX, originY, 3, shoulderY + 6, 2, 1, Dark);
            FillRect(pixels, originX, originY, 7, shoulderY + 6, 2, 1, Dark);
            FillRect(pixels, originX, originY, 11, shoulderY + 6, 2, 1, Dark);

            if (backFacing)
            {
                FillRect(pixels, originX, originY, 4, shoulderY + 2, 8, 5, Light);
                FillRect(pixels, originX, originY, 5, shoulderY + 3, 6, 3, Mid);
            }

            return;
        }

        // Default tattered cloak: broad shoulders and a ragged, shaded hem.
        FillRect(pixels, originX, originY, 3, shoulderY, 10, 2, Light);
        FillRect(pixels, originX, originY, 4, shoulderY + 2, 8, 4, Mid);

        if (backFacing)
        {
            FillRect(pixels, originX, originY, 4, shoulderY + 2, 8, 6, Light);
            FillRect(pixels, originX, originY, 5, shoulderY + 3, 6, 4, Mid);
        }

        FillRect(pixels, originX, originY, 4, shoulderY + 2, 1, 4, Dark);
        FillRect(pixels, originX, originY, 11, shoulderY + 2, 1, 4, Dark);
        FillRect(pixels, originX, originY, 5, shoulderY + 6, 2, 1, Dark);
        FillRect(pixels, originX, originY, 8, shoulderY + 6, 1, 1, Dark);
        FillRect(pixels, originX, originY, 10, shoulderY + 6, 2, 1, Dark);
    }

    private static void ApplyOutline(Color[] pixels, int originX, int originY)
    {
        Span<bool> hasContent = stackalloc bool[FrameSize * FrameSize];
        for (var y = 0; y < FrameSize; y++)
        {
            for (var x = 0; x < FrameSize; x++)
            {
                hasContent[y * FrameSize + x] = pixels[(originY + y) * SheetWidth + originX + x].A > 0;
            }
        }

        for (var y = 0; y < FrameSize; y++)
        {
            for (var x = 0; x < FrameSize; x++)
            {
                if (hasContent[y * FrameSize + x])
                {
                    continue;
                }

                var touchesSprite =
                    (x > 0 && hasContent[y * FrameSize + x - 1]) ||
                    (x + 1 < FrameSize && hasContent[y * FrameSize + x + 1]) ||
                    (y > 0 && hasContent[(y - 1) * FrameSize + x]) ||
                    (y + 1 < FrameSize && hasContent[(y + 1) * FrameSize + x]);

                if (touchesSprite)
                {
                    SetPixel(pixels, originX, originY, x, y, Outline);
                }
            }
        }
    }

    private static void FillRect(
        Color[] pixels,
        int originX,
        int originY,
        int x,
        int y,
        int width,
        int height,
        byte brightness)
    {
        for (var py = y; py < y + height; py++)
        {
            for (var px = x; px < x + width; px++)
            {
                SetPixel(pixels, originX, originY, px, py, brightness);
            }
        }
    }

    private static void SetPixel(Color[] pixels, int originX, int originY, int x, int y, byte brightness)
    {
        if ((uint)x >= FrameSize || (uint)y >= FrameSize)
        {
            return;
        }

        pixels[(originY + y) * SheetWidth + originX + x] = new Color(brightness, brightness, brightness, (byte)255);
    }

    private static int GetFacingX(Direction8 direction)
    {
        return direction switch
        {
            Direction8.East or Direction8.NorthEast or Direction8.SouthEast => 1,
            Direction8.West or Direction8.NorthWest or Direction8.SouthWest => -1,
            _ => 0
        };
    }

    private static bool IsProfile(Direction8 direction)
    {
        return direction is Direction8.East or Direction8.West;
    }

    private static bool IsBackFacing(Direction8 direction)
    {
        return direction is Direction8.North or Direction8.NorthEast or Direction8.NorthWest;
    }
}
