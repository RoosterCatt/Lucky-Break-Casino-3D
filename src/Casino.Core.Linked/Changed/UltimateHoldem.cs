namespace Casino.Core.Poker;

/// <summary>The state of an Ultimate Texas Hold'em hand as it walks through its decision points.</summary>
public enum UltimateState
{
    /// <summary>Bets not yet placed — waiting for Ante/Blind (+ optional Trips).</summary>
    AwaitingBets,
    /// <summary>Hole cards dealt; player may make the Play bet at 3× or 4×, or check.</summary>
    PreFlop,
    /// <summary>Flop shown; player (if still to act) may make the Play bet at 2×, or check.</summary>
    Flop,
    /// <summary>Full board shown; player (if still to act) must make the Play bet at 1× or fold.</summary>
    River,
    /// <summary>Hand settled.</summary>
    Complete
}

/// <summary>Win / lose / push outcome of a single wager, with the amount returned to the player
/// (stake + profit on a win, stake on a push, zero on a loss).</summary>
public readonly record struct BetOutcome(string Bet, decimal Staked, decimal Returned, string Result)
{
    public decimal Profit => Returned - Staked;
}

/// <summary>The full settlement of an Ultimate Texas Hold'em hand.</summary>
public sealed class UltimateResult
{
    public required BetOutcome Ante { get; init; }
    public required BetOutcome Blind { get; init; }
    public required BetOutcome Play { get; init; }
    public required BetOutcome Trips { get; init; }
    public required bool Folded { get; init; }
    public required bool DealerQualified { get; init; }
    public required HandValue PlayerHand { get; init; }
    public required HandValue DealerHand { get; init; }

    public decimal TotalStaked => Ante.Staked + Blind.Staked + Play.Staked + Trips.Staked;
    public decimal TotalReturned => Ante.Returned + Blind.Returned + Play.Returned + Trips.Returned;
    public decimal NetProfit => TotalReturned - TotalStaked;
}

/// <summary>
/// Ultimate Texas Hold'em — the house-banked casino table game. The player posts an equal
/// Ante and Blind (and an optional Trips side bet), then plays heads-up against the dealer on
/// a shared five-card board, choosing once whether and when to make a single Play bet: 3× or 4×
/// pre-flop, 2× on the flop, or 1× at the river (or fold). Official hand rankings; the dealer
/// qualifies with a pair or better. All randomness comes from the injected <see cref="IRng"/>.
/// </summary>
public sealed class UltimateHoldem
{
    private readonly Deck _deck = new();

    private Card[] _playerHole = Array.Empty<Card>();
    private Card[] _dealerHole = Array.Empty<Card>();
    private readonly List<Card> _board = new(5); // full board dealt up front, revealed by state

    private decimal _ante;
    private decimal _blind;
    private decimal _trips;
    private decimal _play;
    private bool _folded;

    public UltimateState State { get; private set; } = UltimateState.AwaitingBets;

    /// <summary>The player's two hole cards (dealt once bets are placed).</summary>
    public IReadOnlyList<Card> PlayerHole => _playerHole;

    /// <summary>The dealer's two hole cards — only meaningful once the hand is <see cref="UltimateState.Complete"/>.</summary>
    public IReadOnlyList<Card> DealerHole => _dealerHole;

    /// <summary>The community cards currently visible to the player (0, 3 or 5 depending on state).</summary>
    public IReadOnlyList<Card> VisibleBoard => State switch
    {
        UltimateState.AwaitingBets or UltimateState.PreFlop => Array.Empty<Card>(),
        UltimateState.Flop => _board.Take(3).ToArray(),
        _ => _board.ToArray()
    };

    public decimal Ante => _ante;
    public decimal Blind => _blind;
    public decimal Trips => _trips;
    public decimal Play => _play;

    /// <summary>Total currently at risk (ante + blind + trips + any play bet made).</summary>
    public decimal TotalWagered => _ante + _blind + _trips + _play;

    /// <summary>
    /// Place the opening bets and deal. Blind always equals Ante. Trips is an optional side bet
    /// (pass 0 for none). Shuffles a fresh deck and deals both hands and the full board (revealed
    /// progressively), so the outcome is fixed at deal time — exactly as a real shuffle commits it.
    /// </summary>
    public void PlaceBets(decimal ante, decimal trips, IRng rng)
    {
        if (State != UltimateState.AwaitingBets)
            throw new InvalidOperationException("Bets can only be placed at the start of a hand.");
        if (ante <= 0m) throw new ArgumentOutOfRangeException(nameof(ante), "Ante must be positive.");
        if (trips < 0m) throw new ArgumentOutOfRangeException(nameof(trips));

        _ante = ante;
        _blind = ante; // Blind always matches the Ante.
        _trips = trips;
        _play = 0m;
        _folded = false;

        _deck.Reset();
        _deck.Shuffle(rng);

        // Deal like a table would: two to the player, two to the dealer, then a burned board.
        _playerHole = new[] { _deck.Deal(), _deck.Deal() };
        _dealerHole = new[] { _deck.Deal(), _deck.Deal() };
        _board.Clear();
        _deck.Burn(); _board.Add(_deck.Deal()); _board.Add(_deck.Deal()); _board.Add(_deck.Deal()); // flop
        _deck.Burn(); _board.Add(_deck.Deal()); // turn
        _deck.Burn(); _board.Add(_deck.Deal()); // river

        State = UltimateState.PreFlop;
    }

    /// <summary>Pre-flop: make the Play bet at 3× or 4× the Ante. No further Play decision follows —
    /// the board runs out and the hand settles.</summary>
    public UltimateResult BetPreFlop(int multiple)
    {
        if (State != UltimateState.PreFlop)
            throw new InvalidOperationException("Not at the pre-flop decision.");
        if (multiple is not (3 or 4))
            throw new ArgumentOutOfRangeException(nameof(multiple), "Pre-flop the Play bet is 3× or 4×.");
        _play = _ante * multiple;
        return Settle();
    }

    /// <summary>Pre-flop: check (make no Play bet yet) and see the flop.</summary>
    public void CheckPreFlop()
    {
        if (State != UltimateState.PreFlop)
            throw new InvalidOperationException("Not at the pre-flop decision.");
        State = UltimateState.Flop;
    }

    /// <summary>Flop: make the Play bet at 2× the Ante. The hand then settles.</summary>
    public UltimateResult BetFlop()
    {
        if (State != UltimateState.Flop)
            throw new InvalidOperationException("Not at the flop decision.");
        _play = _ante * 2m;
        return Settle();
    }

    /// <summary>Flop: check again and go to the river decision.</summary>
    public void CheckFlop()
    {
        if (State != UltimateState.Flop)
            throw new InvalidOperationException("Not at the flop decision.");
        State = UltimateState.River;
    }

    /// <summary>River: make the final Play bet at 1× the Ante. The hand settles.</summary>
    public UltimateResult BetRiver()
    {
        if (State != UltimateState.River)
            throw new InvalidOperationException("Not at the river decision.");
        _play = _ante * 1m;
        return Settle();
    }

    /// <summary>River: fold. The Ante and Blind are lost; the Trips side bet still resolves on the
    /// player's own hand. (Folding is only offered here, after the whole board is out.)</summary>
    public UltimateResult Fold()
    {
        if (State != UltimateState.River)
            throw new InvalidOperationException("You can only fold at the river.");
        _folded = true;
        _play = 0m;
        return Settle();
    }

    private UltimateResult Settle()
    {
        var result = SettleHand(_playerHole, _dealerHole, _board, _ante, _blind, _play, _trips, _folded);
        State = UltimateState.Complete;
        return result;
    }

    /// <summary>
    /// Pure settlement of a completed hand — the payout math with no dealing or randomness, so it
    /// can be exercised with hand-built cards. Given both players' hole cards, the five-card board,
    /// the four bet amounts (Play is 0 if never made) and whether the player folded, returns the
    /// full <see cref="UltimateResult"/>.
    /// </summary>
    public static UltimateResult SettleHand(
        IReadOnlyList<Card> playerHole, IReadOnlyList<Card> dealerHole, IReadOnlyList<Card> board,
        decimal ante, decimal blind, decimal play, decimal trips, bool folded)
    {
        var playerCards = playerHole.Concat(board).ToList();
        var dealerCards = dealerHole.Concat(board).ToList();
        HandValue player = HandEvaluator.Evaluate(playerCards);
        HandValue dealer = HandEvaluator.Evaluate(dealerCards);

        bool dealerQualifies = dealer.Category >= HandCategory.OnePair;
        int cmp = folded ? -1 : player.CompareTo(dealer); // a fold forfeits the comparison

        return BuildResult(ante, blind, play, trips, folded, dealerQualifies, cmp, player, dealer);
    }

    private static UltimateResult BuildResult(
        decimal _ante, decimal _blind, decimal _play, decimal _trips, bool _folded,
        bool dealerQualifies, int cmp, HandValue player, HandValue dealer)
    {

        // ---- Ante: pushes if the dealer doesn't qualify; otherwise 1:1 on a win. Lost on a fold. ----
        BetOutcome ante;
        if (_folded)
            ante = new BetOutcome("Ante", _ante, 0m, "Lose");
        else if (!dealerQualifies)
            ante = new BetOutcome("Ante", _ante, _ante, "Push");
        else if (cmp > 0)
            ante = new BetOutcome("Ante", _ante, _ante * 2m, "Win");
        else if (cmp < 0)
            ante = new BetOutcome("Ante", _ante, 0m, "Lose");
        else
            ante = new BetOutcome("Ante", _ante, _ante, "Push");

        // ---- Play: 1:1 on a win, regardless of dealer qualification. Zero staked if folded. ----
        BetOutcome play;
        if (_folded || _play == 0m)
            play = new BetOutcome("Play", 0m, 0m, "—");
        else if (cmp > 0)
            play = new BetOutcome("Play", _play, _play * 2m, "Win");
        else if (cmp < 0)
            play = new BetOutcome("Play", _play, 0m, "Lose");
        else
            play = new BetOutcome("Play", _play, _play, "Push");

        // ---- Blind: pays the bonus table on a win with a straight or better; pushes on a lesser
        //      win; lost on a loss/fold; pushes on a tie. ----
        BetOutcome blind;
        if (_folded)
            blind = new BetOutcome("Blind", _blind, 0m, "Lose");
        else if (cmp > 0)
        {
            decimal mult = BlindPayoutMultiple(player);
            blind = mult > 0m
                ? new BetOutcome("Blind", _blind, _blind + _blind * mult, "Win")
                : new BetOutcome("Blind", _blind, _blind, "Push"); // won, but below a straight
        }
        else if (cmp < 0)
            blind = new BetOutcome("Blind", _blind, 0m, "Lose");
        else
            blind = new BetOutcome("Blind", _blind, _blind, "Push");

        // ---- Trips: resolved on the player's own hand only — independent of the dealer and of a
        //      fold (the whole board is always out by fold time). ----
        BetOutcome trips;
        if (_trips == 0m)
            trips = new BetOutcome("Trips", 0m, 0m, "—");
        else
        {
            decimal mult = TripsPayoutMultiple(player);
            trips = mult > 0m
                ? new BetOutcome("Trips", _trips, _trips + _trips * mult, "Win")
                : new BetOutcome("Trips", _trips, 0m, "Lose");
        }

        return new UltimateResult
        {
            Ante = ante,
            Blind = blind,
            Play = play,
            Trips = trips,
            Folded = _folded,
            DealerQualified = dealerQualifies,
            PlayerHand = player,
            DealerHand = dealer,
        };
    }

    /// <summary>True for an ace-high straight flush — the royal.</summary>
    private static bool IsRoyal(HandValue v) =>
        v.Category == HandCategory.StraightFlush && v.Tiebreak.Count > 0 && v.Tiebreak[0] == 14;

    /// <summary>The Blind bet's profit multiple (x:1) for a winning hand, or 0 to push (a win with
    /// less than a straight). Standard Ultimate Texas Hold'em Blind pay table.</summary>
    public static decimal BlindPayoutMultiple(HandValue v)
    {
        if (IsRoyal(v)) return 500m;
        return v.Category switch
        {
            HandCategory.StraightFlush => 50m,
            HandCategory.FourOfAKind => 10m,
            HandCategory.FullHouse => 3m,
            HandCategory.Flush => 1.5m,   // 3:2
            HandCategory.Straight => 1m,
            _ => 0m                        // less than a straight → push on a win
        };
    }

    /// <summary>The Trips side bet's profit multiple (x:1), or 0 to lose (less than three of a kind).
    /// Standard pay table: RF 50, SF 40, quads 30, full house 8, flush 7, trips 3.</summary>
    public static decimal TripsPayoutMultiple(HandValue v)
    {
        if (IsRoyal(v)) return 50m;
        return v.Category switch
        {
            HandCategory.StraightFlush => 40m,
            HandCategory.FourOfAKind => 30m,
            HandCategory.FullHouse => 8m,
            HandCategory.Flush => 7m,
            HandCategory.Straight => 4m,
            HandCategory.ThreeOfAKind => 3m,
            _ => 0m
        };
    }
}
