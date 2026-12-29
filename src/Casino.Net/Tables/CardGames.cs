using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Blackjack;
using Casino.Core.Pazaak;
using Casino.Core.Poker;
using Casino.Core.Training;
using Casino.Core.Training.Live;

namespace Casino.Net
{
    /// <summary>
    /// One box for each seat, all against the same dealer. Act: A = <see cref="Hit"/> .. <see cref="Surrender"/> in the phase Turns,
    /// <see cref="Insure"/> or <see cref="NoInsurance"/> in the phase Insurance. With <see cref="Patient"/> a player who is alone at the table is not hurried and may
    /// bet on a second circle (A = 1), as in single player. State: Numbers = shoe number, cards left / 100, cards left % 100, running Hi-Lo count + 128, all as before
    /// the first card of the running round; Seats[i].Numbers = the circle of each hand.
    /// </summary>
    public sealed partial class SharedBlackjack : BetTable
    {
        public const int Hit = 1, Stand = 2, Double = 3, Split = 4, Surrender = 5, Insure = 6, NoInsurance = 7, HouseShuffles = 8; public const decimal MaxBet = 500;
        private readonly BlackjackRules _rules; private BlackjackGame? _game; private readonly List<int> _box = new List<int>(), _circle = new List<int>(); private readonly decimal[] _insured; private readonly bool[] _answered; private readonly int[][] _outcome; public double CardTime = 1; public bool Patient; private bool _solo, _fresh, _first; private int _shoes; private LiveCountSession? _count; private int _left, _running;
        public SharedBlackjack(string id, BlackjackRules rules, int seats = 5) : base(id, TableKind.Blackjack, rules.DeckCount == 1 ? Math.Min(seats, 5) : Math.Min(seats, 7)) { _rules = rules; _insured = new decimal[Seats.Length]; _answered = new bool[Seats.Length]; _outcome = new int[Seats.Length][]; }

        internal override string? Allowed(Seat s, TableAct a) => a.A != 0 && !(Patient && a.A == 1) || a.B != 0 ? "No such bet" : a.A == 1 && Seats.Any(x => x.Taken && x != s) ? "One circle each while friends play" : a.A == 1 && Near(Seats.Length, s.No, k => !Seats[k].Taken && _house[k] == null) < 0 ? "No free circle" : a.Amount < 1 || Limit <= 0 && a.Amount > MaxBet ? "Bet $1 to $500" : null;
        private Seat? Now => _game?.CurrentHand is { } h ? Seats[_box[h.BoxIndex]] : null;
        private List<BlackjackHand> Hands(Seat s) => _game == null || !_box.Contains(s.No) ? new List<BlackjackHand>() : _game.Hands.Where(h => _box[h.BoxIndex] == s.No).ToList();
        private decimal Insurance(Seat s) => decimal.Round(Hands(s).Sum(h => h.Bet) * .5m, 2, MidpointRounding.AwayFromZero);

        /// <summary>The house wants a new shoe before the next round.</summary>
        public void Shuffle() => _fresh = true;
        private bool One() { int n = 0; foreach (var s in Seats) if (s.Taken) { if (s.Alone) return false; n++; } return n == 1; }
        internal override void SatDown(Seat s) { if (Open) foreach (var o in Seats) if (o != s && o.Bets.TryGetValue((1, 0), out decimal two)) { Release(o, two); o.Bets.Remove((1, 0)); o.Ready = false; } }

        internal override string? Do(Seat s, TableAct a)
        {
            if (Patient && Phase == TablePhase.Result && a.Op == TableOp.Ready) { s.Ready = a.A == 1; return null; }
            if (Patient && Open && a.Op == TableOp.Act && a.A == HouseShuffles) { _fresh = true; return null; }
            if (Patient && a.Op == TableOp.Act && a.A == Hurry) { _quick = true; if (Phase == TablePhase.Turns && Now is { } n && House(n)) Shorten(.05); return null; }
            if (Phase == TablePhase.Insurance)
            {
                if (a.Op != TableOp.Act || a.A != Insure && a.A != NoInsurance) return "Insurance: yes or no"; if (!_box.Contains(s.No) || _answered[s.No]) return "Not your turn";
                if (a.A == Insure) { decimal m = Insurance(s); if (!Hold(s, m)) return "Not enough money"; _insured[s.No] = m; }
                _answered[s.No] = true; s.Did = a.A; return null;
            }
            if (Phase != TablePhase.Turns) return base.Do(s, a);
            if (a.Op != TableOp.Act || a.A < Hit || a.A > Surrender) return "Not possible now"; if (Now != s) return "Not your turn";
            var act = (BlackjackAction)(a.A - 1); if (!_game!.ActionOptions().Contains(act)) return "Not possible with this hand";
            decimal more = act == BlackjackAction.Double || act == BlackjackAction.Split ? _game.CurrentHand!.Bet : 0; if (!Hold(s, more)) return "Not enough money";
            _game.Act(act); s.Did = a.A; Turn(); return null;
        }
        private void Turn()
        {
            if (_game!.Phase == BlackjackPhase.PlayerActions) { bool first = _first; _first = false; Enter(TablePhase.Turns, House(Now!) ? Thinks(first) : TurnTime); }
            else Enter(TablePhase.Running, Math.Max(.01, CardTime * Math.Max(1, _game.Dealer.Cards.Count - 1)));
        }
        internal override void Check()
        {
            if (Open) GuestBets(false); bool solo = Patient && One(); if (solo) { _solo = true; Unhurried(); return; } if (_solo) { _solo = false; double t = Phase == TablePhase.Betting ? BetTime : Phase == TablePhase.Insurance ? Math.Min(12, TurnTime) : Phase == TablePhase.Turns ? TurnTime : Phase == TablePhase.Result ? ResultTime : 0; if (Until == 0 && t > 0) Shorten(t); }
            if (Patient && Phase == TablePhase.Result && Seats.All(x => !x.Taken || x.Alone || x.Ready)) Shorten(0);
            base.Check(); if (Phase == TablePhase.Turns && Now!.Alone) Shorten(AloneTime);
            if (Phase == TablePhase.Insurance && _box.All(b => _answered[b] || Seats[b].Alone)) Shorten(0);
        }
        /// <summary>Alone at the table: no clock, the player's own button goes on.</summary>
        private void Unhurried()
        {
            var s = Seats.First(x => x.Taken); if (Open) { if (!HasBets(s)) { if (Phase == TablePhase.Betting) Enter(TablePhase.Waiting, 0, false); return; } if (Phase == TablePhase.Waiting) Enter(TablePhase.Betting, 0, false); }
            bool go = Phase == TablePhase.Betting || Phase == TablePhase.Result ? s.Ready : Phase == TablePhase.Insurance && _box.All(b => _answered[b]); if (Phase == TablePhase.Running || Phase == TablePhase.Turns && House(Now!) || Phase == TablePhase.Result && !_box.Contains(s.No)) return; if (go) Shorten(0); else if (Until != 0) { Until = 0; Dirty = true; }
        }
        private void See(BlackjackHand h) { foreach (var c in h.Cards) _count!.Observe(c); }
        private void Reckon() { _left = _game!.Shoe.Remaining; _running = (int)Math.Round(_count!.RunningCount); }
        internal override void Next()
        {
            switch (Phase)
            {
                case TablePhase.Betting:
                    GuestBets(true); if (Seats.All(s => s.Bets.Count == 0)) { Enter(TablePhase.Waiting, 0); return; } _first = true;
                    Round++; _box.Clear(); _circle.Clear(); foreach (var s in Seats) { s.Ready = false; s.Staked = s.Returned = 0; s.Did = 0; _insured[s.No] = 0; _answered[s.No] = House(s); _outcome[s.No] = Array.Empty<int>(); foreach (var b in s.Bets.Keys.OrderBy(k => k.a)) { _box.Add(s.No); _circle.Add(b.a); } }
                    _game ??= new BlackjackGame(_rules, new Shoe(_rules.DeckCount, _rules.ReshuffleThreshold), Rng); _count ??= new LiveCountSession(CountSystem.HiLo, _rules.DeckCount);
                    if (_fresh) { _fresh = false; _game = new BlackjackGame(_rules, new Shoe(_rules.DeckCount, _rules.ReshuffleThreshold), Rng); } if (_game.Shoe.ShouldShuffleForNewRound) { _shoes = (_shoes + 1) % 200; _count.NewShoe(); _left = _rules.DeckCount * 52; _running = (int)Math.Round(_count.RunningCount); } else Reckon();
                    _game.Start(_box.Select((b, i) => Seats[b].Bets[(_circle[i], 0)]).ToList());
                    if (_game.InsuranceOffered) Enter(TablePhase.Insurance, Math.Min(12, TurnTime)); else Turn(); break;
                case TablePhase.Insurance: _game!.TakeInsurance(false); Turn(); break; // each seat's own insurance is kept here and settled below by the same rules
                case TablePhase.Turns: { var s = Now!; var act = _house[s.No] is { } g ? Decides(g) : BlackjackAction.Stand; _game!.Act(act); s.Did = 1 + (int)act; Turn(); break; }
                case TablePhase.Running:
                    foreach (int b in _box.Distinct()) { var s = Seats[b]; var r = BlackjackMath.Settle(_rules, _game!.Dealer, Hands(s), _insured[b] > 0, _insured[b]); if (House(s)) { s.Staked = r.TotalStaked; s.Returned = r.TotalReturned; } else Book(s, r.TotalStaked, r.TotalReturned); _outcome[b] = r.Hands.Select(h => 1 + (int)h.Outcome).ToArray(); }
                    foreach (var h in _game!.Hands) See(h); See(_game.Dealer); Reckon(); Enter(TablePhase.Result, ResultTime); break;
                case TablePhase.Result: Tidy(); _game!.Reset(); _box.Clear(); foreach (var s in Seats) s.Ready = false; FreeSeats(); GuestsGo(); Enter(TablePhase.Waiting, 0); break;
            }
        }
        internal override double Run() => 0;
        internal override void Pay() { }
        internal override void Clear() { _game = null; _count = null; _box.Clear(); }
        internal override void Describe(TableState t, int viewer)
        {
            t.Rules = _rules.Id; for (int i = 0; i < Seats.Length; i++) t.Seats[i].Bot = _house[i] != null; if (_count != null) { t.Numbers.Add(_shoes); t.Numbers.Add(_left / 100); t.Numbers.Add(_left % 100); t.Numbers.Add(Math.Max(0, Math.Min(255, _running + 128))); } if (_game == null || _box.Count == 0) return;
            for (int i = 0; i < _game.Dealer.Cards.Count; i++) t.Dealer.Add(i == 1 && _game.HoleCardHidden ? Cards.Back : Cards.Code(_game.Dealer.Cards[i]));
            foreach (int b in _box.Distinct())
            {
                int k = 0; t.Seats[b].Numbers.Clear(); foreach (var h in Hands(Seats[b])) { t.Seats[b].Numbers.Add(_circle[h.BoxIndex]); bool turn = h == _game.CurrentHand; if (turn && Phase == TablePhase.Turns) { t.Turn = b; t.TurnHand = k; } t.Seats[b].Hands.Add(new HandState { Cards = h.Cards.Select(Cards.Code).ToList(), Bet = h.Bet, Done = h.IsResolved, Doubled = h.IsDoubled, Surrendered = h.IsSurrendered, Outcome = Phase == TablePhase.Result && k < _outcome[b].Length ? _outcome[b][k] : 0 }); k++; }
                if (Seats[b].Player != viewer || Seats[b].Leaving) continue;
                if (Phase == TablePhase.Insurance && !_answered[b]) { t.Call = Insurance(Seats[b]); t.Choices.Add(NoInsurance); if (Seats[b].Account.Free >= t.Call) t.Choices.Add(Insure); }
                if (t.Turn == b) { t.Call = _game.CurrentHand!.Bet; foreach (var o in _game.ActionOptions()) if (o != BlackjackAction.Double && o != BlackjackAction.Split || Seats[b].Account.Free >= t.Call) t.Choices.Add(1 + (int)o); }
            }
        }
    }

    /// <summary>
    /// Everybody plays the same board against the same dealer and decides at the same time. Bet: Amount = ante (the blind is the same), B = 1 with the Trips bet.
    /// Act: A = <see cref="Check_"/>, <see cref="Raise"/> with B = 4, 3, 2 or 1 times, <see cref="Fold"/>. The hole cards of the others stay hidden until the end.
    /// </summary>
    public sealed class SharedUltimate : BetTable
    {
        public const int Check_ = 1, Raise = 2, Fold = 3; public const decimal MaxAnte = 500; private const int Ante = 0, Blind = 1, Trips = 2, Play = 3;
        private sealed class Hand { public Card[] Hole = Array.Empty<Card>(); public decimal Play; public bool Folded, Done, Answered; }
        private readonly Hand?[] _hands; private Card[] _dealer = Array.Empty<Card>(); private readonly List<Card> _board = new List<Card>(); private int _street; public double ShowTime = 5;
        public SharedUltimate(string id, int seats = 5) : base(id, TableKind.Ultimate, Math.Min(seats, 7)) { _hands = new Hand?[Seats.Length]; }
        internal override string? Allowed(Seat s, TableAct a) => null;

        internal override string? Bet(Seat s, TableAct a)
        {
            if (a.A != 0 || a.B > 1) return "No such bet"; decimal ante = a.Amount, trips = a.B == 1 ? ante : 0; if (ante == 0) { TakeBack(s); return null; }
            if (ante < 1 || ante > MaxAnte) return "Ante is $1 to $500"; if (s.Account.Free + s.Held < ante * 6 + trips) return "Keep 4 times the ante for later";
            TakeBack(s); Hold(s, ante * 2 + trips); s.Bets[(Ante, 0)] = ante; s.Bets[(Blind, 0)] = ante; if (trips > 0) s.Bets[(Trips, 0)] = trips; return null;
        }
        internal override string? Do(Seat s, TableAct a)
        {
            if (Phase != TablePhase.Turns) return base.Do(s, a); var h = _hands[s.No]; if (a.Op != TableOp.Act) return "Not possible now"; if (h == null || h.Done || h.Answered) return "Not your turn";
            switch (a.A)
            {
                case Check_: if (_street == 2) return "Raise or fold"; break;
                case Raise: { if (!(_street == 0 && (a.B == 3 || a.B == 4) || _street == 1 && a.B == 2 || _street == 2 && a.B == 1)) return "Not this raise"; decimal m = s.Bets[(Ante, 0)] * a.B; if (!Hold(s, m)) return "Not enough money"; h.Play = m; s.Bets[(Play, 0)] = m; h.Done = true; break; }
                case Fold: if (_street != 2) return "Check instead"; h.Folded = h.Done = true; break;
                default: return "Not possible now";
            }
            h.Answered = true; s.Did = a.A; return null;
        }
        private bool Waits(Seat s) => _hands[s.No] is { Done: false, Answered: false };
        internal override void Check() { base.Check(); if (Phase != TablePhase.Turns) return; var w = Seats.Where(Waits).ToList(); if (w.Count == 0) Shorten(0); else if (w.All(s => s.Alone)) Shorten(AloneTime); }
        internal override void Next()
        {
            switch (Phase)
            {
                case TablePhase.Betting:
                    Round++; var deck = new Deck(); deck.Shuffle(Rng); foreach (var s in Seats) { s.Ready = false; s.Staked = s.Returned = 0; s.Did = 0; _hands[s.No] = s.Bets.Count > 0 ? new Hand { Hole = new[] { deck.Deal(), deck.Deal() } } : null; }
                    _dealer = new[] { deck.Deal(), deck.Deal() }; _board.Clear(); deck.Burn(); _board.AddRange(deck.Deal(3)); deck.Burn(); _board.Add(deck.Deal()); deck.Burn(); _board.Add(deck.Deal()); _street = 0; Enter(TablePhase.Turns, TurnTime); break;
                case TablePhase.Turns:
                    foreach (var s in Seats) if (Waits(s) && _street == 2) { _hands[s.No]!.Folded = _hands[s.No]!.Done = true; s.Did = Fold; }
                    foreach (var h in _hands) if (h != null) h.Answered = false;
                    if (_street == 2 || _hands.All(h => h == null || h.Done)) { _street = 3; Enter(TablePhase.Running, ShowTime); } else { _street++; Enter(TablePhase.Turns, TurnTime); } break;
                case TablePhase.Running:
                    foreach (var s in Seats) if (_hands[s.No] is { } h) { decimal a = s.Bets[(Ante, 0)]; s.Bets.TryGetValue((Trips, 0), out decimal t); var r = UltimateHoldem.SettleHand(h.Hole, _dealer, _board, a, a, h.Play, t, h.Folded); Book(s, r.TotalStaked, r.TotalReturned); }
                    Enter(TablePhase.Result, ResultTime); break;
                case TablePhase.Result: Tidy(); Clear(); FreeSeats(); Enter(TablePhase.Waiting, 0); break;
            }
        }
        internal override double Run() => 0;
        internal override void Pay() { }
        internal override void Clear() { Array.Clear(_hands, 0, _hands.Length); _board.Clear(); _dealer = Array.Empty<Card>(); }
        internal override void Describe(TableState t, int viewer)
        {
            if (_dealer.Length == 0) return; bool open = Phase == TablePhase.Running || Phase == TablePhase.Result;
            t.Dealer.AddRange(_dealer.Select(c => open ? Cards.Code(c) : Cards.Back)); for (int i = 0; i < 5; i++) t.Board.Add(open || i < (_street == 0 ? 0 : _street == 1 ? 3 : 5) ? Cards.Code(_board[i]) : Cards.Back);
            foreach (var s in Seats)
            {
                var h = _hands[s.No]; if (h == null) continue; bool mine = s.Player == viewer && !s.Leaving; t.Seats[s.No].Out = h.Folded;
                t.Seats[s.No].Hands.Add(new HandState { Cards = h.Hole.Select(c => mine || open && !h.Folded ? Cards.Code(c) : Cards.Back).ToList(), Bet = h.Play, Done = h.Done || h.Answered });
                if (mine && Phase == TablePhase.Turns && Waits(s)) { if (_street < 2) t.Choices.Add(Check_); if (s.Account.Free >= s.Bets[(Ante, 0)] * (_street == 0 ? 3 : _street == 1 ? 2 : 1)) t.Choices.Add(Raise); if (_street == 2) t.Choices.Add(Fold); t.Call = s.Bets[(Ante, 0)]; }
            }
        }
    }

    /// <summary>
    /// No-limit Hold'em against each other. Bots of the house sit on the empty seats. A player's stack is the free money, as in the game for one.
    /// Act: A = <see cref="Fold"/>, <see cref="Check_"/>, <see cref="Call"/>, <see cref="Raise"/> (Amount = raise to; also the first bet).
    /// In the phase Betting the next hand is about to start. Everybody sees only their own cards until the showdown.
    /// TableState.Acts is the hand so far, blinds included, so that every screen can play it step by step. With <see cref="Patient"/> only who said Ready gets cards;
    /// the first one starts the clock (PauseTime) for the others, and who plays without friends is not hurried.
    /// </summary>
    public sealed class SharedHoldem : SharedTable
    {
        public const int Fold = 1, Check_ = 2, Call = 3, Raise = 4, /* only in Acts */ Blind = 5, Bet = 6, /* the house plays on at once, for somebody who has folded */ Hurry = 8;
        public static readonly string[] BotNames = { "Ruby", "Vance", "Marlene", "Slick", "Bishop", "Coco" };
        private readonly string[] _names; private readonly bool[] _human; private readonly List<ActState> _acts = new List<ActState>(); private bool _quick; public bool Patient; /// <summary>Time for the cards on the way: a new hand, a new street.</summary>
        public double DealTime = 0, StreetTime = 0;
        private readonly decimal _small, _big; private readonly bool _bots; private HoldemTable? _table; private HandResult? _result; private readonly bool[] _in; private bool _playing; public double PauseTime = 4, BotTime = 1.4, ShowTime = 3;
        public const decimal BotStack = 100;
        public SharedHoldem(string id, decimal small = .5m, decimal big = 1, bool bots = true, int seats = 6, string[]? names = null) : base(id, TableKind.Holdem, Math.Min(seats, 9)) { _small = small; _big = big; _bots = bots; _in = new bool[Seats.Length]; _human = new bool[Seats.Length]; _names = (names ?? BotNames).ToArray(); }

        private bool CanPlay(Seat s) => s.Taken && !s.Alone && s.Account.Free >= _big;
        private bool Wants(Seat s) => CanPlay(s) && (!Patient || s.Ready);
        /// <summary>What is not in the pot goes along at once: who has left only checks or folds.</summary>
        internal override bool TakeOff(Seat s) { if (!_playing || !_in[s.No]) return true; decimal put = _table!.Seats[s.No].Committed; if (s.Held > put) Release(s, s.Held - put); return false; }
        internal override void SatDown(Seat s) { _human[s.No] = true; NewTable(); }
        private void NewTable() { if (_table != null) return; if (_bots && Patient) for (int i = _names.Length - 1; i > 0; i--) { int k = Rng.Next(0, i + 1); (_names[i], _names[k]) = (_names[k], _names[i]); } _table = new HoldemTable(Seats.Select(s => new PokerSeat(_names[s.No % _names.Length], _bots ? BotStack : 0, false)), _small, _big, Rng); }
        private void Regular(int no) { var p = _table!.Seats[no]; p.Name = _names[no % _names.Length]; p.BuyIn(BotStack); _human[no] = false; Dirty = true; }
        private bool One() { int n = 0; foreach (var s in Seats) if (s.Taken && !s.Alone) n++; return n == 1; }
        internal override string? Do(Seat s, TableAct a)
        {
            if (Phase == TablePhase.Waiting || Phase == TablePhase.Betting || Patient && Phase == TablePhase.Result) { if (a.Op != TableOp.Ready) return "Wait for the next hand"; if (Patient && a.A == 1 && s.Account.Free < _big) return "Not enough money"; s.Ready = a.A == 1; return null; }
            if (Patient && Phase == TablePhase.Turns && a.Op == TableOp.Act && a.A == Hurry) { foreach (var x in Seats) if (_in[x.No] && !_table!.Seats[x.No].Folded) return null; _quick = true; if (!_in[_table!.ToActIndex]) Shorten(.05); return null; }
            if (Phase != TablePhase.Turns || a.Op != TableOp.Act) return "Not possible now"; if (_table!.ToActIndex != s.No || !_in[s.No]) return "Not your turn"; var o = _table.Options();
            switch (a.A)
            {
                case Fold: if (o.CanCheck) return "Checking is free"; Play(PokerAction.Fold); return null; // giving up an uncalled bet would also make HoldemTable lose the chips nobody can win
                case Check_: if (!o.CanCheck) return "You have to call or fold"; Play(PokerAction.Check); return null;
                case Call: if (!o.CanCall) return "Nothing to call"; Play(PokerAction.Call); return null;
                case Raise: if (!o.CanRaise) return "You cannot raise"; if (a.Amount < o.MinRaiseTo || a.Amount > o.MaxRaiseTo) return "Raise to " + o.MinRaiseTo + " at least"; Play(PokerAction.Raise(a.Amount)); return null;
                default: return "Not possible now";
            }
        }
        private void Play(PokerAction act)
        {
            int n = _table!.ToActIndex; var s = Seats[n]; var o = _table.Options(); s.Did = act.Type == PokerActionType.Fold ? Fold : act.Type == PokerActionType.Check ? Check_ : act.Type == PokerActionType.Call ? Call : Raise; s.DidAmount = s.Did == Call ? o.CallAmount : s.Did == Raise ? Math.Min(act.ToAmount, o.MaxRaiseTo) : 0;
            var p = _table.ToAct!; decimal had = p.Stack; int street = _table.Board.Count; var log = new ActState { Seat = n, Did = s.Did == Raise && o.IsOpeningBet ? Bet : s.Did, Board = street, To = s.Did == Raise ? s.DidAmount : p.StreetBet + (s.Did == Call ? o.CallAmount : 0) }; log.Put = log.To - p.StreetBet; log.AllIn = log.Put > 0 && log.Put == had;
            var r = _table.Act(act); _acts.Add(log); After(r, _table.Board.Count > street ? StreetTime : 0);
        }
        private void After(HandResult? r, double extra)
        {
            _result = r; if (r != null) { Enter(TablePhase.Running, ShowTime); return; }
            int n = _table!.ToActIndex; Enter(TablePhase.Turns, _in[n] ? TurnTime + extra : _quick ? .05 : BotTime * (.6 + Rng.NextDouble()) + extra);
        }
        internal override void Check()
        {
            if (Phase == TablePhase.Turns) { int n = _table!.ToActIndex; if (!_in[n]) return; if (Seats[n].Alone) Shorten(AloneTime); else if (Patient && One()) { if (Until > 0) { Until = 0; Dirty = true; } } else if (Until == 0) Shorten(TurnTime); return; }
            if (Patient && Phase == TablePhase.Result && Seats.Any(Wants) && Seats.All(s => !CanPlay(s) || s.Ready)) { Shorten(0); return; }
            if (Phase != TablePhase.Waiting && Phase != TablePhase.Betting) return; if (_bots && _table != null) foreach (var s in Seats) if (!s.Taken && _human[s.No]) Regular(s.No);
            var players = Seats.Where(CanPlay).ToList(); bool enough = Seats.Count(Wants) >= (_bots ? 1 : 2);
            if (!enough) { if (Phase == TablePhase.Betting) Enter(TablePhase.Waiting, 0, false); return; }
            if (Phase == TablePhase.Waiting) Enter(TablePhase.Betting, PauseTime, false); if (players.All(s => s.Ready)) Shorten(.25);
        }
        internal override void Next()
        {
            switch (Phase)
            {
                case TablePhase.Betting:
                    if (Seats.Count(Wants) < (_bots ? 1 : 2)) { Enter(TablePhase.Waiting, 0); return; }
                    NewTable(); Round++; _acts.Clear(); _quick = false; _playing = true; _result = null;
                    foreach (var s in Seats)
                    {
                        var p = _table!.Seats[s.No]; _in[s.No] = Wants(s); s.Ready = false; s.Did = 0; s.DidAmount = 0; s.Staked = s.Returned = 0;
                        if (_in[s.No]) { decimal stack = Math.Floor(s.Account.Free * 100) / 100; /* some slots pay parts of a cent; here only whole ones are played */ Hold(s, stack); p.Name = s.Name; p.BuyIn(stack); }
                        else if (s.Taken || !_bots) p.BuyIn(0); else if (_human[s.No] || p.Stack < BotStack / 5) Regular(s.No);
                    }
                    var first = _table!.StartHand(); for (int k = 1; k <= Seats.Length; k++) { int i = (_table.ButtonIndex + k) % Seats.Length; var p = _table.Seats[i]; if (p.Committed > 0) _acts.Add(new ActState { Seat = i, Did = Blind, Put = p.Committed, To = p.Committed, AllIn = p.AllIn }); }
                    After(first, DealTime); break;
                case TablePhase.Turns:
                    {
                        int n = _table!.ToActIndex; var o = _table.Options();
                        if (_in[n]) Play(o.CanCheck ? PokerAction.Check : PokerAction.Fold); else { var p = _table.ToAct!; Play(HoldemBot.Decide(new BotView(p.Hole, _table.Board, o, _table.Pot, p.Stack, _big), Rng)); }
                        break;
                    }
                case TablePhase.Running:
                    foreach (var s in Seats) if (_in[s.No]) { decimal put = _table!.Seats[s.No].Committed; _result!.Winnings.TryGetValue(s.No, out decimal won); Release(s, s.Held - put); Book(s, put, won); }
                    Enter(TablePhase.Result, ResultTime); break;
                case TablePhase.Result: _playing = false; FreeSeats(); Enter(TablePhase.Waiting, 0); break;
            }
        }
        internal override void Clear() { _table = null; _result = null; _playing = false; _acts.Clear(); Array.Clear(_in, 0, _in.Length); }
        internal override void Describe(TableState t, int viewer)
        {
            t.Rules = "Blinds " + _small.ToString(System.Globalization.CultureInfo.InvariantCulture) + " / " + _big.ToString(System.Globalization.CultureInfo.InvariantCulture); if (_table == null) { return; }
            t.Button = _table.ButtonIndex; if (_playing) { t.Board.AddRange(_table.Board.Select(Cards.Code)); t.Pot = _table.Pot; t.ActsFrom = Math.Max(0, _acts.Count - TableState.MostActs); t.Acts.AddRange(_acts.Skip(t.ActsFrom)); if (Phase == TablePhase.Turns) t.Turn = _table.ToActIndex; }
            bool any = !Patient || _playing || Seats.Any(s => s.Taken); foreach (var s in Seats)
            {
                var p = _table.Seats[s.No]; var x = t.Seats[s.No]; bool human = _playing && _in[s.No]; x.Bot = _bots && (s.Taken ? Patient && _playing && !human && p.HasCards : any); if (x.Bot) x.Name = p.Name; x.Stake = 0; /* Bot with a player on the chair: the hand of the regular who made room is played to its end */
                if (!_playing || !human && s.Taken && !p.HasCards) { x.Stack = s.Taken ? s.Account.Free : p.Stack; continue; }
                x.Stack = p.Stack; x.Stake = Phase == TablePhase.Result ? 0 : p.Committed; /* booked already: who goes now loses nothing more */ x.Out = !p.InHand; x.AllIn = p.AllIn; if (_result != null) { x.Staked = p.Committed; _result.Winnings.TryGetValue(s.No, out x.Returned); } if (!p.HasCards) continue;
                bool show = human && s.Player == viewer && !s.Leaving || _result is { WentToShowdown: true } && p.InHand; x.Hands.Add(new HandState { Cards = p.Hole.Select(c => show ? Cards.Code(c) : Cards.Back).ToList(), Bet = p.StreetBet });
                if (t.Turn != s.No || !human || s.Player != viewer || s.Leaving) continue;
                var o = _table.Options(); t.Choices.Add(o.CanCheck ? Check_ : Fold); if (o.CanCall) t.Choices.Add(Call); if (o.CanRaise) t.Choices.Add(Raise); t.Call = o.CallAmount; t.MinRaise = o.MinRaiseTo; t.MaxRaise = o.MaxRaiseTo;
            }
        }
    }

    /// <summary>
    /// Pazaak, one against one, first to three sets. Before the match: Deck with List = 10 places in PazaakLibrary.Catalog (else the house deck),
    /// Bet with Amount = the ante, Ready with A = 1. It starts when both have the same ante and are ready. The winner gets what PazaakPayout pays.
    /// Act: A = <see cref="PlayCard"/> with B = <see cref="Card"/>(...), <see cref="End"/>, <see cref="Stand"/>. Who leaves loses the match.
    /// </summary>
    public sealed class SharedPazaak : SharedTable
    {
        public const int PlayCard = 1, End = 2, Stand = 3, MainCard = 100, Hidden = 255; public double SetTime = 4;
        private PazaakGame? _game; private readonly List<PazaakCard>?[] _decks = new List<PazaakCard>?[2]; private int _loser = -1;
        public SharedPazaak(string id) : base(id, TableKind.Pazaak, 2) { TurnTime = 30; }
        public static int Card(int inHand, bool positive, int value = 0) => inHand | (positive ? 8 : 0) | value << 4;
        private bool Open => Phase == TablePhase.Waiting || Phase == TablePhase.Betting;
        private decimal Ante(Seat s) => s.Bets.TryGetValue((0, 0), out decimal a) ? a : 0;
        private int Turn => _game!.Active == PazaakSeat.Player ? 0 : 1;
        internal override void SatDown(Seat s) => _decks[s.No] = null;

        internal override string? Do(Seat s, TableAct a)
        {
            if (Open) switch (a.Op)
                {
                    case TableOp.Bet: if (a.A != 0 || a.B != 0) return "No such bet"; if (a.Amount != 0 && a.Amount < 1) return "At least $1"; if (a.Amount - s.Held > s.Account.Free) return "Not enough money"; Release(s, s.Held); Hold(s, a.Amount); s.Bets.Clear(); if (a.Amount > 0) s.Bets[(0, 0)] = a.Amount; foreach (var x in Seats) x.Ready = false; return null;
                    case TableOp.Clear: Release(s, s.Held); s.Bets.Clear(); s.Ready = false; return null;
                    case TableOp.Ready: s.Ready = a.A == 1 && Ante(s) > 0; return null;
                    case TableOp.Deck: { if (a.List.Any(i => i >= PazaakLibrary.Catalog.Count)) return "No such card"; var d = a.List.Select(i => PazaakLibrary.Catalog[i]).ToList(); if (!PazaakLibrary.IsLegalDeck(d)) return "A side deck has 10 cards, at most two of each"; _decks[s.No] = d; s.Ready = false; return null; }
                    default: return "Not possible now";
                }
            if (Phase != TablePhase.Turns || a.Op != TableOp.Act) return "Not possible now"; if (Turn != s.No) return "Not your turn";
            switch (a.A)
            {
                case PlayCard: { int i = a.B & 7, v = a.B >> 4; var hand = s.No == 0 ? _game!.PlayerHand : _game!.SecondHand; if (!_game!.CanPlayHandCard) return "One card in a turn"; if (i >= hand.Count || v > 6) return "No such card"; _game.PlayHandCard(i, (a.B & 8) != 0, v); break; }
                case End: _game!.EndTurn(); break;
                case Stand: _game!.Stand(); break;
                default: return "Not possible now";
            }
            s.Did = a.A; After(); return null;
        }
        private void After() { if (_game!.Phase == PazaakPhase.PlayerTurn) Enter(TablePhase.Turns, TurnTime); else { if (_game.IsMatchOver) _loser = _game.PlayerWonMatch ? 1 : 0; Enter(TablePhase.Running, SetTime); } }
        internal override bool TakeOff(Seat s) { if (Open) { Release(s, s.Held); return true; } if (Phase != TablePhase.Result && _loser < 0) { _loser = s.No; Enter(TablePhase.Running, .5); } return false; }
        internal override void Check()
        {
            if (Phase == TablePhase.Turns && Seats[Turn].Alone) { Shorten(AloneTime * 3); return; } if (!Open) return;
            bool go = Seats.All(s => s.Taken && !s.Alone && s.Ready && Ante(s) > 0) && Ante(Seats[0]) == Ante(Seats[1]);
            if (go && Phase == TablePhase.Waiting) Enter(TablePhase.Betting, .5, false); if (!go && Phase == TablePhase.Betting) Enter(TablePhase.Waiting, 0, false);
        }
        internal override void Next()
        {
            switch (Phase)
            {
                case TablePhase.Betting: Round++; _loser = -1; foreach (var s in Seats) { s.Ready = false; s.Staked = s.Returned = 0; s.Did = 0; } _game = new PazaakGame(Rng) { TwoPlayers = true }; _game.StartMatch(_decks[0] ?? PazaakLibrary.DefaultPlayerDeck(), _decks[1] ?? PazaakLibrary.DefaultPlayerDeck()); After(); break;
                case TablePhase.Turns: Seats[Turn].Did = Stand; _game!.Stand(); After(); break;
                case TablePhase.Running:
                    if (_loser < 0) { foreach (var s in Seats) s.Did = 0; _game!.NextSet(); After(); break; }
                    foreach (var s in Seats) { decimal a = Ante(s); Book(s, a, PazaakPayout.AnteReturn(a, s.No != _loser)); } Enter(TablePhase.Result, ResultTime); break;
                case TablePhase.Result: _game = null; _loser = -1; foreach (var s in Seats) s.Bets.Clear(); FreeSeats(); Enter(TablePhase.Waiting, 0); break;
            }
        }
        internal override void Clear() { _game = null; _loser = -1; }
        private static int Code(PazaakCard c) { if (c.IsMain) return MainCard + c.Value; for (int i = 0; i < PazaakLibrary.Catalog.Count; i++) if (PazaakLibrary.Catalog[i] == c) return i; return 0; }
        internal override void Describe(TableState t, int viewer)
        {
            if (_game == null) return; if (Phase == TablePhase.Turns) t.Turn = Turn;
            foreach (var s in Seats)
            {
                var side = s.No == 0 ? _game.Player : _game.Dealer; var hand = s.No == 0 ? _game.PlayerHand : _game.SecondHand; var x = t.Seats[s.No]; bool mine = s.Player == viewer && !s.Leaving;
                x.Sets = s.No == 0 ? _game.PlayerSets : _game.DealerSets; x.Out = side.Stood; foreach (var c in side.Table) x.Row.Add(new RowCard { Card = Code(c.Card), Value = c.Effective }); foreach (var c in hand) x.Numbers.Add(mine ? Code(c) : Hidden);
                if (mine && t.Turn == s.No) { if (_game.CanPlayHandCard) t.Choices.Add(PlayCard); t.Choices.Add(End); t.Choices.Add(Stand); }
            }
        }
    }
}
