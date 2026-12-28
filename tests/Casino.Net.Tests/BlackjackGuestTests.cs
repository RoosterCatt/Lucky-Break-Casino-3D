using Casino.Core;
using Casino.Core.Blackjack;
using Casino.Net;
using Xunit.Abstractions;

namespace Casino.Net.Tests;

/// <summary>Guests of the house at the blackjack table: real hands from the same shoe, no account, no real money.</summary>
public class BlackjackGuestTests
{
    private readonly ITestOutputHelper _out; public BlackjackGuestTests(ITestOutputHelper o) => _out = o;
    private static BlackjackRules Rule(string r) => r == "vegas" ? BlackjackRules.VegasClassic : r == "single" ? BlackjackRules.SingleDeck : BlackjackRules.ModernFloor;
    private static int V(int code) => BlackjackHand.BlackjackValue(Cards.Card(code)); private static int Hi(int code) { int v = V(code); return v <= 6 ? 1 : v >= 10 ? -1 : 0; }
    private static (int, bool) Total(IEnumerable<int> cs) { int t = 0, a = 0; foreach (int c in cs) { int v = V(c); t += v; if (v == 11) a++; } while (t > 21 && a > 0) { t -= 10; a--; } return (t, a > 0); }
    /// <summary>The player alone with the house's guests, as in single player. Plays a simple fixed way.</summary>
    private sealed class One
    {
        public readonly SharedBlackjack T; public readonly OwnTable O; public decimal Money = 1_000_000_000; public int Round; public double Time; public readonly List<string> No = new(); public Exception? Bad;
        public One(BlackjackRules r, int seed, int seat = 2, bool fast = true) { T = new SharedBlackjack("b", r, 5) { Patient = true }; if (fast) { T.GuestTime = T.DealTime = 0; T.CardTime = .001; T.ResultTime = .001; } O = new OwnTable(T, new SeededRng(seed)); O.Failed += e => Bad = e; Say(O.Sit(seat, "P", Money)); }
        public void Say(string? no) { if (no != null) No.Add(no); } public SeatState Mine => O.State.Seats.Single(s => s.Player == OwnTable.Me); public void Pump(double dt = .05) { Time += dt; O.Pump(dt, Money); }
        public void Guests(params int[] seats) { for (int i = 0; i < 5; i++) T.Guest(i, seats.Contains(i) ? 25 : 0); }
        /// <summary>One round to its result; returns net in units of the bet.</summary>
        public decimal Play(decimal a = 10, decimal b = 0, Action<TableState>? each = null, double dt = .05, Func<int, bool>? stop = null)
        {
            if (O.State.Phase == TablePhase.Result) Say(O.Ready()); for (int i = 0; i < 2000 && O.State.Phase > TablePhase.Betting; i++) Pump(dt); int was = O.State.Round; if (a > 0) Say(O.Bet(0, a)); if (b > 0) Say(O.Bet(1, b)); Say(O.Ready());
            for (int i = 0; i < 100000; i++)
            {
                Pump(dt); var s = O.State; if (Bad != null) throw Bad; each?.Invoke(s); if (s.Phase == TablePhase.Result && s.Round > was) { Round = s.Round; var m = Mine; Money += m.Returned - m.Staked; return m.Returned - m.Staked; }
                if (s.Choices.Count == 0) continue; if (s.Phase == TablePhase.Insurance) { Say(O.Act(SharedBlackjack.NoInsurance)); continue; } var (t, soft) = Total(s.Seats[s.Turn].Hands[s.TurnHand].Cards); int up = V(s.Dealer[0]), first = V(s.Seats[s.Turn].Hands[s.TurnHand].Cards[0]);
                Say(O.Act(s.Choices.Contains(4) && (first == 11 || first == 8) ? 4 : s.Choices.Contains(3) && !soft && (t == 11 || t == 10 && up < 10) ? 3 : (soft ? t <= 17 : t <= 11 || t <= 16 && up >= 7) ? 1 : 2));
            }
            throw new Exception("the round does not end");
        }
    }

    [Theory] [InlineData("vegas")] [InlineData("single")] [InlineData("modern")]
    public void The_count_is_the_count_of_all_cards_and_guests_come_and_go(string rules)
    {
        var rule = Rule(rules); var o = new One(rule, 7); var rnd = new Random(4); int shoe = -1, running = 0, seen = 0, hands = 0, splits = 0, doubles = 0, busts = 0, gone = 0; decimal lost = 0, start = o.Money, net = 0; int[] at = { 0, 1, 3 };
        for (int k = 0; k < 1500; k++)
        {
            if (k % 7 == 0) at = new[] { 0, 1, 3, 4 }.Where(_ => rnd.Next(3) > 0).ToArray(); if (o.O.State.Phase == TablePhase.Result) { o.Say(o.O.Ready()); o.Pump(); } o.Guests(at); var plays = at.ToArray(); bool second = k % 5 == 0 && at.Length < 4;
            net += o.Play(10, second ? 15 : 0, s => { if (s.Phase == TablePhase.Turns && k % 11 == 3 && at.Length > 0) { at = at.Skip(1).ToArray(); o.Guests(at); gone++; k++; } }); var v = o.O.State; if (v.Numbers[0] != shoe) { shoe = v.Numbers[0]; running = seen = 0; }
            foreach (int p in plays) { var x = v.Seats[p]; Assert.True(x.Hands.Count > 0, $"guest {p} has no hand"); Assert.Equal(0, x.Player); Assert.Equal(0, x.Stake); Assert.Equal(x.Hands.Sum(h => h.Bet), x.Staked); lost += x.Staked - x.Returned; hands += x.Hands.Count; if (x.Hands.Count > 1) splits++; doubles += x.Hands.Count(h => h.Doubled); busts += x.Hands.Count(h => Total(h.Cards).Item1 > 21); }
            if (second) Assert.Equal(new[] { 0, 1 }, o.Mine.Numbers.Distinct()); var all = v.Dealer.Concat(v.Seats.SelectMany(s => s.Hands).SelectMany(h => h.Cards)).ToList(); Assert.DoesNotContain(52, all); running += all.Sum(Hi); seen += all.Count; Assert.Equal(running, v.Numbers[3] - 128); Assert.Equal(rule.DeckCount * 52 - seen, v.Numbers[1] * 100 + v.Numbers[2]);
        }
        Assert.Empty(o.No); Assert.Equal(start + net, o.Money); Assert.True(splits > 20 && doubles > 50 && busts > 100 && gone > 20); _out.WriteLine($"{rules}: {hands} hands of guests, {splits} splits, {doubles} doubles, {busts} busts, {gone} left in the middle, the guests lost {lost}");
    }
    [Fact] public void Sitting_out_the_guests_play_alone_and_it_goes_on_by_itself()
    {
        var o = new One(BlackjackRules.VegasClassic, 3); o.Say(o.O.Ready()); o.Pump(5); Assert.Equal(TablePhase.Waiting, o.O.State.Phase); o.O.Ready(false); o.Guests(0, 3); decimal net = o.Play(0); Assert.Equal(0, net); Assert.Empty(o.Mine.Hands); Assert.Equal(2, o.O.State.Seats.Count(s => s.Hands.Count > 0)); for (int i = 0; i < 9; i++) o.Pump(); Assert.Equal(TablePhase.Waiting, o.O.State.Phase); Assert.False(o.Mine.Ready);
    }
    [Fact] public void Two_circles_need_a_free_chair_and_no_guest_takes_it()
    {
        var o = new One(BlackjackRules.VegasClassic, 3); o.Guests(0, 1, 3, 4); o.Pump(); Assert.Equal(-1, SharedBlackjack.Second(o.O.State.Seats, 2, true)); Assert.Equal("No free circle", o.O.Bet(1, 10)); o.Guests(0, 1, 4); o.Pump(); Assert.Equal(3, SharedBlackjack.Second(o.O.State.Seats, 2, true)); Assert.Null(o.O.Bet(1, 10)); Assert.Null(o.O.Bet(0, 10));
        o.Guests(0, 1, 3, 4); o.Pump(); Assert.False(o.O.State.Seats[3].Bot); Assert.Null(o.O.Ready()); o.Pump(); Assert.Equal(3, SharedBlackjack.Second(o.O.State.Seats, 2, false)); o.Guests(0, 1, 3, 4); o.Pump(); Assert.True(o.O.State.Seats[3].Bot); Assert.Equal(3, SharedBlackjack.Second(o.O.State.Seats, 2, false));
    }
    [Fact] public void Nobody_sits_on_a_guest_who_plays_and_players_keep_their_money()
    {
        var t = new SharedBlackjack("b", BlackjackRules.VegasClassic) { Patient = true }; using var host = new NetHost(null, new SeededRng(6)); host.AddTable(t); double now = 100; var no = new List<string>(); var c = Enumerable.Range(0, 3).Select(i => host.LocalClient(new JoinInfo { Name = "P" + i, Balance = 1000 })).ToList(); decimal net = 0; int booked = 0; foreach (var x in c) { x.Denied += no.Add; x.Settled += s => { net += s.Net; booked++; }; }
        void Go(double s) { for (double x = 0; x < s; x += .05) { now += .05; foreach (var y in c) y.Pump(now); host.Pump(now); } } Go(.2); foreach (var x in c) x.Watch("b"); c[0].Sit("b", 2); t.Guest(1, 50); t.Guest(3, 25); Go(.2); c[0].Bet("b", 0, 0, 10); Go(.1); c[0].ReadyUp("b"); Go(.3);
        c[1].Sit("b", 1); Go(.1); Assert.Equal("A guest still plays here", Assert.Single(no)); no.Clear(); c[1].Sit("b", 0); Go(.2); t.Guest(1, 0); Assert.True(t.Plays(1)); int k = 0; void Answer(int who) { var s = c[who].StateOf("b")!; if (s.Choices.Count > 0) c[who].Act("b", s.Phase == TablePhase.Insurance ? 7 : 2); }
        while (t.Phase != TablePhase.Result && k++ < 900) { Answer(0); Go(.1); } Go(.1); string Lies(int who) => string.Join("/", c[who].StateOf("b")!.Seats.Select(s => s.Bot + string.Join("|", s.Hands.Select(h => string.Join(",", h.Cards))))); Assert.Equal(Lies(0), Lies(1)); Assert.Equal(Lies(0), Lies(2)); Assert.Equal(1, booked); Go(12); Assert.Equal(TablePhase.Waiting, t.Phase); Assert.False(t.Plays(1)); Assert.False(c[2].StateOf("b")!.Seats[1].Bot);
        c[2].Sit("b", 3); Go(.2); Assert.Empty(no); Assert.False(c[0].StateOf("b")!.Seats[3].Bot); t.Guest(3, 25); Go(.1); Assert.False(c[0].StateOf("b")!.Seats[3].Bot); t.Guest(4, 25);
        for (int r = 0; r < 40; r++) { for (int i = 0; i < 3; i++) { c[i].Bet("b", 0, 0, 10); c[i].ReadyUp("b"); } Go(.5); for (k = 0; k < 900 && t.Phase > TablePhase.Betting; k++) { for (int i = 0; i < 3; i++) { Answer(i); if (t.Phase == TablePhase.Result) c[i].ReadyUp("b"); } Go(.1); } }
        Assert.Equal(3000 + net, c.Sum(x => x.Balance)); Assert.True(booked > 100); Assert.Equal(0, c.Sum(x => x.OnTables));
    }
    /// <summary>Time with all cards laid at the pace of the screens (0.32 s a card), the player answers at once.</summary>
    [Fact] public void A_guest_costs_at_most_two_seconds()
    {
        double Time(int guests, bool hurry) { var o = new One(BlackjackRules.VegasClassic, 11, 2, false) { }; o.T.GuestTime = .35; o.T.DealTime = 0; o.T.CardTime = .01; o.Guests(new[] { 1, 3, 0, 4 }.Take(guests).ToArray()); double sum = 0; int n = 300; for (int i = 0; i < n; i++) { bool said = false; if (o.O.State.Phase == TablePhase.Result) { o.Say(o.O.Ready()); o.Pump(); } double from = o.Time; o.Play(10, 0, _ => { if (hurry && !said) { said = true; o.O.Act(SharedBlackjack.Hurry); } }, .02); sum += o.Time - from + .32 * (o.O.State.Dealer.Count + o.O.State.Seats.Sum(s => s.Hands.Sum(h => h.Cards.Count))); } return sum / n; }
        var t = new[] { 0, 1, 2, 4 }.Select(g => (g, a: Time(g, false), b: Time(g, true))).ToList(); foreach (var (g, a, b) in t) _out.WriteLine($"{g} guests: {a:0.0} s a round, {b:0.0} s when the player hurries them"); Assert.All(t.Skip(1), x => Assert.True((x.a - t[0].a) / x.g <= 2, $"{x}"));
    }
    [Fact] public void The_house_edge_is_the_same_with_and_without_guests()
    {
        int n = int.TryParse(Environment.GetEnvironmentVariable("LBC_EDGE"), out int m) ? m : 40000; var got = new List<(double e, double se)>(); foreach (int guests in new[] { 0, 3 })
        {
            var x = new double[n]; System.Threading.Tasks.Parallel.For(0, 4, p => { var o = new One(BlackjackRules.VegasClassic, 100 + p + guests * 10); if (guests > 0) o.Guests(0, 1, 3); for (int i = p; i < n; i += 4) x[i] = (double)o.Play() / 10; if (o.No.Count > 0) throw new Exception(o.No[0]); }); double e = x.Average(), se = Math.Sqrt(x.Sum(v => (v - e) * (v - e)) / n / n); got.Add((e, se)); _out.WriteLine($"{guests} guests: player {e * 100:0.000} % +-{se * 100:0.000} ({n} rounds)");
        }
        double d = got[1].e - got[0].e, s = Math.Sqrt(got[0].se * got[0].se + got[1].se * got[1].se); _out.WriteLine($"difference {d * 100:0.000} % +-{s * 100:0.000}"); Assert.True(Math.Abs(d) < 3.5 * s);
    }
}
