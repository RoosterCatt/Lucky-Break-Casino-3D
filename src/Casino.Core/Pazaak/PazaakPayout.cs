namespace Casino.Core.Pazaak;

/// <summary>
/// Pure payout math for the Pazaak table. Pazaak is a wager on a whole match (first to three sets), and a
/// match always has a winner — there is no push — so the bet is a clean even-money-style proposition: win the
/// match and the ante returns <see cref="WinMultiplier"/> times its stake (stake + winnings), lose it and the
/// ante is gone.
///
/// The house edge lives entirely in that multiplier being a shade under a true 2× even-money payout. The
/// game itself is kept structurally fair — the set-starting turn alternates so neither side keeps the
/// first-mover position — so a roughly even match win rate against the house dealer, paid at
/// <see cref="WinMultiplier"/>, yields a modest edge in the house's favour (about
/// <c>1 − WinMultiplier × winRate</c>). The exact edge is pinned by a Monte-Carlo gate in the test suite.
/// </summary>
public static class PazaakPayout
{
    /// <summary>The win multiplier at the standard (Normal) dealer tier — a shade under 2×, so a near-even
    /// match win rate leaves the house a small edge. This is the tuning anchor: the other tiers' multipliers
    /// are derived from it so every difficulty keeps roughly the same casino-honest edge.</summary>
    public const decimal NormalWinMultiplier = 1.90m;

    /// <summary>The total return per unit of ante on a match win (stake + winnings), <b>per dealer
    /// difficulty</b>. An easier dealer is beaten far more often, so beating it pays proportionally less;
    /// a harder dealer is beaten less than half the time, so it pays a shade over even money. The values are
    /// edge-normalized against a Normal-strength player's measured win rate at each tier (Easy ~69%, Normal
    /// ~50%, Hard ~49%) so the house keeps ~4% whichever tier the player picks — the "tuning knob" that holds
    /// the edge constant as the challenge changes, pinned by a Monte-Carlo gate in the test suite.</summary>
    public static decimal WinMultiplier(PazaakDifficulty difficulty) => difficulty switch
    {
        PazaakDifficulty.Easy => 1.40m,   // beaten ~69% → a frequent, small win
        PazaakDifficulty.Hard => 1.95m,   // beaten <50% → pays a shade over even money
        _ => NormalWinMultiplier,          // 1.90×
    };

    /// <summary>What a winning ante returns (stake + winnings) at the given difficulty, floored to whole
    /// cents the house-favourable way. A losing ante returns 0.</summary>
    public static decimal AnteReturn(decimal ante, bool won, PazaakDifficulty difficulty = PazaakDifficulty.Normal)
        => won ? Math.Floor(ante * WinMultiplier(difficulty) * 100m) / 100m : 0m;

    /// <summary>The theoretical house edge for a given match win rate at a difficulty's multiplier: the
    /// fraction of each ante the house keeps long-run. Positive means house-favourable.</summary>
    public static double HouseEdge(double playerWinRate, PazaakDifficulty difficulty = PazaakDifficulty.Normal)
        => 1.0 - (double)WinMultiplier(difficulty) * playerWinRate;
}
