using Microsoft.Xna.Framework;

namespace BloodPact.Client.Rendering;

/// <summary>
/// High-contrast, hue-shifted Dark Gothic palette shared by every procedural
/// renderer. Each ramp moves from a cool, inked shadow through a saturated
/// midtone to a warm or moonlit highlight so silhouettes read at 32x32.
/// </summary>
public static class GothicPalette
{
    // Deep ink & shadow outlines.
    public static readonly Color Ink = new(0x10, 0x0C, 0x18);
    public static readonly Color ShadowDeep = new(0x1A, 0x17, 0x2B);
    public static readonly Color ShadowMid = new(0x29, 0x27, 0x47);

    // Moonlit slate & stone.
    public static readonly Color StoneBase = new(0x3D, 0x42, 0x6B);
    public static readonly Color StoneLit = new(0x5B, 0x66, 0x99);
    public static readonly Color MoonRim = new(0x9A, 0xC2, 0xF0);

    // Emerald moss & nocturnal foliage.
    public static readonly Color MossDeep = new(0x17, 0x3D, 0x3B);
    public static readonly Color MossMid = new(0x26, 0x69, 0x60);
    public static readonly Color MossBright = new(0x45, 0xA3, 0x8E);

    // Warm timber, rust & gold.
    public static readonly Color WoodDark = new(0x45, 0x24, 0x1C);
    public static readonly Color WoodMid = new(0x7A, 0x44, 0x30);
    public static readonly Color WoodHighlight = new(0xBA, 0x73, 0x3C);
    public static readonly Color GoldTrim = new(0xE8, 0xAD, 0x48);

    // Vampiric crimson & ember.
    public static readonly Color BloodDried = new(0x6E, 0x0D, 0x1C);
    public static readonly Color Crimson = new(0xC7, 0x1C, 0x30);
    public static readonly Color BloodGlow = new(0xFF, 0x42, 0x58);
    public static readonly Color Ember = new(0xFF, 0xA6, 0x3B);
    public static readonly Color EmberCore = new(0xFF, 0xE6, 0x80);

    // Atmospheric phase tints (multiplied over the whole scene).
    public static readonly Color MoonlightTint = new(0xE4, 0xEC, 0xFF);
    public static readonly Color BloodMoonTint = new(0xFF, 0xD4, 0xDC);

    // Grounded contact shadow: ink at roughly 45% opacity.
    public static readonly Color ContactShadow = new(0x10, 0x0C, 0x18, 0x73);
}
