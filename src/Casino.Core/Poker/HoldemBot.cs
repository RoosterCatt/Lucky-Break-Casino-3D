namespace Casino.Core.Poker;

/// <summary>Everything a bot sees when it is its turn: its own cards, the board, the legal
/// options and the money in play. Deliberately the same public information a human has.</summary>
public readonly record struct BotView(
    IReadOnlyList<Card> Hole,
    IReadOnlyList<Card> Board,
    ActionOptions Options,
    decimal Pot,
    decimal Stack,
    decimal BigBlind);

/// <summary>
/// A heuristic Texas Hold'em opponent. It scores its hand (a hole-card formula pre-flop, the made
/// hand category post-flop), then folds / calls / raises against the pot odds with a dash of
/// injected randomness so it isn't perfectly predictable — including the occasional bluff. Not an
/// optimal solver: a believable table opponent for a fake-money casino. All randomness comes from
/// the passed <see cref="IRng"/>.
/// </summary>
public static class HoldemBot
{
    public static PokerAction Decide(BotView v, IRng rng)
    {
        double strength = HandStrength(v.Hole, v.Board) + (rng.NextDouble() - 0.5) * 0.10; // ±0.05 noise
        strength = Math.Clamp(strength, 0.0, 1.0);
        var opt = v.Options;

        // Not facing a bet: mostly check, bet strong hands for value, occasionally bluff.
        if (opt.CanCheck)
        {
            bool bluff = rng.NextDouble() < 0.08;
            if (opt.CanRaise && (strength > 0.62 || bluff))
                return PokerAction.Bet(SizedRaiseTo(v, fractionOfPot: bluff ? 0.5 : 0.7));
            return PokerAction.Check;
        }

        // Facing a bet: weigh the call against the pot odds.
        double potOdds = (double)(opt.CallAmount / (v.Pot + opt.CallAmount));

        // Strong hands raise for value (or a rare bluff-raise).
        bool bluffRaise = rng.NextDouble() < 0.05;
        if (opt.CanRaise && (strength > 0.80 || bluffRaise))
            return PokerAction.Raise(SizedRaiseTo(v, fractionOfPot: 0.75));

        // Otherwise call when the hand beats the price (with a little slack), else fold.
        if (strength + 0.05 >= potOdds && (strength > 0.30 || opt.CallAmount <= v.BigBlind))
            return PokerAction.Call;

        return PokerAction.Fold;
    }

    /// <summary>A raise/bet size: raise TO roughly <paramref name="fractionOfPot"/> of the pot over
    /// the current bet, clamped to the legal [min, max] window and rounded to the cent.</summary>
    private static decimal SizedRaiseTo(BotView v, double fractionOfPot)
    {
        decimal baseline = v.Options.CallAmount > 0m
            ? v.Options.MinRaiseTo + (decimal)fractionOfPot * v.Pot
            : Math.Max(v.BigBlind, (decimal)fractionOfPot * v.Pot);
        decimal to = Math.Round(baseline, 2, MidpointRounding.AwayFromZero);
        return Math.Clamp(to, v.Options.MinRaiseTo, v.Options.MaxRaiseTo);
    }

    /// <summary>A 0..1 estimate of hand strength: a hole-card formula before the flop, the made-hand
    /// category (with a high-card nudge) once there is a board to evaluate.</summary>
    public static double HandStrength(IReadOnlyList<Card> hole, IReadOnlyList<Card> board)
    {
        if (board.Count == 0) return PreflopStrength(hole);

        var made = HandEvaluator.Evaluate(hole.Concat(board).ToList());
        double baseScore = made.Category switch
        {
            HandCategory.HighCard => 0.15,
            HandCategory.OnePair => 0.42,
            HandCategory.TwoPair => 0.64,
            HandCategory.ThreeOfAKind => 0.76,
            HandCategory.Straight => 0.85,
            HandCategory.Flush => 0.90,
            HandCategory.FullHouse => 0.95,
            HandCategory.FourOfAKind => 0.98,
            HandCategory.StraightFlush => 1.00,
            _ => 0.15
        };
        // Nudge by the top tiebreak rank so top pair beats bottom pair, ace-high beats low, etc.
        double kicker = made.Tiebreak.Count > 0 ? (made.Tiebreak[0] - 2) / 12.0 : 0.0;
        return Math.Clamp(baseScore + kicker * 0.05, 0.0, 1.0);
    }

    private static double PreflopStrength(IReadOnlyList<Card> hole)
    {
        if (hole.Count < 2) return 0.0;
        int r1 = (int)hole[0].Rank, r2 = (int)hole[1].Rank;
        bool pair = r1 == r2;
        bool suited = hole[0].Suit == hole[1].Suit;
        bool connected = Math.Abs(r1 - r2) == 1;

        if (pair)
            return Math.Clamp(0.55 + (r1 - 2) / 12.0 * 0.42, 0.55, 0.97); // 22≈0.55 … AA≈0.97

        double high = Math.Max(r1, r2), low = Math.Min(r1, r2);
        double score = (high + low) / 28.0 * 0.55;
        if (suited) score += 0.06;
        if (connected) score += 0.05;
        if (high == 14) score += 0.05; // an ace kicker is worth something
        return Math.Clamp(score, 0.05, 0.62);
    }
}
