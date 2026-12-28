namespace Casino.Core.Scoundrel;

/// <summary>The side bets that ride alongside the main ante, all locked at run start.</summary>
public enum ScoundrelSideBet
{
    /// <summary>Clear the entire dungeon (survive to the end). A lottery-grade long shot.</summary>
    Delve,
    /// <summary>The score meter reaches at least a chosen mark. The mark is carried on the wager.</summary>
    ReachMark,
    /// <summary>Slay a run of consecutive monster values on a single weapon (poker on the kill stack).</summary>
    WeaponStraight,
}

/// <summary>The classification of the best straight slain on any one weapon during a run.</summary>
public readonly record struct StraightResult(int Length, bool IsFace)
{
    public bool Qualifies => Length >= 5;
    public static readonly StraightResult None = new(0, false);
}

/// <summary>
/// Pure payout math for the Scoundrel table. The centrepiece is the ante curve <see cref="AnteMultiplier"/>:
/// a run pays its flat ante times a multiplier read off where the score meter stops. Scoundrel is a skill
/// game with a very wide skill gap (proven by simulation — average play lands deep in the red, expert play
/// far shallower), so this is a <b>skill-cashout</b>, not a fixed-edge casino bet: the curve is
/// house-favourable for typical play (a typical player keeps ~0.69× long-run) while genuinely skilled play
/// profits, and a full clear pays a ~30:1 jackpot that almost never lands.
///
/// The curve (the calibrated "S3" shape) is piecewise-linear in the score→return-multiplier plane, floored
/// at 0 (you can lose at most your ante) and anchored: bust below −140, ante back (push) at −105, and rising
/// to the clear jackpot at +20. Side-bet odds are deliberate long shots and are flagged for a later
/// calibration pass (their exact rarity depends on how hard players chase them).
/// </summary>
public static class ScoundrelPayout
{
    // Score → total-return-multiple knots (return per 1 unit of ante). Interpolated linearly, floored at 0.
    // Anchors: bust (0×) at/below −140; push (1×) at −105; jackpot (31×) at a full clear (+20).
    private static readonly (int Score, decimal Mult)[] Curve =
    {
        (-208, 0m), (-165, 0m), (-140, 0.30m), (-105, 1.00m), (-70, 1.60m),
        (-35, 2.60m), (-12, 5.00m), (0, 8.00m), (10, 17.00m), (20, 31.00m),
    };

    /// <summary>The return multiple (stake + winnings, per unit ante) for a final meter score. 0 means the
    /// ante is lost; 1 is a push; above 1 is profit. Clamped to the curve's ends (scores past +20 — only
    /// reachable via the last-card-potion special — keep the jackpot multiple).</summary>
    public static decimal AnteMultiplier(int score)
    {
        if (score <= Curve[0].Score) return Curve[0].Mult;
        if (score >= Curve[^1].Score) return Curve[^1].Mult;
        for (int i = 0; i < Curve.Length - 1; i++)
        {
            var (s0, m0) = Curve[i];
            var (s1, m1) = Curve[i + 1];
            if (score >= s0 && score <= s1)
            {
                decimal f = (decimal)(score - s0) / (s1 - s0);
                return m0 + f * (m1 - m0);
            }
        }
        return 0m;
    }

    /// <summary>What the ante returns for a final score (stake + winnings), floored to whole cents the
    /// house-favourable way.</summary>
    public static decimal AnteReturn(decimal ante, int score)
        => Math.Floor(ante * AnteMultiplier(score) * 100m) / 100m;

    // ---- side bets -----------------------------------------------------------
    // NOTE: these are long-shot odds pending a dedicated calibration sim (their true hit rate depends on how
    // hard a player deliberately chases them, which the balance sim does not yet model). Shape pinned by tests.

    /// <summary>Delve — clearing the whole dungeon. A lottery long shot (a strong player clears well under 1%).</summary>
    public const int DelveToOne = 30;

    /// <summary>The score marks a Reach-Mark bet can be placed on, with their "to one" odds. A short, gentle
    /// ladder tuned down (2026-09-17, user ruling) after playtesting showed the old odds paid out far too
    /// richly — deeper marks are harder to reach and pay a little more, but all are modest.</summary>
    public static readonly IReadOnlyDictionary<int, int> ReachMarkOdds = new Dictionary<int, int>
    {
        [-100] = 2,     // easiest mark  → 2:1
        [-75] = 3,      //               → 3:1
        [-50] = 4,      //               → 4:1
        [-25] = 5,      // deepest mark  → 5:1
    };

    /// <summary>Weapon Straight — a graduated "to one" payout for a qualifying straight (5+ consecutive
    /// monster values slain on one weapon). A gentle ladder topping out at 15:1 (graduated ladder restored
    /// 2026-09-17, user ruling — replacing the interim flat 15:1): a bare 5-run pays 10:1, a 6-run 12:1, and
    /// any 7+ run — or a straight containing the full 10-J-Q-K-A face straight — the top 15:1. Fewer than
    /// five in a row pays nothing. The ceiling stays modest (the old escalation topped out at 150:1, which
    /// paid far too richly).</summary>
    public const int WeaponStraightMaxToOne = 15;

    public static int WeaponStraightToOne(StraightResult s)
    {
        if (!s.Qualifies) return 0;
        if (s.IsFace || s.Length >= 7) return WeaponStraightMaxToOne;  // 15:1 — a 7+ run or the face straight
        return s.Length == 6 ? 12 : 10;                               // 6-run → 12:1, a bare 5-run → 10:1
    }

    /// <summary>The "to one" odds for a Reach-Mark bet at the given mark, or 0 if the mark is not offered.</summary>
    public static int ReachMarkToOne(int mark) => ReachMarkOdds.TryGetValue(mark, out int o) ? o : 0;

    /// <summary>Total return on a winning "to one" side bet (stake + winnings), floored to cents.</summary>
    public static decimal ToOneReturn(decimal stake, int toOne)
        => toOne <= 0 ? 0m : Math.Floor(stake * (toOne + 1) * 100m) / 100m;
}
