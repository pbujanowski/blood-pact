using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Generates the layered 32x40 pixel-art sheets used by <see cref="LayeredCharacterRenderer"/>.
/// Every pixel is stored as white/grey so the layers can be tinted with the
/// player's configured skin, hair, eye and cloak colours at draw time.
/// Male and female actors receive distinct silhouettes while keeping the same
/// inked outlines and 45-degree top-left moonlight rim.
/// Layout: one row per facing direction, then idle frames followed by walk frames.
/// </summary>
public sealed class ProceduralCharacterTextures : IDisposable
{
    public const int FrameWidth = 32;
    public const int FrameHeight = 40;
    public const int DirectionCount = 8;
    public const int IdleFrameCount = AnimationStateLayout.IdleFrameCount;
    public const int WalkFrameCount = AnimationStateLayout.WalkFrameCount;
    public const int ColumnsPerDirection = AnimationStateLayout.ColumnCount;
    public const int SheetWidth = FrameWidth * ColumnsPerDirection;
    public const int SheetHeight = FrameHeight * DirectionCount;

    private const byte Outline = 18;
    private const byte Deep = 54;
    private const byte Dark = 90;
    private const byte Mid = 140;
    private const byte Light = 198;
    private const byte Bright = 255;

    private readonly Texture2D[] _bodySheets = new Texture2D[2];
    private readonly Texture2D[] _eyesSheets = new Texture2D[2];
    private readonly Texture2D[] _weaponSheets = new Texture2D[2];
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
            _weaponSheets[index] = CreateSheet(graphicsDevice, LayerKind.Weapon, styleKey: null, gender);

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

    public Texture2D GetWeaponSheet(CharacterGender gender) => _weaponSheets[GetGenderIndex(gender)];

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
        var column = AnimationStateLayout.GetColumn(animation.State, animation.FrameIndex);

        return new Rectangle(column * FrameWidth, row * FrameHeight, FrameWidth, FrameHeight);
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

        foreach (var sheet in _weaponSheets)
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
        Weapon,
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
                var state = AnimationStateLayout.GetStateAtColumn(column);
                var frameIndex = AnimationStateLayout.GetFrameIndexAtColumn(column);
                var walking = state == AnimationState.Walk;
                var poseFrame = walking ? frameIndex : Math.Min(frameIndex, IdleFrameCount - 1);
                var upperBob = state == AnimationState.MistDash
                    ? 0
                    : GetUpperBob(walking, poseFrame);
                var originX = column * FrameWidth;
                var originY = directionIndex * FrameHeight;

                // Mist dash renders as a translucent stretched silhouette without the
                // hair, eye and cloak layers so the afterimage reads as crimson mist.
                if (state == AnimationState.MistDash)
                {
                    if (kind == LayerKind.Body)
                    {
                        DrawMistSilhouette(pixels, originX, originY, direction, frameIndex);
                    }

                    continue;
                }

                switch (kind)
                {
                    case LayerKind.Body:
                        DrawBody(pixels, originX, originY, direction, walking, walking ? frameIndex : 0, upperBob, gender);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        ApplyOutline(pixels, originX, originY);
                        break;
                    case LayerKind.Eyes:
                        DrawEyes(pixels, originX, originY, direction, upperBob, gender);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        break;
                    case LayerKind.Weapon:
                        DrawWeapon(pixels, originX, originY, direction, state, frameIndex);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        break;
                    case LayerKind.Hair:
                        DrawHair(pixels, originX, originY, direction, upperBob, styleKey, gender);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        break;
                    case LayerKind.Cloak:
                        DrawCloak(pixels, originX, originY, direction, upperBob, styleKey, gender);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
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
            return frameIndex is 1 or 3 ? -2 : 0;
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
            1 => 2,
            3 => -2,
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
        var headX = 11 + (profile ? facingX * 2 : 0);
        var headY = 4 + upperBob;

        if (gender == CharacterGender.Female)
        {
            DrawFemaleBody(pixels, originX, originY, direction, walking, frameIndex, upperBob, headX, headY);
            return;
        }

        DrawMaleBody(pixels, originX, originY, direction, walking, frameIndex, headX, headY, facingX, profile);
    }

    private static void DrawMaleBody(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int headX,
        int headY,
        int facingX,
        bool profile)
    {
        var backFacing = IsBackFacing(direction);

        // Head, jaw and chin shadow with a 45-degree top-left rim.
        FillRect(pixels, originX, originY, headX, headY, 10, 8, Mid);
        FillRect(pixels, originX, originY, headX, headY, 10, 2, Light);
        FillRect(pixels, originX, originY, headX, headY, 3, 4, Light);
        FillRect(pixels, originX, originY, headX + 7, headY + 2, 3, 5, Dark);
        FillRect(pixels, originX, originY, headX + 2, headY + 6, 6, 2, Deep);
        FillRect(pixels, originX, originY, headX + 3, headY + 8, 4, 1, Deep);
        FillRect(pixels, originX, originY, headX + 1, headY + 1, 1, 2, Bright);

        // Neck and high gothic collar.
        FillRect(pixels, originX, originY, headX + 3, headY + 8, 4, 3, Dark);
        FillRect(pixels, originX, originY, headX + 2, headY + 9, 7, 2, Mid);

        var shoulderY = headY + 11;
        var torsoY = shoulderY + 3;

        // Broad muscular shoulders (18px) and a straight 12px torso.
        FillRect(pixels, originX, originY, 7, shoulderY, 18, 3, Dark);
        FillRect(pixels, originX, originY, 7, shoulderY, 12, 2, Mid);
        FillRect(pixels, originX, originY, 8, shoulderY, 4, 1, Light);
        FillRect(pixels, originX, originY, 10, torsoY, 12, 10, Dark);
        FillRect(pixels, originX, originY, 10, torsoY, 9, 2, Mid);
        FillRect(pixels, originX, originY, 10, torsoY, 3, 3, Light);

        // Draped coat panels with shaded vertical folds.
        FillRect(pixels, originX, originY, 8, torsoY + 4, 3, 10, Deep);
        FillRect(pixels, originX, originY, 21, torsoY + 4, 3, 10, Deep);
        FillRect(pixels, originX, originY, 9, torsoY + 6, 1, 7, Dark);
        FillRect(pixels, originX, originY, 22, torsoY + 6, 1, 7, Dark);

        // Arms, sleeve cuffs and gloves.
        var leftArmY = shoulderY + 2 + (walking && frameIndex == 0 ? -1 : 0);
        var rightArmY = shoulderY + 2 + (walking && frameIndex == 2 ? -1 : 0);
        FillRect(pixels, originX, originY, 5, leftArmY, 4, 7, Dark);
        FillRect(pixels, originX, originY, 5, leftArmY, 2, 4, Mid);
        FillRect(pixels, originX, originY, 23, rightArmY, 4, 7, Dark);
        FillRect(pixels, originX, originY, 24, rightArmY, 2, 4, Mid);
        FillRect(pixels, originX, originY, 4, leftArmY + 7, 4, 2, Light);
        FillRect(pixels, originX, originY, 24, rightArmY + 7, 4, 2, Light);

        // Leather belt with a bright gold buckle.
        var beltY = torsoY + 9;
        FillRect(pixels, originX, originY, 10, beltY, 12, 2, Deep);
        FillRect(pixels, originX, originY, 14, beltY, 4, 2, Bright);
        FillRect(pixels, originX, originY, 15, beltY + 1, 2, 1, Light);

        if (!backFacing)
        {
            FillRect(pixels, originX, originY, 11, torsoY + 2, 1, 5, Light);
            FillRect(pixels, originX, originY, 20, torsoY + 2, 1, 5, Deep);
        }

        // Sturdy boots with a wider stance.
        var stride = walking ? (frameIndex == 0 ? 2 : frameIndex == 2 ? -2 : 0) : 0;
        var leftLegX = 10 - (stride > 0 ? facingX : 0);
        var rightLegX = 17 + (stride < 0 ? facingX : 0);
        FillRect(pixels, originX, originY, leftLegX, beltY + 2, 5, 6, Deep);
        FillRect(pixels, originX, originY, rightLegX, beltY + 2, 5, 6, Deep);
        FillRect(pixels, originX, originY, leftLegX, beltY + 2, 2, 4, Dark);
        FillRect(pixels, originX, originY, rightLegX + 3, beltY + 2, 2, 4, Dark);
        FillRect(pixels, originX, originY, leftLegX - 1, beltY + 8, 7, 3, Outline);
        FillRect(pixels, originX, originY, rightLegX - 1, beltY + 8, 7, 3, Outline);
        FillRect(pixels, originX, originY, leftLegX, beltY + 8, 4, 1, Mid);
        FillRect(pixels, originX, originY, rightLegX + 1, beltY + 8, 4, 1, Mid);

        if (!profile && !backFacing)
        {
            FillRect(pixels, originX, originY, headX + 3, headY + 5, 1, 2, Deep);
            FillRect(pixels, originX, originY, headX + 6, headY + 5, 1, 2, Deep);
        }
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
        int headY)
    {
        var sway = GetHipSway(walking, frameIndex);
        var facingX = GetFacingX(direction);
        var profile = IsProfile(direction);
        var backFacing = IsBackFacing(direction);
        headX += sway;

        // Head with a softer jaw and chin shadow.
        FillRect(pixels, originX, originY, headX, headY, 9, 8, Mid);
        FillRect(pixels, originX, originY, headX, headY, 9, 2, Light);
        FillRect(pixels, originX, originY, headX, headY, 3, 4, Light);
        FillRect(pixels, originX, originY, headX + 6, headY + 2, 3, 5, Dark);
        FillRect(pixels, originX, originY, headX + 2, headY + 6, 5, 2, Deep);
        FillRect(pixels, originX, originY, headX + 3, headY + 8, 3, 1, Deep);
        FillRect(pixels, originX, originY, headX + 1, headY + 1, 1, 2, Bright);

        // Slender neck and fitted high collar.
        FillRect(pixels, originX, originY, headX + 3, headY + 8, 3, 2, Dark);
        FillRect(pixels, originX, originY, headX + 1, headY + 9, 7, 2, Mid);
        FillRect(pixels, originX, originY, headX, headY + 9, 2, 2, Light);

        var shoulderY = headY + 11;
        var waistY = shoulderY + 4;
        var hipsY = waistY + 5;

        // Narrower shoulders (13px), pinched waist (8px), flared skirt (15px).
        FillRect(pixels, originX, originY, 9, shoulderY, 13, 3, Dark);
        FillRect(pixels, originX, originY, 9, shoulderY, 10, 2, Mid);
        FillRect(pixels, originX, originY, 10, shoulderY, 4, 1, Light);
        FillRect(pixels, originX, originY, 11, shoulderY + 3, 8, 3, Dark);
        FillRect(pixels, originX, originY, 11, shoulderY + 3, 6, 1, Mid);
        FillRect(pixels, originX, originY, 12, waistY + 1, 8, 4, Dark);
        FillRect(pixels, originX, originY, 12, waistY + 1, 6, 1, Mid);

        // Flared gothic skirt/coat with a ragged hem and shaded folds.
        var hipsX = 8 + sway;
        FillRect(pixels, originX, originY, hipsX, hipsY, 15, 8, Dark);
        FillRect(pixels, originX, originY, hipsX + 1, hipsY, 13, 2, Mid);
        FillRect(pixels, originX, originY, hipsX, hipsY, 3, 5, Deep);
        FillRect(pixels, originX, originY, hipsX + 12, hipsY, 3, 5, Deep);
        FillRect(pixels, originX, originY, hipsX + 4, hipsY + 2, 1, 5, Deep);
        FillRect(pixels, originX, originY, hipsX + 9, hipsY + 2, 1, 5, Deep);
        FillRect(pixels, originX, originY, hipsX + 2, hipsY + 8, 4, 1, Deep);
        FillRect(pixels, originX, originY, hipsX + 9, hipsY + 8, 4, 1, Deep);

        // Fitted sleeves with cuffs.
        var leftArmY = shoulderY + 2 + (walking && frameIndex == 0 ? -1 : 0);
        var rightArmY = shoulderY + 2 + (walking && frameIndex == 2 ? -1 : 0);
        FillRect(pixels, originX, originY, 7, leftArmY, 3, 6, Dark);
        FillRect(pixels, originX, originY, 7, leftArmY, 2, 3, Mid);
        FillRect(pixels, originX, originY, 21, rightArmY, 3, 6, Dark);
        FillRect(pixels, originX, originY, 22, rightArmY, 2, 3, Mid);
        FillRect(pixels, originX, originY, 6, leftArmY + 6, 4, 2, Light);
        FillRect(pixels, originX, originY, 21, rightArmY + 6, 4, 2, Light);

        // Belt with a gold buckle.
        FillRect(pixels, originX, originY, 11, waistY + 3, 9, 2, Deep);
        FillRect(pixels, originX, originY, 14, waistY + 3, 4, 2, Bright);
        FillRect(pixels, originX, originY, 15, waistY + 4, 2, 1, Light);

        if (!backFacing)
        {
            FillRect(pixels, originX, originY, 12, shoulderY + 3, 1, 4, Light);
            FillRect(pixels, originX, originY, 18, shoulderY + 3, 1, 4, Deep);
        }

        // Boots peeking below the hem, following the sway and stride.
        var stride = walking ? (frameIndex == 0 ? facingX : frameIndex == 2 ? -facingX : 0) : 0;
        var leftBootX = 12 + sway + (profile ? stride : 0);
        var rightBootX = 16 + sway + (profile ? -stride : 0);
        FillRect(pixels, originX, originY, leftBootX, hipsY + 8, 3, 3, Deep);
        FillRect(pixels, originX, originY, rightBootX, hipsY + 8, 3, 3, Deep);
        FillRect(pixels, originX, originY, leftBootX, hipsY + 10, 3, 1, Outline);
        FillRect(pixels, originX, originY, rightBootX, hipsY + 10, 3, 1, Outline);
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
        var female = gender == CharacterGender.Female;
        var headX = 11 + (profile ? facingX * 2 : 0) + (female ? -1 : 0);
        var headY = 4 + upperBob;
        var eyeY = headY + 5;

        if (profile)
        {
            var eyeX = facingX > 0 ? headX + 6 : headX + 1;
            FillRect(pixels, originX, originY, eyeX, eyeY, 2, 2, Bright);
            FillRect(pixels, originX, originY, eyeX, eyeY - 1, 3, 1, Mid);
            return;
        }

        var shift = facingX * 1;
        var eyeWidth = female ? 2 : 2;
        // Brow line above each 2x2 expressive eye.
        FillRect(pixels, originX, originY, headX + 2 + shift, eyeY - 1, 3, 1, Dark);
        FillRect(pixels, originX, originY, headX + 6 + shift, eyeY - 1, 3, 1, Dark);
        FillRect(pixels, originX, originY, headX + 2 + shift, eyeY, eyeWidth, 2, Bright);
        FillRect(pixels, originX, originY, headX + 6 + shift, eyeY, eyeWidth, 2, Bright);
        FillRect(pixels, originX, originY, headX + 3 + shift, eyeY, 1, 1, Light);
        FillRect(pixels, originX, originY, headX + 7 + shift, eyeY, 1, 1, Light);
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
        var headX = 11 + (profile ? facingX * 2 : 0) + (female ? -1 : 0);
        var headY = 4 + upperBob;

        if (string.Equals(styleKey, "hair_hood", StringComparison.OrdinalIgnoreCase))
        {
            // Heavy hood with a pointed crown, multi-strand folds and a shadowed brow.
            FillRect(pixels, originX, originY, headX - 4, headY - 2, 17, 5, Light);
            FillRect(pixels, originX, originY, headX - 3, headY + 3, 3, female ? 15 : 12, Mid);
            FillRect(pixels, originX, originY, headX + 9, headY + 3, 3, female ? 15 : 12, Mid);
            FillRect(pixels, originX, originY, headX + 4, headY - 4, 3, 2, Bright);
            FillRect(pixels, originX, originY, headX - 4, headY - 2, 4, 2, Bright);
            FillRect(pixels, originX, originY, headX - 3, headY + 5, 1, female ? 11 : 8, Dark);
            FillRect(pixels, originX, originY, headX + 11, headY + 5, 1, female ? 11 : 8, Deep);

            if (IsBackFacing(direction))
            {
                FillRect(pixels, originX, originY, headX - 3, headY + 1, 15, female ? 16 : 13, Mid);
                FillRect(pixels, originX, originY, headX - 1, headY + 4, 11, female ? 11 : 8, Dark);
                FillRect(pixels, originX, originY, headX + 1, headY + 6, 2, 6, Light);
            }
            else
            {
                FillRect(pixels, originX, originY, headX - 1, headY + 6, 11, 2, Deep);
                FillRect(pixels, originX, originY, headX + 1, headY + 6, 2, 1, Mid);
            }

            return;
        }

        // Default to long hair for unknown keys.
        // Multi-strand crown with a 45-degree top-left specular highlight.
        FillRect(pixels, originX, originY, headX - 2, headY - 2, 14, 4, Mid);
        FillRect(pixels, originX, originY, headX - 2, headY - 2, 9, 2, Light);
        FillRect(pixels, originX, originY, headX - 1, headY - 1, 4, 1, Bright);
        FillRect(pixels, originX, originY, headX + 8, headY - 1, 2, 3, Deep);
        FillRect(pixels, originX, originY, headX - 3, headY + 2, 2, female ? 18 : 13, Mid);
        FillRect(pixels, originX, originY, headX + 11, headY + 2, 2, female ? 18 : 13, Dark);
        FillRect(pixels, originX, originY, headX - 2, headY + 3, 1, female ? 15 : 10, Light);
        FillRect(pixels, originX, originY, headX + 11, headY + 3, 1, female ? 15 : 10, Deep);

        if (IsBackFacing(direction))
        {
            FillRect(pixels, originX, originY, headX - 1, headY, 12, female ? 19 : 14, Bright);
            FillRect(pixels, originX, originY, headX, headY + 2, 10, female ? 16 : 11, Light);
            FillRect(pixels, originX, originY, headX + 2, headY + 5, 2, female ? 13 : 9, Mid);
            FillRect(pixels, originX, originY, headX + 7, headY + 6, 2, female ? 11 : 7, Dark);
            FillRect(pixels, originX, originY, headX + 1, headY + 9, 1, female ? 8 : 5, Deep);
        }
        else
        {
            FillRect(pixels, originX, originY, headX + 1, headY + 2, 6, 2, Mid);
            FillRect(pixels, originX, originY, headX + 2, headY + 2, 2, 1, Bright);
            FillRect(pixels, originX, originY, headX + 1, headY + 4, 1, 2, Dark);
            FillRect(pixels, originX, originY, headX + 6, headY + 4, 1, 2, Dark);

            if (female)
            {
                FillRect(pixels, originX, originY, headX - 2, headY + 6, 2, 7, Light);
                FillRect(pixels, originX, originY, headX + 10, headY + 6, 2, 6, Dark);
                FillRect(pixels, originX, originY, headX + 2, headY + 7, 1, 9, Dark);
                FillRect(pixels, originX, originY, headX + 6, headY + 7, 1, 7, Deep);
            }
            else
            {
                FillRect(pixels, originX, originY, headX - 2, headY + 6, 1, 4, Light);
                FillRect(pixels, originX, originY, headX + 11, headY + 6, 1, 3, Dark);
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
        var shoulderY = 15 + upperBob;
        var backFacing = IsBackFacing(direction);
        var female = gender == CharacterGender.Female;

        if (string.Equals(styleKey, "cloak_noble", StringComparison.OrdinalIgnoreCase))
        {
            if (female)
            {
                // High collar, fitted bodice neckline and a flared noble hem.
                FillRect(pixels, originX, originY, 10, shoulderY - 2, 11, 3, Bright);
                FillRect(pixels, originX, originY, 9, shoulderY + 1, 13, 3, Light);
                FillRect(pixels, originX, originY, 9, shoulderY + 4, 11, 3, Mid);
                FillRect(pixels, originX, originY, 8, shoulderY + 7, 15, 2, Light);
                FillRect(pixels, originX, originY, 8, shoulderY + 9, 15, 1, Deep);
                FillRect(pixels, originX, originY, 12, shoulderY + 4, 1, 5, Dark);
                FillRect(pixels, originX, originY, 18, shoulderY + 4, 1, 5, Dark);
                FillRect(pixels, originX, originY, 7, shoulderY + 3, 1, 5, Deep);
                FillRect(pixels, originX, originY, 23, shoulderY + 3, 1, 5, Deep);
            }
            else
            {
                // High gothic collar, smooth hem and restrained vertical folds.
                FillRect(pixels, originX, originY, 8, shoulderY - 2, 16, 3, Bright);
                FillRect(pixels, originX, originY, 7, shoulderY + 1, 18, 3, Light);
                FillRect(pixels, originX, originY, 8, shoulderY + 3, 16, 8, Mid);
                FillRect(pixels, originX, originY, 8, shoulderY + 3, 2, 8, Dark);
                FillRect(pixels, originX, originY, 22, shoulderY + 3, 2, 8, Dark);
                FillRect(pixels, originX, originY, 12, shoulderY + 5, 1, 6, Deep);
                FillRect(pixels, originX, originY, 18, shoulderY + 5, 1, 6, Deep);
                FillRect(pixels, originX, originY, 8, shoulderY + 11, 16, 1, Deep);
            }

            if (backFacing)
            {
                FillRect(pixels, originX, originY, 9, shoulderY + 1, 14, 9, Light);
                FillRect(pixels, originX, originY, 11, shoulderY + 3, 10, 5, Mid);
                FillRect(pixels, originX, originY, 13, shoulderY + 4, 1, 4, Dark);
            }

            return;
        }

        if (string.Equals(styleKey, "cloak_mantle", StringComparison.OrdinalIgnoreCase))
        {
            if (female)
            {
                // Draped mantle that narrows at the shoulders and points at the hem.
                FillRect(pixels, originX, originY, 7, shoulderY, 18, 3, Bright);
                FillRect(pixels, originX, originY, 8, shoulderY + 3, 16, 3, Light);
                FillRect(pixels, originX, originY, 10, shoulderY + 6, 12, 2, Mid);
                FillRect(pixels, originX, originY, 7, shoulderY, 2, 6, Mid);
                FillRect(pixels, originX, originY, 23, shoulderY, 2, 6, Mid);
                FillRect(pixels, originX, originY, 10, shoulderY + 4, 4, 2, Dark);
                FillRect(pixels, originX, originY, 18, shoulderY + 4, 4, 2, Dark);
                return;
            }

            // A wide shoulder mantle with a pointed center and trimmed edges.
            FillRect(pixels, originX, originY, 5, shoulderY, 22, 3, Bright);
            FillRect(pixels, originX, originY, 6, shoulderY + 3, 20, 3, Light);
            FillRect(pixels, originX, originY, 8, shoulderY + 6, 16, 2, Mid);
            FillRect(pixels, originX, originY, 5, shoulderY, 2, 5, Mid);
            FillRect(pixels, originX, originY, 25, shoulderY, 2, 5, Mid);
            FillRect(pixels, originX, originY, 10, shoulderY + 4, 4, 2, Dark);
            FillRect(pixels, originX, originY, 18, shoulderY + 4, 4, 2, Dark);
            return;
        }

        if (female)
        {
            // Tattered cloak with a pinched shoulder line and a ragged hem.
            FillRect(pixels, originX, originY, 8, shoulderY, 16, 3, Light);
            FillRect(pixels, originX, originY, 9, shoulderY + 3, 14, 6, Mid);
            FillRect(pixels, originX, originY, 7, shoulderY + 9, 18, 3, Mid);
            FillRect(pixels, originX, originY, 7, shoulderY + 11, 4, 1, Dark);
            FillRect(pixels, originX, originY, 14, shoulderY + 11, 5, 1, Dark);
            FillRect(pixels, originX, originY, 21, shoulderY + 11, 4, 1, Dark);
            FillRect(pixels, originX, originY, 11, shoulderY + 4, 2, 4, Deep);
            FillRect(pixels, originX, originY, 18, shoulderY + 5, 2, 3, Deep);

            if (backFacing)
            {
                FillRect(pixels, originX, originY, 9, shoulderY + 3, 14, 8, Light);
                FillRect(pixels, originX, originY, 11, shoulderY + 5, 10, 4, Mid);
            }

            return;
        }

        // Default tattered cloak: broad shoulders and a ragged, shaded hem.
        FillRect(pixels, originX, originY, 6, shoulderY, 20, 3, Light);
        FillRect(pixels, originX, originY, 8, shoulderY + 3, 16, 7, Mid);

        if (backFacing)
        {
            FillRect(pixels, originX, originY, 8, shoulderY + 3, 16, 9, Light);
            FillRect(pixels, originX, originY, 10, shoulderY + 5, 12, 6, Mid);
        }

        FillRect(pixels, originX, originY, 8, shoulderY + 3, 2, 7, Dark);
        FillRect(pixels, originX, originY, 22, shoulderY + 3, 2, 7, Dark);
        FillRect(pixels, originX, originY, 10, shoulderY + 10, 4, 1, Dark);
        FillRect(pixels, originX, originY, 16, shoulderY + 10, 3, 1, Dark);
        FillRect(pixels, originX, originY, 21, shoulderY + 10, 3, 1, Dark);
        FillRect(pixels, originX, originY, 13, shoulderY + 4, 1, 5, Deep);
    }

    private static void DrawWeapon(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        AnimationState state,
        int frameIndex)
    {
        var facingX = GetFacingX(direction);
        var side = facingX == 0 ? 1 : facingX;
        const int armY = 20;

        switch (state)
        {
            case AnimationState.AttackWindup:
                // Claw pulled back behind the shoulder, further back on the second frame.
                var pullY = armY - frameIndex;
                var pullX = 15 - side * (9 + frameIndex);
                FillRect(pixels, originX, originY, pullX, pullY, 7, 2, Bright);
                FillRect(pixels, originX, originY, pullX - (side > 0 ? 3 : 0), pullY + 1, 3, 1, Light);
                FillRect(pixels, originX, originY, 15, armY + 1, 5, 2, Mid);
                break;
            case AnimationState.AttackStrike:
                // Full forward lunge: long arm with a silver blade or crimson talons.
                var reach = 11 + frameIndex * 2;
                var startX = 15 + side * 3;
                var endX = startX + side * reach;
                DrawLine(pixels, originX, originY, startX, armY, endX, armY - 1, Bright);
                DrawLine(pixels, originX, originY, startX, armY + 1, endX, armY, Mid);
                FillRect(pixels, originX, originY, Math.Min(endX, endX - (side > 0 ? 2 : -2)), armY - 3, 2, 6, Bright);
                FillRect(pixels, originX, originY, endX, armY - 1, 3, 1, Light);
                break;
            case AnimationState.AttackRecovery:
                // Follow-through returning towards the shoulder.
                var backX = 15 + side * (7 - frameIndex * 3);
                FillRect(pixels, originX, originY, backX, armY, 6, 2, Mid);
                FillRect(pixels, originX, originY, backX + (side > 0 ? 5 : 0), armY - 2, 2, 5, Light);
                break;
            case AnimationState.FeedBite:
                // Predatory grapple talons driven forward at the victim's throat.
                var biteX = 15 + side * (8 + frameIndex);
                FillRect(pixels, originX, originY, biteX, armY - 5, 3, 9, Bright);
                FillRect(pixels, originX, originY, biteX + (side > 0 ? 2 : -2), armY - 6, 2, 3, Light);
                break;
        }
    }

    private static void DrawMistSilhouette(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        int frameIndex)
    {
        var facingX = GetFacingX(direction);
        var trailLength = 5 + frameIndex * 2;

        // Trailing wisps behind an elongated, semi-transparent silhouette.
        for (var step = 0; step < trailLength; step += 2)
        {
            var trailX = 9 - step - (facingX < 0 ? -4 : 0);
            MistFill(pixels, originX, originY, trailX, 12 + step, 7, 16 - step, Deep, 80);
            MistFill(pixels, originX, originY, trailX + 8, 15 + step, 6, 12 - step, Deep, 70);
        }

        MistFill(pixels, originX, originY, 10, 6 + frameIndex, 11, 8, Mid, 160);
        MistFill(pixels, originX, originY, 8, 14 + frameIndex, 15, 12, Mid, 150);
        MistFill(pixels, originX, originY, 7 + facingX, 26, 17, 3, Deep, 120);
        MistFill(pixels, originX, originY, 11, 4 + frameIndex, 5, 2, Light, 170);
    }

    private static void ApplyActionShift(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        AnimationState state,
        int frameIndex)
    {
        var facingX = GetFacingX(direction);
        var side = facingX == 0 ? 1 : facingX;
        var (offsetX, offsetY) = state switch
        {
            AnimationState.AttackWindup => (-side * (1 + frameIndex), 0),
            AnimationState.AttackStrike => (side * (2 + frameIndex), -1),
            AnimationState.AttackRecovery => (side * (1 - frameIndex), 0),
            AnimationState.FeedBite => (side * 2, 1),
            AnimationState.Hurt => (-side * 2, 1),
            _ => (0, 0)
        };

        ShiftFrame(pixels, originX, originY, offsetX, offsetY);
    }

    private static void ShiftFrame(Color[] pixels, int originX, int originY, int offsetX, int offsetY)
    {
        if (offsetX == 0 && offsetY == 0)
        {
            return;
        }

        var buffer = new Color[FrameWidth * FrameHeight];
        for (var y = 0; y < FrameHeight; y++)
        {
            for (var x = 0; x < FrameWidth; x++)
            {
                buffer[y * FrameWidth + x] = pixels[(originY + y) * SheetWidth + originX + x];
            }
        }

        for (var y = 0; y < FrameHeight; y++)
        {
            for (var x = 0; x < FrameWidth; x++)
            {
                pixels[(originY + y) * SheetWidth + originX + x] = default;
            }
        }

        for (var y = 0; y < FrameHeight; y++)
        {
            var targetY = y + offsetY;
            if (targetY < 0 || targetY >= FrameHeight)
            {
                continue;
            }

            for (var x = 0; x < FrameWidth; x++)
            {
                var targetX = x + offsetX;
                if (targetX < 0 || targetX >= FrameWidth)
                {
                    continue;
                }

                pixels[(originY + targetY) * SheetWidth + originX + targetX] = buffer[y * FrameWidth + x];
            }
        }
    }

    private static void DrawLine(
        Color[] pixels,
        int originX,
        int originY,
        int x0,
        int y0,
        int x1,
        int y1,
        byte brightness)
    {
        var dx = Math.Abs(x1 - x0);
        var sx = x0 < x1 ? 1 : -1;
        var dy = -Math.Abs(y1 - y0);
        var sy = y0 < y1 ? 1 : -1;
        var error = dx + dy;

        while (true)
        {
            SetPixel(pixels, originX, originY, x0, y0, brightness);
            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            var doubled = 2 * error;
            if (doubled >= dy)
            {
                error += dy;
                x0 += sx;
            }

            if (doubled <= dx)
            {
                error += dx;
                y0 += sy;
            }
        }
    }

    private static void MistFill(
        Color[] pixels,
        int originX,
        int originY,
        int x,
        int y,
        int width,
        int height,
        byte brightness,
        byte alpha)
    {
        for (var py = y; py < y + height; py++)
        {
            for (var px = x; px < x + width; px++)
            {
                SetPixelAlpha(pixels, originX, originY, px, py, brightness, alpha);
            }
        }
    }

    private static void SetPixelAlpha(
        Color[] pixels,
        int originX,
        int originY,
        int x,
        int y,
        byte brightness,
        byte alpha)
    {
        if ((uint)x >= FrameWidth || (uint)y >= FrameHeight)
        {
            return;
        }

        pixels[(originY + y) * SheetWidth + originX + x] = new Color(brightness, brightness, brightness, alpha);
    }

    private static void ApplyOutline(Color[] pixels, int originX, int originY)
    {
        Span<bool> hasContent = stackalloc bool[FrameWidth * FrameHeight];
        for (var y = 0; y < FrameHeight; y++)
        {
            for (var x = 0; x < FrameWidth; x++)
            {
                hasContent[y * FrameWidth + x] = pixels[(originY + y) * SheetWidth + originX + x].A > 0;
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
        if ((uint)x >= FrameWidth || (uint)y >= FrameHeight)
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
