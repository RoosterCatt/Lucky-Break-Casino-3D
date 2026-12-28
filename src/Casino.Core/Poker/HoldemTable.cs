namespace Casino.Core.Poker;

/// <summary>One layer of the pot: an amount and the seat indices eligible to win it. A hand with
/// no all-ins has a single pot; each all-in for less than the current bet spawns a side pot.</summary>
public readonly record struct SidePot(decimal Amount, IReadOnlyList<int> EligibleSeats);

/// <summary>The result of a hand: which seats won, how much each gained, and whether it went to a
/// showdown (vs everyone else folding).</summary>
public sealed class HandResult
{
    public required bool WentToShowdown { get; init; }
    public required IReadOnlyDictionary<int, decimal> Winnings { get; init; } // seat index → chips won
    public required IReadOnlyList<SidePot> Pots { get; init; }
}

/// <summary>
/// A No-Limit Texas Hold'em ring (cash-game) table: a human seat plus AI seats, small/big blinds,
/// a rotating button, and full pre-flop/flop/turn/river betting with fold/check/call/bet/raise,
/// min-raise enforcement, all-in side pots, and a showdown that awards each pot to the best hand.
/// The table is a state machine: after every action it settles into either "seat N is to act" or a
/// completed hand. All randomness is injected via <see cref="IRng"/>. No UI, no wallet — the caller
/// wires the human's stack to a wallet and the bots' decisions to <see cref="HoldemBot"/>.
/// </summary>
public sealed class HoldemTable
{
    private readonly IRng _rng;
    private readonly Deck _deck = new();
    private readonly List<PokerSeat> _seats;

    public decimal SmallBlind { get; }
    public decimal BigBlind { get; }

    private readonly List<Card> _board = new(5);
    private decimal _minRaise;           // the minimum legal raise increment for the current street
    private int _lastActorIndex = -1;    // seat that acted most recently (round-closing reference)
    private int _scanStart;              // inclusive seat index to begin searching for the next actor

    public HoldemTable(IEnumerable<PokerSeat> seats, decimal smallBlind, decimal bigBlind, IRng rng)
    {
        _seats = seats.ToList();
        if (_seats.Count < 2) throw new ArgumentException("A table needs at least two seats.");
        SmallBlind = smallBlind;
        BigBlind = bigBlind;
        _rng = rng;
        ButtonIndex = _rng.Next(0, _seats.Count);
    }

    public IReadOnlyList<PokerSeat> Seats => _seats;
    public IReadOnlyList<Card> Board => _board;
    public int ButtonIndex { get; private set; }
    public Street Street { get; private set; } = Street.HandComplete;
    public decimal CurrentBet { get; private set; }
    public int ToActIndex { get; private set; } = -1;

    /// <summary>Total chips in the pot(s) — everything committed across all streets this hand.</summary>
    public decimal Pot => _seats.Sum(s => s.Committed);

    /// <summary>The seat whose turn it is, or null when the hand is complete or running out all-in.</summary>
    public PokerSeat? ToAct => ToActIndex >= 0 ? _seats[ToActIndex] : null;

    /// <summary>Seats with chips to play a hand — the rest are busted and sit out.</summary>
    private IEnumerable<int> FundedSeatIndices() =>
        Enumerable.Range(0, _seats.Count).Where(i => _seats[i].Stack > 0m);

    /// <summary>
    /// Begin a new hand: rotate the button to the next funded seat, clear per-hand state, shuffle,
    /// deal two hole cards to each funded seat, post the blinds and open pre-flop betting. Seats
    /// with no chips sit the hand out.
    /// </summary>
    public HandResult? StartHand()
    {
        var funded = FundedSeatIndices().ToList();
        if (funded.Count < 2)
            throw new InvalidOperationException("Need at least two funded seats to deal a hand.");

        // Reset per-hand state.
        foreach (var s in _seats)
        {
            s.Hole = Array.Empty<Card>();
            s.StreetBet = 0m;
            s.Committed = 0m;
            s.Folded = false;
            s.AllIn = false;
            s.NeedsToAct = false;
        }
        _board.Clear();
        CurrentBet = 0m;
        _lastActorIndex = -1;

        // Move the button to the next funded seat.
        ButtonIndex = NextOccupied(ButtonIndex, funded);

        _deck.Reset();
        _deck.Shuffle(_rng);
        foreach (int i in OrderFrom(NextOccupied(ButtonIndex, funded), funded)) // deal starting SB, one at a time (twice)
            _seats[i].Hole = new[] { _deck.Deal() };
        foreach (int i in OrderFrom(NextOccupied(ButtonIndex, funded), funded))
            _seats[i].Hole = new[] { _seats[i].Hole[0], _deck.Deal() };

        Street = Street.Preflop;
        PostBlinds(funded);
        OpenBetting(firstToActPreflop: true, funded);
        return AdvanceAfterAction();
    }

    private void PostBlinds(List<int> funded)
    {
        int sb = NextOccupied(ButtonIndex, funded);
        int bb = NextOccupied(sb, funded);
        // Heads-up exception: the button is the small blind.
        if (funded.Count == 2) { sb = ButtonIndex; bb = NextOccupied(ButtonIndex, funded); }

        Commit(_seats[sb], SmallBlind);
        Commit(_seats[bb], BigBlind);
        CurrentBet = BigBlind;
        _minRaise = BigBlind;
        _headsUp = funded.Count == 2;
        _sbIndex = sb; _bbIndex = bb;
    }

    private bool _headsUp;
    private int _sbIndex, _bbIndex;

    /// <summary>Take chips from a seat into the pot, capping at their stack (an all-in) and marking
    /// state. Updates their street and hand contributions.</summary>
    private void Commit(PokerSeat s, decimal amount)
    {
        decimal put = Math.Min(amount, s.Stack);
        s.Stack -= put;
        s.StreetBet += put;
        s.Committed += put;
        if (s.Stack == 0m) s.AllIn = true;
    }

    private void OpenBetting(bool firstToActPreflop, List<int> funded)
    {
        foreach (var s in _seats) s.NeedsToAct = s.CanAct;
        _lastActorIndex = -1;

        // Pre-flop action starts left of the big blind (heads-up: the SB/button). Post-flop it
        // starts left of the button (the small-blind seat).
        _scanStart = firstToActPreflop
            ? (_headsUp ? _sbIndex : NextOccupied(_bbIndex, funded))
            : NextOccupied(ButtonIndex, funded);
    }

    /// <summary>The legal options for the seat currently to act.</summary>
    public ActionOptions Options()
    {
        if (ToAct is not { } s) throw new InvalidOperationException("No seat is to act.");
        decimal toCall = Math.Min(CurrentBet - s.StreetBet, s.Stack);
        bool canCheck = CurrentBet - s.StreetBet <= 0m;
        bool canCall = toCall > 0m;
        // Raising: the smallest full raise takes the bet to CurrentBet + the last raise size, capped
        // by the shove. A player who can't reach a full raise may still shove for their whole stack.
        decimal maxRaiseTo = s.StreetBet + s.Stack;
        decimal minRaiseTo = Math.Min(CurrentBet + _minRaise, maxRaiseTo);
        bool canRaise = s.Stack > toCall; // has chips beyond a call
        return new ActionOptions(
            CanFold: true,
            CanCheck: canCheck,
            CanCall: canCall,
            CallAmount: toCall,
            CanRaise: canRaise,
            MinRaiseTo: minRaiseTo,
            MaxRaiseTo: maxRaiseTo);
    }

    /// <summary>Apply the current seat's action and advance the state machine. Returns a
    /// <see cref="HandResult"/> when the hand ends, otherwise null (another seat is now to act,
    /// or the board is running out all-in — check <see cref="Street"/>/<see cref="ToAct"/>).</summary>
    public HandResult? Act(PokerAction action)
    {
        if (ToAct is not { } s) throw new InvalidOperationException("No seat is to act.");
        var opt = Options();

        switch (action.Type)
        {
            case PokerActionType.Fold:
                s.Folded = true;
                break;

            case PokerActionType.Check:
                if (!opt.CanCheck) throw new InvalidOperationException("Cannot check facing a bet.");
                break;

            case PokerActionType.Call:
                if (!opt.CanCall) throw new InvalidOperationException("Nothing to call.");
                Commit(s, opt.CallAmount);
                break;

            case PokerActionType.Bet:
            case PokerActionType.Raise:
            {
                if (!opt.CanRaise) throw new InvalidOperationException("Cannot raise.");
                decimal to = action.ToAmount;
                bool isShove = to >= opt.MaxRaiseTo;
                if (isShove) to = opt.MaxRaiseTo;
                else if (to < opt.MinRaiseTo)
                    throw new InvalidOperationException($"Raise must be to at least {opt.MinRaiseTo}.");

                decimal raiseSize = to - CurrentBet;                 // how much this raises the bet by
                Commit(s, to - s.StreetBet);                         // top up this street's contribution to `to`
                bool fullRaise = raiseSize >= _minRaise;             // a short all-in doesn't reopen betting
                if (fullRaise) _minRaise = raiseSize;
                CurrentBet = Math.Max(CurrentBet, s.StreetBet);
                if (fullRaise)
                    foreach (var o in _seats) if (o != s && o.CanAct) o.NeedsToAct = true; // others owe a response
                break;
            }
        }

        s.NeedsToAct = false;
        _lastActorIndex = ToActIndex;
        _scanStart = (ToActIndex + 1) % _seats.Count;
        return AdvanceAfterAction();
    }

    /// <summary>Drive the state machine after an action: end the hand if only one player remains,
    /// pass action to the next seat that owes a turn, or close the street and deal the next one —
    /// running the board out to showdown when no one can act any more.</summary>
    private HandResult? AdvanceAfterAction()
    {
        while (true)
        {
            var contesting = _seats.Where(x => x.InHand).ToList();
            if (contesting.Count <= 1)
                return EndByFold(contesting.Count == 1 ? _seats.IndexOf(contesting[0]) : -1);

            int next = FirstNeedingToAct(_scanStart);
            if (next >= 0) { ToActIndex = next; return null; }

            // Betting for this street is closed — nobody still owes a turn.
            if (Street == Street.River) return Showdown();

            DealNextStreet();
            var funded = FundedSeatIndices().ToList();
            OpenBetting(firstToActPreflop: false, funded);
            // If nobody can act (everyone remaining is all-in), the loop deals the next street
            // and eventually reaches showdown.
        }
    }

    /// <summary>First seat that can and still needs to act, scanning clockwise from
    /// <paramref name="startInclusive"/>, or -1 if the street's betting is closed.</summary>
    private int FirstNeedingToAct(int startInclusive)
    {
        for (int step = 0; step < _seats.Count; step++)
        {
            int i = (startInclusive + step) % _seats.Count;
            if (_seats[i].CanAct && _seats[i].NeedsToAct) return i;
        }
        return -1;
    }

    private void DealNextStreet()
    {
        foreach (var s in _seats) s.StreetBet = 0m;
        CurrentBet = 0m;
        _minRaise = BigBlind;
        _lastActorIndex = -1;

        switch (Street)
        {
            case Street.Preflop:
                _deck.Burn(); _board.Add(_deck.Deal()); _board.Add(_deck.Deal()); _board.Add(_deck.Deal());
                Street = Street.Flop;
                break;
            case Street.Flop:
                _deck.Burn(); _board.Add(_deck.Deal());
                Street = Street.Turn;
                break;
            case Street.Turn:
                _deck.Burn(); _board.Add(_deck.Deal());
                Street = Street.River;
                break;
        }
    }

    private HandResult EndByFold(int winnerIndex)
    {
        decimal pot = Pot;
        var winnings = new Dictionary<int, decimal>();
        if (winnerIndex >= 0)
        {
            _seats[winnerIndex].Stack += pot;
            winnings[winnerIndex] = pot; // gross chips pushed to the seat (caller nets vs Committed)
        }
        Street = Street.HandComplete;
        ToActIndex = -1;
        return new HandResult
        {
            WentToShowdown = false,
            Winnings = winnings,
            Pots = new[] { new SidePot(pot, winnerIndex >= 0 ? new[] { winnerIndex } : Array.Empty<int>()) }
        };
    }

    private HandResult Showdown()
    {
        // Make sure the whole board is out (e.g. an all-in run-out from an earlier street).
        while (_board.Count < 5)
        {
            if (_board.Count == 0) { _deck.Burn(); _board.Add(_deck.Deal()); _board.Add(_deck.Deal()); _board.Add(_deck.Deal()); }
            else { _deck.Burn(); _board.Add(_deck.Deal()); }
        }

        Street = Street.Showdown;
        var pots = BuildSidePots(_seats);
        var winnings = DistributeAtShowdown(_seats, _board, ButtonIndex, pots);

        Street = Street.HandComplete;
        ToActIndex = -1;
        return new HandResult { WentToShowdown = true, Winnings = winnings, Pots = pots };
    }

    /// <summary>
    /// Award each pot to the best hand(s) among its eligible (non-folded) seats — splitting ties to
    /// the cent and pushing any odd remainder to the first winner clockwise from the button — and
    /// credit the winnings to those seats' stacks. Pure but for the stack mutation; returns the gross
    /// chips pushed to each seat. Static and self-contained so pot distribution can be unit-tested
    /// with hand-built seats and a fixed board.
    /// </summary>
    public static IReadOnlyDictionary<int, decimal> DistributeAtShowdown(
        IReadOnlyList<PokerSeat> seats, IReadOnlyList<Card> board, int buttonIndex,
        IReadOnlyList<SidePot> pots)
    {
        var winnings = new Dictionary<int, decimal>();
        var values = new Dictionary<int, HandValue>();
        for (int i = 0; i < seats.Count; i++)
            if (seats[i].InHand)
                values[i] = HandEvaluator.Evaluate(seats[i].Hole.Concat(board).ToList());

        foreach (var pot in pots)
        {
            var eligible = pot.EligibleSeats.Where(i => seats[i].InHand).ToList();
            if (eligible.Count == 0) continue;
            HandValue best = eligible.Select(i => values[i]).Max();
            var winners = eligible.Where(i => values[i].CompareTo(best) == 0).ToList();

            decimal share = Math.Floor(pot.Amount / winners.Count * 100m) / 100m; // even split to the cent
            decimal distributed = 0m;
            foreach (int w in winners)
            {
                seats[w].Stack += share;
                winnings[w] = winnings.GetValueOrDefault(w) + share;
                distributed += share;
            }
            decimal remainder = pot.Amount - distributed; // odd chips to the first winner off the button
            if (remainder > 0m)
            {
                int first = winners.OrderBy(i => ClockwiseDistanceFromButton(i, buttonIndex, seats.Count)).First();
                seats[first].Stack += remainder;
                winnings[first] = winnings.GetValueOrDefault(first) + remainder;
            }
        }
        return winnings;
    }

    private static int ClockwiseDistanceFromButton(int seat, int buttonIndex, int seatCount)
    {
        int d = (seat - buttonIndex) % seatCount;
        return d < 0 ? d + seatCount : d;
    }

    /// <summary>
    /// Split every seat's total contribution into main and side pots. Chips from folded seats are
    /// dead money in the pot but their seats are never eligible to win. Pure and static so the
    /// layering can be unit-tested directly.
    /// </summary>
    public static IReadOnlyList<SidePot> BuildSidePots(IReadOnlyList<PokerSeat> seats)
    {
        var levels = seats.Where(s => s.Committed > 0m).Select(s => s.Committed).Distinct().OrderBy(x => x).ToList();
        var pots = new List<SidePot>();
        decimal prev = 0m;
        foreach (decimal level in levels)
        {
            decimal layerPer = level - prev;
            var contributors = Enumerable.Range(0, seats.Count).Where(i => seats[i].Committed >= level).ToList();
            decimal amount = layerPer * contributors.Count;
            if (amount <= 0m) { prev = level; continue; }
            var eligible = contributors.Where(i => seats[i].InHand).ToList();
            pots.Add(new SidePot(amount, eligible));
            prev = level;
        }

        // Merge adjacent pots with identical eligibility (cosmetic — a single main pot when no all-ins).
        var merged = new List<SidePot>();
        foreach (var p in pots)
        {
            if (merged.Count > 0 && merged[^1].EligibleSeats.SequenceEqual(p.EligibleSeats))
                merged[^1] = merged[^1] with { Amount = merged[^1].Amount + p.Amount };
            else
                merged.Add(p);
        }
        return merged;
    }

    // ---- seat ordering helpers -----------------------------------------------------------

    /// <summary>The next occupied (funded) seat clockwise after <paramref name="index"/>.</summary>
    private int NextOccupied(int index, List<int> funded)
    {
        for (int step = 1; step <= _seats.Count; step++)
        {
            int i = (index + step) % _seats.Count;
            if (funded.Contains(i)) return i;
        }
        return index;
    }

    /// <summary>Funded seat indices in clockwise order starting at <paramref name="start"/>.</summary>
    private IEnumerable<int> OrderFrom(int start, List<int> funded)
    {
        int i = start;
        for (int c = 0; c < funded.Count; c++)
        {
            yield return i;
            i = NextOccupied(i, funded);
        }
    }
}
