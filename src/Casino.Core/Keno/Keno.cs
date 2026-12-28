namespace Casino.Core.Keno;

/// <summary>The result of one keno draw: the 20 numbers the house drew, in the order they came out
/// (so the UI can light the board one ball at a time). Every number is in 1..80 and distinct.</summary>
public readonly record struct KenoDraw(IReadOnlyList<int> Numbers);

/// <summary>One paying row of a spot's pay table: catch this many of your picks, win this many "for 1".</summary>
public readonly record struct KenoPayRow(int Catches, int PayForOne);

/// <summary>
/// A classic 80-number keno game with no player decisions beyond which spots to mark. The player picks
/// 1–10 spots on an 80-number board, the house draws 20, and the bet pays by how many of the picks were
/// among the 20 drawn ("catches") according to the spot's pay table.
///
/// Payouts are "for 1": the listed number is the total returned per unit staked (a pay of 3 returns $3
/// on a $1 ticket; a catch count below the pay table's threshold returns nothing). The pay tables are
/// tuned to a real-casino signature — a steep, consistent house edge of roughly 25–29% across every
/// spot count — with a headline 100,000-for-1 top prize on a caught 10-spot (about 1 in 8.9 million).
///
/// Pure logic: a draw is an unbiased partial Fisher–Yates shuffle of 1..80 via the injected
/// <see cref="IRng"/>, so every 20-number combination is equally likely; the pay tables are static data.
/// </summary>
public static class Keno
{
    /// <summary>Numbers on the board: 1..80.</summary>
    public const int BoardSize = 80;

    /// <summary>How many numbers the house draws each game.</summary>
    public const int DrawCount = 20;

    /// <summary>The fewest / most spots a player may mark.</summary>
    public const int MinSpots = 1;
    public const int MaxSpots = 10;

    /// <summary>
    /// Pay tables by spot count: for a ticket of N spots, how many "for 1" a given catch count pays.
    /// A catch count absent from a row pays nothing. Tuned so every spot count carries a ~25–29% house
    /// edge (see <c>KenoTests</c>, which measures each row's return against its exact hypergeometric
    /// probability and guards that a wrong payout would break the band).
    /// </summary>
    private static readonly IReadOnlyDictionary<int, IReadOnlyDictionary<int, int>> PayTable =
        new Dictionary<int, IReadOnlyDictionary<int, int>>
        {
            [1]  = new Dictionary<int, int> { [1] = 3 },
            [2]  = new Dictionary<int, int> { [2] = 12 },
            [3]  = new Dictionary<int, int> { [2] = 1, [3] = 43 },
            [4]  = new Dictionary<int, int> { [2] = 1, [3] = 4, [4] = 115 },
            [5]  = new Dictionary<int, int> { [3] = 2, [4] = 18, [5] = 550 },
            [6]  = new Dictionary<int, int> { [3] = 1, [4] = 7, [5] = 55, [6] = 1600 },
            [7]  = new Dictionary<int, int> { [4] = 2, [5] = 25, [6] = 300, [7] = 7000 },
            [8]  = new Dictionary<int, int> { [5] = 11, [6] = 90, [7] = 1300, [8] = 22000 },
            [9]  = new Dictionary<int, int> { [5] = 5, [6] = 42, [7] = 330, [8] = 3300, [9] = 30000 },
            [10] = new Dictionary<int, int> { [5] = 2, [6] = 22, [7] = 120, [8] = 1000, [9] = 8000, [10] = 100000 },
        };

    /// <summary>The valid spot counts a player may bet, 1..10.</summary>
    public static IEnumerable<int> SpotCounts => Enumerable.Range(MinSpots, MaxSpots - MinSpots + 1);

    /// <summary>The "for 1" payout for catching <paramref name="catches"/> of a <paramref name="spotCount"/>-spot
    /// ticket. Zero for a catch count that doesn't pay (or an out-of-range spot count).</summary>
    public static int PayFor(int spotCount, int catches) =>
        PayTable.TryGetValue(spotCount, out var row) && row.TryGetValue(catches, out int pay) ? pay : 0;

    /// <summary>The paying rows of a spot's pay table, ascending by catch count (empty for an invalid
    /// spot count). Drives the on-screen pay table and the RTP tests.</summary>
    public static IReadOnlyList<KenoPayRow> PayRows(int spotCount) =>
        PayTable.TryGetValue(spotCount, out var row)
            ? row.OrderBy(kv => kv.Key).Select(kv => new KenoPayRow(kv.Key, kv.Value)).ToArray()
            : Array.Empty<KenoPayRow>();

    /// <summary>The fewest catches that wins anything on a <paramref name="spotCount"/>-spot ticket
    /// (0 for an invalid spot count) — the "catch N to win" the UI shows.</summary>
    public static int HitThreshold(int spotCount) =>
        PayTable.TryGetValue(spotCount, out var row) ? row.Keys.Min() : 0;

    /// <summary>
    /// Draw 20 distinct numbers from 1..80, unbiased, in the order drawn. A partial Fisher–Yates
    /// shuffle: each of the 20 picks is chosen uniformly from the numbers not yet drawn, so every
    /// 20-number combination — and every draw order — is equally likely.
    /// </summary>
    public static KenoDraw Draw(IRng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var pool = new int[BoardSize];
        for (int i = 0; i < BoardSize; i++) pool[i] = i + 1;

        var drawn = new int[DrawCount];
        for (int i = 0; i < DrawCount; i++)
        {
            int j = rng.Next(i, BoardSize);      // uniform over the still-undrawn slots
            (pool[i], pool[j]) = (pool[j], pool[i]);
            drawn[i] = pool[i];
        }
        return new KenoDraw(drawn);
    }

    /// <summary>How many of <paramref name="picks"/> appear among the <paramref name="drawn"/> numbers.</summary>
    public static int Catches(IEnumerable<int> picks, IReadOnlyCollection<int> drawn)
    {
        ArgumentNullException.ThrowIfNull(picks);
        ArgumentNullException.ThrowIfNull(drawn);
        var set = drawn as HashSet<int> ?? new HashSet<int>(drawn);
        return picks.Count(set.Contains);
    }

    /// <summary>
    /// How much a settled ticket returns to the player: the stake times the "for 1" payout for the number
    /// of catches (zero when the catch count doesn't pay). "For 1" means the payout already includes the
    /// stake — a losing ticket returns nothing, since the stake was spent buying the ticket.
    /// </summary>
    public static decimal Returned(IEnumerable<int> picks, IReadOnlyCollection<int> drawn, decimal stake)
    {
        if (stake < 0m) throw new ArgumentOutOfRangeException(nameof(stake));
        int spotCount = picks.Count();
        return stake * PayFor(spotCount, Catches(picks, drawn));
    }
}
