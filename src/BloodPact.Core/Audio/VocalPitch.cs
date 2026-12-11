using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Audio;

/// <summary>
/// Gender-aware pitch offsets applied to humanoid vocal sound effects.
/// Values are deterministic so headless runs and replays stay reproducible.
/// </summary>
public static class VocalPitch
{
    public const float MinOffset = -0.35f;
    public const float MaxOffset = 0.35f;
    public const float FemaleOffset = 0.14f;
    public const float MaleOffset = -0.08f;
    public const float JitterRange = 0.03f;

    /// <summary>Base offset for a gender before organic jitter is added.</summary>
    public static float BaseOffset(CharacterGender gender)
    {
        return gender == CharacterGender.Female ? FemaleOffset : MaleOffset;
    }

    /// <summary>
    /// Computes a clamped pitch offset from a gender and a deterministic seed.
    /// The seed is hashed so repeated barks from the same actor vary slightly.
    /// </summary>
    public static float Compute(CharacterGender gender, uint jitterSeed)
    {
        var noise = Hash(jitterSeed);
        var jitter = (noise / (float)uint.MaxValue * 2f - 1f) * JitterRange;
        return Math.Clamp(BaseOffset(gender) + jitter, MinOffset, MaxOffset);
    }

    /// <summary>Clamps an externally supplied offset into the supported range.</summary>
    public static float Clamp(float offset)
    {
        if (!float.IsFinite(offset))
        {
            return 0f;
        }

        return Math.Clamp(offset, MinOffset, MaxOffset);
    }

    private static uint Hash(uint value)
    {
        value ^= value >> 16;
        value *= 0x7FEB352Du;
        value ^= value >> 15;
        value *= 0x846CA68Bu;
        value ^= value >> 16;
        return value;
    }
}
