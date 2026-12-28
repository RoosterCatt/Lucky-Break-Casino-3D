using System.Reflection;
using Casino.Core;
using Casino.Core.Blackjack;
using Casino.Core.Poker;
using Casino.Net;
using Xunit.Abstractions;

namespace Casino.Net.Tests;

/// <summary>Friends at one blackjack table as the 3D game uses it (Patient): one shoe, one dealer, alone as in single player.</summary>
public class BlackjackTeamTests
{
    private readonly ITestOutputHelper _out; public BlackjackTeamTests(ITestOutputHelper o) => _out = o;
    private sealed class Room : IDisposable
    {
        public NetHost Host; public List<NetClient> C = new(); public double Now = 100; public List<string> No = new(); public readonly string Id;
        public Room(int seed, SharedTable t, params decimal[] money) { Id = t.Id; Host = new NetHost(null, new SeededRng(seed)); Host.AddTable(t); foreach (var m in money) { var c = Host.LocalClient(new JoinInfo { Name = "P" + C.Count, Balance = m }); c.Denied += No.Add; C.Add(c); } Go(.2); foreach (var c in C) c.Watch(Id); }
        /// <summary>The state here is one the player has not answered yet (a second answer to the same one would only be told: too late).</summary>
        public bool New(int who) { var s = S(who); if (_told.TryGetValue(who, out var o) && ReferenceEquals(o, s)) return false; _told[who] = s; return true; } private readonly Dictionary<int, TableState> _told = new();
        public void Sit(int who, int seat) { C[who].Sit(Id, seat); Go(.1); }
        public void Go(double s) { for (double x = 0; x < s; x += .05) Pump(); } public void Pump() { Now += .05; foreach (var c in C) c.Pump(Now); Host.Pump(Now); }
        public TableState S(int who) => C[who].StateOf(Id)!; public SeatState Mine(int who) => C[who].MySeat(S(who))!; public void Dispose() => Host.Dispose();
    }
    private static SharedBlackjack Table(BlackjackRules? r = null) => new("b", r ?? BlackjackRules.VegasClassic) { Patient = true };

    [Fact] public void Alone_there_is_no_clock_and_a_second_circle()
    {
        var t = Table(); using var r = new Room(5, t, 1000, 1000); r.Sit(0, 2); var c = r.C[0]; c.Bet("b", 0, 0, 10); c.Bet("b", 1, 0, 25); r.Go(60); Assert.Empty(r.No); Assert.Equal(TablePhase.Betting, t.Phase); Assert.Equal(0u, r.S(0).Until);
        c.ReadyUp("b"); r.Go(.2); Assert.True(t.Phase is TablePhase.Turns or TablePhase.Insurance); Assert.Equal(new[] { 0, 1 }, r.Mine(0).Numbers); Assert.Equal(new[] { 10m, 25m }, r.Mine(0).Hands.Select(h => h.Bet)); r.Go(90); Assert.True(t.Phase is TablePhase.Turns or TablePhase.Insurance);
        for (int i = 0; i < 40 && t.Phase != TablePhase.Result; i++) { var ch = r.S(0).Choices; if (ch.Count > 0) c.Act("b", ch.Contains(SharedBlackjack.Stand) ? SharedBlackjack.Stand : SharedBlackjack.NoInsurance); r.Go(.5); }
        Assert.Equal(TablePhase.Result, t.Phase); r.Go(60); Assert.Equal(TablePhase.Result, t.Phase); c.ReadyUp("b"); r.Go(.2); Assert.Equal(TablePhase.Waiting, t.Phase); Assert.False(r.Mine(0).Ready);
    }
    [Fact] public void A_friend_sits_down_and_the_second_circle_comes_back_and_the_clock_runs()
    {
        var t = Table(); using var r = new Room(5, t, 1000, 1000); r.Sit(0, 2); r.C[0].Bet("b", 0, 0, 10); r.C[0].Bet("b", 1, 0, 25); r.Go(.2); Assert.Equal(35, r.C[0].OnTables); r.Sit(1, 1); r.Go(.2); Assert.Equal(10, r.C[0].OnTables); Assert.Single(r.Mine(0).Bets); Assert.True(r.S(0).Until > 0);
        r.C[0].Bet("b", 1, 0, 25); r.Go(.1); Assert.Equal("One circle each while friends play", Assert.Single(r.No)); r.Go(26); Assert.NotEqual(TablePhase.Betting, t.Phase); Assert.Empty(r.Mine(1).Hands);
        r.C[1].Bet("b", 0, 0, 5); r.Go(.1); Assert.Equal(2, r.No.Count); // sat down in the middle: the next round
    }
    [Fact] public void In_company_the_turn_runs_out_and_alone_again_it_waits()
    {
        for (int seed = 1; ; seed++)
        {
            var t = Table(); using var r = new Room(seed, t, 1000, 1000); r.Sit(0, 1); r.Sit(1, 2); foreach (var c in r.C) { c.Bet("b", 0, 0, 10); c.ReadyUp("b"); } r.Go(.5); if (t.Phase != TablePhase.Turns || r.S(0).Turn != 1 || r.Mine(1).Hands[0].Done) continue;
            r.Go(21); Assert.Equal(2, r.S(0).Turn); Assert.Equal(SharedBlackjack.Stand, r.Mine(0).Did); r.C[0].GetUp("b"); r.Go(1.5); Assert.Equal(2, r.S(1).Turn); Assert.True(r.S(1).Until > 0); // the one who has gone still has a hand here
            r.C[1].Act("b", SharedBlackjack.Stand); r.Go(12); Assert.Equal(0, r.C[0].OnTables); Assert.Equal(1, r.S(1).Seats.Count(s => s.Player != 0)); return;
        }
    }
    [Theory] [InlineData("vegas", 3)] [InlineData("single", 4)] [InlineData("modern", 5)]
    public void One_shoe_for_all_and_the_count_is_the_count_of_its_cards(string rules, int players)
    {
        var rule = rules == "vegas" ? BlackjackRules.VegasClassic : rules == "single" ? BlackjackRules.SingleDeck : BlackjackRules.ModernFloor; var t = Table(rule); t.ResultTime = .1; t.CardTime = .05; using var r = new Room(9, t, Enumerable.Repeat(100000m, players).ToArray()); for (int i = 0; i < players; i++) r.Sit(i, i);
        var rnd = new Random(3); int done = 0, last = 0, running = 0, seen = 0, shoe = -1, shuffles = 0, splits = 0, doubles = 0, insured = 0, given = 0; var start = r.C.Sum(c => c.Balance); decimal net = 0; foreach (var c in r.C) c.Settled += s => net += s.Net; int Hi(int code) { int v = BlackjackHand.BlackjackValue(Cards.Card(code)); return v <= 6 ? 1 : v >= 10 ? -1 : 0; }
        for (int k = 0; k < 60000 && done < 300; k++)
        {
            foreach (var (c, who) in r.C.Select((c, i) => (c, i))) { if (!r.New(who)) continue; var s = c.StateOf("b")!; var me = c.MySeat(s)!; if (s.Phase <= TablePhase.Betting) { if (me.Bets.Count == 0) c.Bet("b", 0, 0, rnd.Next(1, 100)); else if (!me.Ready) c.ReadyUp("b"); } else if (s.Choices.Count > 0) { int a = s.Choices.Contains(SharedBlackjack.Split) ? SharedBlackjack.Split : s.Choices[rnd.Next(s.Choices.Count)]; if (a == SharedBlackjack.Split) splits++; if (a == SharedBlackjack.Double) doubles++; if (a == SharedBlackjack.Insure) insured++; if (a == SharedBlackjack.Surrender) given++; c.Act("b", a); } }
            r.Pump(); var v = r.S(0); if (v.Phase != TablePhase.Result || v.Round == last) continue; last = v.Round; done++;
            string Cardlist(TableState x) => string.Join("|", x.Dealer) + "/" + string.Join("/", x.Seats.Select(s => string.Join("|", s.Hands.Select(h => string.Join(",", h.Cards))))); for (int i = 1; i < players; i++) Assert.Equal(Cardlist(v), Cardlist(r.S(i)));
            if (v.Numbers[0] != shoe) { shoe = v.Numbers[0]; running = seen = 0; shuffles++; } var all = v.Dealer.Concat(v.Seats.SelectMany(s => s.Hands).SelectMany(h => h.Cards)).ToList(); running += all.Sum(Hi); seen += all.Count; Assert.Equal(running, v.Numbers[3] - 128); Assert.Equal(rule.DeckCount * 52 - seen, v.Numbers[1] * 100 + v.Numbers[2]);
        }
        r.Go(1); Assert.Equal(300, done); Assert.Empty(r.No); Assert.Equal(start + net, r.C.Sum(c => c.Balance)); Assert.True(splits > 20 && doubles > 20 && insured > 3, $"{splits} {doubles} {insured}"); if (rule.SurrenderAllowed) Assert.True(given > 10); Assert.True(rules == "single" ? shuffles == 300 : shuffles is > 10 and < 200, shuffles + " shuffles"); _out.WriteLine($"{rules}: 300 rounds, {shuffles} shoes, {splits} splits, {doubles} doubles, {insured} insured, {given} surrenders, net {net}");
    }
    [Fact] public void The_house_may_shuffle_and_a_floor_may_have_higher_bets()
    {
        var t = Table(); t.Limit = 5000; using var r = new Room(9, t, 50000); r.Sit(0, 2); int before = -1; for (int i = 0; i < 3; i++) { if (i == 2) t.Shuffle(); r.C[0].Bet("b", 0, 0, 5000); r.Go(.1); r.C[0].ReadyUp("b"); r.Go(.3); if (i == 1) before = r.S(0).Numbers[0]; if (i == 2) { Assert.NotEqual(before, r.S(0).Numbers[0]); Assert.Equal(312, r.S(0).Numbers[1] * 100 + r.S(0).Numbers[2]); Assert.Equal(128, r.S(0).Numbers[3]); } for (int k = 0; k < 40 && t.Phase != TablePhase.Result; k++) { var ch = r.S(0).Choices; if (ch.Count > 0) r.C[0].Act("b", ch.Contains(2) ? 2 : 7); r.Go(.4); } r.C[0].ReadyUp("b"); r.Go(.3); } Assert.Empty(r.No); r.C[0].Bet("b", 0, 0, 5001); r.Go(.1); Assert.Single(r.No);
    }
    [Fact] public void The_house_edge_is_that_of_the_single_table()
    {
        static int Choose(int total, bool soft, int up, bool pair, int first, Func<int, bool> may) => pair && (first == 11 || first == 8) && may(4) ? 4 : !soft && (total == 11 || total == 10 && up < 10) && may(3) ? 3 : (soft ? total <= 17 : total <= 11 || total <= 16 && up >= 7) ? 1 : 2;
        static int V(int code) => BlackjackHand.BlackjackValue(Cards.Card(code)); static (int, bool) Total(IEnumerable<int> cs) { int t = 0, a = 0; foreach (int c in cs) { int v = V(c); t += v; if (v == 11) a++; } while (t > 21 && a > 0) { t -= 10; a--; } return (t, a > 0); }
        (double edge, double error) Of(List<double> x) { double m = x.Average(); return (m * 100, Math.Sqrt(x.Sum(v => (v - m) * (v - m)) / x.Count / x.Count) * 100); }
        var one = new List<double>(); { var rng = new SeededRng(77); var g = new BlackjackGame(BlackjackRules.VegasClassic, new Shoe(6, BlackjackRules.VegasClassic.ReshuffleThreshold), rng); for (int n = 0; n < 150000; n++) { g.Reset(); g.Start(new[] { 10m }); if (g.InsuranceOffered) g.TakeInsurance(false); while (g.Phase == BlackjackPhase.PlayerActions) { var h = g.CurrentHand!; var o = g.ActionOptions(); g.Act((BlackjackAction)(Choose(h.Total, h.IsSoft, BlackjackHand.BlackjackValue(g.DealerUpcard), h.IsPair, BlackjackHand.BlackjackValue(h.Cards[0]), a => o.Contains((BlackjackAction)(a - 1))) - 1)); } var s = g.Settle(); one.Add((double)(s.TotalReturned - s.TotalStaked) / 10); } }
        var many = new List<double>(); var t = Table(); t.ResultTime = .01; t.CardTime = .001; using (var r = new Room(78, t, Enumerable.Repeat(9000000m, 5).ToArray())) { for (int i = 0; i < 5; i++) { r.Sit(i, i); r.C[i].Settled += s => many.Add((double)s.Net / 10); }
            while (many.Count < 100000) { foreach (var (c, who) in r.C.Select((c, i) => (c, i))) { if (!r.New(who)) continue; var s = c.StateOf("b")!; var me = c.MySeat(s)!; if (s.Phase <= TablePhase.Betting) { if (me.Bets.Count == 0) { c.Bet("b", 0, 0, 10); c.ReadyUp("b"); } } else if (s.Phase == TablePhase.Insurance) { if (s.Choices.Count > 0) c.Act("b", 7); } else if (s.Turn >= 0 && s.Choices.Count > 0) { var h = me.Hands[s.TurnHand].Cards; var (total, soft) = Total(h); c.Act("b", Choose(total, soft, V(s.Dealer[0]), h.Count == 2 && V(h[0]) == V(h[1]), V(h[0]), a => s.Choices.Contains(a))); } } r.Pump(); } Assert.Empty(r.No); }
        var (a, ea) = Of(one); var (b, eb) = Of(many); eb *= 1.25; /* five hands against one dealer hang together */ _out.WriteLine($"single table {a:0.00} % +- {ea:0.00} ({one.Count} hands), shared table {b:0.00} % +- {eb:0.00} ({many.Count} hands)"); Assert.True(Math.Abs(a - b) < 3 * Math.Sqrt(ea * ea + eb * eb), $"{a} {b}");
    }
}
