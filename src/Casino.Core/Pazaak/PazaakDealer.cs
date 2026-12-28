namespace Casino.Core.Pazaak;

/// <summary>A controller that chooses a side's move on its turn — the house dealer AI in play, or a scripted
/// stand-in in tests. Injected into <see cref="PazaakGame"/> so the dealer's play is swappable.</summary>
public interface IPazaakController
{
    /// <summary>Choose this turn's move from the current table view.</summary>
    PazaakMove Decide(PazaakView view);
}

/// <summary>How sharply the house dealer plays. All three tiers are fully deterministic (no randomness, so a
/// scenario stays reproducible); they differ only in how greedily the dealer draws, whether it plays its
/// side-deck cards, and how hard it presses a standing opponent.
/// <list type="bullet">
/// <item><see cref="Easy"/> — a cautious rookie: never plays its side deck and over-draws (stands only on 19+),
/// so it busts often and wastes its cards.</item>
/// <item><see cref="Normal"/> — the solid default heuristic (stands on 18, uses cards to lock a strong total
/// or overtake a standing opponent). The reference opponent the balance gate is tuned against.</item>
/// <item><see cref="Hard"/> — disciplined: stands on 17 to avoid needless busts and will spend a card to
/// overtake the opponent even when it could merely tie.</item>
/// </list></summary>
public enum PazaakDifficulty { Easy, Normal, Hard }

/// <summary>
/// The house dealer's playing strategy — a solid, deterministic heuristic (no randomness, so a scenario is
/// reproducible). It plays the way a competent Pazaak player does: stand on a strong total, use a hand card to
/// lock 20 or to climb past a standing opponent, cut a bust back under 20 when it can, and force a neutral tie
/// rather than take a losing risk. The same heuristic makes a good reference opponent for the balance
/// simulation. It never sees the opponent's hand — only the totals and card counts a real player would.
/// </summary>
public sealed class PazaakDealer : IPazaakController
{
    private readonly PazaakDifficulty _difficulty;

    /// <summary>The house dealer at a chosen skill tier (defaults to <see cref="PazaakDifficulty.Normal"/> —
    /// the reference opponent the balance gate is tuned against).</summary>
    public PazaakDealer(PazaakDifficulty difficulty = PazaakDifficulty.Normal) => _difficulty = difficulty;

    public PazaakDifficulty Difficulty => _difficulty;

    /// <summary>The per-tier levers. <see cref="LiveFloor"/> is the total the dealer stands on when the
    /// opponent is still live; the four booleans gate the situations in which it will spend a side-deck card.
    /// Normal reproduces the original heuristic exactly (so the balance gate is untouched); Easy is passive
    /// (never climbs with a card, never chases, stands early) and Hard is aggressive (presses even a tie).</summary>
    private readonly record struct Tuning(
        int LiveFloor, bool FixBusts, bool ImproveWhenLive, bool ChaseStander, bool PressTie);

    private static Tuning For(PazaakDifficulty d) => d switch
    {
        // Greedy: over-draws (stands only on 19) and never spends a card to rescue a bust, so it busts
        // often — though it will still use cards to climb or chase when it hasn't gone over.
        PazaakDifficulty.Easy => new Tuning(LiveFloor: 19, FixBusts: false, ImproveWhenLive: true,
                                            ChaseStander: true, PressTie: false),
        // Disciplined: stands on 17 to dodge needless busts and overtakes the opponent even on a tie.
        PazaakDifficulty.Hard => new Tuning(LiveFloor: 17, FixBusts: true, ImproveWhenLive: true,
                                            ChaseStander: true, PressTie: true),
        // The original reference heuristic.
        _ => new Tuning(LiveFloor: 18, FixBusts: true, ImproveWhenLive: true,
                        ChaseStander: true, PressTie: false),
    };

    /// <summary>Choose this turn's move from the current table view.</summary>
    public PazaakMove Decide(PazaakView v)
    {
        var t = For(_difficulty);
        int total = v.DealerTotal;

        // Already sitting on 20 — nothing beats it.
        if (total == PazaakLibrary.Target) return PazaakMove.StandPat;

        // Over 20: the only hope is a hand card that cuts back to a safe total. Prefer the play that lands
        // highest at or under 20; if none exists we can't be saved, so end the turn and bust.
        if (total > PazaakLibrary.Target)
        {
            if (t.FixBusts)
            {
                var fix = BestPlay(v, floor: int.MinValue, ceil: PazaakLibrary.Target);
                if (fix is { } f) return PazaakMove.Play(f.Index, f.Positive, stand: f.Total >= 18, value: f.Value);
            }
            return PazaakMove.EndTurn; // unavoidable bust
        }

        if (v.PlayerStood)
        {
            int target = v.PlayerTotal;
            if (total > target) return PazaakMove.StandPat;              // already ahead

            // Try to overtake with a card. Normal only bothers when actually behind; Hard presses even a tie
            // (a set win beats a replay). Easy never spends a card here.
            if (t.ChaseStander && (total < target || t.PressTie))
            {
                var lead = BestPlay(v, floor: target + 1, ceil: PazaakLibrary.Target);
                if (lead is { } l) return PazaakMove.Play(l.Index, l.Positive, stand: true, value: l.Value);
            }

            if (total == target) return PazaakMove.StandPat;            // settle for a tie (a replay)
            return PazaakMove.EndTurn;                                   // behind, no overtake — draw again
        }

        // Opponent still live: stand once at/above the tier's floor, else lock a strong 18–20 with a card
        // (tiers that improve), else draw again.
        if (total >= t.LiveFloor) return PazaakMove.StandPat;
        if (t.ImproveWhenLive)
        {
            var strong = BestPlay(v, floor: 18, ceil: PazaakLibrary.Target);
            if (strong is { } s) return PazaakMove.Play(s.Index, s.Positive, stand: true, value: s.Value);
        }
        return PazaakMove.EndTurn;
    }

    private readonly record struct Play(int Index, bool Positive, int Value, int Total);

    /// <summary>The hand card + sign (+ dual-pair magnitude) that lands the dealer's total in [floor, ceil] as
    /// high as possible, or null if no single card can.</summary>
    private static Play? BestPlay(PazaakView v, int floor, int ceil)
    {
        Play? best = null;
        for (int i = 0; i < v.Hand.Count; i++)
        {
            var card = v.Hand[i];
            foreach (var (positive, value) in Options(card))
            {
                int delta = Delta(card, positive, value, v.DealerTotal);
                int total = v.DealerTotal + delta;
                if (total < floor || total > ceil) continue;
                if (best is null || total > best.Value.Total)
                    best = new Play(i, positive, value, total);
            }
        }
        return best;
    }

    /// <summary>The play choices a card offers: a dual-pair card has four (±FlipA, ±FlipB), any other
    /// sign-choosing card has two (±), and a fixed card has one.</summary>
    private static IEnumerable<(bool positive, int value)> Options(PazaakCard card)
    {
        if (card.Kind == PazaakKind.DualPair)
        {
            yield return (true, card.FlipA);
            yield return (true, card.FlipB);
            yield return (false, card.FlipA);
            yield return (false, card.FlipB);
        }
        else if (card.ChoosesSign)
        {
            yield return (true, 0);
            yield return (false, 0);
        }
        else
        {
            yield return (true, 0);
        }
    }

    /// <summary>The change a card would make to the current total (modifiers included).</summary>
    private static int Delta(PazaakCard card, bool positive, int value, int currentTotal) => card.Kind switch
    {
        PazaakKind.Double => currentTotal,   // doubling the running total (its last card) ≈ +currentTotal for the estimate
        PazaakKind.Flip => 0,                // a flip's swing depends on the exact cards down; treat as neutral here
        _ => card.SignedValue(positive, value),
    };
}
