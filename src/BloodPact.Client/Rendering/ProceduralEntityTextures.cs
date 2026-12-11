using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Generates the 8-direction enemy sheets and 16x16 pickup sprites listed in
/// <c>assets_manifest.json</c>. Every generated texture is registered in a
/// <see cref="ClientTextureRegistry"/> so actors and pickups carrying a
/// <c>SpriteComponent.TextureKey</c> render without additional wiring.
/// Palettes use the shared <c>#141018</c> outline and 45-degree top-left lighting.
/// </summary>
public sealed class ProceduralEntityTextures : IDisposable
{
    public const int DirectionCount = 8;
    public const int IdleFrameCount = 2;
    public const int WalkFrameCount = 4;
    public const int ColumnsPerDirection = IdleFrameCount + WalkFrameCount;
    public const int PickupFrameSize = 16;

    private static readonly Color OutlineColor = new(0x14, 0x10, 0x18);
    private static readonly Color GhoulSkin = new(0x7A, 0x8B, 0x7A);
    private static readonly Color GhoulSkinLight = new(0x9D, 0xAF, 0x96);
    private static readonly Color GhoulSkinDark = new(0x57, 0x66, 0x57);
    private static readonly Color GhoulCloth = new(0x3B, 0x32, 0x38);
    private static readonly Color GhoulClothLight = new(0x59, 0x4B, 0x54);
    private static readonly Color GhoulClothDark = new(0x29, 0x23, 0x28);
    private static readonly Color CrimsonClaw = new(0x9E, 0x1B, 0x24);
    private static readonly Color CrimsonEye = new(0xD9, 0x26, 0x38);
    private static readonly Color HoundFur = new(0x25, 0x23, 0x2E);
    private static readonly Color HoundFurLight = new(0x3E, 0x3B, 0x4B);
    private static readonly Color HoundFurDark = new(0x16, 0x14, 0x1D);
    private static readonly Color HunterCoat = new(0x2E, 0x22, 0x28);
    private static readonly Color HunterCoatLight = new(0x4C, 0x3A, 0x43);
    private static readonly Color HunterHat = new(0x1C, 0x17, 0x1D);
    private static readonly Color HunterHatLight = new(0x38, 0x2E, 0x39);
    private static readonly Color PaleSkin = new(0xC2, 0xA7, 0x99);
    private static readonly Color Crimson = new(0x9E, 0x1B, 0x24);
    private static readonly Color CrimsonLight = new(0xC8, 0x3A, 0x46);
    private static readonly Color Silver = new(0xC8, 0xD6, 0xE5);
    private static readonly Color SilverDark = new(0x7F, 0x8C, 0x9B);
    private static readonly Color Gold = new(0xB9, 0x8A, 0x3A);
    private static readonly Color GoldLight = new(0xE0, 0xB7, 0x63);
    private static readonly Color Slate = new(0x4A, 0x4F, 0x61);
    private static readonly Color SlateDark = new(0x2D, 0x30, 0x3D);
    private static readonly Color Glass = new(0xB8, 0xCF, 0xD8);
    private static readonly Color GlassDark = new(0x6E, 0x86, 0x91);
    private static readonly Color Cork = new(0x6B, 0x4A, 0x32);

    private readonly ClientTextureRegistry _registry = new();
    private bool _disposed;

    public ProceduralEntityTextures(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        RegisterEnemy(graphicsDevice, "enemy_feral_ghoul", 16, 20);
        RegisterEnemy(graphicsDevice, "enemy_grave_hound", 16, 20);
        RegisterEnemy(graphicsDevice, "enemy_witch_hunter", 16, 20);
        RegisterEnemy(graphicsDevice, "enemy_huntmaster_varr", 16, 24);

        RegisterPickup(graphicsDevice, "item_moon_chalice");
        RegisterPickup(graphicsDevice, "item_burial_token");
        RegisterPickup(graphicsDevice, "item_blood_vial");
    }

    public ClientTextureRegistry Registry => _registry;

    public bool TryGetSheet(string? textureKey, out EntitySpriteSheet? sheet)
    {
        return _registry.TryGetSheet(textureKey, out sheet);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _registry.Dispose();
    }

    private void RegisterEnemy(GraphicsDevice graphicsDevice, string textureKey, int frameWidth, int frameHeight)
    {
        var sheetWidth = frameWidth * ColumnsPerDirection;
        var sheetHeight = frameHeight * DirectionCount;
        var pixels = new Color[sheetWidth * sheetHeight];

        for (var directionIndex = 0; directionIndex < DirectionCount; directionIndex++)
        {
            var direction = (Direction8)directionIndex;
            for (var column = 0; column < ColumnsPerDirection; column++)
            {
                var walking = column >= IdleFrameCount;
                var frameIndex = walking ? column - IdleFrameCount : column;
                var bob = GetFrameBob(walking, frameIndex);
                var frame = new FrameCanvas(
                    pixels,
                    sheetWidth,
                    column * frameWidth,
                    directionIndex * frameHeight,
                    frameWidth,
                    frameHeight);

                switch (textureKey)
                {
                    case "enemy_feral_ghoul":
                        DrawFeralGhoul(in frame, direction, walking, frameIndex, bob);
                        break;
                    case "enemy_grave_hound":
                        DrawGraveHound(in frame, direction, walking, frameIndex, bob);
                        break;
                    case "enemy_witch_hunter":
                        DrawWitchHunter(in frame, direction, walking, frameIndex, bob);
                        break;
                    case "enemy_huntmaster_varr":
                        DrawHuntmasterVarr(in frame, direction, walking, frameIndex, bob);
                        break;
                }

                ApplyOutline(pixels, sheetWidth, frame, frameWidth, frameHeight);
            }
        }

        var texture = new Texture2D(graphicsDevice, sheetWidth, sheetHeight);
        texture.SetData(pixels);
        _registry.Register(new EntitySpriteSheet(
            textureKey,
            texture,
            frameWidth,
            frameHeight,
            DirectionCount,
            IdleFrameCount,
            WalkFrameCount));
    }

    private void RegisterPickup(GraphicsDevice graphicsDevice, string textureKey)
    {
        var pixels = new Color[PickupFrameSize * PickupFrameSize];
        var frame = new FrameCanvas(pixels, PickupFrameSize, 0, 0, PickupFrameSize, PickupFrameSize);

        switch (textureKey)
        {
            case "item_moon_chalice":
                DrawMoonChalice(in frame);
                break;
            case "item_burial_token":
                DrawBurialToken(in frame);
                break;
            case "item_blood_vial":
                DrawBloodVial(in frame);
                break;
        }

        ApplyOutline(pixels, PickupFrameSize, frame, PickupFrameSize, PickupFrameSize);

        var texture = new Texture2D(graphicsDevice, PickupFrameSize, PickupFrameSize);
        texture.SetData(pixels);
        _registry.Register(new EntitySpriteSheet(
            textureKey,
            texture,
            PickupFrameSize,
            PickupFrameSize,
            1,
            1,
            0));
    }

    private static int GetFrameBob(bool walking, int frameIndex)
    {
        if (walking)
        {
            return frameIndex is 1 or 3 ? -1 : 0;
        }

        return frameIndex == 1 ? 1 : 0;
    }

    private static void DrawFeralGhoul(
        in FrameCanvas frame,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int bob)
    {
        var facingX = GetFacingX(direction);
        var profileShift = IsProfile(direction) ? facingX : 0;
        var backFacing = IsBackFacing(direction);
        var headX = 5 + profileShift + (walking && frameIndex == 2 ? facingX : 0);
        var headY = 4 + bob;
        var shoulderY = headY + 4;

        // Hunched back hump and skull.
        frame.Fill(headX - 2, headY + 1, 2, 4, GhoulSkinDark);
        frame.Fill(headX - 1, headY - 1, 8, 2, GhoulSkinDark);
        frame.Fill(headX, headY, 6, 4, GhoulSkin);
        frame.Fill(headX, headY, 6, 1, GhoulSkinLight);
        frame.Fill(headX, headY, 1, 4, GhoulSkinLight);
        frame.Fill(headX + 1, headY + 3, 4, 1, GhoulSkinDark);

        if (!backFacing)
        {
            var eyeX = headX + 2 + facingX;
            frame.Set(eyeX, headY + 2, CrimsonEye);
            if (!IsProfile(direction))
            {
                frame.Set(headX + 4 + facingX, headY + 2, CrimsonEye);
            }
        }

        // Ragged cloth torso with a sunken chest.
        frame.Fill(3, shoulderY, 10, 2, GhoulClothLight);
        frame.Fill(4, shoulderY + 1, 8, 5, GhoulCloth);
        frame.Fill(5, shoulderY + 2, 6, 3, GhoulClothDark);
        frame.Fill(4, shoulderY + 6, 2, 1, GhoulClothLight);
        frame.Fill(8, shoulderY + 6, 3, 1, GhoulClothLight);
        frame.Fill(6, shoulderY + 6, 1, 1, GhoulClothDark);

        // Long arms ending in crimson claws.
        var leftArmX = 2 + (walking && frameIndex == 0 ? facingX : 0);
        var rightArmX = 12 + (walking && frameIndex == 2 ? facingX : 0);
        frame.Fill(leftArmX, shoulderY + 2, 2, 4, GhoulSkin);
        frame.Fill(rightArmX, shoulderY + 2, 2, 4, GhoulSkin);
        frame.Fill(leftArmX, shoulderY + 2, 1, 3, GhoulSkinLight);
        frame.Fill(rightArmX, shoulderY + 2, 1, 3, GhoulSkinLight);
        frame.Fill(leftArmX, shoulderY + 6, 2, 2, CrimsonClaw);
        frame.Fill(rightArmX, shoulderY + 6, 2, 2, CrimsonClaw);
        frame.Set(leftArmX + 1, shoulderY + 7, CrimsonLight);
        frame.Set(rightArmX + 1, shoulderY + 7, CrimsonLight);

        // Bent legs and bare feet.
        var leftLegX = 5 + (walking && frameIndex == 0 ? facingX : 0);
        var rightLegX = 9 + (walking && frameIndex == 2 ? facingX : 0);
        frame.Fill(leftLegX, shoulderY + 6, 2, 4, GhoulSkinDark);
        frame.Fill(rightLegX, shoulderY + 6, 2, 4, GhoulSkinDark);
        frame.Fill(leftLegX, shoulderY + 9, 2, 1, GhoulSkin);
        frame.Fill(rightLegX, shoulderY + 9, 2, 1, GhoulSkin);
    }

    private static void DrawGraveHound(
        in FrameCanvas frame,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int bob)
    {
        var facingX = GetFacingX(direction);
        var backFacing = IsBackFacing(direction);
        var profile = IsProfile(direction);
        var bodyY = 10 + bob;
        var stride = walking && frameIndex is 1 or 3 ? 1 : 0;

        // Long low body with a raised spine.
        frame.Fill(3, bodyY, 10, 5, HoundFur);
        frame.Fill(4, bodyY + 1, 8, 3, HoundFurDark);
        frame.Fill(3, bodyY, 10, 1, HoundFurLight);
        frame.Fill(3, bodyY, 1, 5, HoundFurLight);

        if (profile)
        {
            var headX = facingX > 0 ? 11 : 1;
            frame.Fill(headX, bodyY - 1, 4, 4, HoundFur);
            frame.Fill(headX, bodyY - 1, 4, 1, HoundFurLight);
            frame.Fill(headX + (facingX > 0 ? 2 : 0), bodyY + 1, 2, 2, HoundFurDark);
            frame.Set(headX + (facingX > 0 ? 3 : 0), bodyY, CrimsonEye);
            frame.Fill(facingX > 0 ? 1 : 13, bodyY + 2, 2, 1, HoundFurDark);
        }
        else
        {
            frame.Fill(5, bodyY - 2, 6, 4, HoundFur);
            frame.Fill(5, bodyY - 2, 6, 1, HoundFurLight);
            frame.Fill(6, bodyY + 2, 4, 1, HoundFurDark);

            if (!backFacing)
            {
                frame.Set(6, bodyY, CrimsonEye);
                frame.Set(9, bodyY, CrimsonEye);
            }
            else
            {
                frame.Fill(5, bodyY - 1, 6, 2, HoundFurDark);
            }
        }

        // Four legs, alternating during the walk cycle.
        frame.Fill(4, bodyY + 5 + stride, 2, 3 - stride, HoundFurDark);
        frame.Fill(6, bodyY + 5, 2, 3, HoundFurDark);
        frame.Fill(9, bodyY + 5, 2, 3, HoundFurDark);
        frame.Fill(11, bodyY + 5 + stride, 2, 3 - stride, HoundFurDark);
        frame.Fill(4, bodyY + 7, 2, 1, HoundFur);
        frame.Fill(11, bodyY + 7, 2, 1, HoundFur);
    }

    private static void DrawWitchHunter(
        in FrameCanvas frame,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int bob)
    {
        var facingX = GetFacingX(direction);
        var profileShift = IsProfile(direction) ? facingX : 0;
        var profile = IsProfile(direction);
        var backFacing = IsBackFacing(direction);
        var headX = 5 + profileShift;
        var headY = 5 + bob;

        // Wide-brimmed inquisitor hat.
        frame.Fill(2 + profileShift, headY - 2, 12, 2, HunterHat);
        frame.Fill(5 + profileShift, headY - 4, 6, 2, HunterHat);
        frame.Fill(2 + profileShift, headY - 2, 1, 2, HunterHatLight);
        frame.Fill(5 + profileShift, headY - 4, 6, 1, HunterHatLight);

        // Face beneath the brim.
        frame.Fill(headX, headY, 6, 4, PaleSkin);
        frame.Fill(headX, headY, 6, 1, HunterHatLight);
        if (!backFacing)
        {
            frame.Set(headX + 1 + facingX, headY + 2, CrimsonEye);
            if (!IsProfile(direction))
            {
                frame.Set(headX + 4 + facingX, headY + 2, CrimsonEye);
            }
        }

        // Long dark leather coat.
        var coatY = headY + 4;
        frame.Fill(4, coatY, 8, 8, HunterCoat);
        frame.Fill(4, coatY, 8, 1, HunterCoatLight);
        frame.Fill(4, coatY, 1, 8, HunterCoatLight);
        frame.Fill(4, coatY + 7, 8, 1, HunterHat);
        frame.Fill(6, coatY + 2, 1, 5, HunterHat);
        frame.Fill(9, coatY + 2, 1, 5, HunterHat);

        // Gloved hands and boots.
        frame.Fill(3, coatY + 2, 1, 3, HunterHatLight);
        frame.Fill(12, coatY + 2, 1, 3, HunterHatLight);
        var leftBootX = 5 + (walking && frameIndex == 0 ? facingX : 0);
        var rightBootX = 9 + (walking && frameIndex == 2 ? facingX : 0);
        frame.Fill(leftBootX, coatY + 8, 2, 3, HunterHat);
        frame.Fill(rightBootX, coatY + 8, 2, 3, HunterHat);

        // Silver blade catching the moonlight.
        var bladeX = profile ? (facingX > 0 ? 13 : 2) : 13;
        frame.Line(bladeX, coatY - 1, bladeX, coatY + 7, Silver);
        frame.Set(bladeX, coatY - 2, Silver);
        frame.Set(bladeX, coatY + 8, SilverDark);
    }

    private static void DrawHuntmasterVarr(
        in FrameCanvas frame,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int bob)
    {
        var facingX = GetFacingX(direction);
        var profileShift = IsProfile(direction) ? facingX : 0;
        var profile = IsProfile(direction);
        var backFacing = IsBackFacing(direction);
        var headX = 5 + profileShift;
        var headY = 5 + bob;

        // Tall captain silhouette with a silver-edged mantle.
        frame.Fill(4, headY - 1, 8, 2, HunterHat);
        frame.Fill(4, headY - 1, 8, 1, HunterHatLight);
        frame.Fill(headX, headY + 1, 6, 4, PaleSkin);
        frame.Fill(headX, headY + 1, 6, 1, HunterHatLight);
        if (!backFacing)
        {
            frame.Set(headX + 1 + facingX, headY + 3, CrimsonEye);
            if (!IsProfile(direction))
            {
                frame.Set(headX + 4 + facingX, headY + 3, CrimsonEye);
            }
        }

        var mantleY = headY + 5;
        frame.Fill(3, mantleY, 10, 3, Crimson);
        frame.Fill(3, mantleY, 10, 1, CrimsonLight);
        frame.Fill(2, mantleY + 1, 2, 3, Silver);
        frame.Fill(12, mantleY + 1, 2, 3, Silver);
        frame.Set(2, mantleY + 1, Silver);
        frame.Set(13, mantleY + 1, Silver);

        var coatY = mantleY + 3;
        frame.Fill(4, coatY, 8, 8, HunterCoat);
        frame.Fill(4, coatY, 8, 1, HunterCoatLight);
        frame.Fill(4, coatY, 1, 8, Crimson);
        frame.Fill(11, coatY, 1, 8, Crimson);
        frame.Fill(6, coatY + 2, 1, 5, HunterHat);
        frame.Fill(9, coatY + 2, 1, 5, HunterHat);

        // Greatsword held diagonally at the captain's side.
        var bladeBaseX = profile ? (facingX > 0 ? 12 : 2) : 12;
        var bladeTipX = profile ? (facingX > 0 ? 14 : 1) : 14;
        frame.Line(bladeBaseX, coatY + 2, bladeTipX, coatY + 10, Silver);
        frame.Line(bladeBaseX + 1, coatY + 2, bladeTipX + 1, coatY + 10, SilverDark);
        frame.Set(bladeTipX, coatY + 11, Silver);
        frame.Fill(bladeBaseX - 1, coatY + 2, 3, 1, Silver);

        var leftBootX = 5 + (walking && frameIndex == 0 ? facingX : 0);
        var rightBootX = 9 + (walking && frameIndex == 2 ? facingX : 0);
        frame.Fill(leftBootX, coatY + 8, 2, 4, HunterHat);
        frame.Fill(rightBootX, coatY + 8, 2, 4, HunterHat);
        frame.Fill(leftBootX, coatY + 11, 2, 1, Crimson);
        frame.Fill(rightBootX, coatY + 11, 2, 1, Crimson);
    }

    private static void DrawMoonChalice(in FrameCanvas frame)
    {
        // Silver rim, crimson wine and a heavy stem.
        frame.Fill(4, 3, 8, 1, Silver);
        frame.Fill(4, 4, 8, 4, SilverDark);
        frame.Fill(5, 4, 6, 3, Crimson);
        frame.Fill(5, 4, 6, 1, CrimsonLight);
        frame.Fill(6, 5, 2, 2, Crimson);
        frame.Fill(7, 8, 2, 4, Silver);
        frame.Fill(7, 8, 1, 4, Silver);
        frame.Fill(5, 12, 6, 2, SilverDark);
        frame.Fill(5, 12, 6, 1, Silver);
        frame.Set(4, 4, Silver);
        frame.Set(5, 3, Silver);
    }

    private static void DrawBurialToken(in FrameCanvas frame)
    {
        // Engraved slate medallion with a gold rim.
        frame.Fill(4, 3, 8, 10, Gold);
        frame.Fill(5, 4, 6, 8, Slate);
        frame.Fill(5, 4, 6, 1, SlateDark);
        frame.Fill(5, 4, 1, 8, SlateDark);
        frame.Fill(7, 5, 2, 6, Gold);
        frame.Fill(6, 7, 4, 2, Gold);
        frame.Fill(7, 11, 2, 1, GoldLight);
        frame.Set(4, 3, GoldLight);
        frame.Set(5, 3, GoldLight);
        frame.Set(4, 4, GoldLight);
        frame.Set(11, 12, SlateDark);
    }

    private static void DrawBloodVial(in FrameCanvas frame)
    {
        // Corked glass vial filled with crimson blood.
        frame.Fill(6, 1, 4, 2, Cork);
        frame.Fill(6, 1, 4, 1, Gold);
        frame.Fill(7, 3, 2, 2, GlassDark);
        frame.Fill(5, 5, 6, 9, GlassDark);
        frame.Fill(6, 5, 4, 9, Glass);
        frame.Fill(6, 7, 4, 6, Crimson);
        frame.Fill(6, 7, 4, 1, CrimsonLight);
        frame.Fill(6, 5, 1, 8, Glass);
        frame.Fill(5, 5, 1, 8, Glass);
        frame.Set(5, 5, Silver);
        frame.Set(6, 5, Silver);
        frame.Set(9, 12, CrimsonLight);
        frame.Fill(6, 13, 4, 1, GlassDark);
    }

    private static void ApplyOutline(
        Color[] pixels,
        int stride,
        in FrameCanvas frame,
        int frameWidth,
        int frameHeight)
    {
        Span<bool> hasContent = stackalloc bool[frameWidth * frameHeight];
        for (var y = 0; y < frameHeight; y++)
        {
            for (var x = 0; x < frameWidth; x++)
            {
                hasContent[y * frameWidth + x] =
                    pixels[(frame.OriginY + y) * stride + frame.OriginX + x].A > 0;
            }
        }

        for (var y = 0; y < frameHeight; y++)
        {
            for (var x = 0; x < frameWidth; x++)
            {
                if (hasContent[y * frameWidth + x])
                {
                    continue;
                }

                var touchesSprite =
                    (x > 0 && hasContent[y * frameWidth + x - 1]) ||
                    (x + 1 < frameWidth && hasContent[y * frameWidth + x + 1]) ||
                    (y > 0 && hasContent[(y - 1) * frameWidth + x]) ||
                    (y + 1 < frameHeight && hasContent[(y + 1) * frameWidth + x]);

                if (touchesSprite)
                {
                    frame.Set(x, y, OutlineColor);
                }
            }
        }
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

    private readonly struct FrameCanvas
    {
        private readonly Color[] _pixels;
        private readonly int _stride;

        public FrameCanvas(
            Color[] pixels,
            int stride,
            int originX,
            int originY,
            int width,
            int height)
        {
            _pixels = pixels;
            _stride = stride;
            OriginX = originX;
            OriginY = originY;
            Width = width;
            Height = height;
        }

        public int OriginX { get; }

        public int OriginY { get; }

        public int Width { get; }

        public int Height { get; }

        public void Fill(int x, int y, int width, int height, Color color)
        {
            for (var py = y; py < y + height; py++)
            {
                for (var px = x; px < x + width; px++)
                {
                    Set(px, py, color);
                }
            }
        }

        public void Set(int x, int y, Color color)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
            {
                return;
            }

            _pixels[(OriginY + y) * _stride + OriginX + x] = color;
        }

        public void Line(int x0, int y0, int x1, int y1, Color color)
        {
            var dx = Math.Abs(x1 - x0);
            var sx = x0 < x1 ? 1 : -1;
            var dy = -Math.Abs(y1 - y0);
            var sy = y0 < y1 ? 1 : -1;
            var error = dx + dy;

            while (true)
            {
                Set(x0, y0, color);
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
    }
}
