namespace Casino.Core.Craps;

/// <summary>The fate of a single wager on one roll.</summary>
public enum WagerFate
{
    /// <summary>Rode through untouched (still working, or off on the come-out).</summary>
    Working,
    /// <summary>A come / don't-come bet travelled from the box to a point number (no money changes hands).</summary>
    Established,
    Won,
    Lost,
    /// <summary>Returned in full (the barred-12 don't push, or an odds portion that was off on the come-out).</summary>
    Push,
}

/// <summary>One wager on the felt. Flat line/come bets carry an <see cref="Odds"/> amount riding behind
/// them; come / don't-come bets carry the box <see cref="Number"/> they've travelled to (null while still
/// in the come box). Amounts are mutated only by the owning <see cref="CrapsTable"/>.</summary>
public sealed class CrapsWager
{
    internal CrapsWager(CrapsBetType type, decimal amount, int? number = null)
    {
        Type = type;
        Amount = amount;
        Number = number;
    }

    public CrapsBetType Type { get; }
    public decimal Amount { get; internal set; }
    public decimal Odds { get; internal set; }
    /// <summary>The box number a come / don't-come bet has moved to; the point a pass/don't-pass bet is
    /// riding; null for a bet with no attached number yet.</summary>
    public int? Number { get; internal set; }
}

/// <summary>How one wager settled on a roll: what it was, how much flat + odds it carried, its fate, and
/// how much came back to the player (stake + winnings on a win, the stake on a push, zero on a loss).</summary>
public sealed record WagerResult(CrapsBetType Type, int? Number, decimal Flat, decimal Odds, WagerFate Fate, decimal Returned)
{
    /// <summary>The money that actually resolved this roll (flat + odds) for bets that won/lost/pushed —
    /// what the wallet treats as this roll's stake. Zero for bets that merely rode or got established.</summary>
    public decimal Resolved => Fate is WagerFate.Won or WagerFate.Lost or WagerFate.Push ? Flat + Odds : 0m;
}

/// <summary>The full outcome of one roll: the dice, the point before/after, and every wager's fate.</summary>
public sealed record CrapsResolution(DiceRoll Roll, int? PointBefore, int? PointAfter, IReadOnlyList<WagerResult> Results)
{
    /// <summary>Total flat+odds that resolved this roll (the wallet's "staked" for the roll).</summary>
    public decimal TotalStaked => Results.Sum(r => r.Resolved);
    /// <summary>Total returned to the player this roll (stake back + winnings on winners, stakes on pushes).</summary>
    public decimal TotalReturned => Results.Sum(r => r.Returned);
    public decimal Net => TotalReturned - TotalStaked;
    public bool PointMade => PointBefore is not null && PointAfter is null && Roll.Total == PointBefore;
    public bool SevenOut => PointBefore is not null && PointAfter is null && Roll.Total == 7;
    public bool PointEstablished => PointBefore is null && PointAfter is not null;
}

/// <summary>
/// A stateful craps table for a single player against the house. It holds the point (null on the
/// come-out) and the set of working wagers, and advances one roll at a time via <see cref="Roll"/> —
/// resolving winners and losers, moving come bets to their box numbers, and toggling the come-out↔point
/// phase. It is deliberately RNG-free: the caller rolls the <see cref="DiceRoll"/> (from the injected
/// <see cref="IRng"/>) and feeds it in, so a test can drive an exact sequence and the fairness gates can
/// simulate millions of hands deterministically.
///
/// Rule set (standard Las Vegas): pass/come win the come-out on 7/11 and lose on 2/3/12; don't pass/don't
/// come mirror it with the 12 barred (push); the point pays even money and free odds pay true odds
/// (3-4-5×). Place bets and hardways are OFF on the come-out. Come odds are OFF on the come-out (returned if
/// the come flat resolves there), while don't-come lay odds are ALWAYS working — the standard asymmetric
/// default. Field, place, prop and hardway payouts follow <see cref="CrapsMath"/>.
/// </summary>
public sealed class CrapsTable
{
    private readonly List<CrapsWager> _wagers = new();

    /// <summary>The current point, or null on the come-out.</summary>
    public int? Point { get; private set; }

    /// <summary>Whether the table is on the come-out (no point established).</summary>
    public bool IsComeOut => Point is null;

    /// <summary>The live wagers on the felt (read-only view for the UI).</summary>
    public IReadOnlyList<CrapsWager> Wagers => _wagers;

    /// <summary>The 3-4-5× odds cap: 3× the flat on the 4/10, 4× on the 5/9, 5× on the 6/8 — the standard
    /// max free odds, chosen so the odds win the same top amount (6× the flat) on every point.</summary>
    public static decimal MaxOddsMultiple(int number) => number switch
    {
        4 or 10 => 3m,
        5 or 9 => 4m,
        6 or 8 => 5m,
        _ => 0m,
    };

    // ---- placing bets --------------------------------------------------------

    /// <summary>Whether a flat bet of this type may be placed right now. Pass/Don't Pass only on the
    /// come-out; Come/Don't Come only once a point is on; everything else any time.</summary>
    public bool CanPlace(CrapsBetType type) => type switch
    {
        CrapsBetType.PassLine or CrapsBetType.DontPass => IsComeOut,
        CrapsBetType.Come or CrapsBetType.DontCome => !IsComeOut,
        CrapsBetType.PassOdds or CrapsBetType.DontPassOdds or CrapsBetType.ComeOdds or CrapsBetType.DontComeOdds => false,
        _ => true,
    };

    /// <summary>Place (or add to) a flat bet. Come/Don't Come bets go into the box (no number yet); a new
    /// pass/don't-come of the same kind merges into the existing one.</summary>
    public CrapsWager PlaceBet(CrapsBetType type, decimal amount)
    {
        if (amount <= 0m) throw new ArgumentOutOfRangeException(nameof(amount));
        if (!CanPlace(type)) throw new InvalidOperationException($"Cannot place {type} right now.");

        // Merge into an existing flat bet of the same type that has no travelled number
        // (pass/don't-pass, or a come/don't-come still sitting in the box).
        var existing = _wagers.FirstOrDefault(w => w.Type == type && w.Number is null);
        if (existing is not null) { existing.Amount += amount; return existing; }

        var wager = new CrapsWager(type, amount);
        _wagers.Add(wager);
        return wager;
    }

    /// <summary>Lay free odds behind the pass line (the flat pass bet, once a point is on). Clamps to the
    /// 3-4-5× cap. No-op if there is no point or no pass bet.</summary>
    public void SetPassOdds(decimal amount) => SetLineOdds(CrapsBetType.PassLine, Point, amount);
    public void SetDontPassOdds(decimal amount) => SetLineOdds(CrapsBetType.DontPass, Point, amount);

    /// <summary>Lay odds behind an established come / don't-come point.</summary>
    public void SetComeOdds(int number, decimal amount) => SetTravelledOdds(CrapsBetType.Come, number, amount);
    public void SetDontComeOdds(int number, decimal amount) => SetTravelledOdds(CrapsBetType.DontCome, number, amount);

    private void SetLineOdds(CrapsBetType flat, int? point, decimal amount)
    {
        if (point is null || amount < 0m) return;
        var wager = _wagers.FirstOrDefault(w => w.Type == flat && w.Number is null);
        if (wager is null) return;
        wager.Odds = Math.Min(amount, wager.Amount * MaxOddsMultiple(point.Value));
    }

    private void SetTravelledOdds(CrapsBetType flat, int number, decimal amount)
    {
        if (amount < 0m) return;
        var wager = _wagers.FirstOrDefault(w => w.Type == flat && w.Number == number);
        if (wager is null) return;
        wager.Odds = Math.Min(amount, wager.Amount * MaxOddsMultiple(number));
    }

    /// <summary>
    /// Whether a wager may legally be taken down. Craps contract bets can't be pulled once they carry risk:
    /// the pass line once a point is on, and any come flat bet (in the box or travelled). Letting those come
    /// down would be an exploit — a point-phase pass/come bet is a mathematical underdog, so a player who
    /// could pull it would keep only the player-favourable come-out action and flip the house edge. The
    /// don't-side bets, place bets, odds, field and props are all freely removable (pulling a favourite or a
    /// fair odds bet gains nothing).
    /// </summary>
    public bool CanRemove(CrapsWager wager)
    {
        if (wager.Type == CrapsBetType.PassLine && !IsComeOut) return false;
        if (wager.Type == CrapsBetType.Come) return false;
        return true;
    }

    /// <summary>Whether any bet on the felt can currently be taken down (drives the CLEAR affordance).</summary>
    public bool HasRemovableBets => _wagers.Any(CanRemove);

    /// <summary>Take a bet (and its odds) down off the felt before it resolves. Refuses contract bets (see
    /// <see cref="CanRemove"/>). Returns the amount removed (for the UI to un-reserve), or 0 if it can't.</summary>
    public decimal RemoveBet(CrapsWager wager)
    {
        if (!_wagers.Contains(wager) || !CanRemove(wager)) return 0m;
        decimal freed = wager.Amount + wager.Odds;
        _wagers.Remove(wager);
        return freed;
    }

    /// <summary>Total flat + odds currently committed on the felt (for the UI's reserved-balance display).</summary>
    public decimal TotalOnFelt => _wagers.Sum(w => w.Amount + w.Odds);

    // ---- the roll ------------------------------------------------------------

    /// <summary>Advance one roll: resolve every wager against the dice and the current phase, move come
    /// bets to their box numbers, and flip the come-out↔point phase. Returns a full
    /// <see cref="CrapsResolution"/>; the table's state is updated in place.</summary>
    public CrapsResolution Roll(DiceRoll roll)
    {
        int t = roll.Total;
        int? pointBefore = Point;
        var results = new List<WagerResult>();
        var toRemove = new List<CrapsWager>();

        foreach (var w in _wagers)
        {
            var (fate, returned) = Resolve(w, roll, pointBefore);
            results.Add(new WagerResult(w.Type, w.Number, w.Amount, w.Odds, fate, returned));

            // A resolved bet leaves the felt — except place/hardway winners, which stay working, and
            // come/don't-come bets that merely got established or moved.
            if (fate is WagerFate.Won or WagerFate.Lost or WagerFate.Push)
            {
                bool staysUp = fate == WagerFate.Won && (CrapsMath.IsPlace(w.Type) || CrapsMath.IsHardway(w.Type));
                if (!staysUp) toRemove.Add(w);
            }
        }

        foreach (var w in toRemove) _wagers.Remove(w);

        // Phase transition, driven by the pass-line come-out / point cycle.
        if (pointBefore is null)
        {
            if (CrapsMath.IsBoxNumber(t)) Point = t;      // come-out set a point
        }
        else if (t == pointBefore || t == 7)
        {
            Point = null;                                  // point made, or seven-out
        }

        return new CrapsResolution(roll, pointBefore, Point, results);
    }

    /// <summary>Resolve one wager against a roll in the given phase, mutating it where it merely changes
    /// state (a come bet travelling, an odds push on the come-out). Returns its fate and the amount
    /// returned to the player.</summary>
    private (WagerFate Fate, decimal Returned) Resolve(CrapsWager w, DiceRoll roll, int? pointBefore)
    {
        int t = roll.Total;
        bool pointOn = pointBefore is not null;

        switch (w.Type)
        {
            case CrapsBetType.PassLine:
                if (!pointOn)
                    return CrapsMath.PassComeOut(t) switch
                    {
                        ComeOutResult.NaturalWin => (WagerFate.Won, w.Amount * 2m),          // even money, no odds yet
                        ComeOutResult.CrapsLose => (WagerFate.Lost, 0m),
                        _ => (WagerFate.Working, 0m),                                          // point set — rides on
                    };
                if (t == pointBefore) return (WagerFate.Won, w.Amount * 2m + OddsReturn(w, pointBefore!.Value, passSide: true));
                if (t == 7) return (WagerFate.Lost, 0m);
                return (WagerFate.Working, 0m);

            case CrapsBetType.DontPass:
                if (!pointOn)
                    return CrapsMath.DontPassComeOut(t) switch
                    {
                        ComeOutResult.NaturalWin => (WagerFate.Won, w.Amount * 2m),
                        ComeOutResult.CrapsLose => (WagerFate.Lost, 0m),
                        ComeOutResult.CrapsPush => (WagerFate.Push, w.Amount),                 // 12 barred
                        _ => (WagerFate.Working, 0m),
                    };
                if (t == 7) return (WagerFate.Won, w.Amount * 2m + OddsReturn(w, pointBefore!.Value, passSide: false));
                if (t == pointBefore) return (WagerFate.Lost, 0m);
                return (WagerFate.Working, 0m);

            case CrapsBetType.Come:
                if (w.Number is null) // still in the come box — its own come-out
                {
                    switch (CrapsMath.PassComeOut(t))
                    {
                        case ComeOutResult.NaturalWin: return (WagerFate.Won, w.Amount * 2m);
                        case ComeOutResult.CrapsLose: return (WagerFate.Lost, 0m);
                        default: w.Number = t; return (WagerFate.Established, 0m);            // travels to the box number
                    }
                }
                if (t == w.Number) return (WagerFate.Won, w.Amount * 2m + OddsReturn(w, w.Number.Value, passSide: true, working: pointOn));
                if (t == 7) return (WagerFate.Lost, ComeOutOddsPush(w, pointOn));              // 7 kills the come point; its odds are off on the come-out
                return (WagerFate.Working, 0m);

            case CrapsBetType.DontCome:
                if (w.Number is null)
                {
                    switch (CrapsMath.DontPassComeOut(t))
                    {
                        case ComeOutResult.NaturalWin: return (WagerFate.Won, w.Amount * 2m);
                        case ComeOutResult.CrapsLose: return (WagerFate.Lost, 0m);
                        case ComeOutResult.CrapsPush: return (WagerFate.Push, w.Amount);
                        default: w.Number = t; return (WagerFate.Established, 0m);
                    }
                }
                // Don't-come lay odds are ALWAYS working, including on the come-out (the Vegas default, the
                // mirror of come odds being off) — so they win with the 7 and lose with the number every roll.
                if (t == 7) return (WagerFate.Won, w.Amount * 2m + OddsReturn(w, w.Number.Value, passSide: false, working: true));
                if (t == w.Number) return (WagerFate.Lost, 0m);
                return (WagerFate.Working, 0m);

            case CrapsBetType.Field:
            {
                var pay = CrapsMath.FieldPayout(t);
                return pay is null ? (WagerFate.Lost, 0m) : (WagerFate.Won, pay.Value.Return(w.Amount));
            }

            case CrapsBetType.Any7:
            case CrapsBetType.AnyCraps:
            case CrapsBetType.Eleven:
            case CrapsBetType.Three:
            case CrapsBetType.Two:
            case CrapsBetType.Twelve:
            {
                var pay = CrapsMath.PropPayout(w.Type, t);
                return pay is null ? (WagerFate.Lost, 0m) : (WagerFate.Won, pay.Value.Return(w.Amount));
            }

            case CrapsBetType.Place4:
            case CrapsBetType.Place5:
            case CrapsBetType.Place6:
            case CrapsBetType.Place8:
            case CrapsBetType.Place9:
            case CrapsBetType.Place10:
            {
                if (!pointOn) return (WagerFate.Working, 0m);                                  // off on the come-out
                int num = CrapsMath.NumberFor(w.Type);
                if (t == num) return (WagerFate.Won, CrapsMath.PlacePayout(num).Return(w.Amount));
                if (t == 7) return (WagerFate.Lost, 0m);
                return (WagerFate.Working, 0m);
            }

            case CrapsBetType.Hard4:
            case CrapsBetType.Hard6:
            case CrapsBetType.Hard8:
            case CrapsBetType.Hard10:
            {
                if (!pointOn) return (WagerFate.Working, 0m);                                  // off on the come-out
                int num = CrapsMath.NumberFor(w.Type);
                if (t == num)
                    return roll.IsHard
                        ? (WagerFate.Won, CrapsMath.HardwayPayout(num).Return(w.Amount))
                        : (WagerFate.Lost, 0m);                                                // rolled easy — hardway dies
                if (t == 7) return (WagerFate.Lost, 0m);
                return (WagerFate.Working, 0m);
            }

            default:
                return (WagerFate.Working, 0m);
        }
    }

    /// <summary>The odds portion of a winning line/come bet: the stake back plus true-odds winnings. When
    /// <paramref name="working"/> is false (a come/don't-come point resolving on the come-out) the odds are
    /// off, so only the odds stake is returned (a push on the odds).</summary>
    private static decimal OddsReturn(CrapsWager w, int number, bool passSide, bool working = true)
    {
        if (w.Odds <= 0m) return 0m;
        if (!working) return w.Odds; // odds off on the come-out — returned, not won
        var pay = passSide ? CrapsMath.PassOddsPayout(number) : CrapsMath.DontOddsPayout(number);
        return pay.Return(w.Odds);
    }

    /// <summary>When a come/don't-come flat bet loses but its odds were off on the come-out, the odds stake
    /// comes back. Returns the odds stake to add to the (otherwise zero) return.</summary>
    private static decimal ComeOutOddsPush(CrapsWager w, bool pointOn) => (!pointOn && w.Odds > 0m) ? w.Odds : 0m;

    /// <summary>Take down every bet the player may legally pull, leaving contract bets (an established pass
    /// line, any come flat) working. Returns the total un-reserved.</summary>
    public decimal ClearBets()
    {
        decimal freed = _wagers.Where(CanRemove).Sum(w => w.Amount + w.Odds);
        _wagers.RemoveAll(CanRemove);
        return freed;
    }

    /// <summary>Reset to a fresh come-out with no bets — a brand-new shooter.</summary>
    public void Reset() { _wagers.Clear(); Point = null; }
}
