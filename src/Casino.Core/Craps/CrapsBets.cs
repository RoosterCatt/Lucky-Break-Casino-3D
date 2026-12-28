namespace Casino.Core.Craps;

/// <summary>
/// Every wager type on a full craps layout. The line bets (pass / don't pass / come / don't come)
/// carry the come-out→point cycle; the odds bets ride behind them at true odds; the place, field,
/// proposition and hardway bets round out the felt. One-roll bets (field + the centre props) settle
/// on every throw; the rest are multi-roll.
/// </summary>
public enum CrapsBetType
{
    // Line bets (even money, come-out/point cycle)
    PassLine, DontPass, Come, DontCome,

    // True-odds bets that ride behind an established line/come point (no house edge)
    PassOdds, DontPassOdds, ComeOdds, DontComeOdds,

    // The field — a one-roll bet on 2,3,4,9,10,11,12
    Field,

    // Place bets on the box numbers (working while a point is on)
    Place4, Place5, Place6, Place8, Place9, Place10,

    // Centre proposition bets (one-roll)
    Any7, AnyCraps, Eleven, Three, Two, Twelve,

    // Hardways (multi-roll: the paired form before the easy form or a 7)
    Hard4, Hard6, Hard8, Hard10,
}

/// <summary>A "to-one" payout expressed as an exact ratio (profit = stake × <see cref="Num"/> ÷
/// <see cref="Den"/>). Kept rational because several craps payouts (3:2, 6:5, 7:6, 7:5, 9:5) don't
/// terminate cleanly in decimal, and a real table pays them to the cent — the ratio avoids drift.</summary>
public readonly record struct Payout(int Num, int Den)
{
    /// <summary>The profit on a winning stake (the "to one" part), floored to whole cents the way a
    /// casino pays a fractional odds bet (house-favourable rounding).</summary>
    public decimal Profit(decimal stake) => Math.Floor(stake * Num / Den * 100m) / 100m;

    /// <summary>Total returned on a win: the stake back plus the profit.</summary>
    public decimal Return(decimal stake) => stake + Profit(stake);

    public override string ToString() => $"{Num}:{Den}";
}

/// <summary>The fate of the come-out roll for a pass-line-style bet.</summary>
public enum ComeOutResult { NaturalWin, CrapsLose, CrapsPush, PointSet }

/// <summary>
/// Pure craps math: the come-out resolution, the point/number classifications, and every payout
/// table on the felt. No state — the <see cref="CrapsTable"/> drives the multi-roll cycle on top of
/// these. All payouts are the standard Las Vegas schedule (3-4-5× odds, triple-field-12), which gives
/// the game its textbook house edges — pinned by the fairness gates in the tests.
/// </summary>
public static class CrapsMath
{
    /// <summary>The six place / point box numbers.</summary>
    public static readonly IReadOnlyList<int> BoxNumbers = new[] { 4, 5, 6, 8, 9, 10 };

    /// <summary>A come-out roll (for the pass line and a freshly-made come bet): 7/11 is a natural win,
    /// 2/3/12 is craps (lose), anything else sets the point.</summary>
    public static ComeOutResult PassComeOut(int total) => total switch
    {
        7 or 11 => ComeOutResult.NaturalWin,
        2 or 3 or 12 => ComeOutResult.CrapsLose,
        _ => ComeOutResult.PointSet,
    };

    /// <summary>The don't side mirrors the pass side, but 12 is barred (a push, not a win) so the
    /// house keeps its edge: 2/3 win, 7/11 lose, 12 push, anything else sets the point.</summary>
    public static ComeOutResult DontPassComeOut(int total) => total switch
    {
        2 or 3 => ComeOutResult.NaturalWin,
        7 or 11 => ComeOutResult.CrapsLose,
        12 => ComeOutResult.CrapsPush,
        _ => ComeOutResult.PointSet,
    };

    /// <summary>Whether a total can be a point / box number (4,5,6,8,9,10).</summary>
    public static bool IsBoxNumber(int total) => total is 4 or 5 or 6 or 8 or 9 or 10;

    /// <summary>True odds behind a pass/come point: 2:1 on 4 &amp; 10, 3:2 on 5 &amp; 9, 6:5 on 6 &amp; 8 —
    /// a fair bet with zero house edge, the reason craps is beatable-feeling.</summary>
    public static Payout PassOddsPayout(int point) => point switch
    {
        4 or 10 => new Payout(2, 1),
        5 or 9 => new Payout(3, 2),
        6 or 8 => new Payout(6, 5),
        _ => throw new ArgumentOutOfRangeException(nameof(point), point, "Odds are only laid behind a box number."),
    };

    /// <summary>Lay-odds behind a don't point — the inverse of the pass odds (you lay more to win less,
    /// because the don't bettor is now the favourite): 1:2 against 4 &amp; 10, 2:3 against 5 &amp; 9,
    /// 5:6 against 6 &amp; 8. Also zero house edge.</summary>
    public static Payout DontOddsPayout(int point) => point switch
    {
        4 or 10 => new Payout(1, 2),
        5 or 9 => new Payout(2, 3),
        6 or 8 => new Payout(5, 6),
        _ => throw new ArgumentOutOfRangeException(nameof(point), point, "Lay odds are only laid against a box number."),
    };

    /// <summary>Place-bet payouts: 9:5 on 4 &amp; 10, 7:5 on 5 &amp; 9, 7:6 on 6 &amp; 8 — a little short of
    /// true odds, which is where the house edge on a place bet comes from.</summary>
    public static Payout PlacePayout(int number) => number switch
    {
        4 or 10 => new Payout(9, 5),
        5 or 9 => new Payout(7, 5),
        6 or 8 => new Payout(7, 6),
        _ => throw new ArgumentOutOfRangeException(nameof(number), number, "Place bets are only on box numbers."),
    };

    /// <summary>The field is a one-roll bet paying even money on 3,4,9,10,11, double on the 2 and triple
    /// on the 12 (the common triple-12 layout, ~2.78% edge); 5,6,7,8 lose. Returns the "to one" payout,
    /// or null when the total loses the field.</summary>
    public static Payout? FieldPayout(int total) => total switch
    {
        2 => new Payout(2, 1),
        12 => new Payout(3, 1),
        3 or 4 or 9 or 10 or 11 => new Payout(1, 1),
        _ => null, // 5,6,7,8 lose
    };

    /// <summary>Payout for a centre proposition bet on the given roll total, or null if it doesn't hit.
    /// One-roll bets, standard Vegas schedule.</summary>
    public static Payout? PropPayout(CrapsBetType bet, int total) => bet switch
    {
        CrapsBetType.Any7 => total == 7 ? new Payout(4, 1) : null,
        CrapsBetType.AnyCraps => total is 2 or 3 or 12 ? new Payout(7, 1) : null,
        CrapsBetType.Eleven => total == 11 ? new Payout(15, 1) : null,
        CrapsBetType.Three => total == 3 ? new Payout(15, 1) : null,
        CrapsBetType.Two => total == 2 ? new Payout(30, 1) : null,
        CrapsBetType.Twelve => total == 12 ? new Payout(30, 1) : null,
        _ => throw new ArgumentOutOfRangeException(nameof(bet), bet, "Not a one-roll proposition bet."),
    };

    /// <summary>Payout for a hardway bet: 7:1 on hard 4 &amp; 10, 9:1 on hard 6 &amp; 8.</summary>
    public static Payout HardwayPayout(int number) => number switch
    {
        4 or 10 => new Payout(7, 1),
        6 or 8 => new Payout(9, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(number), number, "Hardways are 4,6,8,10 only."),
    };

    /// <summary>The box number a place / hardway bet type refers to.</summary>
    public static int NumberFor(CrapsBetType bet) => bet switch
    {
        CrapsBetType.Place4 or CrapsBetType.Hard4 => 4,
        CrapsBetType.Place5 => 5,
        CrapsBetType.Place6 or CrapsBetType.Hard6 => 6,
        CrapsBetType.Place8 or CrapsBetType.Hard8 => 8,
        CrapsBetType.Place9 => 9,
        CrapsBetType.Place10 or CrapsBetType.Hard10 => 10,
        _ => throw new ArgumentOutOfRangeException(nameof(bet), bet, "Not a numbered bet."),
    };

    /// <summary>The place-bet type for a box number.</summary>
    public static CrapsBetType PlaceFor(int number) => number switch
    {
        4 => CrapsBetType.Place4,
        5 => CrapsBetType.Place5,
        6 => CrapsBetType.Place6,
        8 => CrapsBetType.Place8,
        9 => CrapsBetType.Place9,
        10 => CrapsBetType.Place10,
        _ => throw new ArgumentOutOfRangeException(nameof(number), number, "Not a box number."),
    };

    /// <summary>One-roll bets settle on every throw (field + the centre props); everything else is
    /// multi-roll.</summary>
    public static bool IsOneRoll(CrapsBetType bet) => bet is
        CrapsBetType.Field or CrapsBetType.Any7 or CrapsBetType.AnyCraps or
        CrapsBetType.Eleven or CrapsBetType.Three or CrapsBetType.Two or CrapsBetType.Twelve;

    /// <summary>The centre proposition bets (one-roll, high edge).</summary>
    public static bool IsProp(CrapsBetType bet) => bet is
        CrapsBetType.Any7 or CrapsBetType.AnyCraps or CrapsBetType.Eleven or
        CrapsBetType.Three or CrapsBetType.Two or CrapsBetType.Twelve;

    public static bool IsHardway(CrapsBetType bet) => bet is
        CrapsBetType.Hard4 or CrapsBetType.Hard6 or CrapsBetType.Hard8 or CrapsBetType.Hard10;

    public static bool IsPlace(CrapsBetType bet) => bet is
        CrapsBetType.Place4 or CrapsBetType.Place5 or CrapsBetType.Place6 or
        CrapsBetType.Place8 or CrapsBetType.Place9 or CrapsBetType.Place10;
}
