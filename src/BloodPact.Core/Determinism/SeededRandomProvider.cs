namespace BloodPact.Core.Determinism;

/// <summary>
/// Allocation-free xorshift64* generator. The same seed yields the same
/// sequence on every platform, so tests stay reproducible.
/// </summary>
public sealed class SeededRandomProvider : IRandomProvider
{
    private const float SingleScale = 1f / 16777216f;
    private ulong _state;

    public SeededRandomProvider(ulong seed)
    {
        _state = seed == 0UL ? 0x9E3779B97F4A7C15UL : seed;
    }

    public float NextSingle()
    {
        return (NextUInt64() >> 40) * SingleScale;
    }

    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxExclusive),
                maxExclusive,
                "The exclusive bound must be greater than the inclusive bound.");
        }

        var range = (ulong)((long)maxExclusive - minInclusive);
        return (int)(minInclusive + (long)(NextUInt64() % range));
    }

    private ulong NextUInt64()
    {
        var value = _state;
        value ^= value << 13;
        value ^= value >> 7;
        value ^= value << 17;
        _state = value;
        return value * 2685821657736338717UL;
    }
}
