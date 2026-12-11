using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Generates the layered 32x48 pixel-art sheets used by <see cref="LayeredCharacterRenderer"/>.
/// Fills stay greyscale so the layers can be tinted with the player's configured colours at
/// draw time, while the outlines keep the literal <see cref="#100C18"/> ink and are surrounded
/// by 50% blended pixels from a deterministic startup-only anti-aliasing pass.
/// The head is a 10x11 rounded oval on a three-heads-tall body; male and female actors share
/// the anatomy but use distinct shoulder, waist and hip silhouettes.
/// Layout: one row per facing direction, then idle frames followed by walk frames.
/// </summary>
public sealed class ProceduralCharacterTextures : IDisposable
{
    public const int FrameWidth = 32;
    public const int FrameHeight = 48;
    public const int DirectionCount = 8;
    public const int IdleFrameCount = AnimationStateLayout.IdleFrameCount;
    public const int WalkFrameCount = AnimationStateLayout.WalkFrameCount;
    public const int ColumnsPerDirection = AnimationStateLayout.ColumnCount;
    public const int SheetWidth = FrameWidth * ColumnsPerDirection;
    public const int SheetHeight = FrameHeight * DirectionCount;

    public const byte Outline = 18;
    private const byte Deep = 54;
    private const byte Dark = 90;
    private const byte Mid = 140;
    private const byte Light = 198;
    private const byte Bright = 255;

    // #100C18 selective outline.
    private static readonly Color Ink = new(0x10, 0x0C, 0x18);
    private static readonly Color Rose = new(0xC2, 0x84, 0x8C);
    private static readonly Color Gold = new(0xE8, 0xAD, 0x48);
    private static readonly Color Silver = new(0xC8, 0xD2, 0xDE);
    private static readonly Color Crimson = new(0xB8, 0x1B, 0x2E);
    private static readonly Color Ruby = new(0xD2, 0x2A, 0x44);

    private readonly Texture2D[] _bodySheets = new Texture2D[2];
    private readonly Texture2D[] _eyesSheets = new Texture2D[2];
    private readonly Texture2D[] _weaponSheets = new Texture2D[2];
    private readonly Dictionary<string, Texture2D>[] _hairSheets =
    [
        new(StringComparer.OrdinalIgnoreCase),
        new(StringComparer.OrdinalIgnoreCase)
    ];
    private readonly Dictionary<string, Texture2D>[] _hairBackSheets =
    [
        new(StringComparer.OrdinalIgnoreCase),
        new(StringComparer.OrdinalIgnoreCase)
    ];
    private readonly Dictionary<string, Texture2D>[] _cloakSheets =
    [
        new(StringComparer.OrdinalIgnoreCase),
        new(StringComparer.OrdinalIgnoreCase)
    ];
    private readonly Dictionary<string, Texture2D>[] _outfitSheets =
    [
        new(StringComparer.OrdinalIgnoreCase),
        new(StringComparer.OrdinalIgnoreCase)
    ];
    private readonly Dictionary<string, Texture2D>[] _facialSheets =
    [
        new(StringComparer.OrdinalIgnoreCase),
        new(StringComparer.OrdinalIgnoreCase)
    ];
    private readonly Dictionary<string, Texture2D>[] _accessorySheets =
    [
        new(StringComparer.OrdinalIgnoreCase),
        new(StringComparer.OrdinalIgnoreCase)
    ];

    public ProceduralCharacterTextures(GraphicsDevice graphicsDevice, AppearanceOptions appearanceOptions)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(appearanceOptions);

        foreach (var gender in new[] { CharacterGender.Male, CharacterGender.Female })
        {
            var index = GetGenderIndex(gender);
            _bodySheets[index] = CreateSheet(graphicsDevice, LayerKind.Body, styleKey: null, gender);
            _eyesSheets[index] = CreateSheet(graphicsDevice, LayerKind.Eyes, styleKey: null, gender);
            _weaponSheets[index] = CreateSheet(graphicsDevice, LayerKind.Weapon, styleKey: null, gender);

            foreach (var key in appearanceOptions.HairStyleKeys)
            {
                _hairSheets[index][key] = CreateSheet(graphicsDevice, LayerKind.Hair, key, gender);
                _hairBackSheets[index][key] = CreateSheet(graphicsDevice, LayerKind.HairBack, key, gender);
            }

            foreach (var key in appearanceOptions.CloakStyleKeys)
            {
                _cloakSheets[index][key] = CreateSheet(graphicsDevice, LayerKind.Cloak, key, gender);
            }

            foreach (var key in appearanceOptions.OutfitStyleKeys)
            {
                _outfitSheets[index][key] = CreateSheet(graphicsDevice, LayerKind.Outfit, key, gender);
            }

            foreach (var key in appearanceOptions.FacialDetailKeys)
            {
                _facialSheets[index][key] = CreateSheet(graphicsDevice, LayerKind.Facial, key, gender);
            }

            foreach (var key in appearanceOptions.AccessoryKeys)
            {
                _accessorySheets[index][key] = CreateSheet(graphicsDevice, LayerKind.Accessory, key, gender);
            }
        }
    }

    public Texture2D GetBodySheet(CharacterGender gender) => _bodySheets[GetGenderIndex(gender)];

    public Texture2D GetEyesSheet(CharacterGender gender) => _eyesSheets[GetGenderIndex(gender)];

    public Texture2D GetWeaponSheet(CharacterGender gender) => _weaponSheets[GetGenderIndex(gender)];

    public Texture2D? GetHairSheet(CharacterGender gender, string? styleKey)
    {
        return TryGet(_hairSheets, gender, styleKey);
    }

    public Texture2D? GetHairBackSheet(CharacterGender gender, string? styleKey)
    {
        return TryGet(_hairBackSheets, gender, styleKey);
    }

    public Texture2D? GetCloakSheet(CharacterGender gender, string? styleKey)
    {
        return TryGet(_cloakSheets, gender, styleKey);
    }

    public Texture2D? GetOutfitSheet(CharacterGender gender, string? styleKey)
    {
        return TryGet(_outfitSheets, gender, styleKey);
    }

    public Texture2D? GetFacialSheet(CharacterGender gender, string? styleKey)
    {
        return TryGet(_facialSheets, gender, styleKey);
    }

    public Texture2D? GetAccessorySheet(CharacterGender gender, string? styleKey)
    {
        return TryGet(_accessorySheets, gender, styleKey);
    }

    public static Rectangle GetSourceRectangle(AnimationComponent animation)
    {
        var row = Math.Clamp((int)animation.Direction, 0, DirectionCount - 1);
        var column = AnimationStateLayout.GetColumn(animation.State, animation.FrameIndex);

        return new Rectangle(column * FrameWidth, row * FrameHeight, FrameWidth, FrameHeight);
    }

    public void Dispose()
    {
        DisposeAll(_bodySheets);
        DisposeAll(_eyesSheets);
        DisposeAll(_weaponSheets);
        DisposeLayers(_hairSheets);
        DisposeLayers(_hairBackSheets);
        DisposeLayers(_cloakSheets);
        DisposeLayers(_outfitSheets);
        DisposeLayers(_facialSheets);
        DisposeLayers(_accessorySheets);
    }

    private static void DisposeAll(Texture2D[] sheets)
    {
        foreach (var sheet in sheets)
        {
            sheet.Dispose();
        }
    }

    private static void DisposeLayers(Dictionary<string, Texture2D>[] layers)
    {
        foreach (var sheets in layers)
        {
            foreach (var texture in sheets.Values)
            {
                texture.Dispose();
            }

            sheets.Clear();
        }
    }

    private static Texture2D? TryGet(
        Dictionary<string, Texture2D>[] layers,
        CharacterGender gender,
        string? styleKey)
    {
        return styleKey is not null && layers[GetGenderIndex(gender)].TryGetValue(styleKey, out var texture)
            ? texture
            : null;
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
        HairBack,
        Cloak,
        Outfit,
        Facial,
        Accessory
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
                // hair, eye, outfit, facial and accessory layers.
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
                        DrawBody(pixels, originX, originY, direction, walking, poseFrame, upperBob, gender);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        ApplyOutline(pixels, originX, originY);
                        ApplyPixelArtAntiAliasing(pixels, originX, originY);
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
                        DrawHair(pixels, originX, originY, direction, upperBob, styleKey, gender, backLayer: false);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        ApplyOutline(pixels, originX, originY);
                        ApplyPixelArtAntiAliasing(pixels, originX, originY);
                        break;
                    case LayerKind.HairBack:
                        DrawHair(pixels, originX, originY, direction, upperBob, styleKey, gender, backLayer: true);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        ApplyOutline(pixels, originX, originY);
                        ApplyPixelArtAntiAliasing(pixels, originX, originY);
                        break;
                    case LayerKind.Cloak:
                        DrawCloak(pixels, originX, originY, direction, upperBob, styleKey, gender);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        ApplyOutline(pixels, originX, originY);
                        ApplyPixelArtAntiAliasing(pixels, originX, originY);
                        break;
                    case LayerKind.Outfit:
                        DrawOutfit(pixels, originX, originY, direction, upperBob, styleKey, gender);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        ApplyOutline(pixels, originX, originY);
                        ApplyPixelArtAntiAliasing(pixels, originX, originY);
                        break;
                    case LayerKind.Facial:
                        DrawFacialDetail(pixels, originX, originY, direction, upperBob, styleKey);
                        ApplyActionShift(pixels, originX, originY, direction, state, frameIndex);
                        break;
                    case LayerKind.Accessory:
                        DrawAccessory(pixels, originX, originY, direction, upperBob, styleKey);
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
            return frameIndex is 1 or 3 ? -1 : 0;
        }

        return frameIndex == 1 ? 1 : 0;
    }

    private static int GetHipSway(bool walking, int frameIndex)
    {
        if (!walking)
        {
            return 0;
        }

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
        var backFacing = IsBackFacing(direction);
        var headX = 11 + (profile ? facingX * 2 : 0);
        var headY = 2 + upperBob;

        DrawHead(pixels, originX, originY, headX, headY, facingX, profile, backFacing, gender);

        var neckY = headY + 11;
        Fill(pixels, originX, originY, headX + 4, neckY, 2, 2, Dark);
        SetPixelShade(pixels, originX, originY, headX + 4, neckY + 1, Deep);
        SetPixelShade(pixels, originX, originY, headX + 5, neckY + 1, Deep);

        var shoulderY = headY + 13;

        if (gender == CharacterGender.Female)
        {
            DrawFemaleBody(pixels, originX, originY, direction, walking, frameIndex, shoulderY, facingX, profile);
        }
        else
        {
            DrawMaleBody(pixels, originX, originY, direction, walking, frameIndex, shoulderY, facingX, profile);
        }
    }

    private static void DrawHead(
        Color[] pixels,
        int originX,
        int originY,
        int headX,
        int headY,
        int facingX,
        bool profile,
        bool backFacing,
        CharacterGender gender)
    {
        // 10x11 rounded oval with a tapered jawline.
        Span<int> widths = stackalloc int[11] { 6, 8, 10, 10, 10, 10, 10, 10, 9, 8, 5 };
        Span<int> offsets = stackalloc int[11] { 2, 1, 0, 0, 0, 0, 0, 0, 0, 1, 3 };
        for (var row = 0; row < 11; row++)
        {
            var shade = row < 2 ? Light : Mid;
            Fill(pixels, originX, originY, headX + offsets[row], headY + row, widths[row], 1, shade);
        }

        // 45-degree top-left moon rim and right cheek shadow.
        Fill(pixels, originX, originY, headX, headY + 2, 1, 7, Light);
        Fill(pixels, originX, originY, headX + 1, headY + 1, 4, 1, Bright);
        Fill(pixels, originX, originY, headX + 7, headY + 3, 2, 4, Dark);
        Fill(pixels, originX, originY, headX + 1, headY + 8, 8, 1, Dark);
        Fill(pixels, originX, originY, headX + 2, headY + 9, 6, 1, Dark);
        Fill(pixels, originX, originY, headX + 3, headY + 10, 3, 1, Deep);

        if (backFacing)
        {
            return;
        }

        // Nose bridge, natural mouth line and subtle shading around it.
        var noseX = headX + (profile ? (facingX > 0 ? 7 : 2) : 5);
        SetPixelShade(pixels, originX, originY, noseX, headY + 6, Light);
        SetPixelShade(pixels, originX, originY, noseX + 1, headY + 7, Deep);
        Fill(pixels, originX, originY, headX + 4 + (profile ? facingX : 0), headY + 8, 3, 1, Deep);
        SetPixelRgb(pixels, originX, originY, headX + 5 + (profile ? facingX : 0), headY + 8, Rose);

        if (gender == CharacterGender.Female)
        {
            SetPixelShade(pixels, originX, originY, headX + 2, headY + 4, Bright);
        }
    }

    private static void DrawMaleBody(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int shoulderY,
        int facingX,
        bool profile)
    {
        var backFacing = IsBackFacing(direction);

        // Broad tapered shoulders (14px) and a defined chest-to-waist V-taper.
        Fill(pixels, originX, originY, 10, shoulderY, 12, 1, Light);
        Fill(pixels, originX, originY, 9, shoulderY + 1, 14, 3, Mid);
        Fill(pixels, originX, originY, 10, shoulderY + 1, 5, 1, Light);
        Fill(pixels, originX, originY, 10, shoulderY + 4, 12, 4, Mid);
        Fill(pixels, originX, originY, 10, shoulderY + 8, 11, 2, Mid);
        Fill(pixels, originX, originY, 11, shoulderY + 10, 10, 1, Dark);

        // Vertical tailoring shadows and lapel hint.
        Fill(pixels, originX, originY, 10, shoulderY + 4, 1, 6, Dark);
        Fill(pixels, originX, originY, 21, shoulderY + 4, 1, 6, Dark);
        if (!backFacing)
        {
            Fill(pixels, originX, originY, 11, shoulderY + 5, 1, 4, Light);
        }

        // Arms with cuffs.
        var leftArmY = shoulderY + 2 + (walking && frameIndex == 0 ? -1 : 0);
        var rightArmY = shoulderY + 2 + (walking && frameIndex == 2 ? -1 : 0);
        Fill(pixels, originX, originY, 7, leftArmY, 3, 8, Mid);
        Fill(pixels, originX, originY, 7, leftArmY, 1, 4, Light);
        Fill(pixels, originX, originY, 22, rightArmY, 3, 8, Dark);
        Fill(pixels, originX, originY, 7, leftArmY + 8, 3, 1, Light);
        Fill(pixels, originX, originY, 22, rightArmY + 8, 3, 1, Deep);

        // Leather belt with a gold buckle.
        var beltY = shoulderY + 11;
        Fill(pixels, originX, originY, 10, beltY, 12, 2, Deep);
        FillRgb(pixels, originX, originY, 14, beltY, 4, 1, Gold);

        // Long tailored trousers and knee-high boots.
        var stride = walking ? (frameIndex == 0 ? 1 : frameIndex == 2 ? -1 : 0) : 0;
        var leftLegX = 11 + (profile ? stride : 0);
        var rightLegX = 17 - (profile ? stride : 0);
        Fill(pixels, originX, originY, leftLegX, beltY + 2, 4, 12, Mid);
        Fill(pixels, originX, originY, rightLegX, beltY + 2, 4, 12, Dark);
        Fill(pixels, originX, originY, leftLegX, beltY + 2, 1, 9, Light);
        Fill(pixels, originX, originY, leftLegX - 1, beltY + 14, 6, 5, Deep);
        Fill(pixels, originX, originY, rightLegX - 1, beltY + 14, 6, 5, Deep);
        Fill(pixels, originX, originY, leftLegX - 1, beltY + 14, 6, 1, Dark);
        Fill(pixels, originX, originY, rightLegX - 1, beltY + 14, 6, 1, Dark);
    }

    private static void DrawFemaleBody(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int shoulderY,
        int facingX,
        bool profile)
    {
        var backFacing = IsBackFacing(direction);
        var sway = GetHipSway(walking, frameIndex);

        // Graceful 11px shoulders, sculpted 8px waist and flared hips.
        Fill(pixels, originX, originY, 11, shoulderY, 10, 1, Light);
        Fill(pixels, originX, originY, 10, shoulderY + 1, 11, 3, Mid);
        Fill(pixels, originX, originY, 11, shoulderY + 1, 4, 1, Light);
        Fill(pixels, originX, originY, 11, shoulderY + 4, 9, 2, Mid);
        Fill(pixels, originX, originY, 12, shoulderY + 6, 8, 3, Mid);
        Fill(pixels, originX, originY, 12, shoulderY + 9, 8, 1, Dark);

        Fill(pixels, originX, originY, 10, shoulderY + 4, 1, 5, Light);
        Fill(pixels, originX, originY, 20, shoulderY + 4, 1, 5, Dark);
        if (!backFacing)
        {
            Fill(pixels, originX, originY, 13, shoulderY + 6, 1, 3, Light);
        }

        // Fitted sleeves.
        var leftArmY = shoulderY + 2 + (walking && frameIndex == 0 ? -1 : 0);
        var rightArmY = shoulderY + 2 + (walking && frameIndex == 2 ? -1 : 0);
        Fill(pixels, originX, originY, 8, leftArmY, 2, 7, Mid);
        Fill(pixels, originX, originY, 21, rightArmY, 2, 7, Dark);
        Fill(pixels, originX, originY, 8, leftArmY + 7, 2, 1, Light);

        // Belt with a gold buckle above the flared hem.
        var beltY = shoulderY + 10;
        Fill(pixels, originX, originY, 11, beltY, 9, 2, Deep);
        FillRgb(pixels, originX, originY, 14, beltY, 3, 1, Gold);

        // Flared gothic skirt or fitted riding trousers.
        var hipsX = 9 + sway;
        Fill(pixels, originX, originY, hipsX, beltY + 2, 13, 9, Mid);
        Fill(pixels, originX, originY, hipsX + 1, beltY + 2, 11, 1, Light);
        Fill(pixels, originX, originY, hipsX, beltY + 2, 2, 6, Dark);
        Fill(pixels, originX, originY, hipsX + 11, beltY + 2, 2, 6, Dark);
        Fill(pixels, originX, originY, hipsX + 4, beltY + 4, 1, 6, Dark);
        Fill(pixels, originX, originY, hipsX + 8, beltY + 4, 1, 6, Deep);
        Fill(pixels, originX, originY, hipsX + 2, beltY + 10, 3, 1, Dark);
        Fill(pixels, originX, originY, hipsX + 8, beltY + 10, 3, 1, Dark);

        // Slender boots peeking below the hem.
        var stride = walking ? (frameIndex == 0 ? facingX : frameIndex == 2 ? -facingX : 0) : 0;
        var leftBootX = hipsX + 3 + (profile ? stride : 0);
        var rightBootX = hipsX + 8 - (profile ? stride : 0);
        Fill(pixels, originX, originY, leftBootX, beltY + 11, 2, 4, Mid);
        Fill(pixels, originX, originY, rightBootX, beltY + 11, 2, 4, Deep);
        Fill(pixels, originX, originY, leftBootX - 1, beltY + 15, 3, 1, Deep);
        Fill(pixels, originX, originY, rightBootX - 1, beltY + 15, 3, 1, Deep);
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
        var headX = 11 + (profile ? facingX * 2 : 0);
        var headY = 2 + upperBob;
        var eyeY = headY + 5;

        if (profile)
        {
            var eyeX = facingX > 0 ? headX + 6 : headX + 2;
            FillRgb(pixels, originX, originY, eyeX, eyeY, 2, 2, new Color(230, 230, 235));
            SetPixelRgb(pixels, originX, originY, eyeX + (facingX > 0 ? 1 : 0), eyeY, Color.White);
            Fill(pixels, originX, originY, eyeX, eyeY - 1, 3, 1, Outline);
            return;
        }

        // Expressive 2x2 eyes with a dark lash line and a 1px white catchlight.
        var leftX = headX + 2;
        var rightX = headX + 6;
        Fill(pixels, originX, originY, leftX - 1, eyeY - 1, 3, 1, Outline);
        Fill(pixels, originX, originY, rightX - 1, eyeY - 1, 3, 1, Outline);
        FillRgb(pixels, originX, originY, leftX, eyeY, 2, 2, new Color(Bright, Bright, Bright));
        FillRgb(pixels, originX, originY, rightX, eyeY, 2, 2, new Color(Bright, Bright, Bright));
        SetPixelRgb(pixels, originX, originY, leftX, eyeY, Color.White);
        SetPixelRgb(pixels, originX, originY, rightX, eyeY, Color.White);
        Fill(pixels, originX, originY, leftX, eyeY + 1, 1, 1, Dark);
        Fill(pixels, originX, originY, rightX + 1, eyeY + 1, 1, 1, Dark);

        if (gender == CharacterGender.Female)
        {
            SetPixelShade(pixels, originX, originY, leftX + 1, eyeY, Bright);
        }
    }

    private static void DrawHair(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        int upperBob,
        string? styleKey,
        CharacterGender gender,
        bool backLayer)
    {
        var facingX = GetFacingX(direction);
        var profile = IsProfile(direction);
        var backFacing = IsBackFacing(direction);
        if (string.Equals(styleKey, "hair_none", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(styleKey, "none", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var headX = 11 + (profile ? facingX * 2 : 0);
        var headY = 2 + upperBob;
        var style = NormalizeHairStyle(styleKey);

        if (backLayer)
        {
            DrawBackHair(pixels, originX, originY, style, headX, headY, gender, backFacing);
            return;
        }

        // Shared crown that sits outside the skull silhouette.
        Fill(pixels, originX, originY, headX - 1, headY - 1, 12, 2, Mid);
        Fill(pixels, originX, originY, headX, headY - 2, 10, 1, Mid);
        Fill(pixels, originX, originY, headX - 1, headY - 1, 7, 1, Light);
        Fill(pixels, originX, originY, headX + 1, headY - 2, 3, 1, Bright);
        Fill(pixels, originX, originY, headX + 9, headY, 2, 2, Deep);

        switch (style)
        {
            case HairStyle.SlickedNoble:
                Fill(pixels, originX, originY, headX, headY, 10, 1, Light);
                Fill(pixels, originX, originY, headX - 1, headY + 1, 2, 4, Mid);
                Fill(pixels, originX, originY, headX + 9, headY + 1, 2, 4, Dark);
                break;
            case HairStyle.SweptFringe:
                Fill(pixels, originX, originY, headX + 1, headY, 8, 2, Mid);
                Fill(pixels, originX, originY, headX + 2, headY + 1, 5, 1, Light);
                Fill(pixels, originX, originY, headX + 7, headY + 2, 3, 1, Dark);
                Fill(pixels, originX, originY, headX - 1, headY + 2, 2, 5, Mid);
                Fill(pixels, originX, originY, headX + 9, headY + 2, 2, 5, Dark);
                break;
            case HairStyle.LongFlowing:
                Fill(pixels, originX, originY, headX + 1, headY, 8, 2, Mid);
                Fill(pixels, originX, originY, headX + 2, headY + 1, 4, 1, Light);
                Fill(pixels, originX, originY, headX - 2, headY + 1, 3, 14, Mid);
                Fill(pixels, originX, originY, headX + 9, headY + 1, 3, 13, Dark);
                Fill(pixels, originX, originY, headX - 2, headY + 1, 1, 11, Light);
                Fill(pixels, originX, originY, headX + 11, headY + 3, 1, 10, Deep);
                Fill(pixels, originX, originY, headX, headY + 2, 1, 5, Dark);
                break;
            case HairStyle.HighPonytail:
                Fill(pixels, originX, originY, headX + 2, headY - 1, 7, 2, Mid);
                Fill(pixels, originX, originY, headX + 4, headY - 2, 4, 1, Light);
                Fill(pixels, originX, originY, headX + 9, headY - 3, 3, 2, Mid);
                Fill(pixels, originX, originY, headX + 10, headY - 1, 2, 7, Dark);
                Fill(pixels, originX, originY, headX - 1, headY + 1, 2, 3, Mid);
                break;
            case HairStyle.BraidedCrown:
                Fill(pixels, originX, originY, headX, headY - 1, 10, 2, Mid);
                for (var i = 0; i < 5; i++)
                {
                    SetPixelShade(pixels, originX, originY, headX + 1 + i * 2, headY, Bright);
                    SetPixelShade(pixels, originX, originY, headX + 2 + i * 2, headY + 1, Deep);
                }

                Fill(pixels, originX, originY, headX - 1, headY + 1, 2, 9, Mid);
                Fill(pixels, originX, originY, headX + 9, headY + 1, 2, 9, Dark);
                break;
            case HairStyle.TousledShort:
                Fill(pixels, originX, originY, headX, headY - 1, 10, 1, Mid);
                SetPixelShade(pixels, originX, originY, headX + 2, headY - 1, Bright);
                SetPixelShade(pixels, originX, originY, headX + 6, headY - 2, Light);
                SetPixelShade(pixels, originX, originY, headX + 8, headY - 1, Deep);
                Fill(pixels, originX, originY, headX, headY, 4, 1, Light);
                Fill(pixels, originX, originY, headX - 1, headY + 1, 1, 3, Mid);
                break;
            case HairStyle.SideParted:
                Fill(pixels, originX, originY, headX, headY - 1, 10, 2, Mid);
                Fill(pixels, originX, originY, headX + 6, headY - 1, 1, 9, Deep);
                Fill(pixels, originX, originY, headX + 1, headY, 5, 1, Light);
                Fill(pixels, originX, originY, headX - 1, headY + 1, 2, 6, Mid);
                Fill(pixels, originX, originY, headX + 9, headY + 1, 2, 5, Dark);
                break;
            default:
                Fill(pixels, originX, originY, headX, headY - 1, 10, 2, Mid);
                Fill(pixels, originX, originY, headX, headY + 1, 2, 6, Mid);
                Fill(pixels, originX, originY, headX + 8, headY + 1, 2, 6, Dark);
                Fill(pixels, originX, originY, headX, headY + 2, 1, 4, Light);
                Fill(pixels, originX, originY, headX + 4, headY + 1, 4, 1, Deep);
                break;
        }

        if (backFacing)
        {
            Fill(pixels, originX, originY, headX - 1, headY, 12, 10, Mid);
            Fill(pixels, originX, originY, headX, headY + 1, 10, 8, Light);
            Fill(pixels, originX, originY, headX + 3, headY + 3, 4, 5, Mid);
            Fill(pixels, originX, originY, headX + 2, headY + 4, 1, 4, Deep);
        }
    }

    private static void DrawBackHair(
        Color[] pixels,
        int originX,
        int originY,
        HairStyle style,
        int headX,
        int headY,
        CharacterGender gender,
        bool backFacing)
    {
        var length = gender == CharacterGender.Female ? 30 : 24;
        switch (style)
        {
            case HairStyle.LongFlowing:
                Fill(pixels, originX, originY, headX - 2, headY + 4, 14, length, Mid);
                Fill(pixels, originX, originY, headX - 1, headY + 6, 12, length - 4, Dark);
                Fill(pixels, originX, originY, headX + 1, headY + 8, 3, length - 8, Light);
                Fill(pixels, originX, originY, headX + 8, headY + 10, 2, length - 10, Deep);
                break;
            case HairStyle.HighPonytail:
                Fill(pixels, originX, originY, headX + 6, headY - 2, 4, 4, Mid);
                Fill(pixels, originX, originY, headX + 8, headY + 2, 4, length - 8, Dark);
                Fill(pixels, originX, originY, headX + 9, headY + 4, 2, length - 12, Mid);
                break;
            case HairStyle.BraidedCrown:
                Fill(pixels, originX, originY, headX - 1, headY + 5, 12, length - 4, Mid);
                Fill(pixels, originX, originY, headX + 1, headY + 7, 10, length - 8, Dark);
                Fill(pixels, originX, originY, headX + 4, headY + 8, 1, length - 10, Light);
                Fill(pixels, originX, originY, headX + 7, headY + 8, 1, length - 12, Deep);
                break;
            default:
                if (backFacing)
                {
                    Fill(pixels, originX, originY, headX - 1, headY + 4, 12, 9, Mid);
                    Fill(pixels, originX, originY, headX, headY + 5, 10, 7, Dark);
                }

                break;
        }
    }

    private static void DrawOutfit(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        int upperBob,
        string? styleKey,
        CharacterGender gender)
    {
        var headY = 2 + upperBob;
        var shoulderY = headY + 13;
        var beltY = shoulderY + (gender == CharacterGender.Female ? 10 : 11);
        var backFacing = IsBackFacing(direction);
        var outfit = NormalizeOutfit(styleKey);

        switch (outfit)
        {
            case OutfitStyle.AristocratCoat:
                Fill(pixels, originX, originY, 9, shoulderY + 1, 14, 2, Light);
                Fill(pixels, originX, originY, 10, shoulderY + 3, 12, beltY - shoulderY - 1, Mid);
                Fill(pixels, originX, originY, 10, shoulderY + 3, 4, 4, Light);
                Fill(pixels, originX, originY, 18, shoulderY + 3, 4, 4, Dark);
                Fill(pixels, originX, originY, 15, shoulderY + 4, 1, beltY - shoulderY - 2, Deep);
                Fill(pixels, originX, originY, 8, beltY, 4, 12, Mid);
                Fill(pixels, originX, originY, 20, beltY, 4, 12, Dark);
                FillRgb(pixels, originX, originY, 14, beltY, 4, 1, Gold);
                break;
            case OutfitStyle.ShadowTunic:
                Fill(pixels, originX, originY, 10, shoulderY + 1, 12, 3, Dark);
                Fill(pixels, originX, originY, 11, shoulderY + 4, 10, 8, Mid);
                Fill(pixels, originX, originY, 15, shoulderY + 4, 1, 8, Deep);
                Fill(pixels, originX, originY, 11, shoulderY + 4, 2, 6, Light);
                FillRgb(pixels, originX, originY, 13, shoulderY + 6, 1, 1, Silver);
                FillRgb(pixels, originX, originY, 17, shoulderY + 6, 1, 1, Silver);
                break;
            case OutfitStyle.GothicBodiceVest:
                Fill(pixels, originX, originY, 11, shoulderY + 2, 9, beltY - shoulderY - 2, Mid);
                Fill(pixels, originX, originY, 12, shoulderY + 2, 2, 6, Light);
                Fill(pixels, originX, originY, 14, shoulderY + 3, 1, 8, Dark);
                Fill(pixels, originX, originY, 17, shoulderY + 3, 1, 8, Deep);
                for (var i = 0; i < 4; i++)
                {
                    SetPixelShade(pixels, originX, originY, 14, shoulderY + 4 + i * 2, Bright);
                    SetPixelShade(pixels, originX, originY, 17, shoulderY + 4 + i * 2, Light);
                }

                Fill(pixels, originX, originY, 10, beltY, 11, 6, Mid);
                break;
            case OutfitStyle.HighCollarCape:
                Fill(pixels, originX, originY, 10, shoulderY - 3, 12, 4, Light);
                Fill(pixels, originX, originY, 9, shoulderY - 5, 3, 4, Light);
                Fill(pixels, originX, originY, 20, shoulderY - 5, 3, 4, Mid);
                Fill(pixels, originX, originY, 9, shoulderY + 1, 14, beltY - shoulderY - 1, Mid);
                Fill(pixels, originX, originY, 10, shoulderY + 2, 12, 3, Dark);
                Fill(pixels, originX, originY, 15, shoulderY + 2, 2, 3, Deep);
                FillRgb(pixels, originX, originY, 15, shoulderY + 2, 2, 1, Silver);
                break;
            case OutfitStyle.HunterAttire:
                Fill(pixels, originX, originY, 10, shoulderY + 1, 12, 3, Mid);
                Fill(pixels, originX, originY, 11, shoulderY + 4, 10, beltY - shoulderY - 1, Dark);
                Fill(pixels, originX, originY, 15, shoulderY + 3, 2, beltY - shoulderY, Deep);
                FillRgb(pixels, originX, originY, 10, shoulderY + 6, 5, 1, Gold);
                Fill(pixels, originX, originY, 11, beltY, 9, 2, Deep);
                FillRgb(pixels, originX, originY, 15, beltY, 2, 1, Silver);
                break;
            default:
                Fill(pixels, originX, originY, 10, shoulderY - 2, 12, 4, Light);
                Fill(pixels, originX, originY, 11, shoulderY + 2, 10, beltY - shoulderY, Mid);
                Fill(pixels, originX, originY, 11, shoulderY + 2, 10, 2, Dark);
                Fill(pixels, originX, originY, 13, shoulderY + 4, 1, beltY - shoulderY, Deep);
                Fill(pixels, originX, originY, 18, shoulderY + 4, 1, beltY - shoulderY, Deep);
                Fill(pixels, originX, originY, 9, beltY, 14, 14, Mid);
                Fill(pixels, originX, originY, 9, beltY, 2, 12, Dark);
                Fill(pixels, originX, originY, 21, beltY, 2, 12, Dark);
                break;
        }

        if (!backFacing && outfit != OutfitStyle.CovenantRobes)
        {
            FillRgb(pixels, originX, originY, 12, shoulderY + 3, 1, 1, Silver);
            FillRgb(pixels, originX, originY, 19, shoulderY + 3, 1, 1, Silver);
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
            var width = female ? 13 : 16;
            var x = 16 - width / 2;
            Fill(pixels, originX, originY, x, shoulderY - 2, width, 2, Light);
            Fill(pixels, originX, originY, x - 1, shoulderY, width + 2, 3, Mid);
            Fill(pixels, originX, originY, x, shoulderY + 3, width, 6, Mid);
            Fill(pixels, originX, originY, x, shoulderY + 3, 2, 6, Dark);
            Fill(pixels, originX, originY, x + width - 2, shoulderY + 3, 2, 6, Dark);
            Fill(pixels, originX, originY, 15, shoulderY + 4, 1, 5, Deep);
            Fill(pixels, originX, originY, 18, shoulderY + 4, 1, 5, Deep);
            Fill(pixels, originX, originY, x, shoulderY + 9, width, 1, Deep);
            return;
        }

        if (string.Equals(styleKey, "cloak_mantle", StringComparison.OrdinalIgnoreCase))
        {
            var width = female ? 15 : 18;
            var x = 16 - width / 2;
            Fill(pixels, originX, originY, x, shoulderY, width, 3, Light);
            Fill(pixels, originX, originY, x + 1, shoulderY + 3, width - 2, 2, Mid);
            Fill(pixels, originX, originY, x + 3, shoulderY + 5, width - 6, 1, Mid);
            Fill(pixels, originX, originY, x, shoulderY, 2, 4, Dark);
            Fill(pixels, originX, originY, x + width - 2, shoulderY, 2, 4, Dark);
            return;
        }

        var cloakWidth = female ? 15 : 18;
        var cloakX = 16 - cloakWidth / 2;
        Fill(pixels, originX, originY, cloakX, shoulderY, cloakWidth, 3, Light);
        Fill(pixels, originX, originY, cloakX + 1, shoulderY + 3, cloakWidth - 2, 6, Mid);
        Fill(pixels, originX, originY, cloakX, shoulderY + 3, 2, 6, Dark);
        Fill(pixels, originX, originY, cloakX + cloakWidth - 2, shoulderY + 3, 2, 6, Dark);
        Fill(pixels, originX, originY, cloakX + 2, shoulderY + 9, 3, 1, Dark);
        Fill(pixels, originX, originY, cloakX + 7, shoulderY + 9, 4, 1, Dark);
        Fill(pixels, originX, originY, cloakX + cloakWidth - 5, shoulderY + 9, 3, 1, Dark);

        if (backFacing)
        {
            Fill(pixels, originX, originY, cloakX + 1, shoulderY + 3, cloakWidth - 2, 7, Light);
            Fill(pixels, originX, originY, cloakX + 3, shoulderY + 4, cloakWidth - 6, 5, Mid);
        }
    }

    private static void DrawFacialDetail(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        int upperBob,
        string? styleKey)
    {
        if (IsBackFacing(direction))
        {
            return;
        }

        var profile = IsProfile(direction);
        var facingX = GetFacingX(direction);
        var headX = 11 + (profile ? facingX * 2 : 0);
        var headY = 2 + upperBob;
        var mouthY = headY + 8;
        var mouthX = headX + 4 + (profile ? facingX : 0);

        switch (styleKey)
        {
            case "subtle_fangs":
                SetPixelShade(pixels, originX, originY, mouthX, mouthY + 1, Bright);
                SetPixelShade(pixels, originX, originY, mouthX + 2, mouthY + 1, Bright);
                break;
            case "noble_goatee":
                Fill(pixels, originX, originY, mouthX - 1, mouthY + 1, 5, 1, Deep);
                Fill(pixels, originX, originY, headX + 4, headY + 9, 3, 1, Deep);
                SetPixelShade(pixels, originX, originY, headX + 5, headY + 10, Deep);
                break;
            case "trimmed_beard":
                Fill(pixels, originX, originY, mouthX - 2, mouthY, 7, 1, Deep);
                Fill(pixels, originX, originY, headX + 2, headY + 8, 6, 1, Deep);
                Fill(pixels, originX, originY, headX + 3, headY + 9, 4, 1, Dark);
                Fill(pixels, originX, originY, headX + 4, headY + 10, 3, 1, Dark);
                break;
            case "aristocrat_eyeshadow":
                Fill(pixels, originX, originY, headX + 1, headY + 4, 3, 1, Deep);
                Fill(pixels, originX, originY, headX + 6, headY + 4, 3, 1, Deep);
                break;
            case "cheek_scar":
                SetPixelShade(pixels, originX, originY, headX + 2, headY + 5, Deep);
                SetPixelShade(pixels, originX, originY, headX + 3, headY + 6, Deep);
                SetPixelShade(pixels, originX, originY, headX + 2, headY + 7, Deep);
                break;
        }
    }

    private static void DrawAccessory(
        Color[] pixels,
        int originX,
        int originY,
        Direction8 direction,
        int upperBob,
        string? styleKey)
    {
        var profile = IsProfile(direction);
        var facingX = GetFacingX(direction);
        var backFacing = IsBackFacing(direction);
        var headX = 11 + (profile ? facingX * 2 : 0);
        var headY = 2 + upperBob;

        switch (styleKey)
        {
            case "silver_circlet":
                FillRgb(pixels, originX, originY, headX, headY + 1, 10, 1, Silver);
                SetPixelRgb(pixels, originX, originY, headX + 5, headY + 1, Ruby);
                break;
            case "crimson_cravat":
                FillRgb(pixels, originX, originY, headX + 3, headY + 12, 4, 2, Crimson);
                FillRgb(pixels, originX, originY, headX + 4, headY + 14, 2, 3, Crimson);
                break;
            case "ruby_amulet":
                if (!backFacing)
                {
                    FillRgb(pixels, originX, originY, headX + 3, headY + 12, 1, 5, Silver);
                    FillRgb(pixels, originX, originY, headX + 6, headY + 12, 1, 5, Silver);
                    SetPixelRgb(pixels, originX, originY, headX + 4, headY + 16, Ruby);
                    SetPixelRgb(pixels, originX, originY, headX + 5, headY + 16, Ruby);
                }

                break;
            case "inquisitor_hat":
                FillRgb(pixels, originX, originY, headX - 3, headY - 1, 16, 2, new Color((byte)0x3A, (byte)0x2E, (byte)0x33));
                FillRgb(pixels, originX, originY, headX + 1, headY - 6, 8, 5, new Color((byte)0x2E, (byte)0x22, (byte)0x28));
                FillRgb(pixels, originX, originY, headX + 2, headY - 5, 6, 1, new Color((byte)0x45, (byte)0x37, (byte)0x3C));
                FillRgb(pixels, originX, originY, headX + 3, headY - 1, 4, 1, Gold);
                break;
            case "shadow_hood":
                Fill(pixels, originX, originY, headX - 2, headY - 3, 14, 4, Mid);
                Fill(pixels, originX, originY, headX - 2, headY + 1, 2, 8, Mid);
                Fill(pixels, originX, originY, headX + 10, headY + 1, 2, 8, Dark);
                Fill(pixels, originX, originY, headX + 1, headY + 1, 8, 2, Deep);
                Fill(pixels, originX, originY, headX + 1, headY - 3, 6, 1, Light);
                break;
        }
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
        const int armY = 26;

        switch (state)
        {
            case AnimationState.AttackWindup:
                var pullY = armY - frameIndex;
                var pullX = 15 - side * (8 + frameIndex);
                Fill(pixels, originX, originY, pullX, pullY, 7, 2, Bright);
                Fill(pixels, originX, originY, pullX - (side > 0 ? 3 : 0), pullY + 1, 3, 1, Light);
                Fill(pixels, originX, originY, 15, armY + 1, 5, 2, Mid);
                break;
            case AnimationState.AttackStrike:
                var reach = 10 + frameIndex * 2;
                var startX = 15 + side * 3;
                var endX = startX + side * reach;
                DrawLine(pixels, originX, originY, startX, armY, endX, armY - 1, Bright);
                DrawLine(pixels, originX, originY, startX, armY + 1, endX, armY, Mid);
                Fill(pixels, originX, originY, Math.Min(endX, endX - (side > 0 ? 2 : -2)), armY - 3, 2, 6, Bright);
                Fill(pixels, originX, originY, endX, armY - 1, 3, 1, Light);
                break;
            case AnimationState.AttackRecovery:
                var backX = 15 + side * (6 - frameIndex * 3);
                Fill(pixels, originX, originY, backX, armY, 6, 2, Mid);
                Fill(pixels, originX, originY, backX + (side > 0 ? 5 : 0), armY - 2, 2, 5, Light);
                break;
            case AnimationState.FeedBite:
                var biteX = 15 + side * (8 + frameIndex);
                Fill(pixels, originX, originY, biteX, armY - 5, 3, 9, Bright);
                Fill(pixels, originX, originY, biteX + (side > 0 ? 2 : -2), armY - 6, 2, 3, Light);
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
        var trailLength = 6 + frameIndex * 2;

        for (var step = 0; step < trailLength; step += 2)
        {
            var trailX = 9 - step - (facingX < 0 ? -4 : 0);
            MistFill(pixels, originX, originY, trailX, 16 + step, 7, 20 - step, Deep, 80);
            MistFill(pixels, originX, originY, trailX + 8, 19 + step, 6, 15 - step, Deep, 70);
        }

        MistFill(pixels, originX, originY, 10, 4 + frameIndex, 11, 10, Mid, 160);
        MistFill(pixels, originX, originY, 8, 17 + frameIndex, 15, 15, Mid, 150);
        MistFill(pixels, originX, originY, 7 + facingX, 32, 17, 3, Deep, 120);
        MistFill(pixels, originX, originY, 11, 2 + frameIndex, 5, 2, Light, 170);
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
            SetPixelShade(pixels, originX, originY, x0, y0, brightness);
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

    /// <summary>
    /// Startup-only pixel-art anti-aliasing. Diagonal 1px stair-steps on the silhouette get a
    /// 50% blend between the inner fill colour and the ink outline. Interior fill pixels,
    /// including the eyes, are never sampled, so facial features stay crisp.
    /// </summary>
    private static void ApplyPixelArtAntiAliasing(Color[] pixels, int originX, int originY)
    {
        Span<Color> snapshot = stackalloc Color[FrameWidth * FrameHeight];
        for (var y = 0; y < FrameHeight; y++)
        {
            for (var x = 0; x < FrameWidth; x++)
            {
                snapshot[y * FrameWidth + x] = pixels[(originY + y) * SheetWidth + originX + x];
            }
        }

        for (var y = 1; y < FrameHeight - 1; y++)
        {
            for (var x = 1; x < FrameWidth - 1; x++)
            {
                if (!IsInk(snapshot[y * FrameWidth + x]))
                {
                    continue;
                }

                var left = IsFill(snapshot[y * FrameWidth + x - 1]);
                var right = IsFill(snapshot[y * FrameWidth + x + 1]);
                var up = IsFill(snapshot[(y - 1) * FrameWidth + x]);
                var down = IsFill(snapshot[(y + 1) * FrameWidth + x]);

                if (left && up && !IsFill(snapshot[(y - 1) * FrameWidth + x - 1]))
                {
                    BlendOutlinePixel(pixels, originX, originY, x, y,
                        snapshot[y * FrameWidth + x - 1], snapshot[(y - 1) * FrameWidth + x]);
                }
                else if (up && right && !IsFill(snapshot[(y - 1) * FrameWidth + x + 1]))
                {
                    BlendOutlinePixel(pixels, originX, originY, x, y,
                        snapshot[(y - 1) * FrameWidth + x], snapshot[y * FrameWidth + x + 1]);
                }
                else if (right && down && !IsFill(snapshot[(y + 1) * FrameWidth + x + 1]))
                {
                    BlendOutlinePixel(pixels, originX, originY, x, y,
                        snapshot[y * FrameWidth + x + 1], snapshot[(y + 1) * FrameWidth + x]);
                }
                else if (down && left && !IsFill(snapshot[(y + 1) * FrameWidth + x - 1]))
                {
                    BlendOutlinePixel(pixels, originX, originY, x, y,
                        snapshot[(y + 1) * FrameWidth + x], snapshot[y * FrameWidth + x - 1]);
                }
            }
        }
    }

    private static void BlendOutlinePixel(
        Color[] pixels,
        int originX,
        int originY,
        int x,
        int y,
        Color first,
        Color second)
    {
        var fillR = (first.R + second.R) / 2;
        var fillG = (first.G + second.G) / 2;
        var fillB = (first.B + second.B) / 2;
        var blended = new Color(
            (byte)((fillR + Ink.R) / 2),
            (byte)((fillG + Ink.G) / 2),
            (byte)((fillB + Ink.B) / 2),
            (byte)255);
        pixels[(originY + y) * SheetWidth + originX + x] = blended;
    }

    private static bool IsInk(Color color)
    {
        return color.A > 0 && color.R == Ink.R && color.G == Ink.G && color.B == Ink.B;
    }

    private static bool IsFill(Color color)
    {
        return color.A > 0 && !IsInk(color);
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
                    SetPixelRgb(pixels, originX, originY, x, y, Ink);
                }
            }
        }
    }

    private static void Fill(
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
                SetPixelShade(pixels, originX, originY, px, py, brightness);
            }
        }
    }

    private static void FillRgb(
        Color[] pixels,
        int originX,
        int originY,
        int x,
        int y,
        int width,
        int height,
        Color color)
    {
        for (var py = y; py < y + height; py++)
        {
            for (var px = x; px < x + width; px++)
            {
                SetPixelRgb(pixels, originX, originY, px, py, color);
            }
        }
    }

    private static void SetPixelShade(Color[] pixels, int originX, int originY, int x, int y, byte brightness)
    {
        if ((uint)x >= FrameWidth || (uint)y >= FrameHeight)
        {
            return;
        }

        pixels[(originY + y) * SheetWidth + originX + x] = new Color(brightness, brightness, brightness, (byte)255);
    }

    private static void SetPixelRgb(Color[] pixels, int originX, int originY, int x, int y, Color color)
    {
        if ((uint)x >= FrameWidth || (uint)y >= FrameHeight)
        {
            return;
        }

        pixels[(originY + y) * SheetWidth + originX + x] = new Color(color.R, color.G, color.B, (byte)255);
    }

    private enum HairStyle
    {
        SlickedNoble,
        SweptFringe,
        LongFlowing,
        HighPonytail,
        BraidedCrown,
        TousledShort,
        SideParted,
        GothicBob
    }

    private enum OutfitStyle
    {
        AristocratCoat,
        ShadowTunic,
        GothicBodiceVest,
        HighCollarCape,
        HunterAttire,
        CovenantRobes
    }

    private static HairStyle NormalizeHairStyle(string? key)
    {
        return key switch
        {
            "long_flowing" => HairStyle.LongFlowing,
            "high_ponytail" => HairStyle.HighPonytail,
            "braided_crown" => HairStyle.BraidedCrown,
            "tousled_short" => HairStyle.TousledShort,
            "side_parted" => HairStyle.SideParted,
            "gothic_bob" => HairStyle.GothicBob,
            "swept_fringe" => HairStyle.SweptFringe,
            _ => HairStyle.SlickedNoble
        };
    }

    private static OutfitStyle NormalizeOutfit(string? key)
    {
        return key switch
        {
            "shadow_tunic" => OutfitStyle.ShadowTunic,
            "gothic_bodice_vest" => OutfitStyle.GothicBodiceVest,
            "high_collar_cape" => OutfitStyle.HighCollarCape,
            "hunter_attire" => OutfitStyle.HunterAttire,
            "covenant_robes" => OutfitStyle.CovenantRobes,
            _ => OutfitStyle.AristocratCoat
        };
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
