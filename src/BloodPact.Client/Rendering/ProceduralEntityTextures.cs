using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Generates the 8-direction 32x40/32x48 enemy sheets and 32x32 pickup sprites
/// listed in <c>assets_manifest.json</c>. Every generated texture is registered in a
/// <see cref="ClientTextureRegistry"/> so actors and pickups carrying a
/// <c>SpriteComponent.TextureKey</c> render without additional wiring.
/// Palettes come from <see cref="GothicPalette"/> with 45-degree top-left moonlight.
/// </summary>
public sealed class ProceduralEntityTextures : IDisposable
{
    public const int DirectionCount = 8;
    public const int IdleFrameCount = AnimationStateLayout.IdleFrameCount;
    public const int WalkFrameCount = AnimationStateLayout.WalkFrameCount;
    public const int ColumnsPerDirection = AnimationStateLayout.ColumnCount;
    public const int PickupFrameSize = 32;

    private static readonly Color OutlineColor = GothicPalette.Ink;
    private static readonly Color GhoulSkin = GothicPalette.MossMid;
    private static readonly Color GhoulSkinLight = GothicPalette.MossBright;
    private static readonly Color GhoulSkinDark = GothicPalette.MossDeep;
    private static readonly Color GhoulCloth = GothicPalette.ShadowMid;
    private static readonly Color GhoulClothLight = GothicPalette.StoneBase;
    private static readonly Color GhoulClothDark = GothicPalette.ShadowDeep;
    private static readonly Color ClawColor = GothicPalette.BloodDried;
    private static readonly Color ClawTip = GothicPalette.BloodGlow;
    private static readonly Color CrimsonEye = GothicPalette.BloodGlow;
    private static readonly Color HoundFur = GothicPalette.ShadowMid;
    private static readonly Color HoundFurLight = GothicPalette.StoneBase;
    private static readonly Color HoundFurDark = GothicPalette.ShadowDeep;
    private static readonly Color HunterCoat = GothicPalette.ShadowDeep;
    private static readonly Color HunterCoatLight = GothicPalette.ShadowMid;
    private static readonly Color HunterHat = GothicPalette.Ink;
    private static readonly Color HunterHatLight = GothicPalette.StoneBase;
    private static readonly Color PaleSkin = GothicPalette.StoneLit;
    private static readonly Color Crimson = GothicPalette.Crimson;
    private static readonly Color CrimsonLight = GothicPalette.BloodGlow;
    private static readonly Color Silver = GothicPalette.MoonRim;
    private static readonly Color SilverDark = GothicPalette.StoneBase;
    private static readonly Color Gold = GothicPalette.GoldTrim;
    private static readonly Color GoldLight = GothicPalette.EmberCore;
    private static readonly Color Slate = GothicPalette.StoneBase;
    private static readonly Color SlateDark = GothicPalette.ShadowMid;
    private static readonly Color Glass = GothicPalette.MoonRim;
    private static readonly Color GlassDark = GothicPalette.StoneBase;
    private static readonly Color Cork = GothicPalette.WoodMid;

    private readonly ClientTextureRegistry _registry = new();
    private bool _disposed;

    public ProceduralEntityTextures(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        RegisterEnemy(graphicsDevice, "enemy_feral_ghoul", 32, 40);
        RegisterEnemy(graphicsDevice, "enemy_grave_hound", 32, 40);
        RegisterEnemy(graphicsDevice, "enemy_witch_hunter", 32, 40);
        RegisterEnemy(graphicsDevice, "enemy_huntmaster_varr", 32, 48);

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
                var state = AnimationStateLayout.GetStateAtColumn(column);
                var frameIndex = AnimationStateLayout.GetFrameIndexAtColumn(column);
                var walking = state == AnimationState.Walk;
                var poseFrame = walking ? frameIndex : 0;
                var bob = state == AnimationState.MistDash
                    ? 0
                    : GetFrameBob(walking, walking ? frameIndex : Math.Min(frameIndex, IdleFrameCount - 1));
                var frame = new FrameCanvas(
                    pixels,
                    sheetWidth,
                    column * frameWidth,
                    directionIndex * frameHeight,
                    frameWidth,
                    frameHeight);

                if (state == AnimationState.MistDash)
                {
                    DrawMistOverlay(in frame, direction, frameIndex);
                    ApplyOutline(pixels, sheetWidth, frame);
                    continue;
                }

                switch (textureKey)
                {
                    case "enemy_feral_ghoul":
                        DrawFeralGhoul(in frame, direction, walking, poseFrame, bob);
                        break;
                    case "enemy_grave_hound":
                        DrawGraveHound(in frame, direction, walking, poseFrame, bob);
                        break;
                    case "enemy_witch_hunter":
                        DrawWitchHunter(in frame, direction, walking, poseFrame, bob);
                        break;
                    case "enemy_huntmaster_varr":
                        DrawHuntmasterVarr(in frame, direction, walking, poseFrame, bob);
                        break;
                }

                ApplyActionPose(in frame, textureKey, direction, state, frameIndex);
                ApplyOutline(pixels, sheetWidth, frame);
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
            WalkFrameCount,
            hasActionFrames: true));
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

        ApplyOutline(pixels, PickupFrameSize, frame);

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

    private static void DrawMistOverlay(in FrameCanvas frame, Direction8 direction, int frameIndex)
    {
        var facingX = GetFacingX(direction);
        var trailLength = 5 + frameIndex * 2;
        var mistMid = new Color(GothicPalette.ShadowMid.R, GothicPalette.ShadowMid.G, GothicPalette.ShadowMid.B, (byte)150);
        var mistDeep = new Color(GothicPalette.ShadowDeep.R, GothicPalette.ShadowDeep.G, GothicPalette.ShadowDeep.B, (byte)95);

        // Two trailing afterimage wisps behind the elongated silhouette.
        for (var step = 0; step < trailLength; step += 2)
        {
            frame.Fill(9 - step, 12 + step, 7, 16 - step, mistDeep);
            frame.Fill(17 - step, 15 + step, 6, 12 - step, mistDeep);
        }

        frame.Fill(10, 6 + frameIndex, 11, 8, mistMid);
        frame.Fill(8, 14 + frameIndex, 15, 12, mistMid);
        frame.Fill(7 + facingX, 26, 17, 3, mistDeep);
    }

    private static void ApplyActionPose(
        in FrameCanvas frame,
        string textureKey,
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

        frame.Shift(offsetX, offsetY);

        switch (state)
        {
            case AnimationState.AttackStrike:
                switch (textureKey)
                {
                    case "enemy_feral_ghoul":
                        var clawX = 15 + side * (10 + frameIndex);
                        frame.Fill(clawX, 19, 4, 3, ClawColor);
                        frame.Fill(clawX + (side > 0 ? 3 : 0), 18, 2, 5, ClawTip);
                        break;
                    case "enemy_grave_hound":
                        frame.Fill(15 + side * 12, 19, 5, 3, ClawTip);
                        break;
                    default:
                        // Silver blade thrust shared by hunter archetypes.
                        frame.Line(15 + side * 3, 21, 15 + side * (17 + frameIndex), 19, Silver);
                        frame.Fill(15 + side * 3, 20, 4, 2, SilverDark);
                        break;
                }

                break;
            case AnimationState.AttackWindup:
                if (textureKey is "enemy_witch_hunter" or "enemy_huntmaster_varr")
                {
                    frame.Line(15 - side * 3, 21, 15 - side * 12, 15, Silver);
                }
                else
                {
                    frame.Fill(15 - side * 10, 20, 4, 3, ClawColor);
                }

                break;
            case AnimationState.FeedBite:
                frame.Fill(15 + side * (8 + frameIndex), 15, 3, 9, ClawTip);
                break;
        }
    }

    private static int GetFrameBob(bool walking, int frameIndex)
    {
        if (walking)
        {
            return frameIndex is 1 or 3 ? -2 : 0;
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
        var profileShift = IsProfile(direction) ? facingX * 2 : 0;
        var backFacing = IsBackFacing(direction);
        var headX = 11 + profileShift;
        var headY = 4 + bob;
        var shoulderY = headY + 9;

        // Hunched back hump and skull with a 45-degree rim highlight.
        frame.Fill(headX - 5, headY + 2, 4, 8, GhoulSkinDark);
        frame.Fill(headX - 3, headY - 2, 14, 4, GhoulSkinDark);
        frame.Fill(headX, headY, 10, 8, GhoulSkin);
        frame.Fill(headX, headY, 10, 2, GhoulSkinLight);
        frame.Fill(headX, headY, 3, 5, GhoulSkinLight);
        frame.Fill(headX + 7, headY + 2, 3, 6, GhoulSkinDark);
        frame.Fill(headX + 2, headY + 6, 7, 2, GhoulSkinDark);
        frame.Fill(headX + 3, headY + 8, 4, 1, GhoulSkinDark);

        if (!backFacing)
        {
            var eyeX = headX + 2 + facingX;
            frame.Fill(eyeX, headY + 3, 2, 2, CrimsonEye);
            if (!IsProfile(direction))
            {
                frame.Fill(headX + 7 + facingX, headY + 3, 2, 2, CrimsonEye);
            }
        }

        // Tattered cloth torso with exposed ribs and a sunken chest.
        frame.Fill(8, shoulderY, 16, 3, GhoulClothLight);
        frame.Fill(7, shoulderY + 1, 18, 6, GhoulCloth);
        frame.Fill(9, shoulderY + 3, 14, 5, GhoulClothDark);
        frame.Fill(10, shoulderY + 4, 12, 1, GhoulClothLight);
        frame.Fill(10, shoulderY + 6, 12, 1, GhoulClothLight);
        frame.Fill(9, shoulderY + 7, 4, 2, GhoulClothLight);
        frame.Fill(17, shoulderY + 8, 3, 2, GhoulClothLight);
        frame.Fill(13, shoulderY + 8, 4, 1, GhoulClothDark);

        // Long arms ending in bloody claws.
        var leftArmX = 4 + (walking && frameIndex == 0 ? facingX * 2 : 0);
        var rightArmX = 24 + (walking && frameIndex == 2 ? facingX * 2 : 0);
        frame.Fill(leftArmX, shoulderY + 3, 4, 7, GhoulSkin);
        frame.Fill(rightArmX, shoulderY + 3, 4, 7, GhoulSkin);
        frame.Fill(leftArmX, shoulderY + 3, 2, 5, GhoulSkinLight);
        frame.Fill(rightArmX + 2, shoulderY + 3, 2, 5, GhoulSkinLight);
        frame.Fill(leftArmX, shoulderY + 10, 4, 4, ClawColor);
        frame.Fill(rightArmX, shoulderY + 10, 4, 4, ClawColor);
        frame.Fill(leftArmX, shoulderY + 13, 1, 1, ClawTip);
        frame.Fill(leftArmX + 3, shoulderY + 13, 1, 1, ClawTip);
        frame.Fill(rightArmX, shoulderY + 13, 1, 1, ClawTip);
        frame.Fill(rightArmX + 3, shoulderY + 13, 1, 1, ClawTip);

        // Bent legs and bare feet.
        var leftLegX = 11 + (walking && frameIndex == 0 ? facingX * 2 : 0);
        var rightLegX = 18 + (walking && frameIndex == 2 ? facingX * 2 : 0);
        frame.Fill(leftLegX, shoulderY + 8, 4, 7, GhoulSkinDark);
        frame.Fill(rightLegX, shoulderY + 8, 4, 7, GhoulSkinDark);
        frame.Fill(leftLegX, shoulderY + 8, 2, 5, GhoulSkin);
        frame.Fill(rightLegX + 2, shoulderY + 8, 2, 5, GhoulSkin);
        frame.Fill(leftLegX - 1, shoulderY + 15, 6, 2, GhoulSkinDark);
        frame.Fill(rightLegX - 1, shoulderY + 15, 6, 2, GhoulSkinDark);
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
        var bodyY = 15 + bob;
        var stride = walking && frameIndex is 1 or 3 ? 2 : 0;

        // Long low body with a raised spine and ribcage shading.
        frame.Fill(7, bodyY, 18, 8, HoundFur);
        frame.Fill(8, bodyY + 2, 16, 4, HoundFurDark);
        frame.Fill(7, bodyY, 18, 2, HoundFurLight);
        frame.Fill(7, bodyY, 2, 8, HoundFurLight);
        frame.Fill(12, bodyY + 2, 10, 1, HoundFurLight);
        frame.Fill(12, bodyY + 4, 10, 1, HoundFurLight);
        frame.Fill(12, bodyY + 6, 9, 1, HoundFurLight);

        if (profile)
        {
            var headX = facingX > 0 ? 21 : 3;
            frame.Fill(headX, bodyY - 3, 8, 7, HoundFur);
            frame.Fill(headX, bodyY - 3, 8, 2, HoundFurLight);
            frame.Fill(headX + (facingX > 0 ? 5 : 0), bodyY, 3, 3, HoundFurDark);
            frame.Fill(headX + (facingX > 0 ? 6 : 1), bodyY - 1, 2, 2, CrimsonEye);
            frame.Line(facingX > 0 ? 4 : 27, bodyY + 3, facingX > 0 ? 1 : 30, bodyY + 1, HoundFurDark);
        }
        else
        {
            frame.Fill(11, bodyY - 5, 10, 8, HoundFur);
            frame.Fill(11, bodyY - 5, 10, 2, HoundFurLight);
            frame.Fill(12, bodyY + 2, 8, 2, HoundFurDark);

            if (!backFacing)
            {
                frame.Fill(12, bodyY, 2, 2, CrimsonEye);
                frame.Fill(18, bodyY, 2, 2, CrimsonEye);
            }
            else
            {
                frame.Fill(11, bodyY - 3, 10, 4, HoundFurDark);
            }
        }

        // Four legs, alternating during the walk cycle.
        frame.Fill(8, bodyY + 8 + stride, 3, 7 - stride, HoundFurDark);
        frame.Fill(12, bodyY + 8, 3, 7, HoundFurDark);
        frame.Fill(19, bodyY + 8, 3, 7, HoundFurDark);
        frame.Fill(22, bodyY + 8 + stride, 3, 7 - stride, HoundFurDark);
        frame.Fill(8, bodyY + 14, 3, 1, HoundFur);
        frame.Fill(22, bodyY + 14, 3, 1, HoundFur);
    }

    private static void DrawWitchHunter(
        in FrameCanvas frame,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int bob)
    {
        var facingX = GetFacingX(direction);
        var profileShift = IsProfile(direction) ? facingX * 2 : 0;
        var profile = IsProfile(direction);
        var backFacing = IsBackFacing(direction);
        var headX = 11 + profileShift;
        var headY = 9 + bob;

        // Wide-brimmed inquisitor hat with a gold buckle.
        frame.Fill(4 + profileShift, headY - 3, 23, 4, HunterHat);
        frame.Fill(4 + profileShift, headY - 3, 23, 1, HunterHatLight);
        frame.Fill(11 + profileShift, headY - 8, 9, 5, HunterHat);
        frame.Fill(11 + profileShift, headY - 8, 9, 2, HunterHatLight);
        frame.Fill(13 + profileShift, headY - 6, 5, 2, Gold);
        frame.Fill(14 + profileShift, headY - 5, 3, 1, GoldLight);

        // Face beneath the brim.
        frame.Fill(headX, headY + 1, 10, 7, PaleSkin);
        frame.Fill(headX, headY + 1, 10, 2, SilverDark);
        frame.Fill(headX + 7, headY + 2, 3, 6, SilverDark);
        if (!backFacing)
        {
            frame.Fill(headX + 2 + facingX, headY + 3, 2, 2, CrimsonEye);
            if (!profile)
            {
                frame.Fill(headX + 7 + facingX, headY + 3, 2, 2, CrimsonEye);
            }
        }

        // High-collared leather coat with silver buttons and tattered tails.
        var coatY = headY + 8;
        frame.Fill(10, coatY, 12, 3, HunterCoatLight);
        frame.Fill(9, coatY + 2, 14, 14, HunterCoat);
        frame.Fill(9, coatY + 2, 2, 14, HunterCoatLight);
        frame.Fill(9, coatY + 15, 14, 1, HunterHat);
        frame.Fill(13, coatY + 3, 1, 12, HunterHat);
        frame.Fill(18, coatY + 3, 1, 12, HunterHat);
        frame.Fill(15, coatY + 4, 2, 1, Silver);
        frame.Fill(15, coatY + 8, 2, 1, Silver);
        frame.Fill(10, coatY + 16, 4, 1, HunterHat);
        frame.Fill(18, coatY + 16, 3, 1, HunterHat);

        // Gloved hands and boots.
        frame.Fill(7, coatY + 3, 2, 5, HunterHatLight);
        frame.Fill(23, coatY + 3, 2, 5, HunterHatLight);
        var leftBootX = 11 + (walking && frameIndex == 0 ? facingX * 2 : 0);
        var rightBootX = 18 + (walking && frameIndex == 2 ? facingX * 2 : 0);
        frame.Fill(leftBootX, coatY + 16, 4, 5, HunterHat);
        frame.Fill(rightBootX, coatY + 16, 4, 5, HunterHat);
        frame.Fill(leftBootX, coatY + 20, 4, 1, HunterHatLight);
        frame.Fill(rightBootX, coatY + 20, 4, 1, HunterHatLight);

        // Silver rapier catching the moonlight.
        var bladeX = profile ? (facingX > 0 ? 27 : 3) : 26;
        var bladeTip = profile ? (facingX > 0 ? 30 : 1) : 29;
        frame.Line(bladeX, coatY, bladeTip, coatY - 9, Silver);
        frame.Line(bladeX + 1, coatY, bladeTip + 1, coatY - 9, SilverDark);
        frame.Fill(bladeX - 2, coatY - 1, 5, 1, Gold);
        frame.Fill(bladeX, coatY - 1, 1, 3, GoldLight);
    }

    private static void DrawHuntmasterVarr(
        in FrameCanvas frame,
        Direction8 direction,
        bool walking,
        int frameIndex,
        int bob)
    {
        var facingX = GetFacingX(direction);
        var profileShift = IsProfile(direction) ? facingX * 2 : 0;
        var profile = IsProfile(direction);
        var backFacing = IsBackFacing(direction);
        var headX = 11 + profileShift;
        var headY = 6 + bob;

        // Tall captain silhouette with a silver-edged crimson mantle.
        frame.Fill(headX, headY, 10, 8, PaleSkin);
        frame.Fill(headX, headY, 10, 2, SilverDark);
        frame.Fill(headX, headY, 3, 5, Silver);
        frame.Fill(headX + 7, headY + 2, 3, 6, SilverDark);
        frame.Fill(headX + 2, headY + 7, 6, 1, SilverDark);
        frame.Fill(headX + 1, headY - 2, 8, 2, HunterHat);
        frame.Fill(14, headY - 1, 4, 1, Gold);

        if (!backFacing)
        {
            frame.Fill(headX + 2 + facingX, headY + 3, 2, 2, CrimsonEye);
            if (!profile)
            {
                frame.Fill(headX + 7 + facingX, headY + 3, 2, 2, CrimsonEye);
            }
        }

        var mantleY = headY + 9;
        frame.Fill(8, mantleY, 16, 4, Crimson);
        frame.Fill(8, mantleY, 16, 2, CrimsonLight);
        frame.Fill(8, mantleY + 3, 16, 1, GothicPalette.BloodDried);
        frame.Fill(9, mantleY + 2, 14, 1, Gold);
        frame.Fill(5, mantleY + 1, 4, 5, Silver);
        frame.Fill(23, mantleY + 1, 4, 5, Silver);
        frame.Fill(5, mantleY + 1, 4, 1, SilverDark);
        frame.Fill(23, mantleY + 4, 4, 1, SilverDark);

        var coatY = mantleY + 5;
        frame.Fill(10, coatY, 12, 16, HunterCoat);
        frame.Fill(10, coatY, 12, 2, HunterCoatLight);
        frame.Fill(10, coatY, 2, 16, Crimson);
        frame.Fill(20, coatY, 2, 16, Crimson);
        frame.Fill(14, coatY + 2, 1, 13, HunterHat);
        frame.Fill(18, coatY + 2, 1, 13, HunterHat);
        frame.Fill(15, coatY + 3, 2, 1, Gold);
        frame.Fill(15, coatY + 7, 2, 1, Gold);
        frame.Fill(11, coatY + 16, 4, 1, HunterHat);
        frame.Fill(18, coatY + 16, 3, 1, HunterHat);

        // Ornate greatsword held diagonally at the captain's side.
        var bladeBaseX = profile ? (facingX > 0 ? 22 : 6) : 23;
        var bladeTipX = profile ? (facingX > 0 ? 29 : 2) : 28;
        var bladeBaseY = coatY + 3;
        var bladeTipY = coatY + 17;
        frame.Line(bladeBaseX, bladeBaseY, bladeTipX, bladeTipY, Silver);
        frame.Line(bladeBaseX + 1, bladeBaseY, bladeTipX + 1, bladeTipY, SilverDark);
        frame.Fill(bladeBaseX - 3, bladeBaseY, 7, 1, Gold);
        frame.Fill(bladeBaseX, bladeBaseY, 1, 4, GoldLight);
        frame.Fill(bladeTipX, bladeTipY + 1, 1, 1, Silver);

        var leftBootX = 11 + (walking && frameIndex == 0 ? facingX * 2 : 0);
        var rightBootX = 18 + (walking && frameIndex == 2 ? facingX * 2 : 0);
        frame.Fill(leftBootX, coatY + 16, 4, 6, HunterHat);
        frame.Fill(rightBootX, coatY + 16, 4, 6, HunterHat);
        frame.Fill(leftBootX, coatY + 21, 4, 1, Crimson);
        frame.Fill(rightBootX, coatY + 21, 4, 1, Crimson);
    }

    private static void DrawMoonChalice(in FrameCanvas frame)
    {
        // Silver rim, crimson wine and a heavy stem.
        frame.Fill(8, 6, 16, 2, Silver);
        frame.Fill(8, 8, 16, 8, SilverDark);
        frame.Fill(10, 8, 12, 6, Crimson);
        frame.Fill(10, 8, 12, 2, CrimsonLight);
        frame.Fill(12, 11, 4, 3, GothicPalette.BloodDried);
        frame.Fill(14, 16, 4, 8, Silver);
        frame.Fill(14, 16, 2, 8, SilverDark);
        frame.Fill(10, 24, 12, 4, SilverDark);
        frame.Fill(10, 24, 12, 2, Silver);
        frame.Fill(12, 28, 8, 2, SlateDark);
        frame.Fill(8, 8, 1, 2, Silver);
        frame.Fill(9, 6, 2, 1, Silver);
    }

    private static void DrawBurialToken(in FrameCanvas frame)
    {
        // Engraved slate medallion with a gold rim and skull relief.
        frame.Fill(8, 6, 16, 20, Gold);
        frame.Fill(10, 8, 12, 16, Slate);
        frame.Fill(10, 8, 12, 2, SlateDark);
        frame.Fill(10, 8, 2, 16, SlateDark);
        frame.Fill(13, 11, 6, 5, Gold);
        frame.Fill(14, 16, 4, 4, Gold);
        frame.Fill(13, 19, 2, 2, Gold);
        frame.Fill(17, 19, 2, 2, Gold);
        frame.Fill(14, 12, 1, 2, GothicPalette.Ink);
        frame.Fill(17, 12, 1, 2, GothicPalette.Ink);
        frame.Fill(13, 22, 6, 1, GoldLight);
        frame.Fill(8, 6, 3, 2, GoldLight);
        frame.Fill(21, 23, 2, 2, SlateDark);
    }

    private static void DrawBloodVial(in FrameCanvas frame)
    {
        // Corked glass vial filled with crimson blood.
        frame.Fill(13, 2, 6, 4, Cork);
        frame.Fill(13, 2, 6, 2, Gold);
        frame.Fill(14, 6, 4, 4, GlassDark);
        frame.Fill(10, 10, 12, 18, GlassDark);
        frame.Fill(12, 10, 8, 18, Glass);
        frame.Fill(12, 14, 8, 12, Crimson);
        frame.Fill(12, 14, 8, 2, CrimsonLight);
        frame.Fill(12, 23, 8, 3, GothicPalette.BloodDried);
        frame.Fill(12, 10, 2, 16, Glass);
        frame.Fill(10, 10, 2, 16, Glass);
        frame.Fill(10, 10, 2, 2, Silver);
        frame.Fill(11, 10, 1, 2, Silver);
        frame.Fill(18, 24, 2, 3, CrimsonLight);
        frame.Fill(12, 28, 8, 2, GlassDark);
    }

    private static void ApplyOutline(
        Color[] pixels,
        int stride,
        in FrameCanvas frame)
    {
        Span<bool> hasContent = stackalloc bool[frame.Width * frame.Height];
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                hasContent[y * frame.Width + x] =
                    pixels[(frame.OriginY + y) * stride + frame.OriginX + x].A > 0;
            }
        }

        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                if (hasContent[y * frame.Width + x])
                {
                    continue;
                }

                var touchesSprite =
                    (x > 0 && hasContent[y * frame.Width + x - 1]) ||
                    (x + 1 < frame.Width && hasContent[y * frame.Width + x + 1]) ||
                    (y > 0 && hasContent[(y - 1) * frame.Width + x]) ||
                    (y + 1 < frame.Height && hasContent[(y + 1) * frame.Width + x]);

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

        public void Shift(int offsetX, int offsetY)
        {
            if (offsetX == 0 && offsetY == 0)
            {
                return;
            }

            var buffer = new Color[Width * Height];
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    buffer[y * Width + x] = _pixels[(OriginY + y) * _stride + OriginX + x];
                }
            }

            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    _pixels[(OriginY + y) * _stride + OriginX + x] = default;
                }
            }

            for (var y = 0; y < Height; y++)
            {
                var targetY = y + offsetY;
                if (targetY < 0 || targetY >= Height)
                {
                    continue;
                }

                for (var x = 0; x < Width; x++)
                {
                    var targetX = x + offsetX;
                    if (targetX < 0 || targetX >= Width)
                    {
                        continue;
                    }

                    _pixels[(OriginY + targetY) * _stride + OriginX + targetX] = buffer[y * Width + x];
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
