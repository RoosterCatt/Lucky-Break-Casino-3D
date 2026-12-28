namespace Casino.Core.Roulette;

public enum BetKind
{
    StraightUp, // single number
    Split,      // 2 adjacent numbers
    Street,     // 3 numbers in a row
    Corner,     // 4 numbers
    SixLine,    // 6 numbers
    Column,     // 12 numbers
    Dozen,      // 12 numbers
    FiveNumber, // 0-00-1-2-3 (American top line)
    Red, Black,
    Even, Odd,
    Low, High   // 1-18 / 19-36
}

/// <summary>
/// A single wager on the roulette layout. A bet is fully described by the set of
/// pockets it covers plus its stake; the payout is derived from that coverage so
/// the odds can never silently drift from the geometry of the bet.
/// </summary>
public sealed class RouletteBet
{
    public BetKind Kind { get; }
    public string Description { get; }
    public decimal Stake { get; }
    public IReadOnlyCollection<int> CoveredNumbers { get; }

    /// <summary>
    /// Payout expressed as "X to 1": a winning bet returns Stake + Stake*PayoutToOne.
    /// Every standard bet derives this from coverage (36/coverage - 1), so the odds can
    /// never drift from the geometry. The one exception is the American five-number
    /// (top-line) bet, which the house pays a flat 6:1 — worse than any coverage-derived
    /// value — via an explicit override.
    /// </summary>
    public int PayoutToOne { get; }

    private readonly HashSet<int> _covered;

    private RouletteBet(BetKind kind, string description, decimal stake, HashSet<int> covered,
        int? payoutToOneOverride = null)
    {
        if (stake <= 0) throw new ArgumentOutOfRangeException(nameof(stake), "Stake must be positive.");
        if (covered.Count is < 1 or > 36) throw new ArgumentException("A bet must cover 1..36 numbers.");

        Kind = kind;
        Description = description;
        Stake = stake;
        _covered = covered;
        CoveredNumbers = covered;
        // Coverage-derived payout (35,17,11,8,5,2,1) unless the caller overrides it
        // (only the five-number top-line bet does, at a flat 6:1).
        PayoutToOne = payoutToOneOverride ?? (36 / covered.Count - 1);
    }

    public bool Covers(int pocket) => _covered.Contains(pocket);

    // ---- Inside bets -------------------------------------------------------
    public static RouletteBet StraightUp(int n, decimal stake)
    {
        Require(RouletteWheel.IsValidPocket(n), "Straight-up number must be 0..36 or 00.");
        return new(BetKind.StraightUp, $"Straight {RouletteWheel.Display(n)}", stake, new HashSet<int> { n });
    }

    /// <summary>
    /// The American-only five-number (top-line) bet on 0-00-1-2-3. It covers five pockets
    /// but the house pays a flat 6:1 — the worst bet on the table (~7.89% edge) — so its
    /// payout is set explicitly rather than derived from coverage.
    /// </summary>
    public static RouletteBet FiveNumber(decimal stake)
        => new(BetKind.FiveNumber, "Five number 0-00-1-2-3", stake,
            new HashSet<int> { 0, RouletteWheel.DoubleZero, 1, 2, 3 }, payoutToOneOverride: 6);

    public static RouletteBet Split(int a, int b, decimal stake)
        => new(BetKind.Split, $"Split {a}/{b}", stake, new HashSet<int> { a, b });

    public static RouletteBet Street(int firstOfRow, decimal stake)
    {
        Require(firstOfRow is >= 1 and <= 34 && firstOfRow % 3 == 1, "Street must start a row (1,4,7,...,34).");
        return new(BetKind.Street, $"Street {firstOfRow}-{firstOfRow + 2}", stake,
            new HashSet<int> { firstOfRow, firstOfRow + 1, firstOfRow + 2 });
    }

    public static RouletteBet Corner(int topLeft, decimal stake)
        => new(BetKind.Corner, $"Corner {topLeft}", stake,
            new HashSet<int> { topLeft, topLeft + 1, topLeft + 3, topLeft + 4 });

    public static RouletteBet SixLine(int firstOfRow, decimal stake)
    {
        Require(firstOfRow is >= 1 and <= 31 && firstOfRow % 3 == 1, "Six-line must start a row (1,4,...,31).");
        var set = new HashSet<int>();
        for (int i = 0; i < 6; i++) set.Add(firstOfRow + i);
        return new(BetKind.SixLine, $"Six line {firstOfRow}-{firstOfRow + 5}", stake, set);
    }

    // ---- Outside bets ------------------------------------------------------
    public static RouletteBet Column(int column, decimal stake)
    {
        Require(column is >= 1 and <= 3, "Column must be 1..3.");
        var set = new HashSet<int>();
        for (int n = column; n <= 36; n += 3) set.Add(n);
        return new(BetKind.Column, $"Column {column}", stake, set);
    }

    public static RouletteBet Dozen(int dozen, decimal stake)
    {
        Require(dozen is >= 1 and <= 3, "Dozen must be 1..3.");
        int start = (dozen - 1) * 12 + 1;
        var set = new HashSet<int>();
        for (int n = start; n < start + 12; n++) set.Add(n);
        return new(BetKind.Dozen, $"Dozen {start}-{start + 11}", stake, set);
    }

    public static RouletteBet Red(decimal stake)
        => new(BetKind.Red, "Red", stake, Numbers(n => RouletteWheel.IsRed(n)));

    public static RouletteBet Black(decimal stake)
        => new(BetKind.Black, "Black", stake, Numbers(n => RouletteWheel.IsBlack(n)));

    public static RouletteBet Even(decimal stake)
        => new(BetKind.Even, "Even", stake, Numbers(n => n != 0 && n % 2 == 0));

    public static RouletteBet Odd(decimal stake)
        => new(BetKind.Odd, "Odd", stake, Numbers(n => n % 2 == 1));

    public static RouletteBet Low(decimal stake)
        => new(BetKind.Low, "1-18", stake, Numbers(n => n is >= 1 and <= 18));

    public static RouletteBet High(decimal stake)
        => new(BetKind.High, "19-36", stake, Numbers(n => n is >= 19 and <= 36));

    private static HashSet<int> Numbers(Func<int, bool> predicate)
    {
        var set = new HashSet<int>();
        for (int n = 1; n <= 36; n++) if (predicate(n)) set.Add(n);
        return set;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new ArgumentException(message);
    }
}
