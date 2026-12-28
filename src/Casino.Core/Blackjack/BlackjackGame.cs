using Casino.Core.Poker;

namespace Casino.Core.Blackjack;

/// <summary>Where a round is in its life cycle.</summary>
public enum BlackjackPhase { AwaitingBets, InsuranceDecision, PlayerActions, DealerPlay, Complete }

/// <summary>An action the player can take on the current hand.</summary>
public enum BlackjackAction { Hit, Stand, Double, Split, Surrender }

/// <summary>How one hand (or insurance) settled against the dealer.</summary>
public enum HandOutcome { Loss, Push, Win, Blackjack, Surrender }

/// <summary>The settlement of one player hand.</summary>
public readonly record struct HandSettlement(int BoxIndex, HandOutcome Outcome, decimal Bet, decimal Returned);

/// <summary>The full result of a completed round — every hand plus the insurance side bet, and the
/// round totals the wallet reconciles with <c>ApplyRound(TotalStaked, TotalReturned)</c>.</summary>
public sealed record RoundSettlement(
    IReadOnlyList<HandSettlement> Hands,
    bool InsuranceTaken,
    decimal InsuranceBet,
    decimal InsuranceReturned,
    decimal TotalStaked,
    decimal TotalReturned);

/// <summary>
/// One blackjack round against the house dealer, played across 1 or 2 betting boxes. Pure and
/// RNG-injected: it deals from a <see cref="Shoe"/>, enforces the legal actions per hand under the
/// table's <see cref="BlackjackRules"/>, runs the dealer to the rule (stands/hits soft 17), and
/// settles every hand. Money never lives here — the caller reconciles the round through the wallet.
/// </summary>
public sealed class BlackjackGame
{
    private readonly IRng _rng;
    private readonly List<BlackjackHand> _hands = new(4);
    private readonly List<decimal> _boxBets = new(2);
    private RoundSettlement? _settlement;

    public BlackjackGame(BlackjackRules rules, Shoe shoe, IRng rng)
    {
        Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        Shoe = shoe ?? throw new ArgumentNullException(nameof(shoe));
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        rules.Validate();
    }

    public BlackjackRules Rules { get; }
    public Shoe Shoe { get; }
    public BlackjackPhase Phase { get; private set; } = BlackjackPhase.AwaitingBets;

    /// <summary>The dealer's hand. During player actions the hole (second) card is hidden from the
    /// player — see <see cref="HoleCardHidden"/> — but is fully known to the engine.</summary>
    public BlackjackHand Dealer { get; private set; } = new(0m, -1);

    /// <summary>The dealer's face-up card (the first card dealt).</summary>
    public Card DealerUpcard => Dealer.Cards[0];

    /// <summary>True while the dealer's hole card should be shown face-down (before dealer play).</summary>
    public bool HoleCardHidden { get; private set; } = true;

    /// <summary>The player hands in play order (box 0 first, then box 1; splits inserted in place).</summary>
    public IReadOnlyList<BlackjackHand> Hands => _hands;

    /// <summary>Index into <see cref="Hands"/> of the hand the player is acting on.</summary>
    public int CurrentHandIndex { get; private set; }

    public BlackjackHand? CurrentHand =>
        Phase == BlackjackPhase.PlayerActions && CurrentHandIndex < _hands.Count ? _hands[CurrentHandIndex] : null;

    /// <summary>True when the dealer shows an ace and insurance is on offer.</summary>
    public bool InsuranceOffered => Phase == BlackjackPhase.InsuranceDecision;

    public bool InsuranceTaken { get; private set; }

    /// <summary>The insurance stake if taken — half the sum of the initial box bets (a single
    /// insurance decision covers both of the player's boxes).</summary>
    public decimal InsuranceBet { get; private set; }

    /// <summary>Everything currently committed to the table: every hand's bet (doubles and splits
    /// folded in) plus any insurance. The caller checks the next action against
    /// <c>balance − CommittedStake</c> so the player can never stake more than their bankroll.</summary>
    public decimal CommittedStake => _hands.Sum(h => h.Bet) + (InsuranceTaken ? InsuranceBet : 0m);

    // ---- Round setup ----

    /// <summary>Begin a round with one or two box bets. Reshuffles the shoe at the cut card first,
    /// deals two cards to each box and the dealer, then either offers insurance (dealer ace) or
    /// checks the dealer's natural and opens play.</summary>
    public void Start(IReadOnlyList<decimal> boxBets)
    {
        if (Phase != BlackjackPhase.AwaitingBets)
            throw new InvalidOperationException("A round is already in progress.");
        if (boxBets is null || boxBets.Count is < 1 or > 2)
            throw new ArgumentException("Blackjack takes one or two box bets.", nameof(boxBets));
        foreach (var b in boxBets)
            if (b <= 0m) throw new ArgumentOutOfRangeException(nameof(boxBets), "Each box bet must be positive.");

        if (Shoe.ShouldShuffleForNewRound)
            Shoe.Shuffle(_rng);

        _hands.Clear();
        _boxBets.Clear();
        _boxBets.AddRange(boxBets);
        _settlement = null;
        InsuranceTaken = false;
        InsuranceBet = 0m;
        HoleCardHidden = true;
        CurrentHandIndex = 0;
        Dealer = new BlackjackHand(0m, -1);

        for (int i = 0; i < boxBets.Count; i++)
            _hands.Add(new BlackjackHand(boxBets[i], i));

        // Standard deal order: a card to each box, then the dealer up; a second to each box, then the hole.
        foreach (var h in _hands) h.Add(Shoe.Deal());
        Dealer.Add(Shoe.Deal());
        foreach (var h in _hands) h.Add(Shoe.Deal());
        Dealer.Add(Shoe.Deal());

        if (DealerUpcard.Rank == Rank.Ace)
        {
            InsuranceBet = decimal.Round(_boxBets.Sum() * 0.5m, 2, MidpointRounding.AwayFromZero);
            Phase = BlackjackPhase.InsuranceDecision;
            return;
        }

        ResolvePeekAndOpenPlay();
    }

    /// <summary>Answer the insurance offer, then proceed (dealer peeks for a natural).</summary>
    public void TakeInsurance(bool take)
    {
        if (Phase != BlackjackPhase.InsuranceDecision)
            throw new InvalidOperationException("Insurance is not on offer.");
        InsuranceTaken = take;
        if (!take) InsuranceBet = 0m;
        ResolvePeekAndOpenPlay();
    }

    private void ResolvePeekAndOpenPlay()
    {
        // The dealer peeks for a natural on an ace or ten-value upcard (US hole-card rules). A natural
        // ends the round before the player acts; nothing else lets the dealer hold a natural.
        bool peekable = DealerUpcard.Rank == Rank.Ace || BlackjackHand.BlackjackValue(DealerUpcard) == 10;
        if (peekable && DealerIsNatural)
        {
            HoleCardHidden = false;
            Phase = BlackjackPhase.Complete;
            return;
        }

        // Player naturals stand pat (they take no actions and win 3:2 unless the dealer also had one,
        // already excluded above). Mark them resolved so play skips them.
        foreach (var h in _hands)
            if (h.IsBlackjack) h.IsResolved = true;

        CurrentHandIndex = 0;
        if (AllHandsResolved) { BeginDealerPlay(); return; }
        AdvanceToNextActionableHand();
        Phase = BlackjackPhase.PlayerActions;
    }

    private bool DealerIsNatural => Dealer.Cards.Count == 2 && Dealer.Total == 21;

    private bool AllHandsResolved => _hands.All(h => h.IsResolved);

    // ---- Player actions ----

    /// <summary>The rule-legal actions on the current hand. The caller may further disable any it
    /// can't afford (double/split add a bet). Empty when it isn't the player's turn.</summary>
    public IReadOnlyList<BlackjackAction> ActionOptions()
    {
        var hand = CurrentHand;
        if (hand is null || hand.IsResolved) return Array.Empty<BlackjackAction>();

        var options = new List<BlackjackAction> { BlackjackAction.Hit, BlackjackAction.Stand };

        bool firstTwo = hand.Cards.Count == 2;
        bool canDouble = firstTwo && (!hand.IsFromSplit || Rules.DoubleAfterSplit);
        if (canDouble) options.Add(BlackjackAction.Double);

        int handsInBox = _hands.Count(h => h.BoxIndex == hand.BoxIndex);
        if (hand.IsPair && handsInBox < Rules.MaxHands && CanSplit(hand))
            options.Add(BlackjackAction.Split);

        if (Rules.SurrenderAllowed && firstTwo && !hand.IsFromSplit)
            options.Add(BlackjackAction.Surrender);

        return options;
    }

    private bool CanSplit(BlackjackHand hand)
    {
        // A pair of aces may be split once; resplitting aces needs the rule. A split-ace hand is
        // auto-resolved (one card), so it never actually reaches here to offer a resplit unless
        // ResplitAces is on and it stayed live — handled uniformly by this guard.
        bool aces = hand.Cards[0].Rank == Rank.Ace;
        if (aces && hand.IsFromSplit && !Rules.ResplitAces) return false;
        return true;
    }

    /// <summary>Apply an action to the current hand.</summary>
    public void Act(BlackjackAction action)
    {
        if (Phase != BlackjackPhase.PlayerActions)
            throw new InvalidOperationException("It is not the player's turn.");
        var hand = CurrentHand ?? throw new InvalidOperationException("No hand to act on.");
        if (!ActionOptions().Contains(action))
            throw new InvalidOperationException($"{action} is not legal on the current hand.");

        switch (action)
        {
            case BlackjackAction.Hit:
                hand.Add(Shoe.Deal());
                if (hand.Total >= 21) hand.IsResolved = true;
                break;

            case BlackjackAction.Stand:
                hand.IsResolved = true;
                break;

            case BlackjackAction.Double:
                hand.Double();
                hand.Add(Shoe.Deal());
                hand.IsResolved = true;
                break;

            case BlackjackAction.Surrender:
                hand.Surrender();
                break;

            case BlackjackAction.Split:
                SplitCurrentHand();
                break;
        }

        if (Phase == BlackjackPhase.PlayerActions)
        {
            if (CurrentHand is null || CurrentHand.IsResolved)
                AdvanceToNextActionableHand();
        }
    }

    private void SplitCurrentHand()
    {
        var hand = _hands[CurrentHandIndex];
        var first = hand.Cards[0];
        var second = hand.Cards[1];
        bool aces = first.Rank == Rank.Ace;

        var h1 = new BlackjackHand(hand.Bet, hand.BoxIndex, fromSplit: true);
        var h2 = new BlackjackHand(hand.Bet, hand.BoxIndex, fromSplit: true);
        h1.Add(first);
        h2.Add(second);
        h1.Add(Shoe.Deal());
        h2.Add(Shoe.Deal());

        _hands[CurrentHandIndex] = h1;
        _hands.Insert(CurrentHandIndex + 1, h2);

        if (aces && !Rules.HitSplitAces)
        {
            // Split aces get exactly one card each and stand.
            h1.IsResolved = true;
            h2.IsResolved = true;
        }
        else
        {
            if (h1.Total >= 21) h1.IsResolved = true;
            if (h2.Total >= 21) h2.IsResolved = true;
        }
    }

    private void AdvanceToNextActionableHand()
    {
        while (CurrentHandIndex < _hands.Count && _hands[CurrentHandIndex].IsResolved)
            CurrentHandIndex++;

        if (CurrentHandIndex >= _hands.Count)
            BeginDealerPlay();
    }

    // ---- Dealer play & settlement ----

    private void BeginDealerPlay()
    {
        Phase = BlackjackPhase.DealerPlay;
        HoleCardHidden = false;

        // The dealer only draws if at least one player hand is still live (not busted or surrendered).
        bool anyLive = _hands.Any(h => !h.IsBust && !h.IsSurrendered);
        if (anyLive)
            while (ShouldDealerHit())
                Dealer.Add(Shoe.Deal());

        Phase = BlackjackPhase.Complete;
    }

    private bool ShouldDealerHit() => BlackjackMath.DealerShouldHit(Rules, Dealer.Total, Dealer.IsSoft);

    /// <summary>Settle every hand (and insurance) against the final dealer hand. Pure over the
    /// completed state — safe to call repeatedly; the result is computed once and cached. The
    /// caller applies <see cref="RoundSettlement.TotalStaked"/> / <see cref="RoundSettlement.TotalReturned"/>
    /// to the wallet in a single <c>ApplyRound</c>.</summary>
    public RoundSettlement Settle()
    {
        if (Phase != BlackjackPhase.Complete)
            throw new InvalidOperationException("The round is not complete.");
        if (_settlement is not null) return _settlement;

        _settlement = BlackjackMath.Settle(Rules, Dealer, _hands, InsuranceTaken, InsuranceBet);
        return _settlement;
    }

    /// <summary>Reset to await the next round's bets (keeps the shoe and its penetration).</summary>
    public void Reset()
    {
        Phase = BlackjackPhase.AwaitingBets;
        _hands.Clear();
        _boxBets.Clear();
        _settlement = null;
        InsuranceTaken = false;
        InsuranceBet = 0m;
        HoleCardHidden = true;
        CurrentHandIndex = 0;
        Dealer = new BlackjackHand(0m, -1);
    }
}
