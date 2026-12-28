using System.Security.Cryptography;

namespace Casino.Core;

/// <summary>
/// Random source abstraction. Injected everywhere randomness is needed so that
/// tests can feed a deterministic sequence and assert exact outcomes — the game
/// logic never news-up a random generator itself.
/// </summary>
public interface IRng
{
    /// <summary>Uniform integer in [minInclusive, maxExclusive).</summary>
    int Next(int minInclusive, int maxExclusive);

    /// <summary>Uniform double in [0, 1).</summary>
    double NextDouble();
}

/// <summary>Production RNG backed by a cryptographic generator (unbiased).</summary>
public sealed class SecureRng : IRng
{
    public int Next(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
            throw new ArgumentException("maxExclusive must be greater than minInclusive.");
        return RandomNumberGenerator.GetInt32(minInclusive, maxExclusive);
    }

    public double NextDouble()
    {
        // 53 bits of entropy mapped into [0,1).
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        ulong value = BitConverter.ToUInt64(bytes) >> 11; // keep 53 bits
        return value / (double)(1UL << 53);
    }
}

/// <summary>
/// Deterministic RNG for tests and reproducible simulations. Same seed → same
/// sequence, so a spin can be pinned to an exact pocket in a unit test.
/// </summary>
public sealed class SeededRng : IRng
{
    private readonly Random _random;

    public SeededRng(int seed) => _random = new Random(seed);

    public int Next(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);

    public double NextDouble() => _random.NextDouble();
}
