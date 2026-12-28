namespace Casino.Core.Slots;

/// <summary>What flavour of Coin Link coin landed on the window.</summary>
public enum CoinKind
{
    /// <summary>A plain credit coin: shows a credit value and pays via horizontal adjacency (or a collect).</summary>
    Cash,
    /// <summary>A collect symbol: banks every cash coin on the window immediately (adjacency waived) and
    /// pays out the accumulated Big Money pot.</summary>
    Collect,
    /// <summary>A Big Money coin: its credits fly into the persistent Big Money pot rather than paying
    /// directly; the pot is banked when a collect lands.</summary>
    BigMoney,
}

/// <summary>
/// One coin sitting on a window cell during a Coin Link event. <see cref="Credits"/> is its worth in
/// credits (the feature meters entirely in credits; the caller multiplies by the denomination to get
/// cash, exactly as a real slot does). A <see cref="CoinKind.Collect"/> coin carries no credits of its own.
/// </summary>
public sealed record CashCoin(decimal Credits, CoinKind Kind);

/// <summary>
/// Per-machine tuning for the Coin Link / Cash-On-Reels feature (Golden Wheel only; null on every
/// other machine, which never runs the feature). Pure data — no RNG, no UI — so it travels with the
/// machine definition and stays serializable like the rest of Core. Everything is in <b>credits</b>, so
/// the feature is denomination-agnostic and a $1 cabinet pays proportionally more cash than a penny one.
///
/// <para>A spin lands a coin on each window cell with probability <see cref="CoinChance"/>. A landed coin
/// is a <see cref="CoinKind.Collect"/> with probability <see cref="CollectChance"/>, else a
/// <see cref="CoinKind.BigMoney"/> with probability <see cref="BigMoneyChance"/>, else a plain cash coin;
/// a cash / Big Money coin's credit value is drawn from <see cref="ValueWeights"/>. The feature's expected
/// return is a <i>bonus</i> on top of the base game and is deliberately excluded from the base-RTP band —
/// it has its own measured EV test.</para>
/// </summary>
public sealed record CashLinkConfig(
    double CoinChance,
    IReadOnlyList<(int Credits, double Weight)> ValueWeights,
    double CollectChance,
    double BigMoneyChance,
    decimal BigMoneySeedCredits)
{
    /// <summary>Validate the config is internally sane; thrown by <see cref="SlotMachine.Validate"/>.</summary>
    public void Validate(string machineName)
    {
        if (CoinChance is < 0 or > 1) throw new InvalidOperationException($"{machineName}: CoinChance must be 0..1.");
        if (CollectChance is < 0 or > 1) throw new InvalidOperationException($"{machineName}: CollectChance must be 0..1.");
        if (BigMoneyChance is < 0 or > 1) throw new InvalidOperationException($"{machineName}: BigMoneyChance must be 0..1.");
        if (CollectChance + BigMoneyChance > 1) throw new InvalidOperationException($"{machineName}: Collect+BigMoney chance exceeds 1.");
        if (BigMoneySeedCredits < 0m) throw new InvalidOperationException($"{machineName}: BigMoneySeedCredits must be non-negative.");
        if (ValueWeights.Count == 0) throw new InvalidOperationException($"{machineName}: Coin Link needs value weights.");
        foreach (var (credits, weight) in ValueWeights)
        {
            if (credits <= 0) throw new InvalidOperationException($"{machineName}: coin credit value must be positive.");
            if (weight <= 0) throw new InvalidOperationException($"{machineName}: coin value weight must be positive.");
        }
    }
}

/// <summary>
/// The full outcome of one Coin Link roll layered over a spin, metered in <b>credits</b>. <see cref="Grid"/>
/// is [row][reel] of the window (null where no coin landed), so the UI can paint the coins exactly where the
/// Core scored them. Awards are split so the caller can bank them and the base-game RTP stays untouched:
/// <see cref="CashOnReels"/> is the instant Cash-On-Reels award, <see cref="BigMoneyPaid"/> is the pot banked
/// this spin (only on a collect). The Big Money pot is caller-owned persistent state (in credits); the roll
/// reports what it should become via <see cref="BigMoneyPotAfter"/>. Multiply <see cref="TotalAward"/> by the
/// spin's denomination to get cash.
/// </summary>
public sealed record CashLinkResult(
    CashCoin?[][] Grid,
    decimal CashOnReels,
    decimal BigMoneyPaid,
    decimal BigMoneyPotBefore,
    decimal BigMoneyPotAfter,
    bool Collected)
{
    /// <summary>Everything the player wins this spin from the feature, in credits (× denomination = cash).</summary>
    public decimal TotalAward => CashOnReels + BigMoneyPaid;

    public bool IsWin => TotalAward > 0m;

    /// <summary>How many coins (of any kind) landed on the window.</summary>
    public int CoinCount => Grid.Sum(row => row.Count(c => c is not null));
}

/// <summary>
/// The pure Coin Link engine — the Golden Wheel-only feature that layers on top of a normal spin. Mirrors
/// <see cref="SlotEngine"/>'s split: <see cref="Roll"/> is the only method that touches randomness (via the
/// injected <see cref="IRng"/>) to lay coins on the window; <see cref="Score"/> is entirely deterministic —
/// given a coin grid and the current Big Money pot it returns the exact award — so a layout can be pinned in
/// a unit test and the credits asserted precisely. Everything is metered in credits; the caller converts to
/// cash with the denomination.
///
/// <para><b>Scoring.</b> Big Money coins first add their credits to the pot. Then, if any collect coin landed,
/// the window "collects": every cash coin on the window is banked (adjacency waived) <i>and</i> the whole
/// Big Money pot is paid out and reset to its seed. Otherwise it is Cash-On-Reels: within each row, a
/// horizontal run of two or more adjacent cash coins pays the sum of their credits; a lone cash coin pays
/// nothing. Collect and Big Money coins never form or extend a cash run.</para>
/// </summary>
public static class CashLinkFeature
{
    /// <summary>Roll a Coin Link event for one spin: lay coins on the window at random, then score them
    /// against the current Big Money pot. <paramref name="bigMoneyPotCredits"/> is the caller-owned pot
    /// (in credits) going in.</summary>
    public static CashLinkResult Roll(SlotMachine machine, IRng rng, decimal bigMoneyPotCredits)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(rng);
        var config = machine.CashLink
            ?? throw new InvalidOperationException($"{machine.Name} has no Coin Link feature configured.");

        var grid = new CashCoin?[machine.RowCount][];
        for (int row = 0; row < machine.RowCount; row++)
        {
            grid[row] = new CashCoin?[machine.ReelCount];
            for (int reel = 0; reel < machine.ReelCount; reel++)
                grid[row][reel] = rng.NextDouble() < config.CoinChance ? MakeCoin(config, rng) : null;
        }

        return Score(grid, bigMoneyPotCredits, config);
    }

    /// <summary>Score a fixed coin grid with no randomness — the deterministic core the tests pin.</summary>
    public static CashLinkResult Score(CashCoin?[][] grid, decimal bigMoneyPotCredits, CashLinkConfig config)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(config);

        // Big Money coins fund the pot first, so a collect on the same spin banks the boosted pot.
        decimal pot = bigMoneyPotCredits;
        foreach (var row in grid)
            foreach (var coin in row)
                if (coin is { Kind: CoinKind.BigMoney }) pot += coin.Credits;

        bool collected = grid.Any(row => row.Any(c => c is { Kind: CoinKind.Collect }));

        decimal cashOnReels;
        decimal bigMoneyPaid;
        decimal potAfter;

        if (collected)
        {
            // Collect banks every cash coin on the window (adjacency waived) plus the whole pot; pot resets.
            cashOnReels = grid.Sum(row => row.Where(c => c is { Kind: CoinKind.Cash }).Sum(c => c!.Credits));
            bigMoneyPaid = pot;
            potAfter = config.BigMoneySeedCredits;
        }
        else
        {
            cashOnReels = grid.Sum(RowAdjacencyPay);
            bigMoneyPaid = 0m;
            potAfter = pot; // carries forward (grown by any Big Money coins this spin)
        }

        return new CashLinkResult(grid, cashOnReels, bigMoneyPaid, bigMoneyPotCredits, potAfter, collected);
    }

    /// <summary>Cash-On-Reels for one row: sum every horizontal run of two-or-more adjacent cash coins.</summary>
    private static decimal RowAdjacencyPay(CashCoin?[] row)
    {
        decimal paid = 0m;
        int runLen = 0;
        decimal runSum = 0m;
        foreach (var coin in row)
        {
            if (coin is { Kind: CoinKind.Cash })
            {
                runLen++;
                runSum += coin.Credits;
            }
            else
            {
                if (runLen >= 2) paid += runSum;
                runLen = 0;
                runSum = 0m;
            }
        }
        if (runLen >= 2) paid += runSum;
        return paid;
    }

    private static CashCoin MakeCoin(CashLinkConfig config, IRng rng)
    {
        double flavour = rng.NextDouble();
        if (flavour < config.CollectChance)
            return new CashCoin(0m, CoinKind.Collect);

        var kind = flavour < config.CollectChance + config.BigMoneyChance ? CoinKind.BigMoney : CoinKind.Cash;
        return new CashCoin(PickCredits(config.ValueWeights, rng), kind);
    }

    private static int PickCredits(IReadOnlyList<(int Credits, double Weight)> weights, IRng rng)
    {
        double total = 0d;
        foreach (var w in weights) total += w.Weight;
        double roll = rng.NextDouble() * total;
        foreach (var (credits, weight) in weights)
        {
            roll -= weight;
            if (roll < 0) return credits;
        }
        return weights[^1].Credits;
    }
}
