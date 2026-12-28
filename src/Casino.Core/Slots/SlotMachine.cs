namespace Casino.Core.Slots;

/// <summary>
/// One line of the pay table: landing <see cref="Count"/> of <see cref="SymbolId"/> pays
/// <see cref="Multiplier"/>. For a normal symbol the multiplier is applied to the <i>line</i>
/// bet (denomination × bet level); for the scatter it is applied to the <i>total</i> bet.
/// Counts that aren't listed pay nothing.
/// </summary>
public sealed record PayRule(string SymbolId, int Count, decimal Multiplier);

/// <summary>
/// A complete, self-contained slot machine: its reels, paylines, pay table, the symbol set
/// (so wild/scatter behaviour is discoverable), the denominations a player may select, and
/// theme/colour hints for the UI. This is pure data + betting math — no RNG, no UI — so the
/// whole thing is serializable and server-portable later, exactly like the roulette Core.
///
/// <para><b>Betting model.</b> Every payline is always active. The player picks a
/// <i>denomination</i> (credit value) and a <i>bet level</i> (1..<see cref="MaxBetLevel"/>). The spin's
/// total bet is denomination × level × <see cref="BetUnits"/>, where bet units is the credits staked per
/// level. Bet units defaults to the line count, so a standard machine wagers one credit per line and its
/// minimum bet is smallest-denomination × line count (at level 1). A <i>bet-multiplier</i> cabinet (Wheel
/// of Fortune) decouples the two — 30 lines but a fixed 20 bet units — so its minimum is independent of the
/// line count; the per-line bet is then the spin cost spread across the paylines (see <see cref="BetUnits"/>,
/// <see cref="LineBet"/>, <see cref="TotalBet"/>).</para>
/// </summary>
public sealed class SlotMachine
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Theme { get; init; }
    public required string Blurb { get; init; }

    /// <summary>The reels, left to right. <see cref="ReelCount"/> is their number.</summary>
    public required IReadOnlyList<Reel> Reels { get; init; }

    /// <summary>Number of symbol rows visible in the machine window (1 for a single-line
    /// classic; typically 3 for a video slot).</summary>
    public required int RowCount { get; init; }

    /// <summary>
    /// The paylines. Each is one row index (0..<see cref="RowCount"/>-1) per reel, describing
    /// the zig-zag the line traces across the window, read left to right.
    /// </summary>
    public required IReadOnlyList<int[]> Paylines { get; init; }

    public required IReadOnlyList<PayRule> PayTable { get; init; }

    /// <summary>Every distinct symbol the machine uses (deduped by id), for the UI legend and
    /// for validation that the pay table and reels reference only known symbols.</summary>
    public required IReadOnlyList<SlotSymbol> Symbols { get; init; }

    /// <summary>Selectable credit values, ascending. The first is the machine's base denom.</summary>
    public required IReadOnlyList<decimal> Denominations { get; init; }

    /// <summary>Highest credits-per-line the player may wager. Bet level runs 1..this.</summary>
    public int MaxBetLevel { get; init; } = 5;

    /// <summary>Credits staked per bet level — the "bet multiplier" spin cost, decoupled from the payline
    /// count. Classic and standard video machines wager one credit per line, so this defaults to
    /// <see cref="LineCount"/> and every bet number is exactly as before. The Golden Wheel cabinet
    /// decouples the two this way ("PLAYING 30 LINES WITH A BET MULTIPLIER OF N"):
    /// it evaluates 30 paylines but stakes a fixed 20 credits per level, so its $1 minimum (20 × 5¢) holds at
    /// 30 lines. A spin's total bet is denomination × bet level × bet units; the per-line stake is that spread
    /// across the paylines, so the base RTP stays line-count-neutral.</summary>
    private readonly int? _betUnits;
    public int BetUnits
    {
        get => _betUnits ?? LineCount;
        init => _betUnits = value <= 0 ? null : value;
    }

    /// <summary>Fewest scatters anywhere in the window that pays anything (usually 3).</summary>
    public int MinScatterToPay { get; init; } = 3;

    /// <summary>Optional named progressive tiers (e.g. mini / minor / major / grand for a Wheel of
    /// Fortune cabinet). When null, the machine carries a single anonymous progressive seeded from
    /// its economics — the default for every other machine. A jackpot win picks one tier by weight.</summary>
    public IReadOnlyList<JackpotTier>? JackpotTiers { get; init; }

    /// <summary>Optional Coin Link / Cash-On-Reels feature tuning (Golden Wheel only). Null on every
    /// other machine, which never runs the feature. See <see cref="CashLinkFeature"/>.</summary>
    public CashLinkConfig? CashLink { get; init; }

    /// <summary>Optional Bonus wheel tuning (Golden Wheel only). Null on every other machine. When
    /// present, Golden Wheel's jackpots are won through this wheel (money + Coin Link + jackpot tiers) rather than
    /// a hidden per-spin roll. See <see cref="BonusWheelFeature"/>.</summary>
    public BonusWheelConfig? BonusWheel { get; init; }

    /// <summary>Optional Free Games tuning (Golden Wheel only). Null on every other machine, which never
    /// runs the feature. A flat per-spin trigger seeds a Big Money pot and plays a set of free spins that grow
    /// it, paying the whole pot at the end. See <see cref="FreeGamesFeature"/>.</summary>
    public FreeGamesConfig? FreeGames { get; init; }

    // ---- Theme hints for the UI (never read by Core logic) ----
    public string AccentHex { get; init; } = "#D9B24B";
    public string CabinetHex { get; init; } = "#12261C";
    public string ReelHex { get; init; } = "#F3ECD6";

    public int ReelCount => Reels.Count;
    public int LineCount => Paylines.Count;

    /// <summary>The line bet for a chosen denomination and level: what one payline stakes — the spin's total
    /// bet spread across the paylines. Equals denomination × level when a machine wagers one credit per line
    /// (<see cref="BetUnits"/> == <see cref="LineCount"/>, exact, no rounding); on a bet-multiplier cabinet it
    /// is the fractional per-line share of the fixed spin cost.</summary>
    public decimal LineBet(decimal denomination, int betLevel)
    {
        RequireDenomination(denomination);
        if (betLevel < 1 || betLevel > MaxBetLevel)
            throw new ArgumentOutOfRangeException(nameof(betLevel), betLevel, $"Bet level must be 1..{MaxBetLevel}.");
        if (BetUnits == LineCount) return denomination * betLevel; // one credit per line — exact
        return denomination * betLevel * BetUnits / LineCount;      // bet-multiplier cabinet (fractional share)
    }

    /// <summary>Total staked for a denomination and level: denomination × bet level × bet units. On a
    /// one-credit-per-line machine that equals the line bet × the payline count; on a bet-multiplier cabinet
    /// the bet units (not the line count) fix the cost, so the minimum bet is independent of the line count.</summary>
    public decimal TotalBet(decimal denomination, int betLevel)
    {
        RequireDenomination(denomination);
        if (betLevel < 1 || betLevel > MaxBetLevel)
            throw new ArgumentOutOfRangeException(nameof(betLevel), betLevel, $"Bet level must be 1..{MaxBetLevel}.");
        return denomination * betLevel * BetUnits;
    }

    /// <summary>The cheapest possible spin: smallest denomination, bet level 1, all bet units.</summary>
    public decimal MinBet => Denominations.Min() * BetUnits;

    /// <summary>The dearest possible spin: largest denomination, top bet level, all bet units.</summary>
    public decimal MaxBet => Denominations.Max() * MaxBetLevel * BetUnits;

    internal void RequireDenomination(decimal denomination)
    {
        if (!Denominations.Contains(denomination))
            throw new ArgumentException($"Denomination {denomination} is not offered by {Name}.", nameof(denomination));
    }

    /// <summary>Look up a pay-table multiplier, or 0 if that (symbol, count) doesn't pay.</summary>
    public decimal Multiplier(string symbolId, int count)
    {
        decimal best = 0m;
        foreach (var rule in PayTable)
            if (rule.SymbolId == symbolId && rule.Count == count && rule.Multiplier > best)
                best = rule.Multiplier;
        return best;
    }

    public SlotSymbol? Wild => Symbols.FirstOrDefault(s => s.IsWild);
    public SlotSymbol? Scatter => Symbols.FirstOrDefault(s => s.IsScatter);

    /// <summary>
    /// Validate internal consistency: non-empty reels, well-formed paylines, and a pay table /
    /// reels that reference only declared symbols. Thrown eagerly by the catalog so a
    /// mis-defined machine fails loudly at startup rather than paying wrong later.
    /// </summary>
    public void Validate()
    {
        if (ReelCount < 3) throw new InvalidOperationException($"{Name}: needs at least 3 reels.");
        if (RowCount < 1) throw new InvalidOperationException($"{Name}: needs at least 1 visible row.");
        if (LineCount < 1) throw new InvalidOperationException($"{Name}: needs at least 1 payline.");
        if (BetUnits < 1) throw new InvalidOperationException($"{Name}: bet units must be at least 1.");
        if (Denominations.Count == 0) throw new InvalidOperationException($"{Name}: needs denominations.");

        var ids = Symbols.Select(s => s.Id).ToHashSet();
        if (ids.Count != Symbols.Count) throw new InvalidOperationException($"{Name}: duplicate symbol ids.");
        if (Symbols.Count(s => s.IsWild) > 1) throw new InvalidOperationException($"{Name}: more than one wild.");
        if (Symbols.Count(s => s.IsScatter) > 1) throw new InvalidOperationException($"{Name}: more than one scatter.");

        foreach (var line in Paylines)
        {
            if (line.Length != ReelCount)
                throw new InvalidOperationException($"{Name}: a payline has {line.Length} stops but there are {ReelCount} reels.");
            foreach (int row in line)
                if (row < 0 || row >= RowCount)
                    throw new InvalidOperationException($"{Name}: payline row {row} is outside 0..{RowCount - 1}.");
        }

        foreach (var reel in Reels)
            foreach (var s in reel.Strip)
                if (!ids.Contains(s.Id))
                    throw new InvalidOperationException($"{Name}: reel uses undeclared symbol '{s.Id}'.");

        foreach (var rule in PayTable)
        {
            if (!ids.Contains(rule.SymbolId))
                throw new InvalidOperationException($"{Name}: pay table references undeclared symbol '{rule.SymbolId}'.");
            if (rule.Count < 1 || rule.Count > ReelCount)
                throw new InvalidOperationException($"{Name}: pay rule count {rule.Count} is outside 1..{ReelCount}.");
            if (rule.Multiplier <= 0m)
                throw new InvalidOperationException($"{Name}: pay rule multiplier must be positive.");
        }

        if (Denominations.Any(d => d <= 0m))
            throw new InvalidOperationException($"{Name}: denominations must be positive.");
        for (int i = 1; i < Denominations.Count; i++)
            if (Denominations[i] <= Denominations[i - 1])
                throw new InvalidOperationException($"{Name}: denominations must be strictly ascending.");

        CashLink?.Validate(Name);
        BonusWheel?.Validate(Name);
        FreeGames?.Validate(Name);
    }
}
