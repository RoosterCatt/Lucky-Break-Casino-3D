using System.Globalization;
using Casino.Core;

namespace Casino.Mob;

/// <summary>Answer to a command: did it work, and one sentence that is ready to show.</summary>
public readonly record struct Reply(bool Ok, string Message)
{
    public static Reply Yes(string message = "") => new(true, message);
    public static Reply No(string message) => new(false, message);
}

/// <summary>What the small picture beside a line shows. The app has one icon for each.</summary>
public enum Icon { None, Eye, Camera, Dice, Money, Count, Chair, Door, Fist, Face, Talk, Glass, Clock, Shovel, Car, Envelope, Badge, Fire, Star, Note }

/// <summary>One thing that happened, for the ticker, a subtitle or a bubble. <see cref="Player"/> 0 means everybody may see it.</summary>
public sealed class MobNews
{
    public int Number { get; internal set; }
    public int Player { get; internal set; }
    public double Minute { get; internal set; }
    public Icon Icon { get; internal set; }
    public string Text { get; internal set; } = "";
    /// <summary>Money that moved for the player, 0 if none.</summary>
    public decimal Amount { get; internal set; }
    /// <summary>Points the danger bar moved with this message, 0 if none.</summary>
    public double Delta { get; internal set; }
}

/// <summary>The random source (xoshiro256**). Seeded from the IRng the app hands in; its state goes into the save.</summary>
internal sealed class MobRng : IRng
{
    public ulong[] State { get; private set; }

    public MobRng(IRng seed)
    {
        State = new ulong[4];
        for (int i = 0; i < 4; i++)
            for (int part = 0; part < 4; part++) State[i] = State[i] << 16 | (uint)seed.Next(0, 65536);
        State[0] |= 1;
    }

    /// <summary>Works directly on the array of the saved state.</summary>
    public MobRng(ulong[] state) => State = state;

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

    public int Next(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) throw new ArgumentException("maxExclusive must be greater than minInclusive.");
        ulong range = (ulong)((long)maxExclusive - minInclusive), limit = ulong.MaxValue / range * range, x;
        do x = Draw(); while (x >= limit);
        return (int)(minInclusive + (long)(x % range));
    }
}

internal static class Tools
{
    public static bool Chance(this IRng rng, double p) => rng.NextDouble() < p;
    public static double Range(this IRng rng, double lo, double hi) => lo + (hi - lo) * rng.NextDouble();
    public static T Pick<T>(this IRng rng, IReadOnlyList<T> list) => list[rng.Next(0, list.Count)];
    /// <summary>A normal random number (mean 0, spread 1).</summary>
    public static double Bell(this IRng rng) => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
    public static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    public static double Clamp(double x, double lo, double hi) => x < lo ? lo : x > hi ? hi : x;
    public static string Money(decimal amount) => (amount < 0 ? "-$" : "$") + Math.Abs(Math.Round(amount)).ToString("#,0", CultureInfo.InvariantCulture);
    /// <summary>Rounds to a sum people say out loud: 12,340 becomes 12,300.</summary>
    public static decimal Say(double amount)
    {
        if (amount < 10) return Math.Max(0, Math.Round((decimal)amount));
        decimal step = (decimal)Math.Pow(10, Math.Max(0, Math.Floor(Math.Log10(amount)) - 1));
        return Math.Round((decimal)amount / step) * step;
    }
    public static double Distance(double x1, double z1, double x2, double z2) => Math.Sqrt((x1 - x2) * (x1 - x2) + (z1 - z2) * (z1 - z2));

    /// <summary>Picks a line that was not used yet; when all are used up, it starts again. Used lines are kept in the save.</summary>
    public static string Fresh(this IRng rng, IReadOnlyList<string> lines, List<string> used)
    {
        var left = new List<string>();
        foreach (var l in lines) if (!used.Contains(l)) left.Add(l);
        if (left.Count == 0) { foreach (var l in lines) used.Remove(l); left.AddRange(lines); }
        string pick = rng.Pick(left);
        used.Add(pick);
        return pick;
    }
}
