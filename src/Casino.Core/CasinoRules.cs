namespace Casino.Core;

/// <summary>
/// Central, tunable economy + game constants. Kept in one place so tests and UI
/// read the same numbers and there are no magic values scattered around.
/// </summary>
public static class CasinoRules
{
    /// <summary>Every new (or restarted) profile begins with this balance — unless it's the
    /// High Roller (see <see cref="StartingBalanceFor"/>).</summary>
    public const decimal StartingBalance = 100m;

    /// <summary>The High Roller profile's fatter starting (and restart) bankroll. Its only perk —
    /// no special table limits or exclusive machines (user ruling 2026-09-11).</summary>
    public const decimal HighRollerStartingBalance = 1000m;

    /// <summary>The profile id that is the House's "High Roller" — seeded and restarted at
    /// <see cref="HighRollerStartingBalance"/> instead of <see cref="StartingBalance"/>.</summary>
    public const int HighRollerProfileId = 4;

    /// <summary>The starting balance for a given profile id: the High Roller starts rich, everyone
    /// else at the standard <see cref="StartingBalance"/>. Both seeding and Restart read this so a
    /// high-roller restart returns to $1,000, not $100.</summary>
    public static decimal StartingBalanceFor(int profileId) =>
        profileId == HighRollerProfileId ? HighRollerStartingBalance : StartingBalance;

    /// <summary>A single casino loan hands the player exactly this much cash (and debt).</summary>
    public const decimal LoanAmount = 100m;

    /// <summary>
    /// The per-round interest rate scales with the size of the debt: it rises by this
    /// fraction for every $100 of outstanding debt. 0.005 = +0.5% per $100. So $100 debt →
    /// 0.5%/round, $300 → 1.5%/round, $50 → 0.25%/round. The rate is always computed from the
    /// CURRENT balance, so paying debt down — even partially — immediately lowers it
    /// (e.g. $300 at 1.5%, win $200 → $100 debt now accrues at 0.5%). User ruling 2026-09-10
    /// (halved from the original 1% per $100 set 2026-09-08).
    /// </summary>
    public const decimal InterestPerHundredDebtPerRound = 0.005m;

    /// <summary>
    /// The interest rate charged this round on the given outstanding debt (see
    /// <see cref="InterestPerHundredDebtPerRound"/>). Zero when there is no debt.
    /// </summary>
    public static decimal InterestRateFor(decimal debt) =>
        debt <= 0m ? 0m : debt / 100m * InterestPerHundredDebtPerRound;

    // ---- Progressive jackpot (Model A: mystery bet-weighted roll) ------------------------------
    // Every spin carries a tiny chance to hit the pot; the chance scales with the total bet and
    // gets a mild extra bump from the denomination, so a higher denomination buys marginally better
    // jackpot odds (user ruling 2026-09-11). This is a break from the "all denoms equal EV" base
    // game — deliberately, and only for the jackpot. The base-game RTP band tests exclude the
    // jackpot; the mechanic has its own behavioural tests instead.

    /// <summary>Base per-spin jackpot hit chance per $1 of total bet, before the denomination bump.</summary>
    public const double JackpotChancePerDollarBet = 0.00002; // ~1 in 50k spins at a $1 total bet

    /// <summary>The denomination's extra odds bump: higher denom = slightly better jackpot odds.</summary>
    public static double JackpotDenomFactor(decimal denomination) => 1.0 + (double)denomination;

    /// <summary>This spin's chance of hitting the jackpot, capped at 1. Scales with the stake and
    /// the denomination bump.</summary>
    public static double JackpotWinChance(decimal totalBet, decimal denomination) =>
        Math.Min(1.0, (double)totalBet * JackpotChancePerDollarBet * JackpotDenomFactor(denomination));

    /// <summary>The far-lower chance that a simulated other player/bot hits a machine's pot on one
    /// ambient tick — so the player mostly watches it climb and only occasionally sees it reset
    /// "won by someone else". Much rarer than the human's per-spin chance, per the design ruling.</summary>
    public const double JackpotAmbientWinChancePerTick = 0.0000008;

    /// <summary>Chip denominations the player can select at a table.</summary>
    public static readonly decimal[] ChipDenominations = { 1m, 5m, 10m, 25m, 50m, 100m, 500m, 1000m };

    /// <summary>The smallest bet that can be placed — the lowest chip denomination. A player
    /// who can't cover this can't wager at all, so it's also the borrow threshold.</summary>
    public static decimal SmallestChip => ChipDenominations.Min();
}
