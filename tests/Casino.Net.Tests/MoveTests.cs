using System.Diagnostics;
using System.Net.Sockets;
using Casino.Net;
using Xunit.Abstractions;

namespace Casino.Net.Tests;

public class MoveTests
{
    private readonly ITestOutputHelper _out; public MoveTests(ITestOutputHelper o) => _out = o;

    [Fact] public void Smooth_and_150_ms_behind()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); h.AllIn(); double t0 = h.Now; h.Host.AddFigure(5, 77, "Vera", default); double X() => h.Now < t0 + 2 ? 0 : 1.2 * (h.Now - t0 - 2); double worst = 0, jump = 0, last = 0; int n = 0;
        while (h.Now < t0 + 8) { h.Host.MoveFigure(5, new Stance { X = (float)X(), Z = -3, Yaw = 350 + (float)(h.Now - t0) * 4, Pose = 2, State = 300 }); h.Step(1 / 60.0); Thread.Sleep(1); if (!a.Figures.TryGetValue(5, out var f)) continue; n++; if (h.Now < t0 + 1) continue; double want = Math.Max(0, 1.2 * (h.Now - .15 - t0 - 2)); worst = Math.Max(worst, Math.Abs(f.At.X - want)); jump = Math.Max(jump, Math.Abs(f.At.X - last)); last = f.At.X; }
        var g = a.Figures[5]; _out.WriteLine($"MEASURED smoothing: worst distance from the ideal {worst * 100:0.0} cm, biggest step in one frame {jump * 100:0.0} cm (ideal 2.0)"); Assert.True(n > 300); Assert.Equal((77, "Vera", (byte)2, (ushort)300, -3f), (g.Look, g.Name, g.At.Pose, g.At.State, g.At.Z)); Assert.True(worst < .06, "worst " + worst); Assert.True(jump < .06, "jump " + jump);
        int gone = 0; a.FigureGone += _ => gone++; h.Host.RemoveFigure(5); h.Until(() => gone == 1); Assert.Empty(a.Figures);
    }
    [Fact] public void Players_see_each_other_and_not_themselves()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); a.Move(new Stance { X = 12.34f, Z = -5, Yaw = 90, Pose = 3 }); h.Until(() => b.FigureOf(a.Id) is { } f && f.At.Pose == 3); h.For(1); Assert.Equal(12.34f, b.FigureOf(a.Id)!.At.X, 2); Assert.Null(a.FigureOf(a.Id)); Assert.True(h.Host.Where(a.Id, out var at)); Assert.Equal(90, at.Yaw);
    }
    /// <summary>Jumping and standing on a table: the height goes over the net, smoothly, and strange values are cut.</summary>
    [Fact] public void Height_and_moving_state()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); a.Move(new Stance { X = 1, Pose = 0x31 }); h.Until(() => b.FigureOf(a.Id) is { } f && f.At.Pose == 0x31); Assert.Equal(0, b.FigureOf(a.Id)!.At.Y);
        a.Move(new Stance { X = 1, Pose = 0x31, Y = .93f }); bool between = false; h.Until(() => { float y = b.FigureOf(a.Id)!.At.Y; between |= y > .02f && y < .9f; return Math.Abs(y - .93f) < .001f; }); Assert.True(between, "the height jumped");
        a.Move(new Stance { X = 1, Y = 99 }); h.Until(() => b.FigureOf(a.Id)!.At.Y == 2.55f); a.Move(new Stance { X = 1, Y = float.NaN }); h.Until(() => b.FigureOf(a.Id)!.At.Y == 0);
    }
    /// <summary>The head of a player goes along with the turn, smoothly; strange angles are cut, and the crowd looks about by itself.</summary>
    [Fact] public void Head_of_a_player()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); h.Host.AddFigure(5, 1, "", new Stance { Yaw = 10, Looks = true, Head = 50, Nod = 20 }); a.Move(new Stance { Yaw = 350 }); h.Until(() => b.FigureOf(a.Id) is { } f && f.At.Yaw > 340 && b.Figures.ContainsKey(5)); Assert.False(b.FigureOf(a.Id)!.At.Looks); h.For(.5); Assert.Equal((false, 0f, 0f), (b.Figures[5].At.Looks, b.Figures[5].At.Head, b.Figures[5].At.Nod));
        a.Move(new Stance { Yaw = 350, Looks = true }); h.Until(() => b.FigureOf(a.Id)!.At.Looks); Assert.Equal((0f, 0f), (b.FigureOf(a.Id)!.At.Head, b.FigureOf(a.Id)!.At.Nod));
        a.Move(new Stance { Yaw = 350, Looks = true, Head = -75, Nod = 30 }); bool between = false; h.Until(() => { var at = b.FigureOf(a.Id)!.At; between |= at.Head < -5 && at.Head > -70; return at.Head == -75 && at.Nod == 30; }); Assert.True(between, "the head jumped"); Assert.True(h.Host.Where(a.Id, out var there)); Assert.Equal((-75f, 30f, true), (there.Head, there.Nod, there.Looks));
        a.Move(new Stance { Looks = true, Head = 999, Nod = -999 }); h.Until(() => b.FigureOf(a.Id)!.At is { Head: 90, Nod: -90 }); a.Move(new Stance { Looks = true, Head = float.NaN, Nod = float.PositiveInfinity }); h.Until(() => b.FigureOf(a.Id)!.At is { Head: 0, Nod: 90 }); a.Move(default); h.Until(() => !b.FigureOf(a.Id)!.At.Looks);
    }
    /// <summary>Every floor of the building stands 150 m further west: players and crowd must arrive there to the centimetre.</summary>
    [Theory] [InlineData(-300)] [InlineData(-450)] [InlineData(-600)] [InlineData(-640)] [InlineData(-750)] [InlineData(-790)] [InlineData(600)] public void Far_floors(float x)
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); h.Host.AddFigure(5, 1, "", new Stance { X = x + 1.23f, Z = -22.4f }); a.Move(new Stance { X = x, Z = 12.34f, Yaw = 90 }); h.Until(() => b.FigureOf(a.Id) is { } f && f.At.Yaw > 80 && b.Figures.ContainsKey(5)); h.For(.5);
        Assert.True(h.Host.Where(a.Id, out var at)); Assert.Equal(x, at.X, .006); Assert.Equal(12.34, at.Z, .006); Assert.Equal(x, b.FigureOf(a.Id)!.At.X, .006); Assert.Equal(x + 1.23, b.Figures[5].At.X, .006); Assert.Equal(-22.4, b.Figures[5].At.Z, .006);
    }
    /// <summary>Every value of the two bytes of the head, as a stranger may send them: inside the neck or the connection ends.</summary>
    [Fact] public void Head_from_a_stranger()
    {
        for (int k = 0; k < 256; k += 5) foreach (bool nod in new[] { false, true })
        {
            using var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); var line = a.Line!; var p = new Pack(); p.Write(); p.Far(0); p.Int(0, -32767, 32767); p.Int(0, 0, 255); p.Int(0, 0, 255); p.Int(nod ? 90 : k, 0, 255); p.Int(nod ? k : 91, 0, 255); p.Int(0, 0, 255); p.Int(0, 0, 65535); line.Send((byte)Net.Msg.Move, p); h.For(.4);
            bool good = nod ? k <= 181 : k <= 180; Assert.True(good != line.Closed, $"{(nod ? "up" : "side")} {k}: closed {line.Closed}"); Assert.Equal(ClientState.In, b.State); if (good && h.Host.Where(a.Id, out var at)) { Assert.InRange(at.Head, -90, 90); Assert.InRange(at.Nod, -90, 90); }
        }
    }
    [Fact] public void Clock_agrees()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); h.AllIn(); h.For(3, .02); Assert.InRange(a.HostMs - h.Host.Ms(h.Now), -45, 45);
    }

    /// <summary>8 players, 120 figures of whom a third walk all the time (and a bad case: all of them), one minute of made-up time.</summary>
    [Theory] [InlineData(.35)] [InlineData(1.0)] public void Traffic(double walking)
    {
        using var h = new House(sockets: true); h.Here("Host"); for (int i = 1; i < 8; i++) h.Tcp("P" + i); h.AllIn(); var r = new Random(5); var fig = new (double x, double z, double yaw, double until, bool go)[121]; for (int i = 1; i <= 120; i++) { fig[i] = (r.Next(-20, 20), r.Next(-15, 15), r.Next(360), 0, false); h.Host.AddFigure(i, i, "Guest " + i, new Stance { X = (float)fig[i].x, Z = (float)fig[i].z }); } h.For(1);
        var p = h.All[1]; long out0 = h.Host.BytesTo(p.Id), in0 = h.Host.BytesFrom(p.Id); double t0 = h.Now; long alloc = GC.GetAllocatedBytesForCurrentThread(); var w = Stopwatch.StartNew(); const double dt = 1 / 60.0; int steps = 0; double hostTime = 0;
        while (h.Now < t0 + 30)
        {
            h.Now += dt; steps++;
            for (int i = 1; i <= 120; i++) { ref var f = ref fig[i]; if (h.Now > f.until) { f.go = r.NextDouble() < walking; f.yaw = r.Next(360); f.until = h.Now + 3 + r.NextDouble() * 5; } if (!f.go) continue; f.x += Math.Sin(f.yaw * Math.PI / 180) * 1.2 * dt; f.z += Math.Cos(f.yaw * Math.PI / 180) * 1.2 * dt; h.Host.MoveFigure(i, new Stance { X = (float)f.x, Z = (float)f.z, Yaw = (float)(f.yaw + 5 * Math.Sin(h.Now)), Pose = 1 }); }
            for (int i = 0; i < 8; i++) h.All[i].Move(new Stance { X = (float)(i + 3 * Math.Sin(h.Now)), Z = (float)(3 * Math.Cos(h.Now + i)), Yaw = (float)(h.Now * 60), Pose = 1 });
            foreach (var c in h.All) c.Pump(h.Now); long tick = Stopwatch.GetTimestamp(); h.Host.Pump(h.Now); hostTime += Stopwatch.GetElapsedTime(tick).TotalMilliseconds; if (steps % 8 == 0) Thread.Sleep(1);
        }
        alloc = GC.GetAllocatedBytesForCurrentThread() - alloc; double s = h.Now - t0, down = (h.Host.BytesTo(p.Id) - out0) / s, up = (h.Host.BytesFrom(p.Id) - in0) / s;
        _out.WriteLine($"MEASURED {walking:P0} walking: to each player {down / 1000:0.0} kB/s, from each {up / 1000:0.00} kB/s, host sends {down * 7 / 1000:0.0} kB/s to 7 friends; host and 8 clients allocate {alloc / s / 1000:0.0} kB/s together; host pump {hostTime / steps:0.000} ms a frame");
        Assert.Equal(127, h.All[1].Figures.Count); Assert.InRange(down, 500, 14000); Assert.True(up < 400); Assert.True(alloc / s < 60000, "allocates " + alloc / s);
    }

    [Fact] public void Stuck_client_does_not_hold_up_the_others()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); for (int i = 1; i <= 120; i++) h.Host.AddFigure(i, i, "Guest " + i, default); h.All.Remove(b); // b hangs: reads nothing any more, its connection stays open
        double longest = 0, gap = 0, seen = h.Now; float was = 0; double t0 = h.Now; int chats = 0; a.Chatted += (_, _) => chats++; var told = new byte[12000];
        while (h.Now < t0 + 9) { for (int i = 1; i <= 120; i++) h.Host.MoveFigure(i, new Stance { X = (float)(h.Now - t0), Yaw = i }); if (h.Now - t0 < 2) h.Host.Tell(b.Id, 1, told); var w = Stopwatch.StartNew(); h.Step(.05); longest = Math.Max(longest, w.Elapsed.TotalMilliseconds); Thread.Sleep(1); if (a.Figures.TryGetValue(3, out var f) && f.At.X != was) { was = f.At.X; seen = h.Now; } gap = Math.Max(gap, h.Now - seen); if (h.All.Count == 1 && chats == 0) a.Chat("hello"); }
        _out.WriteLine($"MEASURED with a stuck client: longest step {longest:0.0} ms, longest time without movement for the other {gap:0.00} s, waiting for the stuck one {h.Host.LineTo(b.Id)?.Waiting}"); Assert.True(gap < .6, "gap " + gap); Assert.True(chats >= 1); h.For(3); Assert.True(a.Players.Single(p => p.Id == b.Id).Away);
    }
    [Fact] public void Slow_client_gets_the_newest_not_everything()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); for (int i = 1; i <= 120; i++) h.Host.AddFigure(i, i, "Guest " + i, default); h.For(1); int k = 0; var all = h.All.ToArray(); h.All.Remove(b); long before = h.Host.BytesTo(b.Id), beforeA = h.Host.BytesTo(a.Id); double t0 = h.Now;
        while (h.Now < t0 + 60) { for (int i = 1; i <= 120; i++) h.Host.MoveFigure(i, new Stance { X = (float)(h.Now - t0), Yaw = (float)h.Now * 40 }); h.Step(.05); if (++k % 120 == 0) b.Pump(h.Now); if (k % 4 == 0) Thread.Sleep(1); Assert.True(h.Host.LineTo(b.Id) is { } l && l.Waiting < 20000, "waiting " + h.Host.LineTo(b.Id)?.Waiting); }
        h.All.Add(b); h.For(1.5); Assert.Equal(ClientState.In, b.State); Assert.Equal(a.Figures[7].At.X, b.Figures[7].At.X, 1); _out.WriteLine($"MEASURED looking only every 6 s: {(h.Host.BytesTo(b.Id) - before) / 1000} kB instead of {(h.Host.BytesTo(a.Id) - beforeA) / 1000} kB");
    }
}
public class CrapsRebuildTests
{
    /// <summary>Random play; after every roll the table is built anew from the plain bets and must be the same, also in what the next roll pays.</summary>
    [Fact] public void Same_table_again()
    {
        var r = new Random(3); var t = new Casino.Core.Craps.CrapsTable(); int moved = 0, odds = 0, no = 0, n = 0;
        for (int i = 0; i < 20000; i++)
        {
            for (int k = 0; k < 3; k++) { var type = (Casino.Core.Craps.CrapsBetType)r.Next((int)Casino.Core.Craps.CrapsBetType.Hard10 + 1); if (type >= Casino.Core.Craps.CrapsBetType.PassOdds && type <= Casino.Core.Craps.CrapsBetType.DontComeOdds) continue; if (t.CanPlace(type) && !t.Wagers.Any(w => w.Type == type && w.Number == null)) t.PlaceBet(type, 10); }
            if (r.Next(2) == 0 && t.Point is { }) { if (t.Wagers.Any(w => w.Type == Casino.Core.Craps.CrapsBetType.PassLine)) t.SetPassOdds(20); foreach (var w in t.Wagers.Where(w => w.Type == Casino.Core.Craps.CrapsBetType.Come && w.Number != null).ToList()) t.SetComeOdds(w.Number!.Value, 10); }
            string Show(Casino.Core.Craps.CrapsTable x) => (x.Point ?? 0) + ": " + string.Join(", ", x.Wagers.Select(w => $"{w.Type} {w.Number} {w.Amount} {w.Odds}").OrderBy(s => s)); var bets = t.Wagers.Select(w => new BetState { A = (int)w.Type, B = w.Number ?? 0, Amount = w.Amount, Extra = w.Odds }).ToList(); moved += bets.Count(b => b.B > 0); odds += bets.Count(b => b.Extra > 0);
            var again = SharedCraps.Rebuild(bets, t.Point ?? 0); var roll = new Casino.Core.Craps.DiceRoll(r.Next(1, 7), r.Next(1, 7)); if (again == null) { no++; t.Roll(roll); continue; }
            n++; Assert.Equal(Show(t), Show(again)); var a = t.Roll(roll); var b2 = again.Roll(roll); Assert.Equal((a.TotalStaked, a.TotalReturned), (b2.TotalStaked, b2.TotalReturned));
        }
        Assert.True(moved > 1000 && odds > 100); Assert.True(no < n / 50, $"{no} of {n} not possible");
    }
}
