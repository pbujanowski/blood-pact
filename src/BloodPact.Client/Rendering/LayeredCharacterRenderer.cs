using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Draws a layered vampire actor (body, eyes, hair, cloak) using the procedural
/// grayscale sheets and the colours stored in <see cref="CharacterAppearanceComponent"/>.
/// The draw path is allocation-free and relies on integer scaling with point sampling.
/// </summary>
public sealed class LayeredCharacterRenderer : IDisposable
{
    /// <summary>Sub-offset applied per layer so depth ordering stays deterministic.</summary>
    public const float LayerDepthOffset = 0.001f;
    private const float PreviewIdleSeconds = 2.4f;
    private const float PreviewWalkSeconds = 2.4f;
    private const float PreviewCycleSeconds = PreviewIdleSeconds + PreviewWalkSeconds;

    private const float PixelsPerWorldUnit = 32f;
    private static readonly Color CrimsonClaw = new((byte)255, (byte)66, (byte)88);
    private static readonly Color MistCrimson = new((byte)214, (byte)32, (byte)64);

    private readonly ProceduralCharacterTextures _textures;
    private readonly ProceduralSlashArc _slashArcs;
    private readonly Color[] _skinColors;
    private readonly Color[] _hairColors;
    private readonly Color[] _eyeColors;
    private readonly Color[] _cloakColors;
    private readonly string[] _hairStyleKeys;
    private readonly string[] _cloakStyleKeys;
    private readonly string[] _outfitStyleKeys;
    private readonly string[] _facialDetailKeys;
    private readonly string[] _accessoryKeys;
    private readonly SpriteBatch _previewBatch;

    public LayeredCharacterRenderer(
        GraphicsDevice graphicsDevice,
        ProceduralCharacterTextures textures,
        AppearanceOptions appearanceOptions)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _textures = textures ?? throw new ArgumentNullException(nameof(textures));
        ArgumentNullException.ThrowIfNull(appearanceOptions);

        _skinColors = ToColors(appearanceOptions.SkinTones);
        _hairColors = ToColors(appearanceOptions.HairColors);
        _eyeColors = ToColors(appearanceOptions.EyeColors);
        _cloakColors = ToColors(appearanceOptions.CloakColors);
        _hairStyleKeys = ToKeys(appearanceOptions.HairStyleKeys);
        _cloakStyleKeys = ToKeys(appearanceOptions.CloakStyleKeys);
        _outfitStyleKeys = ToKeys(appearanceOptions.OutfitStyleKeys);
        _facialDetailKeys = ToKeys(appearanceOptions.FacialDetailKeys);
        _accessoryKeys = ToKeys(appearanceOptions.AccessoryKeys);
        _slashArcs = new ProceduralSlashArc(graphicsDevice);
        _previewBatch = new SpriteBatch(graphicsDevice);
    }

    public static float GetLayerDepth(float worldDepth, int layerIndex)
    {
        return worldDepth + layerIndex * LayerDepthOffset;
    }

    /// <summary>
    /// Draws a layered actor into an already-begun sprite batch.
    /// Layer order is explicit so no per-frame sorting allocations are required.
    /// </summary>
    public void Draw(
        SpriteBatch spriteBatch,
        in AnimationComponent animation,
        in CharacterAppearanceComponent appearance,
        in CharacterIdentityComponent identity,
        CharacterGender gender,
        Vector2 groundAnchor,
        float scale,
        float worldDepth,
        Color tint,
        in MeleeAttackComponent attack = default,
        Color slashColor = default)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);

        var source = ProceduralCharacterTextures.GetSourceRectangle(animation);
        var mistDash = animation.State == AnimationState.MistDash;
        if (mistDash)
        {
            tint = Multiply(MistCrimson, tint);
        }
        var origin = new Vector2(
            ProceduralCharacterTextures.FrameWidth * 0.5f,
            ProceduralCharacterTextures.FrameHeight - 1f);

        var skinColor = Multiply(GetColor(_skinColors, appearance.SkinColorIndex), tint);
        var hairColor = Multiply(GetColor(_hairColors, appearance.HairColorIndex), tint);
        var eyeColor = Multiply(GetColor(_eyeColors, appearance.EyeColorIndex), tint);
        var cloakColor = Multiply(GetColor(_cloakColors, appearance.CloakColorIndex), tint);
        var hairSheet = mistDash ? null : _textures.GetHairSheet(gender, GetKey(_hairStyleKeys, appearance.HairStyleIndex));
        var hairBackSheet = mistDash ? null : _textures.GetHairBackSheet(gender, GetKey(_hairStyleKeys, appearance.HairStyleIndex));
        var cloakSheet = mistDash ? null : _textures.GetCloakSheet(gender, GetKey(_cloakStyleKeys, appearance.CloakStyleIndex));
        var outfitSheet = mistDash ? null : _textures.GetOutfitSheet(gender, GetKey(_outfitStyleKeys, identity.OutfitIndex));
        var facialSheet = mistDash ? null : _textures.GetFacialSheet(gender, GetKey(_facialDetailKeys, identity.FacialDetailIndex));
        var accessorySheet = mistDash ? null : _textures.GetAccessorySheet(gender, GetKey(_accessoryKeys, identity.AccessoryIndex));
        var bodySheet = _textures.GetBodySheet(gender);
        var eyesSheet = _textures.GetEyesSheet(gender);
        var weaponSheet = _textures.GetWeaponSheet(gender);
        var attackActive = attack.Phase != MeleeAttackPhase.Idle;

        // Back-facing actors draw the cloak over the hair so the cape reads as a single
        // silhouette; front-facing actors let the hair fall over the collar instead.
        var backFacing = IsBackFacing(animation.Direction);
        var layer = 0;

        // Long hair draws its back mass behind the torso so it never clips the coat.
        if (hairBackSheet is not null)
        {
            DrawLayer(spriteBatch, hairBackSheet, groundAnchor, source, hairColor, scale, origin, worldDepth, layer++);
        }

        DrawLayer(spriteBatch, bodySheet, groundAnchor, source, mistDash ? tint : skinColor, scale, origin, worldDepth, layer++);

        if (outfitSheet is not null)
        {
            DrawLayer(spriteBatch, outfitSheet, groundAnchor, source, cloakColor, scale, origin, worldDepth, layer++);
        }

        if (attackActive && !mistDash)
        {
            DrawLayer(spriteBatch, weaponSheet, groundAnchor, source, Multiply(CrimsonClaw, tint), scale, origin, worldDepth, layer++);
        }

        if (!backFacing && !mistDash)
        {
            DrawLayer(spriteBatch, eyesSheet, groundAnchor, source, eyeColor, scale, origin, worldDepth, layer++);
            if (facialSheet is not null)
            {
                DrawLayer(spriteBatch, facialSheet, groundAnchor, source, hairColor, scale, origin, worldDepth, layer++);
            }

            if (cloakSheet is not null)
            {
                DrawLayer(spriteBatch, cloakSheet, groundAnchor, source, cloakColor, scale, origin, worldDepth, layer++);
            }

            if (hairSheet is not null)
            {
                DrawLayer(spriteBatch, hairSheet, groundAnchor, source, hairColor, scale, origin, worldDepth, layer++);
            }
        }
        else if (!mistDash)
        {
            if (hairSheet is not null)
            {
                DrawLayer(spriteBatch, hairSheet, groundAnchor, source, hairColor, scale, origin, worldDepth, layer++);
            }

            if (cloakSheet is not null)
            {
                DrawLayer(spriteBatch, cloakSheet, groundAnchor, source, cloakColor, scale, origin, worldDepth, layer++);
            }
        }

        if (accessorySheet is not null)
        {
            DrawLayer(spriteBatch, accessorySheet, groundAnchor, source, Multiply(Color.White, tint), scale, origin, worldDepth, layer++);
        }

        if (attack.Phase == MeleeAttackPhase.Active && animation.State == AnimationState.AttackStrike)
        {
            var color = slashColor.A == 0 ? CrimsonClaw : slashColor;
            DrawSlashArc(spriteBatch, groundAnchor, attack.ActiveDirection, attack.Range, attack.HalfAngleRadians, color, scale);
        }
    }

    /// <summary>
    /// Draws a crescent slash whose radius follows the melee range and whose span
    /// follows the melee half angle, so the visual arc matches the hit test.
    /// </summary>
    public void DrawSlashArc(
        SpriteBatch spriteBatch,
        Vector2 groundAnchor,
        Vector2 direction,
        float range,
        float halfAngleRadians,
        Color color,
        float spriteScale)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);

        if (!float.IsFinite(range) || range <= 0f ||
            !float.IsFinite(halfAngleRadians) || halfAngleRadians <= 0f ||
            !float.IsFinite(direction.X) || !float.IsFinite(direction.Y) ||
            !float.IsFinite(spriteScale) || spriteScale <= 0f)
        {
            return;
        }

        var directionLengthSquared = direction.LengthSquared();
        if (directionLengthSquared <= float.Epsilon)
        {
            return;
        }

        var arc = _slashArcs.GetArc(halfAngleRadians);
        var scale = range * PixelsPerWorldUnit * spriteScale / ProceduralSlashArc.OuterRadius;
        var center = groundAnchor + new Vector2(0f, -20f * spriteScale);
        spriteBatch.Draw(
            arc,
            center,
            null,
            color,
            MathF.Atan2(direction.Y, direction.X),
            new Vector2(ProceduralSlashArc.TextureSize * 0.5f),
            scale,
            SpriteEffects.None,
            0f);
    }

    /// <summary>
    /// Draws the creator preview inside the supplied screen-space bounds using an
    /// integer scale. The preview alternates a looping idle breath with a short
    /// walk cycle so the full silhouette, hair and cloak are visible while customizing.
    /// </summary>
    public void DrawPreview(
        Rectangle bounds,
        Direction8 direction,
        in CharacterAppearanceComponent appearance,
        in CharacterIdentityComponent identity,
        CharacterGender gender,
        float totalSeconds,
        int integerScale)
    {
        var elapsed = MathF.Max(0f, totalSeconds);
        var cycle = elapsed % PreviewCycleSeconds;
        var walking = cycle >= PreviewIdleSeconds;
        var frameIndex = walking
            ? (int)((cycle - PreviewIdleSeconds) * 5f) % ProceduralCharacterTextures.WalkFrameCount
            : (int)(elapsed * 1.6f) % ProceduralCharacterTextures.IdleFrameCount;

        var animation = new AnimationComponent
        {
            State = walking ? AnimationState.Walk : AnimationState.Idle,
            Direction = direction,
            FrameIndex = frameIndex,
            FrameTimer = 0f
        };

        var scale = Math.Max(1, integerScale);
        var anchor = new Vector2(
            bounds.X + bounds.Width * 0.5f,
            bounds.Y + bounds.Height * 0.82f);

        _previewBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        Draw(_previewBatch, animation, appearance, identity, gender, anchor, scale, 0f, Color.White);
        _previewBatch.End();
    }

    public void Dispose()
    {
        _slashArcs.Dispose();
        _previewBatch.Dispose();
    }

    private static void DrawLayer(
        SpriteBatch spriteBatch,
        Texture2D texture,
        Vector2 position,
        Rectangle source,
        Color color,
        float scale,
        Vector2 origin,
        float worldDepth,
        int layerIndex)
    {
        // The renderer passes a depth already normalised into [0.1, 0.8]; the tiny
        // per-layer offset keeps body, eyes, cloak and hair ordered inside the actor.
        var layerDepth = Math.Clamp(GetLayerDepth(worldDepth, layerIndex), 0f, 1f);
        spriteBatch.Draw(
            texture,
            position,
            source,
            color,
            0f,
            origin,
            scale,
            SpriteEffects.None,
            layerDepth);
    }

    private static bool IsBackFacing(Direction8 direction)
    {
        return direction is Direction8.North or Direction8.NorthEast or Direction8.NorthWest;
    }

    private static Color GetColor(Color[] colors, int index)
    {
        if (colors.Length == 0)
        {
            return Color.White;
        }

        var wrapped = index % colors.Length;
        if (wrapped < 0)
        {
            wrapped += colors.Length;
        }

        return colors[wrapped];
    }

    private static string? GetKey(string[] keys, int index)
    {
        if (keys.Length == 0)
        {
            return null;
        }

        var wrapped = index % keys.Length;
        if (wrapped < 0)
        {
            wrapped += keys.Length;
        }

        return keys[wrapped];
    }

    private static Color Multiply(Color color, Color tint)
    {
        return new Color(
            (byte)(color.R * tint.R / 255),
            (byte)(color.G * tint.G / 255),
            (byte)(color.B * tint.B / 255),
            (byte)(color.A * tint.A / 255));
    }

    private static Color[] ToColors(IReadOnlyList<uint> values)
    {
        var result = new Color[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            var rgba = values[i];
            result[i] = new Color(
                (byte)(rgba >> 24),
                (byte)(rgba >> 16),
                (byte)(rgba >> 8),
                (byte)rgba);
        }

        return result;
    }

    private static string[] ToKeys(IReadOnlyList<string> values)
    {
        var result = new string[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            result[i] = values[i];
        }

        return result;
    }
}
