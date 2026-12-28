using Casino.Core;

namespace Casino.Manager;

/// <summary>
/// The random source of a running owner game (xoshiro256**). It is seeded from the IRng the app hands in, and its
/// four state words go into the save, so a loaded game carries on with exactly the same luck.
/// </summary>
internal sealed class ManagerRng : IRng
{
    public ulong[] State { get; private set; } = new ulong[4];

    public ManagerRng() { }

    public ManagerRng(IRng seed)
    {
        for (int i = 0; i < 4; i++)
            for (int part = 0; part < 4; part++)
                State[i] = State[i] << 16 | (uint)seed.Next(0, 65536);
        State[0] |= 1; // never all zero
    }

    private static ulong Rotate(ulong x, int by) => x << by | x >> 64 - by;

    private ulong Draw()
    {
        var s = State;
        ulong result = Rotate(s[1] * 5, 7) * 9, t = s[1] << 17;
        s[2] ^= s[0]; s[3] ^= s[1]; s[1] ^= s[2]; s[0] ^= s[3];
        s[2] ^= t; s[3] = Rotate(s[3], 45);
        return result;
    }

    public double NextDouble() => (Draw() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Unbiased: values from the short last block are thrown away and drawn again.</summary>
    public int Next(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) throw new ArgumentException("maxExclusive must be greater than minInclusive.");
        uint range = (uint)((long)maxExclusive - minInclusive);
        ulong m = (Draw() >> 32) * range;
        if ((uint)m < range)
        {
            uint floor = (0u - range) % range;
            while ((uint)m < floor) m = (Draw() >> 32) * range;
        }
        return (int)(minInclusive + (long)(m >> 32));
    }
}

internal static class RngTools
{
    public static bool Chance(this IRng rng, double p) => rng.NextDouble() < p;
    public static double Range(this IRng rng, double lo, double hi) => lo + (hi - lo) * rng.NextDouble();
    public static T Pick<T>(this IRng rng, IReadOnlyList<T> list) => list[rng.Next(0, list.Count)];
}
