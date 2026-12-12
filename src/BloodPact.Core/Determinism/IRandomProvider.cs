namespace BloodPact.Core.Determinism;

/// <summary>
/// Injectable randomness so combat and AI decisions stay deterministic and
/// reproducible in headless tests.
/// </summary>
public interface IRandomProvider
{
    /// <summary>Returns a value in the range [0, 1).</summary>
    float NextSingle();

    /// <summary>Returns a value in the range [minInclusive, maxExclusive).</summary>
    int NextInt(int minInclusive, int maxExclusive);
}
