namespace Casino.Core.Slots;

/// <summary>
/// Per-machine tuning for the Golden Wheel <b>Free Games</b> feature (Golden Wheel only; null on every other
/// machine, which never runs it). Pure data — no RNG, no UI — so it travels with the machine definition and
/// stays serializable like the rest of Core. Everything is in <b>credits</b>, so the feature is
/// denomination-agnostic and a $1 cabinet pays proportionally more cash than a penny one.
///
/// <para>Like the Bonus wheel, Free Games is <b>triggered per spin with a flat chance</b>
/// (<see cref="TriggerChancePerSpin"/>), independent of the bet — narrated on the real cabinet as three
/// "Free Games" symbols landing, but modelled as a layered trigger roll so the base reels and their RTP are
/// never touched (exactly the approach the Bonus-wheel trigger takes). When it fires the player picks one of
/// <see cref="StartingValueOptions"/> (uniformly) to <b>seed the Big Money pot</b>, then plays
/// <see cref="SpinCount"/> free spins. Each free spin lands a coin on a window cell with probability
/// <see cref="CoinChance"/> whose credit value is drawn from <see cref="CoinValueWeights"/>; <i>every</i>
/// coin feeds the growing pot (no adjacency, no collect — the pot only climbs). The whole pot is paid out
/// at the end of the free spins.</para>
///
/// <para>The feature's expected return is a <i>bonus</i> on top of the base game and the per-spin Coin Link
/// / Bonus-wheel features, deliberately excluded from the base-RTP band — it has its own measured EV test
/// (<c>FreeGamesTests</c>). Because the trigger is flat per spin and the award is in fixed credits, the
/// feature return as a fraction of turnover is denomination-agnostic; it is measured and banded at bet
/// level 1 exactly like the Coin Link feature (coins land per window cell, not per line).</para>
/// </summary>
public sealed record FreeGamesConfig(
    double TriggerChancePerSpin,
    int SpinCount,
    IReadOnlyList<decimal> StartingValueOptions,
    double CoinChance,
    IReadOnlyList<(int Credits, double Weight)> CoinValueWeights)
{
    /// <summary>Validate the config is internally sane; thrown by <see cref="SlotMachine.Validate"/>.</summary>
    public void Validate(string machineName)
    {
        if (TriggerChancePerSpin < 0) throw new InvalidOperationException($"{machineName}: Free Games trigger chance must be non-negative.");
        if (SpinCount < 1) throw new InvalidOperationException($"{machineName}: Free Games needs at least one spin.");
        if (CoinChance is < 0 or > 1) throw new InvalidOperationException($"{machineName}: Free Games CoinChance must be 0..1.");
        if (StartingValueOptions.Count == 0) throw new InvalidOperationException($"{machineName}: Free Games needs starting-value options.");
        foreach (var v in StartingValueOptions)
            if (v <= 0m) throw new InvalidOperationException($"{machineName}: Free Games starting value must be positive.");
        if (CoinValueWeights.Count == 0) throw new InvalidOperationException($"{machineName}: Free Games needs coin value weights.");
        foreach (var (credits, weight) in CoinValueWeights)
        {
            if (credits <= 0) throw new InvalidOperationException($"{machineName}: Free Games coin credit value must be positive.");
            if (weight <= 0) throw new InvalidOperationException($"{machineName}: Free Games coin value weight must be positive.");
        }
    }
}

/// <summary>
/// The outcome of one free spin, metered in <b>credits</b>. <see cref="Coins"/> is [row][reel] of the window
/// (null where no coin landed, else the coin's credit value), so the UI can paint the coins exactly where
/// Core laid them. <see cref="Added"/> is the credits this spin fed into the pot (the sum of every coin);
/// <see cref="PotAfter"/> is the Big Money pot after this spin.
/// </summary>
public sealed record FreeSpinResult(decimal?[][] Coins, decimal Added, decimal PotAfter)
{
    /// <summary>How many coins landed on the window this spin.</summary>
    public int CoinCount => Coins.Sum(row => row.Count(c => c is not null));
}

/// <summary>
/// The full outcome of one Free Games feature, metered in <b>credits</b>. <see cref="StartingValue"/> is the
/// pot seed the player picked (its index in the config's options is <see cref="StartingValueIndex"/>, for the
/// UI to light the chosen card); <see cref="Spins"/> are the per-free-spin results in order; the whole pot
/// is paid out at the end, so <see cref="TotalAward"/> is the final pot (seed + every coin across the spins).
/// Multiply <see cref="TotalAward"/> by the spin's denomination to get cash.
/// </summary>
public sealed record FreeGamesResult(
    decimal StartingValue,
    int StartingValueIndex,
    IReadOnlyList<FreeSpinResult> Spins,
    decimal TotalAward)
{
    /// <summary>The final Big Money pot paid out — identical to <see cref="TotalAward"/> (the whole pot pays).</summary>
    public decimal FinalPot => TotalAward;

    public int SpinCount => Spins.Count;

    public bool IsWin => TotalAward > 0m;
}

/// <summary>
/// The pure Free Games engine (Golden Wheel only). Mirrors the split used by <see cref="SlotEngine"/>,
/// <see cref="CashLinkFeature"/> and <see cref="BonusWheelFeature"/>: <see cref="Triggers"/>,
/// <see cref="RollSpin"/> and <see cref="Play"/> are the only methods that touch randomness (via the injected
/// <see cref="IRng"/>); <see cref="ScoreSpin"/> is entirely deterministic — given a coin grid it returns the
/// credits fed to the pot — so a spin can be pinned in a unit test and the credits asserted precisely.
/// Everything is metered in credits; the caller converts to cash with the denomination.
/// </summary>
public static class FreeGamesFeature
{
    /// <summary>Does this spin trigger Free Games? A flat per-spin chance, independent of the bet — narrated
    /// as the Free Games symbols landing but rolled independently so the base reels and their RTP are never
    /// touched (as the Bonus-wheel trigger does). Chance is capped at 1.</summary>
    public static bool Triggers(SlotMachine machine, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(rng);
        var config = machine.FreeGames
            ?? throw new InvalidOperationException($"{machine.Name} has no Free Games feature configured.");
        double chance = Math.Min(1.0, config.TriggerChancePerSpin);
        return rng.NextDouble() < chance;
    }

    /// <summary>Pick which starting value seeds the Big Money pot — a uniform choice among the config's
    /// options, returned as an index so the UI can light the chosen card. Uses <see cref="IRng.NextDouble"/>
    /// so it is scriptable in tests.</summary>
    public static int PickStartingIndex(FreeGamesConfig config, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(rng);
        int n = config.StartingValueOptions.Count;
        int i = (int)(rng.NextDouble() * n);
        return i >= n ? n - 1 : i; // clamp the (measure-zero) NextDouble()==1.0 case
    }

    /// <summary>Score a fixed coin grid with no randomness — the deterministic core the tests pin. Every coin
    /// feeds the pot, so the credits added this spin are simply the sum of every coin's value.</summary>
    public static decimal ScoreSpin(decimal?[][] coins)
    {
        ArgumentNullException.ThrowIfNull(coins);
        decimal sum = 0m;
        foreach (var row in coins)
            foreach (var coin in row)
                if (coin is { } c) sum += c;
        return sum;
    }

    /// <summary>Roll one free spin: lay coins on the window at random (each cell a coin with probability
    /// <see cref="FreeGamesConfig.CoinChance"/>, its value drawn from the weights), then score them against
    /// the current pot. <paramref name="potBefore"/> is the Big Money pot (in credits) going in.</summary>
    public static FreeSpinResult RollSpin(SlotMachine machine, IRng rng, decimal potBefore)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(rng);
        var config = machine.FreeGames
            ?? throw new InvalidOperationException($"{machine.Name} has no Free Games feature configured.");

        var coins = new decimal?[machine.RowCount][];
        for (int row = 0; row < machine.RowCount; row++)
        {
            coins[row] = new decimal?[machine.ReelCount];
            for (int reel = 0; reel < machine.ReelCount; reel++)
                coins[row][reel] = rng.NextDouble() < config.CoinChance
                    ? PickCredits(config.CoinValueWeights, rng)
                    : null;
        }

        decimal added = ScoreSpin(coins);
        return new FreeSpinResult(coins, added, potBefore + added);
    }

    /// <summary>Play a whole Free Games feature: pick a starting value to seed the pot, run
    /// <see cref="FreeGamesConfig.SpinCount"/> free spins (each feeding the growing pot), and pay out the
    /// whole pot at the end. The award is a bonus layered on the base game (excluded from the base-RTP band,
    /// with its own measured EV test).</summary>
    public static FreeGamesResult Play(SlotMachine machine, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(rng);
        var config = machine.FreeGames
            ?? throw new InvalidOperationException($"{machine.Name} has no Free Games feature configured.");

        int index = PickStartingIndex(config, rng);
        decimal seed = config.StartingValueOptions[index];

        decimal pot = seed;
        var spins = new FreeSpinResult[config.SpinCount];
        for (int i = 0; i < config.SpinCount; i++)
        {
            spins[i] = RollSpin(machine, rng, pot);
            pot = spins[i].PotAfter;
        }

        return new FreeGamesResult(seed, index, spins, pot);
    }

    /// <summary>Weighted pick of a coin's credit value — the same shape <see cref="CashLinkFeature"/> uses.</summary>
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
