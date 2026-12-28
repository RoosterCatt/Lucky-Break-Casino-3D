using System.Text;
using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

/// <summary>Whole evenings with real cards. "Worth" is each bet times the edge at that count, measured with Casino.Core beforehand: evenings of real money are far too noisy to compare.</summary>
public class TeamSim(ITestOutputHelper log)
{
    private static readonly (double X, double Z)[] At = [(-7, 0), (0, 0), (7, 0)];
    private static readonly int First = int.TryParse(Environment.GetEnvironmentVariable("TEAM_FIRST"), out int f) ? f : 0;
    private static double[]? _edge;
    /// <summary>Average result per unit of opening bet, by true count -6..6.</summary>
    private static double[] Edge()
    {
        if (_edge is not null) return _edge;
        var sum = new double[13]; var n = new double[13]; var t = new Tables(new SeededRng(4242));
        for (int i = 0; i < 1_500_000; i++) { var r = t.Hand(_ => 10, true, out double c); int k = Math.Clamp((int)Math.Round(c), -6, 6) + 6; sum[k] += (double)(r.Returned - r.Stake) / 10; n[k]++; }
        // A straight line through the buckets, weighted: single buckets are still noisy.
        double w = 0, x = 0, y = 0, xx = 0, xy = 0; for (int k = 0; k < 13; k++) { w += n[k]; x += n[k] * (k - 6); y += sum[k]; xx += n[k] * (k - 6) * (k - 6); xy += (k - 6) * sum[k]; }
        double b = (w * xy - x * y) / (w * xx - x * x), a = (y - b * x) / w; return _edge = Enumerable.Range(0, 13).Select(k => a + b * (k - 6)).ToArray();
    }

    private static GuestGame Open(int seed, int floor)
    {
        var g = GuestGame.New(new SeededRng(seed)); g.UseFloors(); g.SetPainfulWin(6000);
        for (int i = 0; i < 3; i++) g.AddObserver(EyeKind.Dealer, "Dealer " + (i + 1), 0.45 + 0.05 * floor + 0.05 * i, At[i].X, -1, 0, "t" + i);
        g.AddObserver(EyeKind.PitBoss, "Mr. Hale", 0.75, 2, -4, 340); g.AddObserver(EyeKind.PitBoss, "Mrs. Orr", 0.65, -8, -4, 20);
        g.AddObserver(EyeKind.Camera, "Camera 4", 0.7, -13, -5, 60); g.AddObserver(EyeKind.Camera, "Camera 7", 0.7, 13, 5, 250); g.AddObserver(EyeKind.Camera, "Camera 9", 0.6, 0, 9, 180);
        g.AddObserver(EyeKind.Guard, "Guard One", 0.5, 10, 9, 200); g.AddObserver(EyeKind.Guard, "Guard Two", 0.6, -10, 9, 160); g.AddObserver(EyeKind.Scout, "Scout Bell", 0.7, 5, 5, 220); g.AddObserver(EyeKind.Waiter, "Pearl", 0.4, -3, 5, 180);
        return g;
    }

    private sealed class Result { public double Money, Worth, Hot, End, Top; public bool Watched, Fallen, All; public double Tie; }
    private enum Kind { Careful, Greedy, Clumsy, Friends, Lone, OneFriend }

    private static Result Evening(int seed, int floor, Kind kind)
    {
        var edge = Edge(); var res = new Result(); var g = Open(seed, floor); var rng = new SeededRng(seed + 7); var def = FloorBook.All[floor - 1];
        decimal max = def.MaxBet, least = max / 50; var cards = Enumerable.Range(0, 3).Select(i => new Tables(new SeededRng(seed * 3 + i))).ToArray();
        int people = kind is Kind.Lone or Kind.OneFriend ? 1 : kind == Kind.Friends ? 2 : 3; bool teamed = kind <= Kind.Clumsy;
        var ai = new ComputerTeam((TeamStyle)Math.Min((int)kind, 2), least, max, rng); var fell = new bool[people + 1]; var gone = new bool[people + 1];
        var guards = Security.New(new SeededRng(seed + 1));
        for (int i = 1; i <= people; i++) { g.AddPlayer(i, "P" + i, max * 40, 0); guards.OnFloor(i, def); }
        void Enter(int i) { g.Go(i, Place.Floor); g.Move(i, 0, 6 - i); g.StandsOn(i, floor); }
        void Sit(int i, int t) { g.Move(i, At[t].X + (i - 2) * 0.8, 0.8); g.Sit(i, "t" + t, Game.Blackjack, cards[t].TrueCount); }
        if (kind != Kind.Careful && kind != Kind.Greedy) for (int i = 1; i <= people; i++) Enter(i);
        void Down(int i) { if (!fell[i]) { fell[i] = true; gone[i] = true; } }
        void Out(int i) { if (gone[i]) return; gone[i] = true; g.Stand(i); g.Go(i, Place.CarPark); }
        double called = -1, code = 0; int hot = -1, funTable = 1, calls = 0; const double dt = 0.75;
        for (double now = 0; now < 180; now += dt)
        {
            if (kind is Kind.Careful or Kind.Greedy) for (int i = 1; i <= people; i++) if (Math.Abs(now - i * 6) < 0.1) Enter(i);
            // Whoever is hunted is caught, unless near a door with some luck; whoever got away does not come back tonight.
            for (int i = 1; i <= people; i++)
            {
                var p = g.Player(i);
                if (!gone[i] && (g.HuntFor(i) is not null || p.Talk is { } t0 && p.Place == Place.BackRoom)) Down(i);
                for (int k = 0; k < 100 && p.Talk is not null; k++) g.Answer(i, g.Answers(i)[0].Index);
                if (p.InviteMinutes > 0) { g.AnswerInvite(i, false); }
            }
            foreach (var r in g.TakeReports()) if (guards.Saw(r.Player, Offence.Report)) { var v = guards.Warn(r.Player); g.Warned(r.Player, v.Points, v.Number, v.Out); if (v.Out) Down(r.Player); }
            for (int i = 1; i <= people; i++) { guards.Tick(i, dt, !gone[i]); if (!gone[i] && g.StageOf(i) >= Stage.Watched) res.Watched = true; if (fell[i] && g.HuntFor(i) is not null) g.Caught(i); }
            if (Enumerable.Range(1, people).All(i => gone[i])) break;
            if (teamed && ai.Together && fell.Any(f => f) && now > 0) { /* the clumsy ones stay and look */ }
            // One round at each table.
            for (int i = 1; i <= people; i++)
            {
                var p = g.Player(i); if (gone[i] || p.Place != Place.Floor) continue;
                bool big = teamed && i == people || kind == Kind.Lone; int t = teamed && !big ? i - 1 : teamed ? hot : kind == Kind.Lone ? 1 : funTable;
                double danger = g.Danger(i), tie = g.TiesOf(i).Select(x => x.Strength).DefaultIfEmpty(0).Max();
                if (teamed)
                {
                    if (!big && (kind == Kind.Careful && (danger > 58 || tie > 78) || kind == Kind.Greedy && danger > 64)) { Out(i); continue; }
                    if (big)
                    {
                        bool seated = p.PlotId.Length > 0;
                        var move = ai.Next(g.StageOf(i), danger, tie, seated, called >= 0 && now >= called, dt);
                        if (move == BigMove.GoHome) { Out(i); continue; }
                        if (move == BigMove.Cover) { g.Do(i, rng.NextDouble() < 0.6 ? Deed.Tip : Deed.SmallTalk); res.Money -= (double)least / 5; res.Worth -= (double)least / 5; if (!seated) continue; }
                        if (!seated) { if (called >= 0 && now >= called && hot >= 0 && move == BigMove.Come && !gone[hot + 1]) Sit(i, hot); else { g.Move(i, (now % 20) - 7, 4.5); if (called < 0) continue; if (move == BigMove.Wait && now > called + 4) { called = -1; hot = -1; } continue; } }
                        t = hot;
                    }
                    else if (p.PlotId.Length == 0) Sit(i, t);
                }
                else if (p.PlotId.Length == 0) Sit(i, t);
                double count = 0; decimal bet = least;
                var hand = cards[t].Hand(c => { count = c; return bet = teamed ? big ? ai.BigBet(c) : ai.SpotterBet : kind == Kind.Lone ? least * (c >= 3 ? 6 : c >= 2 ? 4 : c >= 1 ? 2 : 1) : least * (1 + rng.Next(0, 4) + (rng.NextDouble() < 0.05 ? 8 : 0)); }, true, out _);
                hand.PlotId = "t" + t; g.Round(i, hand);
                res.Money += (double)(hand.Returned - hand.Stake); res.Worth += (double)bet * edge[Math.Clamp((int)Math.Round(count), -6, 6) + 6];
                if (kind == Kind.Lone && danger >= 20 && rng.NextDouble() < 0.1) g.Do(i, Deed.Tip);
                if (kind == Kind.Lone && danger >= 45) { Out(i); continue; }
                if (!teamed && rng.NextDouble() < 0.02) g.Do(i, rng.NextDouble() < 0.5 ? Deed.Drink : Deed.Tip);
                if (teamed && !big)
                {
                    int b = people; bool here = hot == t && g.Player(b).PlotId.Length > 0;
                    if (!gone[b] && g.Player(b).Place == Place.Floor && (here || called < 0 || cards[t].TrueCount < 1 && hot == t) && ai.Spot(cards[t].TrueCount, here) is { } s)
                    {
                        var bp = g.Player(b).Person; if (!here && !ai.Clear) g.Move(b, At[t].X, 5); // the careful one walks past and looks
                        g.Signal(i, s, ai.Clear, out var sent, [new(b, Math.Atan2(p.Person.X - bp.X, p.Person.Z - bp.Z) * 180 / Math.PI, false)]);
                        if (sent.Read.Count > 0) { if (s == Signal.ComeBetBig) { calls++; hot = t; called = now + ai.Delay; } else { g.Stand(b); hot = -1; called = -1; } }
                    }
                }
                if (teamed && rng.NextDouble() < ai.Slip * dt) { g.Said(i, 1 + rng.Next(0, 3), [new(g.Observers[Math.Max(0, t)].Id, 0, 1.5), new(0, 1 + rng.Next(0, 400), 2)]); if (g.WhisperOf(i) is not null) g.TalkOut(i, Excuse.Joke); }
                res.Tie = Math.Max(res.Tie, tie); if (big) { res.Hot++; res.End = now; } res.Top = Math.Max(res.Top, danger);
            }
            if (kind == Kind.Friends) { if (rng.NextDouble() < 0.1) g.TalkedTogether(1, 2); if (rng.NextDouble() < 0.02) { funTable = rng.Next(0, 3); g.Stand(1); g.Stand(2); } }
            if (teamed && ai.CodeLasts > 0 && now - code > ai.CodeLasts && hot < 0) { code = now; for (int i = 1; i <= people; i++) if (!gone[i]) { g.Stand(i); g.Go(i, Place.CarPark); } g.NewCode(1); g.Tick(1); for (int i = 1; i <= people; i++) if (!gone[i]) { g.Go(i, Place.Floor); g.Move(i, 0, 6 - i); g.StandsOn(i, floor); } }
            g.Tick(dt);
        }
        res.Fallen = fell.Any(f => f); res.All = fell.Skip(1).All(f => f); return res;
    }

    [Fact]
    public void Teams_friends_and_a_lone_counter()
    {
        int n = int.TryParse(Environment.GetEnvironmentVariable("TEAM_SEEDS"), out int v) ? v : 60; var o = new StringBuilder(">> edge at 0: " + Edge()[6].ToString("P2") + ", per count " + (Edge()[7] - Edge()[6]).ToString("P2") + "\n");
        var table = new Dictionary<(Kind, int), (double Worth, double Fallen, double All, double Tie)>();
        foreach (int floor in new[] { 1, 2, 4 })
            foreach (Kind k in Enum.GetValues<Kind>())
            {
                var r = Enumerable.Range(1, n).Select(s => Evening((s + First) * 13, floor, k)).ToList();
                var x = table[(k, floor)] = (r.Average(a => a.Worth), r.Average(a => a.Fallen ? 1.0 : 0), r.Average(a => a.All ? 1.0 : 0), r.Max(a => a.Tie));
                o.AppendLine($">> floor {floor} {k,-9} worth {x.Worth,7:0} money {r.Average(a => a.Money),7:0} watched {r.Average(a => a.Watched ? 1.0 : 0),4:P0} caught {x.Fallen,4:P0} all {x.All,4:P0} big hands {r.Average(a => a.Hot),4:0} until {r.Average(a => a.End),4:0} danger {r.Average(a => a.Top),3:0} tie avg {r.Average(a => a.Tie),3:0} max {x.Tie,3:0}");
            }
        log.WriteLine(o.ToString()); if (Environment.GetEnvironmentVariable("TEAM_LOG") is { Length: > 0 } file) File.WriteAllText(file, o.ToString());
        foreach (int f in new[] { 1, 2, 4 })
        {
            Assert.True(table[(Kind.Friends, f)].Tie < 25); Assert.True(table[(Kind.Friends, f)].Fallen <= 0.05);
            Assert.True(table[(Kind.Careful, f)].Worth > 2 * Math.Max(0, table[(Kind.Lone, f)].Worth)); Assert.InRange(table[(Kind.Careful, f)].Fallen, 0.05, 0.3); Assert.True(table[(Kind.Clumsy, f)].Fallen > 0.5);
            Assert.True(table[(Kind.Clumsy, f)].All > table[(Kind.Careful, f)].All);
        }
    }
}
