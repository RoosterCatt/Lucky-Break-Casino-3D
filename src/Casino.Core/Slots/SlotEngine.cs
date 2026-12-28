namespace Casino.Core.Slots;

/// <summary>One winning payline in a spin: which line, the symbol that carried it, how many
/// reels matched from the left, and what it paid.</summary>
public sealed record LineWin(int LineIndex, SlotSymbol Symbol, int Count, decimal Amount);

/// <summary>A scatter win (if any): how many scattered and what it paid on the total bet.</summary>
public sealed record ScatterWin(SlotSymbol Symbol, int Count, decimal Amount);

/// <summary>
/// The full outcome of one spin. <see cref="Grid"/> is [row][reel] of the visible window,
/// so the UI can paint exactly what the Core scored. Money is reported as staked/returned in
/// the same shape the roulette settlement uses, so the wallet's one-call
/// <c>ApplyRound(TotalBet, TotalReturned)</c> contract carries over unchanged.
/// </summary>
public sealed record SpinResult(
    int[] Stops,
    SlotSymbol[][] Grid,
    IReadOnlyList<LineWin> LineWins,
    ScatterWin? Scatter,
    decimal TotalBet,
    decimal TotalWin)
{
    /// <summary>What the wallet gets back: total winnings (the stake is not returned on a slot spin).</summary>
    public decimal TotalReturned => TotalWin;

    public decimal Net => TotalWin - TotalBet;
    public bool IsWin => TotalWin > 0m;
}

/// <summary>
/// The pure slot engine. <see cref="Spin"/> is the only method that touches randomness (via the
/// injected <see cref="IRng"/>); <see cref="Evaluate"/> is entirely deterministic — given the
/// reel stops it returns the exact payout — so a spin can be pinned to a fixed grid in a unit
/// test and the money math asserted precisely, mirroring <c>RouletteTable.Settle</c>.
/// </summary>
public static class SlotEngine
{
    /// <summary>Spin the machine at the chosen denomination and bet level.</summary>
    public static SpinResult Spin(SlotMachine machine, IRng rng, decimal denomination, int betLevel)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(rng);

        var stops = new int[machine.ReelCount];
        for (int r = 0; r < machine.ReelCount; r++)
            stops[r] = rng.Next(0, machine.Reels[r].Length);

        return Evaluate(machine, stops, denomination, betLevel);
    }

    /// <summary>
    /// Score a set of reel stops with no randomness. Builds the visible grid, pays every
    /// payline left-to-right (wilds substituting), then adds any scatter win.
    /// </summary>
    public static SpinResult Evaluate(SlotMachine machine, int[] stops, decimal denomination, int betLevel)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Length != machine.ReelCount)
            throw new ArgumentException("Stop count must match reel count.", nameof(stops));

        decimal lineBet = machine.LineBet(denomination, betLevel);
        // Total bet from the machine directly (denomination × level × bet units) so it stays exact — on a
        // bet-multiplier cabinet the per-line bet is fractional and lineBet × lineCount would only round back.
        decimal totalBet = machine.TotalBet(denomination, betLevel);

        // Visible window: [row][reel], reading consecutive strip positions from each stop.
        var grid = new SlotSymbol[machine.RowCount][];
        for (int row = 0; row < machine.RowCount; row++)
        {
            grid[row] = new SlotSymbol[machine.ReelCount];
            for (int reel = 0; reel < machine.ReelCount; reel++)
                grid[row][reel] = machine.Reels[reel].At(stops[reel] + row);
        }

        var lineWins = new List<LineWin>();
        decimal totalWin = 0m;

        for (int i = 0; i < machine.Paylines.Count; i++)
        {
            var win = ScoreLine(machine, grid, machine.Paylines[i], i, lineBet);
            if (win is not null)
            {
                lineWins.Add(win);
                totalWin += win.Amount;
            }
        }

        ScatterWin? scatter = ScoreScatter(machine, grid, totalBet);
        if (scatter is not null) totalWin += scatter.Amount;

        return new SpinResult(stops, grid, lineWins, scatter, totalBet, totalWin);
    }

    /// <summary>
    /// Score one payline. Reads the symbol on each reel along the line, then counts the
    /// consecutive run from the leftmost reel. A wild substitutes for the line's paying symbol
    /// (the first non-wild along the line); a line that is all wilds pays the wild's own combo.
    /// The scatter never forms a line win. Returns null if the run pays nothing.
    /// </summary>
    private static LineWin? ScoreLine(SlotMachine machine, SlotSymbol[][] grid, int[] line, int lineIndex, decimal lineBet)
    {
        SlotSymbol First(int reel) => grid[line[reel]][reel];

        // Determine the paying symbol: the first non-wild, non-scatter symbol along the line.
        // If reel 0 is a scatter, the line can't win. If every reel is wild, the wild pays itself.
        SlotSymbol lead = First(0);
        if (lead.IsScatter) return null;

        SlotSymbol? paySymbol = lead.IsWild ? null : lead;
        if (paySymbol is null)
        {
            for (int reel = 1; reel < machine.ReelCount; reel++)
            {
                var s = First(reel);
                if (s.IsScatter) break;
                if (!s.IsWild) { paySymbol = s; break; }
            }
            paySymbol ??= machine.Wild; // whole (scanned) line was wild → pay the wild itself
        }
        if (paySymbol is null) return null;

        // Count the consecutive matching run from the left: a reel matches if it is the paying
        // symbol or a wild. Scatters (and anything else) stop the run.
        int count = 0;
        for (int reel = 0; reel < machine.ReelCount; reel++)
        {
            var s = First(reel);
            if (s.Id == paySymbol.Id || (s.IsWild && !paySymbol.IsScatter)) count++;
            else break;
        }

        decimal mult = machine.Multiplier(paySymbol.Id, count);
        if (mult <= 0m) return null;
        return new LineWin(lineIndex, paySymbol, count, mult * lineBet);
    }

    /// <summary>Score the scatter: count it anywhere in the window; if it meets the machine's
    /// threshold, pay its multiplier on the total bet.</summary>
    private static ScatterWin? ScoreScatter(SlotMachine machine, SlotSymbol[][] grid, decimal totalBet)
    {
        var scatter = machine.Scatter;
        if (scatter is null) return null;

        int count = 0;
        foreach (var row in grid)
            foreach (var s in row)
                if (s.Id == scatter.Id) count++;

        if (count < machine.MinScatterToPay) return null;

        // "N or more" semantics: because a scatter can land several times per reel across the
        // visible rows, the actual count can exceed the highest listed threshold. Pay the largest
        // pay-table threshold that does not exceed the count (e.g. 7 scatters pays the "5" rule).
        int payCount = 0;
        foreach (var rule in machine.PayTable)
            if (rule.SymbolId == scatter.Id && rule.Count <= count && rule.Count > payCount)
                payCount = rule.Count;

        if (payCount < machine.MinScatterToPay) return null;
        decimal mult = machine.Multiplier(scatter.Id, payCount);
        if (mult <= 0m) return null;
        return new ScatterWin(scatter, count, mult * totalBet);
    }
}
