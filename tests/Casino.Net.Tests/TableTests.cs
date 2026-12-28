using Casino.Core;
using Casino.Core.Blackjack;
using Casino.Core.Craps;
using Casino.Core.Pazaak;
using Casino.Core.Poker;
using Casino.Net;
using Xunit.Abstractions;

namespace Casino.Net.Tests;

/// <summary>Every shared game over many rounds with several players who do everything, also nonsense, and come and go.</summary>
public abstract class Soak
{
    private readonly ITestOutputHelper _out; protected Soak(ITestOutputHelper o) => _out = o;
    protected void Run(string id, int players, int rounds, int seed)
    {
        using var h = new House(seed); var t = h.Host.AddTable(Games.Make(id)); var r = new Random(seed); var wallet = new Dictionary<int, decimal>(); int settled = 0, no = 0, hidden = 0, paidOut = 0; decimal put = 0, back = 0; var sent = new Dictionary<int, byte[]>(); var perRound = new Dictionary<int, decimal>();
        for (int i = 0; i < players; i++)
        {
            var c = h.Here("P" + i, r.Next(20, 400)); h.Until(() => c.State == ClientState.In); wallet[c.Id] = h.Host.AccountOf(c.Id)!.Balance; c.Denied += _ => no++;
            c.Settled += s => { Assert.True(s.Staked <= wallet[c.Id], "staked more than there was"); wallet[c.Id] += s.Net; settled++; put += s.Staked; back += s.Returned; if (s.Returned > s.Staked) paidOut++; perRound[s.Round] = perRound.GetValueOrDefault(s.Round) + s.Net; }; c.TableChanged += s => Check(s, c.Id);
            h.Host.LineTo(c.Id)!.Tap = (type, d) => { if (type == (byte)Msg.State) sent[c.Id] = d; };
        }
        int steps = 0; var w = System.Diagnostics.Stopwatch.StartNew();
        while (t.Round < rounds)
        {
            Assert.True(w.Elapsed.TotalSeconds < 50, $"stands still: {id} round {t.Round} {t.Phase}"); steps++;
            foreach (var c in h.All)
            {
                if (r.Next(3) == 0) Games.Play(c, id, r); if (wallet[c.Id] < 8 && h.Host.AccountOf(c.Id)!.OnTables == 0) { c.ReportMoney(100); wallet[c.Id] += 100; }
                if (r.Next(12) == 0) c.Send(new TableAct { Table = 0, Op = (TableOp)r.Next(2, 9), Step = t.Step, A = r.Next(24), B = r.Next(3) == 0 ? r.Next(3000) : r.Next(12), Amount = r.Next(6) == 0 ? 1e9m : r.Next(0, 30000) / 100m, List = Enumerable.Range(0, r.Next(12)).Select(_ => r.Next(30)).ToList() }); // nonsense
                if (r.Next(300) == 0) c.GetUp(id); if (r.Next(150) == 0) t.SetAway(c.Id, true); else if (r.Next(20) == 0) t.SetAway(c.Id, false);
            }
            var turn = t.State(0).Turn; int step = t.Step; sent.Clear(); h.Step(.25);
            foreach (var c in h.All)
            {
                var a = h.Host.AccountOf(c.Id)!; Assert.True(a.Free >= 0 && a.OnTables >= 0); Assert.Equal(t.Seats.Where(s => s.Account == a).Sum(s => s.Held), a.OnTables);
                if (sent.TryGetValue(c.Id, out var raw)) Assert.Equal(Games.Bytes(t, c.Id), raw); if (steps % 3 == 0) hidden += Games.Peek(t, c.Id);
            }
        }
        for (int i = 0; i < 4000 && h.All.Any(c => h.Host.AccountOf(c.Id)!.OnTables > 0); i++) { foreach (var c in h.All) if (i % 40 == 0) { c.ClearBets(id); c.GetUp(id); } h.Step(.5); }
        h.For(1); foreach (var c in h.All) { var a = h.Host.AccountOf(c.Id)!; Assert.Equal(0, a.OnTables); Assert.Equal(wallet[c.Id], a.Balance); Assert.Equal(wallet[c.Id], c.Balance); }
        Assert.Empty(h.Failed); Assert.True(settled > rounds / 2, "only " + settled + " bookings"); Assert.True(paidOut > 0); if (t.Kind >= TableKind.Blackjack && t.Kind != TableKind.Race) Assert.True(hidden > 200, "hidden cards tried: " + hidden); if (id == "pvp") foreach (var x in perRound) Assert.Equal(0, x.Value);
        _out.WriteLine($"MEASURED {id}: {t.Round} rounds, {players} players, {settled} bookings, staked {put}, returned {back} ({(put == 0 ? 0 : back / put):P1}), {no} refused wishes, {hidden} hidden cards tried, {steps} steps, {w.ElapsedMilliseconds} ms");
    }

    /// <summary>Works the money out again from what lies open on the table, without the payout code of the rules.</summary>
    private static void Check(TableState t, int viewer)
    {
        if (t.Phase != TablePhase.Result) return;
        foreach (var s in t.Seats)
        {
            if (s.Player == 0 || s.Staked == 0) continue;
            switch (t.Kind)
            {
                case TableKind.Roulette:
                    {
                        int n = t.Numbers[0]; bool red = "1 3 5 7 9 12 14 16 18 19 21 23 25 27 30 32 34 36".Split(' ').Contains(n.ToString()), real = n >= 1 && n <= 36; decimal back = 0;
                        foreach (var b in s.Bets) { (bool won, int pay) = b.A switch { 0 => (n == b.B, 36), 1 => (n == b.B / 64 || n == b.B % 64, 18), 2 => (n >= b.B && n < b.B + 3, 12), 3 => (n == b.B || n == b.B + 1 || n == b.B + 3 || n == b.B + 4, 9), 4 => (n >= b.B && n < b.B + 6, 6), 5 => (real && (n - b.B) % 3 == 0, 3), 6 => (real && (n - 1) / 12 == b.B - 1, 3), 7 => (n is 0 or 37 or 1 or 2 or 3, 7), 8 => (red, 2), 9 => (real && !red, 2), 10 => (real && n % 2 == 0, 2), 11 => (real && n % 2 == 1, 2), 12 => (n is >= 1 and <= 18, 2), _ => (n is >= 19 and <= 36, 2) }; if (won) back += b.Amount * pay; }
                        Assert.Equal(s.Bets.Sum(b => b.Amount), s.Staked); Assert.Equal(back, s.Returned); break;
                    }
                case TableKind.MoneyWheel: { int landed = t.History[^1]; Assert.Equal(s.Bets.Where(b => b.A == landed).Sum(b => b.Amount * (new[] { 1, 2, 5, 10, 20, 40, 40 }[landed] + 1)), s.Returned); break; }
                case TableKind.Race:
                    {
                        int one = t.Numbers[0], two = t.Numbers[1]; Assert.Equal(7, t.Numbers.Count); Assert.Equal(6, t.Numbers.Take(6).Distinct().Count()); decimal back = 0; string pair = Math.Min(one, two) + "" + Math.Max(one, two); var pays = "01:4 02:5 03:8 04:12 05:16 12:8 13:12 14:19 15:25 23:16 24:24 25:31 34:35 35:45 45:68".Split(' ').Select(x => x.Split(':')).ToList();
                        foreach (var b in s.Bets) back += b.A == 0 ? b.B == one ? b.Amount * (new[] { 2, 3, 4, 6, 9, 12 }[one] + 1) : 0 : pays[b.B][0] == pair ? b.Amount * (int.Parse(pays[b.B][1]) + 1) : 0; Assert.Equal(back, s.Returned); break;
                    }
                case TableKind.Baccarat:
                    {
                        int V(List<int> l) => l.Sum(c => c % 13 == 12 ? 1 : c % 13 >= 8 ? 0 : c % 13 + 2) % 10; int p = V(t.Board), k = V(t.Dealer); decimal back = 0;
                        foreach (var b in s.Bets) back += b.A == 0 ? p > k ? b.Amount * 2 : p == k ? b.Amount : 0 : b.A == 1 ? k > p ? b.Amount + Math.Round(b.Amount * .95m, 2, MidpointRounding.AwayFromZero) : p == k ? b.Amount : 0 : p == k ? b.Amount * 9 : 0; Assert.Equal(back, s.Returned); break;
                    }
                case TableKind.Blackjack:
                    {
                        (int total, bool natural) V(List<int> l) { int x = 0, aces = 0; foreach (int c in l) { int v = c % 13; if (v == 12) { aces++; x += 11; } else x += Math.Min(10, v + 2); } while (x > 21 && aces-- > 0) x -= 10; return (x, x == 21 && l.Count == 2); }
                        Assert.DoesNotContain(Cards.Back, t.Dealer); var d = V(t.Dealer); decimal back = 0, stake = 0; bool split = s.Hands.Count > 1;
                        foreach (var x in s.Hands) { var me = V(x.Cards); stake += x.Bet; bool bj = me.natural && !split; back += x.Surrendered ? Math.Round(x.Bet / 2, 2, MidpointRounding.AwayFromZero) : me.total > 21 ? 0 : bj ? d.natural ? x.Bet : x.Bet + Math.Round(x.Bet * 1.5m, 2, MidpointRounding.AwayFromZero) : d.natural ? 0 : d.total > 21 || me.total > d.total ? x.Bet * 2 : me.total == d.total ? x.Bet : 0; }
                        decimal insured = s.Staked - stake; Assert.True(insured == 0 || t.Dealer[0] % 13 == 12); if (d.natural) back += insured * 3; Assert.Equal(back, s.Returned); break;
                    }
            }
        }
    }
}
// one class for each, so that they run side by side
public class SoakRoulette : Soak { public SoakRoulette(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("roulette", 8, 250, 1); }
public class SoakCraps : Soak { public SoakCraps(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("craps", 6, 700, 2); }
public class SoakWheel : Soak { public SoakWheel(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("wheel", 5, 250, 3); }
public class SoakBaccarat : Soak { public SoakBaccarat(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("baccarat", 5, 400, 4); }
public class SoakKeno : Soak { public SoakKeno(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("keno", 5, 300, 5); }
public class SoakBingo : Soak { public SoakBingo(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("bingo", 5, 300, 6); }
public class SoakBlackjack : Soak { public SoakBlackjack(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("blackjack", 7, 600, 7); }
public class SoakSingleDeck : Soak { public SoakSingleDeck(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("single", 5, 500, 8); }
public class SoakUltimate : Soak { public SoakUltimate(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("ultimate", 6, 350, 9); }
public class SoakRace : Soak { public SoakRace(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("race", 6, 600, 21); }
public class SoakHoldem : Soak { public SoakHoldem(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("holdem", 4, 350, 10); }
public class SoakHoldemWithoutBots : Soak { public SoakHoldemWithoutBots(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("pvp", 5, 400, 11); }
public class SoakPazaak : Soak { public SoakPazaak(ITestOutputHelper o) : base(o) { } [Fact] public void Many_rounds() => Run("pazaak", 3, 150, 12); }

public class TableTests
{
    /// <summary>Gives the numbers written down, then goes on with a fixed seed.</summary>
    private sealed class Script : IRng { private readonly Queue<int> _q; private readonly SeededRng _r = new(5); public Script(params int[] n) => _q = new(n); public int Next(int a, int b) => _q.Count > 0 ? _q.Dequeue() : _r.Next(a, b); public double NextDouble() => _r.NextDouble(); }
    private sealed class Room : IDisposable
    {
        public NetHost Host; public List<NetClient> C = new(); public double Now = 100; public List<string> No = new(); public Room(IRng r, SharedTable t, params decimal[] money) { Host = new NetHost(null, r); Host.AddTable(t); foreach (var m in money) { var c = Host.LocalClient(new JoinInfo { Name = "P", Balance = m }); c.Denied += No.Add; C.Add(c); } Go(.2); for (int i = 0; i < money.Length; i++) C[i].Sit(t.Id, i); Go(.2); }
        public void Go(double s) { for (double x = 0; x < s; x += .05) { Now += .05; foreach (var c in C) c.Pump(Now); Host.Pump(Now); } } public void Dispose() => Host.Dispose();
    }

    [Fact] public void Craps_line_with_odds_and_a_place_bet_that_stays()
    {
        // 2+2 = point 4; 3+3 = 6 pays the place bet 7 to 6; 1+3 = 4 made: line 1 to 1, odds 2 to 1
        var t = new SharedCraps("c"); using var r = new Room(new Script(2, 2, 3, 3, 1, 3), t, 100); var c = r.C[0]; var got = new List<Settlement>(); c.Settled += got.Add;
        c.Bet("c", (int)CrapsBetType.PassLine, 0, 10); r.Go(.1); c.ReadyUp("c"); r.Go(8); Assert.Empty(got); Assert.Equal(4, c.StateOf("c")!.Point); Assert.Equal(10, c.OnTables);
        c.Bet("c", (int)CrapsBetType.PassLine, 0, 0); r.Go(.1); Assert.Single(r.No); // cannot be taken back now
        c.Bet("c", (int)CrapsBetType.PassOdds, 0, 40); r.Go(.1); Assert.Equal(2, r.No.Count); // three times at most
        c.Bet("c", (int)CrapsBetType.PassOdds, 0, 20); c.Bet("c", (int)CrapsBetType.Place6, 0, 12); r.Go(.1); Assert.Equal(42, c.OnTables); c.ReadyUp("c"); r.Go(8); Assert.Equal((12m, 26m), (got[0].Staked, got[0].Returned)); Assert.Equal(42, c.OnTables); Assert.Equal(114, c.Balance);
        c.ReadyUp("c"); r.Go(8); Assert.Equal((30m, 80m), (got[1].Staked, got[1].Returned)); Assert.Equal(12, c.OnTables); Assert.Equal(164, c.Balance); c.ClearBets("c"); r.Go(.1); Assert.Equal(0, c.OnTables); Assert.Equal(164, r.Host.AccountOf(c.Id)!.Free);
    }
    [Fact] public void Leaving_with_a_line_bet_keeps_the_bet_until_it_is_decided()
    {
        var t = new SharedCraps("c"); using var r = new Room(new Script(2, 2, 3, 4), t, 100); var c = r.C[0]; Settlement? s = null; c.Settled += x => s = x; c.Bet("c", 0, 0, 10); c.Bet("c", (int)CrapsBetType.Place6, 0, 6); r.Go(.1); c.ReadyUp("c"); r.Go(8); c.GetUp("c"); r.Go(.1); Assert.Equal(10, r.Host.AccountOf(c.Id)!.OnTables); r.Go(10); Assert.Equal((10m, 0m), (s!.Staked, s.Returned)); Assert.Equal(0, c.Table("c")!.Seats[0]);
    }
    [Fact] public void Nobody_acts_out_of_turn_or_for_others_or_beyond_the_money()
    {
        var t = new SharedBlackjack("b", BlackjackRules.VegasClassic); using var r = new Room(new SeededRng(4), t, 30, 30, 0); foreach (var c in r.C.Take(2)) { c.Bet("b", 0, 0, 20); c.ReadyUp("b"); } r.C[2].Bet("b", 0, 0, 1); r.C[2].ReadyUp("b"); r.Go(1); Assert.Equal("Not enough money", r.No.Single()); r.No.Clear(); Assert.Equal(TablePhase.Turns, t.Phase);
        var s = r.C[0].StateOf("b")!; Assert.Equal(0, s.Turn); var other = r.C[1].StateOf("b")!; Assert.Empty(other.Choices); int step = t.Step; r.C[1].Act("b", SharedBlackjack.Hit); r.Go(.1); Assert.Equal("Not your turn", r.No.Single()); Assert.Equal(step, t.Step);
        Assert.DoesNotContain(SharedBlackjack.Double, s.Choices); r.C[0].Act("b", SharedBlackjack.Double); r.Go(.1); Assert.Equal("Not enough money", r.No[1]); r.C[0].Send(new TableAct { Table = 0, Op = TableOp.Act, Step = step - 1, A = SharedBlackjack.Stand }); r.Go(.1); Assert.Equal("Too late", r.No[2]); Assert.Equal(step, t.Step);
        r.C[0].Act("b", SharedBlackjack.Stand); r.Go(.1); Assert.True(t.Step > step);
    }
    [Fact] public void Turn_timer_and_lost_connection_stand_for_the_player()
    {
        var t = new SharedBlackjack("b", BlackjackRules.VegasClassic); using var r = new Room(new SeededRng(4), t, 100, 100); foreach (var c in r.C) { c.Bet("b", 0, 0, 10); c.ReadyUp("b"); } r.Go(1); Assert.Equal(0, r.C[0].StateOf("b")!.Turn); Assert.InRange(r.C[0].SecondsLeft(r.C[0].StateOf("b")!), 18, 20); t.SetAway(r.C[1].Id, true); r.Go(18); Assert.Equal(0, r.C[0].StateOf("b")!.Turn); r.Go(2.5); Assert.Equal(TablePhase.Running, t.Phase); r.Go(6); Assert.Equal(TablePhase.Result, t.Phase);
    }
    /// <summary>One dollar on every one-roll bet: the odds of real dice, worked out by hand, must come back.</summary>
    [Fact] public void Craps_pays_what_the_odds_say()
    {
        var t = new SharedCraps("c") { RollTime = .05, ResultTime = .05 }; using var r = new Room(new SeededRng(21), t, 1000000); var c = r.C[0]; decimal put = 0, back = 0; c.Settled += s => { put += s.Staked; back += s.Returned; }; var kinds = new[] { 8, 15, 16, 17, 18, 19, 20 };
        for (int i = 0; i < 6000; i++) { r.Go(.1); foreach (int k in kinds) c.Bet("c", k, 0, 1); c.ReadyUp("c"); int was = t.Round; for (int k = 0; t.Round == was || t.Phase != TablePhase.Waiting; k++) { Assert.True(k < 500); r.Go(.05); } } double want = (35 / 36.0 + 30 / 36.0 + 3 * 32 / 36.0 + 2 * 31 / 36.0) / 7; Assert.InRange((double)(back / put), want - .05, want + .05); Assert.Equal(42000, put);
    }
    [Fact] public void An_uncalled_bet_cannot_be_folded_away()
    {
        var t = new SharedHoldem("h", bots: false); using var r = new Room(new SeededRng(3), t, 100, 8, 8); decimal net = 0; int n = 0; foreach (var c in r.C) c.Settled += s => { net += s.Net; n++; }; bool tried = false;
        for (int i = 0; i < 400 && n < 3; i++) { r.Go(.1); foreach (var c in r.C) { var s = c.StateOf("h")!; if (s.Choices.Count == 0) continue; if (c == r.C[0] && s.Board.Count > 0) { Assert.DoesNotContain(SharedHoldem.Fold, s.Choices); r.No.Clear(); c.Act("h", SharedHoldem.Fold); r.Go(.1); Assert.Equal("Checking is free", r.No.Single()); tried = true; c.Act("h", SharedHoldem.Check_); } else if (c == r.C[0] && s.MinRaise <= 20 && s.Call < 20 && s.Seats[0].Stake < 8) c.Act("h", SharedHoldem.Raise, 0, 20); else c.Act("h", s.Choices.Contains(SharedHoldem.Call) ? SharedHoldem.Call : SharedHoldem.Check_); } }
        Assert.Equal(3, n); Assert.Equal(0, net); Assert.True(tried);
    }
    [Fact] public void Watching_shows_only_backs()
    {
        var t = new SharedHoldem("h"); using var r = new Room(new SeededRng(8), t, 100, 100); var w = r.Host.LocalClient(new JoinInfo { Name = "W" }); r.C.Add(w); r.Go(.2); w.Watch("h"); r.Go(6); var s = w.StateOf("h")!; Assert.True(t.Round > 0); Assert.Equal(6, s.Seats.Count(x => x.Hands.Count == 1)); Assert.All(s.Seats, x => Assert.All(x.Hands[0].Cards, c => Assert.Equal(Cards.Back, c))); Assert.Equal(4, s.Seats.Count(x => x.Bot)); var mine = r.C[0].StateOf("h")!; Assert.DoesNotContain(Cards.Back, mine.Seats[0].Hands[0].Cards); Assert.Contains(Cards.Back, mine.Seats[1].Hands[0].Cards);
    }
    [Fact] public void Pazaak_winner_gets_the_payout_of_the_rules_and_leaving_loses()
    {
        var t = new SharedPazaak("p"); using var r = new Room(new SeededRng(8), t, 100, 100); var got = new Dictionary<int, Settlement>(); for (int i = 0; i < 2; i++) { int n = i; r.C[i].Settled += s => got[n] = s; } r.C[0].Bet("p", 0, 0, 20); r.C[1].Bet("p", 0, 0, 10); r.Go(.1); r.C[0].ReadyUp("p"); r.C[1].ReadyUp("p"); r.Go(2); Assert.Equal(TablePhase.Waiting, t.Phase); r.C[1].Bet("p", 0, 0, 20); r.Go(.1); r.C[0].ReadyUp("p"); r.C[1].ReadyUp("p"); r.Go(1); Assert.Equal(TablePhase.Turns, t.Phase);
        Assert.Equal(4, r.C[0].StateOf("p")!.Seats[1].Numbers.Count(n => n == SharedPazaak.Hidden)); r.C[1].GetUp("p"); r.Go(2); Assert.Equal((20m, 0m), (got[1].Staked, got[1].Returned)); Assert.Equal((20m, PazaakPayout.AnteReturn(20, true)), (got[0].Staked, got[0].Returned));
    }
    /// <summary>The opened rule file: against the house it must play exactly as the untouched rules say, and two people must both be able to win.</summary>
    [Fact] public void Pazaak_for_two_is_fair_and_uses_both_side_decks()
    {
        int first = 0; const int n = 3000; for (int i = 0; i < n; i++)
        {
            var g = new PazaakGame(new SeededRng(i)) { TwoPlayers = true }; var plus = Enumerable.Range(0, 10).Select(k => PazaakCard.Plus(k / 2 + 1)).ToList(); g.StartMatch(PazaakLibrary.DefaultPlayerDeck(), i % 2 == 0 ? plus : null); Assert.Equal(4, g.SecondHand.Count); if (i % 2 == 0) Assert.All(g.SecondHand, c => Assert.Equal(PazaakKind.Plus, c.Kind));
            while (!g.IsMatchOver) { if (g.Phase == PazaakPhase.SetOver) { g.NextSet(); continue; } var side = g.Active == PazaakSeat.Player ? g.Player : g.Dealer; if (side.Total >= 17) g.Stand(); else g.EndTurn(); } if (g.PlayerWonMatch) first++;
        }
        Assert.InRange(first / (double)n, .46, .54);
    }
    [Fact] public void Seven_boxes_against_one_dealer_all_get_cards()
    {
        var g = new BlackjackGame(BlackjackRules.VegasClassic, new Shoe(6, 78), new SeededRng(2)); g.Start(Enumerable.Repeat(5m, 7).ToList()); Assert.Equal(7, g.Hands.Count); Assert.All(g.Hands, h => Assert.Equal(2, h.Cards.Count)); Assert.Equal(16, g.Hands.Sum(h => h.Cards.Count) + g.Dealer.Cards.Count);
    }
    [Fact] public void A_table_that_breaks_gives_the_money_back()
    {
        var t = new SharedBlackjack("b", BlackjackRules.SingleDeck); using var r = new Room(new SeededRng(1), t, 100, 100); string? failed = null; r.Host.TableFailed += (_, e) => failed = e.Message; foreach (var c in r.C) { c.Bet("b", 0, 0, 10); c.ReadyUp("b"); } r.Go(.6); var g = (BlackjackGame)typeof(SharedBlackjack).GetField("_game", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(t)!; while (g.Shoe.Remaining > 0) g.Shoe.Deal(); r.C[0].Act("b", SharedBlackjack.Hit); r.Go(.2); Assert.Contains("out of cards", failed); Assert.All(r.C, c => { Assert.Equal(0, r.Host.AccountOf(c.Id)!.OnTables); Assert.Equal(100, c.Balance); }); Assert.Equal(TablePhase.Waiting, t.Phase);
    }
}

public class OwnerTests
{
    private sealed class Fake : IOwnerGame { public int Cash = 5000; public string Last = ""; public bool News = true; public (bool, string) Run(int p, OwnerCommand c) { Last = p + " " + c.Op + " " + c.Plot + " " + c.Amount; if (c.Op != OwnerOp.BuyGame) return (false, "No"); Cash -= 100; News = true; return (true, "Bought " + c.Plot); } public byte[] Snapshot() { var b = new byte[300000]; BitConverter.GetBytes(Cash).CopyTo(b, 0); b[^1] = 9; return b; } public byte[]? Changes() { if (!News) return null; News = false; return BitConverter.GetBytes(Cash); } }
    [Fact] public void Owners_command_and_guests_do_not()
    {
        using var h = new House(sockets: true); var game = new Fake(); h.Host.SetOwnerGame(game); var host = h.Here("Host"); var friend = h.Tcp("Friend"); var guest = h.Tcp("Guest"); h.AllIn(); var seen = new Dictionary<string, int>(); foreach (var c in h.All) { string n = c.Players.First(p => p.Id == c.Id).Name; c.OwnerSnapshot += b => { Assert.Equal(300000, b.Length); Assert.Equal(9, b[^1]); seen[n] = BitConverter.ToInt32(b); }; c.OwnerChanged += b => { Assert.True(seen.ContainsKey(n)); seen[n] = BitConverter.ToInt32(b); }; }
        h.Host.SetOwner(friend.Id, true); h.Until(() => seen.ContainsKey("Friend")); OwnerAnswer? told = null; host.OwnerAnswered += a => told = a; friend.Owner(new OwnerCommand { Op = OwnerOp.BuyGame, Plot = "blackjack-1" }); h.Until(() => told != null && seen["Friend"] == 4900); Assert.Equal((friend.Id, true, "Bought blackjack-1"), (told!.Player, told.Ok, told.Message)); string? no = null; guest.Denied += t => no = t; guest.Owner(new OwnerCommand { Op = OwnerOp.BuyGame, Plot = "x" }); h.Until(() => no != null); Assert.Equal(4900, game.Cash); Assert.False(seen.ContainsKey("Guest"));
    }
}
