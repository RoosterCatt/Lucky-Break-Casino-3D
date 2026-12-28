namespace Casino.Core.Craps;

/// <summary>
/// A pair of six-sided dice — the reusable dice primitive for the casino. A roll is two
/// independent uniform draws over 1..6 via the injected <see cref="IRng"/>, so a
/// <see cref="SeededRng"/> pins an exact roll in a test and the production
/// <see cref="SecureRng"/> is unbiased. All craps outcomes derive from the pair, so the
/// distribution over totals is the real 2d6 triangle (7 most common, 2 and 12 rarest).
/// </summary>
public readonly record struct DiceRoll(int Die1, int Die2)
{
    /// <summary>The combined total, 2..12 — what most craps bets read.</summary>
    public int Total => Die1 + Die2;

    /// <summary>True when both dice show the same pip count (a "hard" roll: 2-2, 3-3, 4-4, 5-5).
    /// Only the even totals 4/6/8/10 can be hard; the hardway bets pay only on the paired form.</summary>
    public bool IsHard => Die1 == Die2;

    /// <summary>Roll the pair: two independent uniform d6 draws.</summary>
    public static DiceRoll Roll(IRng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        return new DiceRoll(rng.Next(1, 7), rng.Next(1, 7));
    }

    public override string ToString() => $"{Die1}-{Die2} ({Total})";
}
