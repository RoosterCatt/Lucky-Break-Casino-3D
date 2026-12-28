using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Baccarat;
using Casino.Core.Craps;
using Casino.Core.MoneyWheel;
using Casino.Core.Roulette;
using Casino.Net;
using UnityEngine;

// How each game talks to the shared tables. The rounds themselves are in Games\*.cs and are the same as in single player.
namespace Lbc.Games
{
    internal static class NetBets
    {
        public static void Mine(Bets bets, Func<Spot, (int, int)> code, Dictionary<(int, int), decimal> into) { foreach (var s in bets.Spots) if (s.Amount > 0) into[code(s)] = s.Amount; }
        public static void Fix(Bets bets, Func<Spot, (int, int)> code, SeatState mine) { foreach (var s in bets.Spots) { var c = code(s); decimal m = 0; foreach (var b in mine.Bets) if (b.A == c.Item1 && b.B == c.Item2) m = b.Amount; if (s.Amount != m) bets.Put(s, m); } }
        public static (Vector3, float)? Find(Bets bets, Felt felt, Func<Spot, (int, int)> code, int a, int b, float most) { foreach (var s in bets.Spots) if (code(s) == (a, b)) { var c = s.ChipsAt ?? s.Px.center; return (felt.At(c.x, c.y), Mathf.Min(most, Mathf.Max(.024f, Mathf.Min(s.Px.width, s.Px.height) / felt.PerMetre * .34f))); } return null; }
    }

    public sealed partial class Roulette : ISharedGame
    {
        private readonly Dictionary<Spot, (int, int)> _codes = new Dictionary<Spot, (int, int)>();
        private Func<Spot, (int, int)> _code; private (int, int) Code(Spot s)
        {
            if (_codes.TryGetValue(s, out var c)) return c; var bet = BetOf(s, 1); int kind = (int)bet.Kind; if (!_known.TryGetValue(kind, out var l)) { _known[kind] = l = new Dictionary<ulong, int>(); for (int i = 37 * 64 + 63; i >= 0; i--) { var t = SharedRoulette.BetOf(kind, i, 1); if (t != null) l[Covered(t)] = i; } }
            if (!l.TryGetValue(Covered(bet), out int b)) Debug.LogError("Roulette spot without a number: " + s.Id); return _codes[s] = (kind, b);
        }
        /// <summary>For each kind of bet: the pockets it covers and the number the host knows it by.</summary>
        private static readonly Dictionary<int, Dictionary<ulong, int>> _known = new Dictionary<int, Dictionary<ulong, int>>(); private static ulong Covered(RouletteBet b) { ulong m = 0; for (int p = 0; p < 38; p++) if (b.Covers(p)) m |= 1ul << p; return m; }
        public SharedTable NetMake(string id) => new SharedRoulette(id, Mathf.Clamp(Chairs.Count, 5, 8));
        public void NetMine(Dictionary<(int a, int b), decimal> into) => NetBets.Mine(_bets, _code ??= Code, into);
        public void NetFix(SeatState mine, TableState s) => NetBets.Fix(_bets, Code, mine);
        public void NetStart(TableState s) { _bets.Remember(); Run(Round(++_round)); }
        public void NetClean() { Tidy(); _bets.Sweep(); }
        public (Vector3 at, float room)? NetSpot(int a, int b) { if (_codes.Count == 0) foreach (var s in _bets.Spots) Code(s); return NetBets.Find(_bets, _felt, _code ??= Code, a, b, .03f); }
    }

    public sealed partial class MoneyWheelGame : ISharedGame
    {
        private Func<Spot, (int, int)> _code; private static (int, int) Code(Spot s) => ((int)(MoneyWheelSymbol)s.Tag, 0);
        public SharedTable NetMake(string id) => new SharedMoneyWheel(id, Mathf.Clamp(Chairs.Count, 5, 8));
        public void NetMine(Dictionary<(int a, int b), decimal> into) => NetBets.Mine(_bets, _code ??= Code, into);
        public void NetFix(SeatState mine, TableState s) => NetBets.Fix(_bets, Code, mine);
        public void NetStart(TableState s) { _bets.Remember(); Run(Round(++_round)); }
        public void NetClean() { Tidy(); _bets.Sweep(); }
        public (Vector3 at, float room)? NetSpot(int a, int b) => NetBets.Find(_bets, _felt, Code, a, b, .08f);
    }

    public sealed partial class Baccarat : ISharedGame
    {
        private Func<Spot, (int, int)> _code; private static (int, int) Code(Spot s) => ((int)(BaccaratBet)s.Tag, 0);
        public SharedTable NetMake(string id) => new SharedBaccarat(id, Mathf.Clamp(Chairs.Count, 5, 8));
        public void NetMine(Dictionary<(int a, int b), decimal> into) => NetBets.Mine(_bets, _code ??= Code, into);
        public void NetFix(SeatState mine, TableState s) => NetBets.Fix(_bets, Code, mine);
        public void NetStart(TableState s) => Deal();
        public void NetClean() => NewRound();
        private static BaccaratCoup NetCoup(TableState s)
        {
            var p = s.Board.Select(Cards.Card).ToList(); var b = s.Dealer.Select(Cards.Card).ToList(); int tp = BaccaratMath.HandTotal(p), tb = BaccaratMath.HandTotal(b);
            return new BaccaratCoup(p, b, tp, tb, tp > tb ? BaccaratOutcome.PlayerWin : tb > tp ? BaccaratOutcome.BankerWin : BaccaratOutcome.Tie, BaccaratMath.HandTotal(p.GetRange(0, 2)) >= 8, BaccaratMath.HandTotal(b.GetRange(0, 2)) >= 8);
        }
        // the row is wide and low: others lie side by side left of my chips
        public (Vector3 at, float room)? NetSpot(int a, int b) { var s = _bets.Spots.FirstOrDefault(x => (int)(BaccaratBet)x.Tag == a); return s == null ? ((Vector3, float)?)null : (_felt.At(1380, s.Px.center.y), .05f); }
    }

    public sealed partial class Craps : ISharedGame
    {
        private static CrapsBetType Behind(CrapsBetType t) => t == CrapsBetType.PassLine ? CrapsBetType.PassOdds : t == CrapsBetType.DontPass ? CrapsBetType.DontPassOdds : t == CrapsBetType.Come ? CrapsBetType.ComeOdds : CrapsBetType.DontComeOdds;
        public SharedTable NetMake(string id) => new SharedCraps(id, 8);
        // a bet that has moved to a number stays by itself; only its odds can still change
        public void NetMine(Dictionary<(int a, int b), decimal> into) { foreach (var w in _table.Wagers) { int n = w.Number ?? 0; into[((int)w.Type + (n > 0 ? Shared.Fixed : 0), n)] = w.Amount; if (w.Odds > 0) into[((int)Behind(w.Type), n)] = w.Odds; } }
        public void NetFix(SeatState mine, TableState s)
        {
var t = SharedCraps.Rebuild(mine.Bets, s.Point); if (t == null) { t = new CrapsTable(); if (s.Point > 0) t.Roll(new DiceRoll(s.Point / 2, s.Point - s.Point / 2)); } _table = t; SyncChips(); PlacePuck(true);
        }
        public void NetStart(TableState s)
        {
            if (!Seated || (_table.Point ?? 0) != s.Point && _table.TotalOnFelt == 0) NetPoint(s.Point); _speed = 1; _rolled = false; if (_won.Count + _lost.Count > 0) { _won.Clear(); _lost.Clear(); Paint(); }
            _hover = null; Glow(null); _banner = "Dice are out"; _sub = ""; Run(Rolling(new DiceRoll(s.Numbers[0], s.Numbers[1]), _gen));
        }
        private void NetPoint(int point) { if ((_table.Point ?? 0) == point) return; _table = new CrapsTable(); if (point > 0) _table.Roll(new DiceRoll(point / 2, point - point / 2)); PlacePuck(true); }
        /// <summary>I sat down in the middle of a game: the puck lies where it lies for everybody.</summary>
        private void NetPlay() { if (Net?.State != null && Net.Open && _table.TotalOnFelt == 0) NetPoint(Net.State.Point); }
        public void NetClean() { }
        public (Vector3 at, float room)? NetSpot(int a, int b) { var x = Find((CrapsBetType)a, (CrapsBetType)a == CrapsBetType.Come || (CrapsBetType)a == CrapsBetType.DontCome ? b : 0); return x == null ? ((Vector3, float)?)null : (_felt.At(x.ChipsAt.x, x.ChipsAt.y), .055f); }
    }

    public sealed partial class Keno : ISharedGame
    {
        private bool _in; private decimal _ticket;
        public SharedTable NetMake(string id) => new SharedKeno(id, 8) { DrawTime = 5 };
        public void NetMine(Dictionary<(int a, int b), decimal> into) { if (_in) { if (_ticket == 0) { _ticket = Stake; Net.Ticket = Picks; } into[(0, 0)] = _ticket; } else _ticket = 0; }
        public void NetFix(SeatState mine, TableState s) { _in = mine.Bets.Count > 0; _ticket = _in ? mine.Bets[0].Amount : 0; if (_in) { Array.Clear(_pick, 0, _pick.Length); foreach (int n in mine.Numbers) _pick[n] = true; Paint(); } }
        public void NetStart(TableState s) { _hurry = false; Run(Round(_in ? Picks : new int[0], _in ? _ticket : 0)); }
        public void NetClean() { _in = false; _ticket = 0; }
        public (Vector3 at, float room)? NetSpot(int a, int b) => null;
        private bool NetPlay(Ui ui)
        {
            if (Net == null) return false; if (Busy) return true; int count = Count; LoungeRail.Hint(ui, _in ? "Your ticket is in: " + Session.Money(_ticket) : count == 0 ? "Click 1 to 10 numbers on the board" : Stake > Session.ToBet ? "Not enough money: pick a smaller chip" : "Ticket " + Session.Money(Stake), 3); Net.Bar(ui, _in); if (!Net.Open) return true;
            if (_in) { if (LoungeRail.Actions(ui, ("Take it back", true, Act.Clear)) == 0) _in = false; return true; }
            int a = LoungeRail.Actions(ui, ("Hand it in", count > 0 && CanBet(0) >= Stake, Act.Deal), ("Quick pick", true, Act.QuickPick), ("Clear", count > 0, Act.Clear)); if (a == 0) { if (_resolved) { Wipe(); Paint(); } _in = true; } else if (a == 1) QuickPick(count > 0 ? count : 8); else if (a == 2) Clear(); return true;
        }
    }

    public sealed partial class Bingo : ISharedGame
    {
        private bool _in; private decimal _ticket;
        public SharedTable NetMake(string id) => new SharedBingo(id, 8) { BallTime = .14 };
        public void NetMine(Dictionary<(int a, int b), decimal> into) { if (_in) { if (_ticket == 0) _ticket = Stake; into[(0, 0)] = _ticket; } else _ticket = 0; }
        public void NetFix(SeatState mine, TableState s) { _in = mine.Bets.Count > 0; _ticket = _in ? mine.Bets[0].Amount : 0; }
        public void NetStart(TableState s) { _hurry = false; Take(); Run(Game(_in ? _ticket : 0)); }
        public void NetClean() { _in = false; _ticket = 0; }
        public (Vector3 at, float room)? NetSpot(int a, int b) => null;
        /// <summary>The balls in order. Those that cannot pay any more are not sent; any order does for them.</summary>
        private static List<int> NetOrder(TableState s) { var l = s.Numbers.ToList(); for (int n = 1; n <= 75; n++) if (!s.Numbers.Contains(n)) l.Add(n); return l; }
        /// <summary>The card comes from the host.</summary>
        private void Take() { var m = Net.MySeat; if (m == null || m.Numbers.Count != _numbers.Length || m.Numbers.SequenceEqual(_numbers)) return; _numbers = m.Numbers.ToArray(); Wipe(); Say("card_deal"); Paint(); }
        private TableState _took;
        private bool NetPlay(Ui ui)
        {
            if (Net == null) return false; if (Busy) return true; if (Net.Open && _took != Net.State) { _took = Net.State; Take(); }
            LoungeRail.Hint(ui, _in ? "You play for " + Session.Money(_ticket) : Stake > Session.ToBet ? "Not enough money: pick a smaller chip" : "Card " + Session.Money(Stake), 2); Net.Bar(ui, _in); if (!Net.Open) return true;
            if (_in) { if (LoungeRail.Actions(ui, ("Take it back", true, Act.Clear)) == 0) _in = false; return true; }
            int a = LoungeRail.Actions(ui, ("Play", CanBet(0) >= Stake, Act.Deal), ("New card", true, Act.NewCard)); if (a == 0) { if (_resolved) { Wipe(); Paint(); } _in = true; } else if (a == 1) Friends.Me.Act(Plot.id, 1); return true;
        }
    }
}
