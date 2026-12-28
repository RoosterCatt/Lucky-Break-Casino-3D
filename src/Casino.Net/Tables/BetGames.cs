using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Baccarat;
using Casino.Core.Craps;
using Casino.Core.Roulette;
using KenoRules = Casino.Core.Keno.Keno;
using BingoRules = Casino.Core.Bingo.Bingo;
using WheelRules = Casino.Core.MoneyWheel.MoneyWheel;
using Casino.Core.MoneyWheel;

namespace Casino.Net
{
    /// <summary>A = BetKind, B = the number (first of a street, corner or six line; 37 = 00), column or dozen. A split: B = low * 64 + high.</summary>
    public sealed class SharedRoulette : BetTable
    {
        private int _pocket = -1; private readonly List<int> _history = new List<int>(); public double SpinTime = 9;
        public SharedRoulette(string id, int seats = 8) : base(id, TableKind.Roulette, seats) { }

        /// <summary>The bet of Casino.Core for a spot, or null if there is no such spot on the felt.</summary>
        public static RouletteBet? BetOf(int a, int b, decimal stake)
        {
            bool Row(int last) => b >= 1 && b <= last && b % 3 == 1;
            switch ((BetKind)a)
            {
                case BetKind.StraightUp: return RouletteWheel.IsValidPocket(b) ? RouletteBet.StraightUp(b, stake) : null;
                case BetKind.Split: { int x = b / 64, y = b % 64; bool zero = x == 0 && (y == 1 || y == 2 || y == RouletteWheel.DoubleZero) || y == RouletteWheel.DoubleZero && (x == 2 || x == 3); return zero || x >= 1 && y <= 36 && (y == x + 3 || y == x + 1 && x % 3 != 0) ? RouletteBet.Split(x, y, stake) : null; }
                case BetKind.Street: return Row(34) ? RouletteBet.Street(b, stake) : null;
                case BetKind.Corner: return b >= 1 && b <= 32 && b % 3 != 0 ? RouletteBet.Corner(b, stake) : null;
                case BetKind.SixLine: return Row(31) ? RouletteBet.SixLine(b, stake) : null;
                case BetKind.Column: return b >= 1 && b <= 3 ? RouletteBet.Column(b, stake) : null;
                case BetKind.Dozen: return b >= 1 && b <= 3 ? RouletteBet.Dozen(b, stake) : null;
            }
            if (b != 0) return null;
            switch ((BetKind)a)
            {
                case BetKind.FiveNumber: return RouletteBet.FiveNumber(stake); case BetKind.Red: return RouletteBet.Red(stake); case BetKind.Black: return RouletteBet.Black(stake);
                case BetKind.Even: return RouletteBet.Even(stake); case BetKind.Odd: return RouletteBet.Odd(stake); case BetKind.Low: return RouletteBet.Low(stake); case BetKind.High: return RouletteBet.High(stake); default: return null;
            }
        }
        internal override string? Allowed(Seat s, TableAct a) => a.Amount < 1 ? "At least $1" : BetOf(a.A, a.B, a.Amount) == null ? "No such bet" : null;
        internal override double Run() { _pocket = RouletteWheel.Spin(Rng); return SpinTime; }
        internal override void Pay()
        {
            _history.Add(_pocket); if (_history.Count > 20) _history.RemoveAt(0);
            foreach (var s in Seats) if (s.Bets.Count > 0) { var r = RouletteTable.Settle(s.Bets.Select(b => BetOf(b.Key.a, b.Key.b, b.Value)!).ToList(), _pocket); Book(s, r.TotalStaked, r.TotalReturned); }
        }
        internal override void Tidy() { base.Tidy(); _pocket = -1; }
        internal override void Clear() => _pocket = -1;
        internal override void Describe(TableState t, int viewer) { if (_pocket >= 0) t.Numbers.Add(_pocket); t.History.AddRange(_history); }
    }

    /// <summary>A = MoneyWheelSymbol, B = 0. Numbers = the slot of the wheel.</summary>
    public sealed class SharedMoneyWheel : BetTable
    {
        private int _slot = -1; private readonly List<int> _history = new List<int>(); public double SpinTime = 9;
        public SharedMoneyWheel(string id, int seats = 8) : base(id, TableKind.MoneyWheel, seats) { }
        internal override string? Allowed(Seat s, TableAct a) => a.Amount < 1 ? "At least $1" : a.A >= WheelRules.Symbols.Count || a.B != 0 ? "No such bet" : null;
        internal override double Run() { _slot = WheelRules.Spin(Rng).SlotIndex; return SpinTime; }
        internal override void Pay()
        {
            var landed = WheelRules.Layout[_slot]; _history.Add((int)landed); if (_history.Count > 20) _history.RemoveAt(0);
            foreach (var s in Seats) if (s.Bets.Count > 0) Book(s, s.Bets.Values.Sum(), s.Bets.Sum(b => WheelRules.Returned((MoneyWheelSymbol)b.Key.a, landed, b.Value)));
        }
        internal override void Tidy() { base.Tidy(); _slot = -1; }
        internal override void Clear() => _slot = -1;
        internal override void Describe(TableState t, int viewer) { if (_slot >= 0) t.Numbers.Add(_slot); t.History.AddRange(_history); }
    }

    /// <summary>A = BaccaratBet, B = 0. Board = the player's cards, Dealer = the banker's. History = BaccaratOutcome.</summary>
    public sealed class SharedBaccarat : BetTable
    {
        private BaccaratGame? _game; private BaccaratCoup? _coup; private readonly List<int> _road = new List<int>(); public double DealTime = 7;
        public SharedBaccarat(string id, int seats = 7) : base(id, TableKind.Baccarat, seats) { }
        internal override string? Allowed(Seat s, TableAct a) => a.Amount < 1 ? "At least $1" : a.A > 2 || a.B != 0 ? "No such bet" : null;
        internal override double Run() { _game ??= new BaccaratGame(Rng); _coup = _game.PlayCoup(); return DealTime; }
        internal override void Pay()
        {
            _road.Add((int)_coup!.Outcome); if (_road.Count > 24) _road.RemoveAt(0);
            foreach (var s in Seats) if (s.Bets.Count > 0) Book(s, s.Bets.Values.Sum(), s.Bets.Sum(b => BaccaratMath.Returned((BaccaratBet)b.Key.a, _coup.Outcome, b.Value)));
        }
        internal override void Tidy() { base.Tidy(); _coup = null; }
        internal override void Clear() { _coup = null; _game = null; }
        internal override void Describe(TableState t, int viewer) { if (_coup != null) { t.Board.AddRange(_coup.PlayerCards.Select(Cards.Code)); t.Dealer.AddRange(_coup.BankerCards.Select(Cards.Code)); } t.History.AddRange(_road); }
    }

    /// <summary>One ticket for each seat: Bet with List = 1 to 10 numbers and the amount. Numbers = the 20 drawn, in order.</summary>
    public sealed class SharedKeno : BetTable
    {
        private readonly List<int> _drawn = new List<int>(); public double DrawTime = 12;
        public SharedKeno(string id, int seats = 8) : base(id, TableKind.Keno, seats) { }
        internal override string? Allowed(Seat s, TableAct a) => a.Amount < 1 ? "At least $1" : a.A != 0 || a.B != 0 ? "No such bet" : a.List.Count < KenoRules.MinSpots || a.List.Count > KenoRules.MaxSpots || a.List.Distinct().Count() != a.List.Count || a.List.Any(n => n < 1 || n > KenoRules.BoardSize) ? "Pick 1 to 10 numbers" : null;
        internal override string? Bet(Seat s, TableAct a) { var no = base.Bet(s, a); if (no == null) s.Numbers = a.Amount > 0 ? a.List : new List<int>(); return no; }
        internal override void TakeBack(Seat s) { base.TakeBack(s); s.Numbers = new List<int>(); }
        internal override double Run() { _drawn.Clear(); _drawn.AddRange(KenoRules.Draw(Rng).Numbers); return DrawTime; }
        internal override void Pay() { foreach (var s in Seats) if (s.Bets.Count > 0) { decimal stake = s.Bets.Values.Sum(); Book(s, stake, KenoRules.Returned(s.Numbers, _drawn, stake)); } }
        internal override void Tidy() { base.Tidy(); _drawn.Clear(); }
        internal override void Clear() => _drawn.Clear();
        internal override void Describe(TableState t, int viewer) => t.Numbers.AddRange(_drawn);
    }

    /// <summary>Everybody gets a card on sitting down (Act with A = 1 for a new one) and plays it with one amount. Numbers = the balls that can still pay, in order.</summary>
    public sealed class SharedBingo : BetTable
    {
        private int[]? _order; public double BallTime = .45;
        public SharedBingo(string id, int seats = 8) : base(id, TableKind.Bingo, seats) { }
        internal override void SatDown(Seat s) => s.Numbers = BingoRules.DealCard(Rng).ToList();
        internal override string? Allowed(Seat s, TableAct a) => a.Amount < 1 ? "At least $1" : a.A != 0 || a.B != 0 ? "No such bet" : null;
        internal override string? Do(Seat s, TableAct a) { if (a.Op != TableOp.Act || a.A != 1) return base.Do(s, a); if (!Open) return "No more bets"; if (s.Bets.Count > 0) return "Take the bet back first"; SatDown(s); return null; }
        internal override double Run() { _order = BingoRules.DrawOrder(Rng); return BallTime * BingoRules.LastPayingBall; }
        internal override void Pay() { foreach (var s in Seats) if (s.Bets.Count > 0) { decimal stake = s.Bets.Values.Sum(); Book(s, stake, BingoRules.Returned(BingoRules.Play(s.Numbers, _order!).BallsToFirstBingo, stake)); } }
        internal override void Tidy() { base.Tidy(); _order = null; }
        internal override void Clear() => _order = null;
        internal override void Describe(TableState t, int viewer) { if (_order != null) t.Numbers.AddRange(_order.Take(BingoRules.LastPayingBall)); }
    }

    /// <summary>
    /// A = CrapsBetType, B = 0 for a bet, or for odds (PassOdds .. DontComeOdds) the number of a come bet that has moved, else 0.
    /// Bets stay until they are decided. Each seat has its own CrapsTable of Casino.Core; all get the same dice.
    /// In the state a bet has B = the number it moved to and Extra = its odds. Button = the shooter.
    /// </summary>
    public sealed class SharedCraps : BetTable
    {
        private CrapsTable[] _tables; private int _point, _shooter = -1; private DiceRoll _roll; private bool _rolled; private readonly CrapsResolution?[] _done; public double RollTime = 4;
        public SharedCraps(string id, int seats = 8) : base(id, TableKind.Craps, seats) { _tables = new CrapsTable[seats]; _done = new CrapsResolution?[seats]; for (int i = 0; i < seats; i++) _tables[i] = new CrapsTable(); BetTime = 20; ResultTime = 2.5; }
        private protected override bool HasBets(Seat s) => _tables[s.No].Wagers.Count > 0;
        internal override void SatDown(Seat s) { _tables[s.No] = Fresh(); if (_shooter < 0) _shooter = s.No; }
        /// <summary>A table without bets that knows the point of this round.</summary>
        private CrapsTable Fresh() { var t = new CrapsTable(); if (_point > 0) t.Roll(new DiceRoll(_point / 2, _point - _point / 2)); return t; }
        internal override string? Allowed(Seat s, TableAct a) => null;

        internal override string? Bet(Seat s, TableAct a)
        {
            if (a.A > (int)CrapsBetType.Hard10) return "No such bet"; var type = (CrapsBetType)a.A; var t = _tables[s.No]; if (a.Amount > 0 && a.Amount < 1) return "At least $1";
            if (type >= CrapsBetType.PassOdds && type <= CrapsBetType.DontComeOdds) return Odds(s, t, type, a);
            if (a.B != 0) return "No such bet";
            var w = t.Wagers.FirstOrDefault(x => x.Type == type && x.Number == null); decimal was = w?.Amount ?? 0;
            if (a.Amount == was) return null;
            if (a.Amount > was) { if (!t.CanPlace(type)) return "Not possible now"; if (!Hold(s, a.Amount - was)) return "Not enough money"; t.PlaceBet(type, a.Amount - was); return null; }
            if (!t.CanRemove(w!)) return "This bet has to stay"; if (a.Amount > 0 && !t.CanPlace(type)) return "Take it down completely or leave it";
            Release(s, t.RemoveBet(w!)); if (a.Amount > 0) { Hold(s, a.Amount); t.PlaceBet(type, a.Amount); }
            return null;
        }
        private string? Odds(Seat s, CrapsTable t, CrapsBetType type, TableAct a)
        {
            bool come = type == CrapsBetType.ComeOdds || type == CrapsBetType.DontComeOdds; var flat = type == CrapsBetType.PassOdds ? CrapsBetType.PassLine : type == CrapsBetType.DontPassOdds ? CrapsBetType.DontPass : type == CrapsBetType.ComeOdds ? CrapsBetType.Come : CrapsBetType.DontCome;
            int? number = come ? a.B : (int?)null; int on = come ? a.B : t.Point ?? 0; var w = t.Wagers.FirstOrDefault(x => x.Type == flat && x.Number == number); if (w == null || on == 0 || !come && a.B != 0) return "No bet to put odds on";
            decimal most = w.Amount * CrapsTable.MaxOddsMultiple(on); if (a.Amount > most) return "Odds are at most " + CrapsTable.MaxOddsMultiple(on) + " times the bet";
            decimal more = a.Amount - w.Odds; if (more > 0) { if (!Hold(s, more)) return "Not enough money"; } else Release(s, -more);
            switch (type) { case CrapsBetType.PassOdds: t.SetPassOdds(a.Amount); break; case CrapsBetType.DontPassOdds: t.SetDontPassOdds(a.Amount); break; case CrapsBetType.ComeOdds: t.SetComeOdds(on, a.Amount); break; default: t.SetDontComeOdds(on, a.Amount); break; }
            return null;
        }
        internal override void TakeBack(Seat s) => Release(s, _tables[s.No].ClearBets());

        internal override double Run()
        {
            if (_shooter < 0 || !Seats[_shooter].Taken) Pass(); _roll = DiceRoll.Roll(Rng); _rolled = true; return RollTime;
        }
        internal override void Pay()
        {
            foreach (var s in Seats)
            {
                var r = _tables[s.No].Roll(_roll); _done[s.No] = r; if (!s.Taken) continue;
                if (r.Results.Any(x => x.Resolved > 0)) Book(s, r.TotalStaked, r.TotalReturned);
                decimal up = _tables[s.No].TotalOnFelt; if (up > s.Held && !Hold(s, up - s.Held)) throw new InvalidOperationException("Bets that stay up are not covered"); // a won place bet stays, paid from its own return
            }
            var one = _done[0]!; _point = one.PointAfter ?? 0; if (one.SevenOut) Pass();
        }
        /// <summary>
        /// A CrapsTable with exactly the bets of a seat, for a screen that lost the thread (late bet, lost connection). Come bets reach their
        /// number only by rolling, so the way there is played once more. Null if it cannot be done.
        /// </summary>
        public static CrapsTable? Rebuild(IReadOnlyList<BetState> bets, int point)
        {
            var t = new CrapsTable(); void Roll(int n) { int d = Math.Min(6, n - 1); t.Roll(new DiceRoll(d, n - d)); }
            bool Line(BetState b) => b.A == (int)CrapsBetType.PassLine || b.A == (int)CrapsBetType.DontPass; int via = point > 0 ? point : new[] { 4, 5, 6, 8, 9, 10 }.FirstOrDefault(n => bets.All(b => b.B != n)); bool moved = bets.Any(b => b.B > 0); if (moved && via == 0 || bets.Any(b => b.B > 0 && b.B == point)) return null;
            if (point > 0) foreach (var b in bets) if (Line(b)) t.PlaceBet((CrapsBetType)b.A, b.Amount); if (point > 0 || moved) Roll(via);
            foreach (var g in bets.Where(b => b.B > 0).GroupBy(b => b.B)) { foreach (var b in g) t.PlaceBet((CrapsBetType)b.A, b.Amount); Roll(g.Key); }
            if (point == 0 && moved) Roll(via); foreach (var b in bets) if (b.B == 0 && !(point > 0 && Line(b))) { if (!t.CanPlace((CrapsBetType)b.A)) return null; t.PlaceBet((CrapsBetType)b.A, b.Amount); }
            foreach (var b in bets) if (b.Extra > 0) switch ((CrapsBetType)b.A) { case CrapsBetType.PassLine: t.SetPassOdds(b.Extra); break; case CrapsBetType.DontPass: t.SetDontPassOdds(b.Extra); break; case CrapsBetType.Come: t.SetComeOdds(b.B, b.Extra); break; case CrapsBetType.DontCome: t.SetDontComeOdds(b.B, b.Extra); break; }
            return t;
        }
        private void Pass() { for (int i = 1; i <= Seats.Length; i++) { int n = (Math.Max(0, _shooter) + i) % Seats.Length; if (Seats[n].Taken && !Seats[n].Alone) { _shooter = n; return; } } _shooter = Array.FindIndex(Seats, s => s.Taken); }
        internal override void Tidy() { _rolled = false; foreach (var s in Seats) if (s.Leaving) TakeBack(s); }
        internal override void Clear() { _point = 0; _rolled = false; for (int i = 0; i < _tables.Length; i++) _tables[i] = new CrapsTable(); }
        internal override void Describe(TableState t, int viewer)
        {
            t.Point = _point; t.Button = _shooter; if (_rolled) { t.Numbers.Add(_roll.Die1); t.Numbers.Add(_roll.Die2); }
            foreach (var s in Seats) if (s.Taken) foreach (var w in _tables[s.No].Wagers) t.Seats[s.No].Bets.Add(new BetState { A = (int)w.Type, B = w.Number ?? 0, Amount = w.Amount, Extra = w.Odds });
        }
    }
}
