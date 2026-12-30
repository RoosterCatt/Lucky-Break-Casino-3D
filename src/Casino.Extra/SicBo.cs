using Casino.Core;

namespace Casino.Extra;

public enum SicKind { Small, Big, Total, AnyTriple, Triple, Double, Pair, Single }

/// <summary>Three dice of one throw.</summary>
public readonly record struct SicThrow(int A, int B, int C)
{
    public int Total => A + B + C; public bool IsTriple => A == B && B == C;
    public int Count(int face) => (A == face ? 1 : 0) + (B == face ? 1 : 0) + (C == face ? 1 : 0);
    public static SicThrow Roll(IRng rng) => new(rng.Next(1, 7), rng.Next(1, 7), rng.Next(1, 7));
}

/// <summary>
/// One field of the Sic Bo table. A = total or face, B = the second face of a pair (A lower than B).
/// Pay table: Atlantic City, see wizardofodds.com/games/sic-bo (read 2026-12-29). The edges are worked out over all 216 throws in SicBoTests.
/// </summary>
public readonly record struct SicBet(SicKind Kind, int A = 0, int B = 0)
{
    /// <summary>Every bet of the table once: 50 fields.</summary>
    public static readonly IReadOnlyList<SicBet> All = Make();
    private static List<SicBet> Make()
    {
        var l = new List<SicBet> { new(SicKind.Small), new(SicKind.Big), new(SicKind.AnyTriple) };
        for (int t = 4; t <= 17; t++) l.Add(new(SicKind.Total, t));
        for (int a = 1; a <= 6; a++) { l.Add(new(SicKind.Triple, a)); l.Add(new(SicKind.Double, a)); l.Add(new(SicKind.Single, a)); for (int b = a + 1; b <= 6; b++) l.Add(new(SicKind.Pair, a, b)); }
        return l;
    }

    /// <summary>What a total pays "to 1".</summary>
    public static int TotalPays(int total) => (total > 10 ? 21 - total : total) switch { 4 => 60, 5 => 30, 6 => 17, 7 => 12, 8 => 8, 9 => 6, 10 => 6, _ => throw new ArgumentOutOfRangeException(nameof(total)) };

    /// <summary>What the bet pays "to 1" for this throw, 0 = lost.</summary>
    public int Pays(SicThrow t) => Kind switch
    {
        SicKind.Small => !t.IsTriple && t.Total <= 10 ? 1 : 0,
        SicKind.Big => !t.IsTriple && t.Total >= 11 ? 1 : 0,
        SicKind.Total => t.Total == A ? TotalPays(A) : 0,
        SicKind.AnyTriple => t.IsTriple ? 30 : 0,
        SicKind.Triple => t.Count(A) == 3 ? 180 : 0,
        SicKind.Double => t.Count(A) >= 2 ? 10 : 0,
        SicKind.Pair => t.Count(A) > 0 && t.Count(B) > 0 ? 5 : 0,
        _ => t.Count(A),
    };
    /// <summary>What comes back for a stake, the stake included.</summary>
    public decimal Returned(decimal stake, SicThrow t) => Pays(t) is var p && p > 0 ? stake * (p + 1) : 0;
}
