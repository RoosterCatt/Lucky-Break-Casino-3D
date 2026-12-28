namespace Casino.Core.Roulette;

/// <summary>Outcome of settling a set of bets against one winning pocket.</summary>
public sealed record RouletteSettlement(
    int Pocket,
    RouletteColor Color,
    decimal TotalStaked,
    decimal TotalReturned,
    IReadOnlyList<BetResult> Results)
{
    /// <summary>Signed result of the round from the player's perspective.</summary>
    public decimal Net => TotalReturned - TotalStaked;
}

public sealed record BetResult(RouletteBet Bet, bool Won, decimal Returned);

/// <summary>
/// Pure settlement logic for a roulette round. Given the bets placed and the
/// pocket the wheel produced, it computes exactly what comes back. No RNG here —
/// the wheel is spun separately so a settlement can be tested against a fixed pocket.
/// </summary>
public static class RouletteTable
{
    public static RouletteSettlement Settle(IReadOnlyList<RouletteBet> bets, int pocket)
    {
        ArgumentNullException.ThrowIfNull(bets);
        if (!RouletteWheel.IsValidPocket(pocket))
            throw new ArgumentOutOfRangeException(nameof(pocket), pocket, "Pocket must be 0..36 or 00 (37).");

        decimal totalStaked = 0m;
        decimal totalReturned = 0m;
        var results = new List<BetResult>(bets.Count);

        foreach (var bet in bets)
        {
            totalStaked += bet.Stake;
            bool won = bet.Covers(pocket);
            // A winning bet returns the stake plus winnings; a loser returns nothing.
            decimal returned = won ? bet.Stake * (bet.PayoutToOne + 1) : 0m;
            totalReturned += returned;
            results.Add(new BetResult(bet, won, returned));
        }

        return new RouletteSettlement(pocket, RouletteWheel.ColorOf(pocket),
            totalStaked, totalReturned, results);
    }
}
