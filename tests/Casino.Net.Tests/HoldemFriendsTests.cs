using Casino.Core;
using Casino.Net;

namespace Casino.Net.Tests;

/// <summary>Hold'em as the 3D game plays it: Patient, with regulars of the house on the free chairs.</summary>
public class HoldemFriendsTests
{
    private sealed class Room : IDisposable
    {
        public NetHost Host; public List<NetClient> C = new(); public double Now = 100; public List<string> No = new(); public readonly SharedHoldem T;
        public Room(int seed, params decimal[] money) { T = new SharedHoldem("h", names: new[] { "Vinny", "Lola", "Ace", "Mabel", "Rex", "Ginny", "Sal", "Dot" }) { Patient = true }; Host = new NetHost(null, new SeededRng(seed)); Host.AddTable(T); Host.TableFailed += (t, e) => No.Add("FAILED " + e); foreach (var m in money) { var c = Host.LocalClient(new JoinInfo { Name = "P" + C.Count, Balance = m }); c.Denied += No.Add; C.Add(c); } Go(.2); foreach (var c in C) c.Watch("h"); Go(.3); }
        public void Sit(int who, int seat) { C[who].Sit("h", seat); Go(.1); }
        public void Go(double s) { for (double x = 0; x < s; x += .05) Pump(); } public void Pump() { Now += .05; foreach (var c in C) c.Pump(Now); Host.Pump(Now); }
        public TableState S(int who) => C[who].StateOf("h")!; public SeatState? Mine(int who) => C[who].MySeat(S(who)); public void Dispose() => Host.Dispose();
        public bool Until(Func<bool> done, double most, Action? each = null) { for (double x = 0; x < most && !done(); x += .05) { each?.Invoke(); Pump(); } bool ok = done(); Pump(); Pump(); return ok; }
        public void Calm(int who) { var s = S(who); if (s.Choices.Count > 0) C[who].Act("h", s.Choices.Contains(SharedHoldem.Call) ? SharedHoldem.Call : SharedHoldem.Check_); }
    }

    [Fact] public void Alone_the_hand_waits_for_Deal_and_nobody_hurries()
    {
        using var r = new Room(5, 500, 500); Assert.DoesNotContain(r.S(1).Seats, s => s.Bot); r.Sit(0, 0); Assert.Equal(5, r.S(1).Seats.Count(s => s.Bot)); Assert.Equal(5, r.S(1).Seats.Where(s => s.Bot).Select(s => s.Name).Distinct().Count());
        r.Go(60); Assert.Equal(0, r.T.Round); r.C[0].ReadyUp("h"); Assert.True(r.Until(() => r.S(0).Choices.Count > 0, 30)); int step = r.S(0).Step; r.Go(120); Assert.Equal(step, r.S(0).Step); Assert.Equal(0u, r.S(0).Until);
        r.Sit(1, 3); r.Go(.2); Assert.True(r.S(0).Until > 0); Assert.InRange(r.C[0].SecondsLeft(r.S(0)), 15, 20); Assert.DoesNotContain(r.Mine(1)!.Hands.SelectMany(h => h.Cards), c => c != Cards.Back); Assert.Empty(r.No);
    }
    [Fact] public void Only_who_is_ready_gets_cards_and_pays_blinds()
    {
        using var r = new Room(6, 500, 500, 500); for (int i = 0; i < 3; i++) r.Sit(i, i); r.C[0].ReadyUp("h"); r.C[1].ReadyUp("h"); r.Go(2); Assert.Equal(TablePhase.Betting, r.T.Phase); Assert.True(r.Until(() => r.T.Phase == TablePhase.Turns, 10));
        var s = r.S(0); Assert.Equal(5, s.Seats.Count(x => x.Hands.Count > 0)); Assert.Empty(s.Seats[2].Hands); Assert.False(s.Seats[2].Bot); Assert.Equal(500, s.Seats[2].Stack); Assert.Equal(0, r.C[2].OnTables); Assert.Equal(500, r.Host.AccountOf(r.C[0].Id)!.OnTables);
    }
    [Fact] public void Who_leaves_in_the_middle_has_the_rest_free_at_once_and_is_booked_once()
    {
        for (int seed = 1; seed < 30; seed++)
        {
            using var r = new Room(seed, 300, 300); r.Sit(0, 0); r.Sit(1, 1); var got = new List<Settlement>(); r.C[1].Settled += got.Add; foreach (var c in r.C) c.ReadyUp("h"); Assert.True(r.Until(() => r.S(1).Choices.Contains(SharedHoldem.Raise) && r.S(1).Turn == 1, 60, () => r.Calm(0))); r.C[1].Act("h", SharedHoldem.Raise, 0, r.S(1).MinRaise); r.Go(.1);
            decimal put = r.S(0).Seats[1].Stake; Assert.True(put > 0); r.C[1].GetUp("h"); r.Go(.1); if (seed % 2 == 0) r.C[1].Watch("h", false); r.Go(.1); if (got.Count == 0) Assert.Equal(put, r.Host.AccountOf(r.C[1].Id)!.OnTables); Assert.True(r.C[1].StateOf("h") == null || r.Mine(1) == null); Assert.True(r.Until(() => got.Count == 1, 200, () => r.Calm(0))); r.Go(20); Assert.Single(got); Assert.Equal(300 + got[0].Net, r.C[1].Balance); Assert.Equal(0, r.C[1].OnTables);
            Assert.True(r.S(0).Seats[1].Bot); if (seed % 2 == 0 && r.C[1].StateOf("h") is { } old) Assert.DoesNotContain(old.Seats, x => x.Hands.Any(h => h.Cards.Any(c => c != Cards.Back) && x.Player == r.C[1].Id && old.Phase == TablePhase.Turns)); Assert.Equal(100, r.S(0).Seats[1].Stack); Assert.DoesNotContain(r.No, x => x.StartsWith("FAILED"));
        }
    }
    [Fact] public void Going_home_after_the_booking_loses_nothing_more()
    {
        using var r = new Room(4, 300, 300); r.Sit(0, 0); r.Sit(1, 1); var got = new List<Settlement>(); r.C[1].Settled += got.Add; foreach (var c in r.C) c.ReadyUp("h"); Assert.True(r.Until(() => got.Count > 0, 200, () => { r.Calm(0); r.Calm(1); })); Assert.Equal(TablePhase.Result, r.T.Phase); Assert.Equal(0, r.C[1].OnTables); Assert.True(got[0].Staked > 0); r.C[1].Leave(); Assert.Single(got); Assert.Equal(300 + got[0].Net, r.C[1].Balance);
    }
    [Fact] public void The_hand_of_a_regular_goes_on_when_a_friend_takes_the_chair()
    {
        using var r = new Room(9, 500, 500); r.Sit(0, 0); r.C[0].ReadyUp("h"); Assert.True(r.Until(() => r.S(0).Choices.Count > 0, 30)); int k = r.S(0).Seats.FindIndex(x => x.Bot && !x.Out); r.Sit(1, k); var x = r.S(1).Seats[k];
        Assert.True(x.Bot); Assert.Equal(r.C[1].Id, x.Player); Assert.StartsWith("P1", r.C[1].Players.First(p => p.Id == x.Player).Name); Assert.NotEqual("P1", x.Name); Assert.All(x.Hands[0].Cards, c => Assert.Equal(Cards.Back, c)); Assert.Empty(r.S(1).Choices); int round = r.T.Round;
        Assert.True(r.Until(() => r.T.Phase == TablePhase.Result, 200, () => r.Calm(0))); r.C[0].ReadyUp("h"); r.C[1].ReadyUp("h"); Assert.True(r.Until(() => r.T.Round > round && r.Mine(1)!.Hands.Count == 1, 5)); Assert.DoesNotContain(Cards.Back, r.Mine(1)!.Hands[0].Cards); Assert.False(r.Mine(1)!.Bot); Assert.Equal(500, r.C[1].Balance);
    }
    [Theory, InlineData(1), InlineData(2), InlineData(3)] public void The_steps_tell_the_whole_hand(int seed)
    {
        using var r = new Room(seed, 400, 150, 80, 0); for (int i = 0; i < 3; i++) r.Sit(i, i * 2); r.T.BotTime = .05; r.T.ShowTime = r.T.ResultTime = .3; r.T.PauseTime = 1; var dice = new Random(seed); int hands = 0, shows = 0, cut = 0; TableState? was = null; var total = r.C.Sum(c => c.Balance); decimal net = 0; foreach (var c in r.C) c.Settled += x => net += x.Net;
        for (int i = 0; i < 60000 && hands < 120; i++)
        {
            r.Pump(); for (int k = 0; k < 3; k++) { var m = r.S(k); var me = r.Mine(k); if (me == null) continue; if (r.C[k].Balance < 1) r.C[k].ReportMoney(100 - r.C[k].Balance); if (m.Phase <= TablePhase.Betting && !me.Ready) r.C[k].ReadyUp("h"); if (m.Choices.Count == 0) continue; int a = m.Choices[dice.Next(m.Choices.Count)]; r.C[k].Act("h", a, 0, a == SharedHoldem.Raise ? dice.Next(8) == 0 ? m.MaxRaise : m.MinRaise : 0); }
            var s = r.S(3); if (s == was || s.Acts.Count == 0) continue; if (was != null && was.Round == s.Round) Assert.True(s.ActsFrom + s.Acts.Count >= was.ActsFrom + was.Acts.Count); if (s.ActsFrom > 0) cut++; else
            {
                var put = new decimal[6]; int board = 0; var street = new decimal[6]; foreach (var a in s.Acts) { if (a.Board > board) Array.Clear(street); Assert.True(a.Board >= board); board = a.Board; put[a.Seat] += a.Put; street[a.Seat] += a.Put; Assert.Equal(street[a.Seat], a.To); } for (int k = 0; k < 6; k++) Assert.Equal(s.Phase == TablePhase.Result ? s.Seats[k].Staked : s.Seats[k].Stake, put[k]); Assert.Equal(s.Pot, put.Sum());
                Assert.True(s.Board.Count >= board);
            }
            if (s.Phase == TablePhase.Running && was?.Phase != TablePhase.Running) { hands++; bool show = s.Seats.Count(x => x.Hands.Count > 0 && !x.Out) > 1; if (show) shows++; Assert.Equal(s.Seats.Sum(x => x.Staked), s.Seats.Sum(x => x.Returned)); foreach (var x in s.Seats) foreach (var h in x.Hands) foreach (int c in h.Cards) Assert.Equal(show && !x.Out, c != Cards.Back); }
            else if (s.Phase == TablePhase.Turns) Assert.All(s.Seats, x => Assert.All(x.Hands, h => Assert.All(h.Cards, c => Assert.Equal(Cards.Back, c))));
            was = s;
        }
        Assert.Equal(120, hands); Assert.True(shows > 20, "showdowns " + shows); Assert.True(net != 0); Assert.DoesNotContain(r.No, x => x.StartsWith("FAILED"));
    }
}
