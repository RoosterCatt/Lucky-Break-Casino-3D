namespace Casino.Core.Pazaak;

/// <summary>Which side of the table a card, turn or win belongs to.</summary>
public enum PazaakSeat { Player, Dealer }

/// <summary>Where a match stands. <see cref="PlayerTurn"/> is the only phase that waits on the human — every
/// dealer turn runs synchronously inside the engine. <see cref="SetOver"/> pauses between sets so the UI can
/// show the set result before <see cref="PazaakGame.NextSet"/> deals the next one.</summary>
public enum PazaakPhase { NotStarted, Dealing, PlayerTurn, SetOver, MatchOver }

/// <summary>How the most recently completed set ended.</summary>
public enum PazaakSetResult { None, PlayerWon, DealerWon, Tie }

/// <summary>One player's side of the table: the cards laid down this set (main-deck draws plus any side-deck
/// cards played), whether they have stood, and whether they played a tiebreaker this set.</summary>
public sealed class PazaakSide
{
    public PazaakSeat Seat { get; }
    public List<PazaakTableCard> Table { get; } = new();
    public bool Stood { get; internal set; }
    public bool PlayedTiebreak { get; internal set; }

    public PazaakSide(PazaakSeat seat) => Seat = seat;

    /// <summary>The running total of every card's signed value.</summary>
    public int Total => Table.Sum(c => c.Effective);
    public int CardCount => Table.Count;
    public bool Busted => Total > PazaakLibrary.Target;

    internal void ResetSet()
    {
        Table.Clear();
        Stood = false;
        PlayedTiebreak = false;
    }
}

/// <summary>The move a controller (the dealer AI, or a scripted test) makes on its turn: optionally play a
/// hand card (by index, with a sign for dual/tiebreak cards and a chosen magnitude for a dual-pair card), then
/// either stand or end the turn. <see cref="Value"/> is ignored for every card but the dual-pair one.</summary>
public readonly record struct PazaakMove(int PlayIndex, bool Positive, bool Stand, int Value = 0)
{
    public bool PlaysCard => PlayIndex >= 0;
    public static PazaakMove EndTurn { get; } = new(-1, true, false);
    public static PazaakMove StandPat { get; } = new(-1, true, true);
    public static PazaakMove Play(int index, bool positive, bool stand, int value = 0) => new(index, positive, stand, value);
}

/// <summary>The read-only view of the table a dealer controller sees when choosing its move.</summary>
public readonly record struct PazaakView(
    int DealerTotal, int DealerCards, IReadOnlyList<PazaakCard> Hand,
    int PlayerTotal, int PlayerCards, bool PlayerStood);

/// <summary>
/// The stateful Pazaak engine — a blackjack cousin from Star Wars: Knights of the Old Republic. Two players
/// race to get as close to 20 as possible without going over across a best-of match (first to three sets).
/// Each turn a player is dealt one positive main-deck card (1..10), then may lay a single side-deck card from
/// a four-card hand kept for the whole match, then stands or ends the turn; going over 20 busts. A tie in a
/// set replays it unless exactly one player used a tiebreaker; filling all nine table slots at 20 or under
/// wins the set outright.
///
/// The engine is the interactive side of the human's play only — every dealer turn is driven synchronously by
/// an injected <see cref="PazaakDealer"/> the moment the human ends their turn, so the caller drives it much
/// like the blackjack table (human acts, then the house plays out). Pure logic, RNG-injected, no UI.
/// </summary>
public sealed class PazaakGame
{
    public const int SetsToWin = 3;

    private readonly IRng _rng;
    private readonly IPazaakController _dealer;

    private List<PazaakCard> _playerHand = new();
    private List<PazaakCard> _dealerHand = new();
    private List<PazaakCard> _mainShoe = new();
    private int _shoeIndex;
    private Queue<int>? _scriptedMain;   // test seam: exact main-card sequence
    private PazaakSeat _active;
    private PazaakSeat _setStarter;
    private bool _playerPlayedThisTurn;

    public PazaakGame(IRng rng, IPazaakController? dealer = null)
    {
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        _dealer = dealer ?? new PazaakDealer();
    }

    // ---- observable state ----------------------------------------------------

    public PazaakSide Player { get; } = new(PazaakSeat.Player);
    public PazaakSide Dealer { get; } = new(PazaakSeat.Dealer);
    public PazaakPhase Phase { get; private set; } = PazaakPhase.NotStarted;

    public int PlayerSets { get; private set; }
    public int DealerSets { get; private set; }
    public int SetNumber { get; private set; }
    public PazaakSetResult LastSetResult { get; private set; } = PazaakSetResult.None;

    /// <summary>The player's remaining hand cards (the four dealt at match start deplete as they are played,
    /// and stay depleted for the rest of the match).</summary>
    public IReadOnlyList<PazaakCard> PlayerHand => _playerHand;
    /// <summary>Shared table: the second seat is a person too, and PlayHandCard, EndTurn and Stand act for <see cref="Active"/>.</summary>
    public bool TwoPlayers { get; set; }
    public IReadOnlyList<PazaakCard> SecondHand => _dealerHand;
    public PazaakSeat Active => _active;
    private PazaakSide ActiveSide => _active == PazaakSeat.Player ? Player : Dealer;
    private List<PazaakCard> ActiveHand => _active == PazaakSeat.Player ? _playerHand : _dealerHand;

    /// <summary>How many cards the dealer still holds (its faces stay hidden until played).</summary>
    public int DealerHandCount => _dealerHand.Count;

    public bool IsMatchOver => Phase == PazaakPhase.MatchOver;
    public bool PlayerWonMatch => PlayerSets >= SetsToWin;

    /// <summary>Whether the human may still lay a hand card this turn (their turn, not yet played one).</summary>
    public bool CanPlayHandCard => Phase == PazaakPhase.PlayerTurn && !_playerPlayedThisTurn && ActiveHand.Count > 0;

    /// <summary>Whose set-starting turn it will be next — alternates each set so neither side keeps the
    /// first-mover position, which is what lets the flat win payout (not the turn order) carry the house edge.</summary>
    public PazaakSeat SetStarter => _setStarter;

    // ---- match lifecycle -----------------------------------------------------

    /// <summary>Begin a match: deal each side a four-card hand from its side deck, then deal the first set.</summary>
    public void StartMatch(IReadOnlyList<PazaakCard> playerSideDeck, IReadOnlyList<PazaakCard>? secondSideDeck = null)
    {
        var deck = (playerSideDeck is { Count: PazaakLibrary.SideDeckSize } && PazaakLibrary.IsLegalDeck(playerSideDeck))
            ? playerSideDeck
            : PazaakLibrary.DefaultPlayerDeck();

        _playerHand = DealHand(deck.ToList());
        _dealerHand = DealHand(secondSideDeck is not null && PazaakLibrary.IsLegalDeck(secondSideDeck) ? secondSideDeck.ToList() : PazaakLibrary.DealerDeck());
        PlayerSets = DealerSets = SetNumber = 0;
        LastSetResult = PazaakSetResult.None;
        // Randomise who leads the opening set (it then alternates). The side that stands first can force the
        // other to chase — a real first-mover edge — so a fixed opener would tilt the match; a coin-flip
        // opener keeps the match near-even, leaving the flat win payout to carry the house edge.
        _setStarter = _rng.Next(0, 2) == 0 ? PazaakSeat.Player : PazaakSeat.Dealer;
        _scriptedMain = null;
        StartSet();
    }

    /// <summary>Test seam: start a match from exact hands, an exact main-card sequence, and a chosen starter,
    /// so scenarios (bust, nine-card, tiebreaker, flip, double) can be driven deterministically.</summary>
    internal void StartMatchScripted(List<PazaakCard> playerHand, List<PazaakCard> dealerHand,
        IEnumerable<int> mainValues, PazaakSeat starter = PazaakSeat.Player)
    {
        _playerHand = playerHand;
        _dealerHand = dealerHand;
        PlayerSets = DealerSets = SetNumber = 0;
        LastSetResult = PazaakSetResult.None;
        _setStarter = starter;
        _scriptedMain = new Queue<int>(mainValues);
        StartSet();
    }

    private List<PazaakCard> DealHand(List<PazaakCard> deck)
    {
        var hand = new List<PazaakCard>(PazaakLibrary.HandSize);
        for (int i = 0; i < PazaakLibrary.HandSize && deck.Count > 0; i++)
        {
            int j = _rng.Next(0, deck.Count);
            hand.Add(deck[j]);
            deck.RemoveAt(j);
        }
        return hand;
    }

    private void StartSet()
    {
        SetNumber++;
        _mainShoe = _scriptedMain is null ? PazaakLibrary.MainShoe(_rng) : new List<PazaakCard>();
        _shoeIndex = 0;
        Player.ResetSet();
        Dealer.ResetSet();
        _active = _setStarter;
        _playerPlayedThisTurn = false;
        Phase = PazaakPhase.Dealing;
        RunEngine();
    }

    /// <summary>Advance to the next set after a completed one (or a tie that must be replayed). No-op unless a
    /// set has just finished and the match is still live.</summary>
    public void NextSet()
    {
        if (Phase != PazaakPhase.SetOver) return;
        StartSet();
    }

    // ---- human actions -------------------------------------------------------

    /// <summary>Lay one hand card on the player's table (at most one per turn). <paramref name="positive"/>
    /// picks the sign for a dual, tiebreak or dual-pair card and is ignored for the rest; <paramref name="value"/>
    /// picks which magnitude a dual-pair card plays (its <c>FlipA</c> or <c>FlipB</c>) and is ignored otherwise.</summary>
    public void PlayHandCard(int handIndex, bool positive = true, int value = 0)
    {
        if (!CanPlayHandCard || handIndex < 0 || handIndex >= ActiveHand.Count) return;
        ApplyHandCard(ActiveSide, ActiveHand, handIndex, positive, value);
        _playerPlayedThisTurn = true;
        // A hand card can complete a nine-card win (or a nine-card bust); otherwise the turn continues.
    }

    /// <summary>End the player's turn. Busting (over 20) loses the set here; otherwise the dealer responds.</summary>
    public void EndTurn()
    {
        if (Phase != PazaakPhase.PlayerTurn) return;
        if (ActiveSide.Busted) { SetWinner(Other(_active)); return; }
        HandOffFromPlayer();
    }

    /// <summary>Stand: lock the player's total for the set. Busting counts as a loss.</summary>
    public void Stand()
    {
        if (Phase != PazaakPhase.PlayerTurn) return;
        if (ActiveSide.Busted) { SetWinner(Other(_active)); return; }
        ActiveSide.Stood = true;
        HandOffFromPlayer();
    }

    private void HandOffFromPlayer()
    {
        _playerPlayedThisTurn = false;
        _active = Other(_active);
        Phase = PazaakPhase.Dealing;
        RunEngine();
    }

    // ---- the engine loop -----------------------------------------------------

    private void RunEngine()
    {
        while (true)
        {
            if (Player.Stood && Dealer.Stood) { ResolveSet(null); return; }

            var side = _active == PazaakSeat.Player ? Player : Dealer;
            if (side.Stood) { _active = Other(_active); continue; }

            if (side.Seat == PazaakSeat.Player || TwoPlayers)
            {
                BeginTurn(side);
                if (IsTerminal) return;
                Phase = PazaakPhase.PlayerTurn;
                return;
            }

            // dealer turn
            BeginTurn(Dealer);
            if (IsTerminal) return;
            DealerActs();
            if (IsTerminal) return;
            _active = PazaakSeat.Player;
        }
    }

    private bool IsTerminal => Phase is PazaakPhase.SetOver or PazaakPhase.MatchOver;

    /// <summary>Deal the forced main-deck card at the start of a side's turn, then apply the nine-card rule.</summary>
    private void BeginTurn(PazaakSide side)
    {
        int v = DrawMain();
        side.Table.Add(new PazaakTableCard(PazaakCard.Main(v), v));   // a main card is always positive
        CheckNineCard(side);
    }

    private int DrawMain()
    {
        if (_scriptedMain is not null)
            return _scriptedMain.Count > 0 ? _scriptedMain.Dequeue() : 1;
        if (_shoeIndex >= _mainShoe.Count) { _mainShoe = PazaakLibrary.MainShoe(_rng); _shoeIndex = 0; }
        return _mainShoe[_shoeIndex++].Value;
    }

    private void DealerActs()
    {
        var move = _dealer.Decide(BuildDealerView());
        if (move.PlaysCard && move.PlayIndex < _dealerHand.Count)
        {
            ApplyHandCard(Dealer, _dealerHand, move.PlayIndex, move.Positive, move.Value);
            if (IsTerminal) return;   // nine-card via a played card
        }
        if (Dealer.Busted) { SetWinner(PazaakSeat.Player); return; }
        if (move.Stand) Dealer.Stood = true;
        // otherwise the dealer ends its turn and will draw again on its next one
    }

    private PazaakView BuildDealerView() => new(
        Dealer.Total, Dealer.CardCount, _dealerHand,
        Player.Total, Player.CardCount, Player.Stood);

    /// <summary>Apply a side-deck card to a side's table, mutating existing cards for flip/double, and remove
    /// it from that side's hand. Applies the nine-card rule after placement.</summary>
    private void ApplyHandCard(PazaakSide side, List<PazaakCard> hand, int index, bool positive, int value)
    {
        var card = hand[index];
        switch (card.Kind)
        {
            case PazaakKind.Flip:
                foreach (var tc in side.Table)
                    if (Math.Abs(tc.Effective) == card.FlipA || Math.Abs(tc.Effective) == card.FlipB)
                        tc.Effective = -tc.Effective;
                side.Table.Add(new PazaakTableCard(card, 0));
                break;

            case PazaakKind.Double:
                if (side.Table.Count > 0) side.Table[^1].Effective *= 2;
                side.Table.Add(new PazaakTableCard(card, 0));
                break;

            case PazaakKind.Tiebreak:
                side.Table.Add(new PazaakTableCard(card, card.SignedValue(positive)));
                side.PlayedTiebreak = true;
                break;

            default: // Plus / Minus / Dual / DualPair
                side.Table.Add(new PazaakTableCard(card, card.SignedValue(positive, value)));
                break;
        }
        hand.RemoveAt(index);
        CheckNineCard(side);
    }

    /// <summary>The nine-card rule: a side that fills all nine table slots wins the set outright if it is at
    /// 20 or under, and busts (loses) if it is over.</summary>
    private void CheckNineCard(PazaakSide side)
    {
        if (side.CardCount < PazaakLibrary.MaxTableCards) return;
        SetWinner(side.Total <= PazaakLibrary.Target ? side.Seat : Other(side.Seat));
    }

    // ---- set / match resolution ----------------------------------------------

    private void SetWinner(PazaakSeat winner) => ResolveSet(winner);

    private void ResolveSet(PazaakSeat? forced)
    {
        PazaakSetResult result;
        if (forced is { } w)
        {
            result = w == PazaakSeat.Player ? PazaakSetResult.PlayerWon : PazaakSetResult.DealerWon;
        }
        else
        {
            int pt = Player.Total, dt = Dealer.Total;
            if (pt > dt) result = PazaakSetResult.PlayerWon;
            else if (dt > pt) result = PazaakSetResult.DealerWon;
            else if (Player.PlayedTiebreak && !Dealer.PlayedTiebreak) result = PazaakSetResult.PlayerWon;
            else if (Dealer.PlayedTiebreak && !Player.PlayedTiebreak) result = PazaakSetResult.DealerWon;
            else result = PazaakSetResult.Tie;
        }

        LastSetResult = result;
        if (result == PazaakSetResult.PlayerWon) PlayerSets++;
        else if (result == PazaakSetResult.DealerWon) DealerSets++;
        // a tie changes no score — the set is replayed with the same hands.

        _setStarter = Other(_setStarter);   // alternate who leads the next set

        Phase = (PlayerSets >= SetsToWin || DealerSets >= SetsToWin)
            ? PazaakPhase.MatchOver
            : PazaakPhase.SetOver;
    }

    private static PazaakSeat Other(PazaakSeat s) => s == PazaakSeat.Player ? PazaakSeat.Dealer : PazaakSeat.Player;
}
