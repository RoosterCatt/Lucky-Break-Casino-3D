using System.Diagnostics;
using Casino.Net;
using Xunit.Abstractions;

namespace Casino.Net.Tests;

public class CostTests
{
    private readonly ITestOutputHelper _say; public CostTests(ITestOutputHelper say) => _say = say;

    [Fact] public void Warming_up_plays_every_table() { Warm.Play(); Assert.Equal(6, Warm.Played); }

    /// <summary>What the host's frame costs with eight players who walk, talk to six tables and see a crowd of forty.</summary>
    [Fact] public void Host_with_eight_players_makes_little_garbage()
    {
        using var h = new House(sockets: true); for (int i = 0; i < 6; i++) h.Host.AddTable(new SharedRoulette("roulette-" + i)); h.Here("Host"); for (int i = 1; i < 8; i++) h.Tcp("P" + i); h.AllIn();
        for (int i = 1; i <= 40; i++) h.Host.AddFigure(i, i, "", new Stance { X = i }); foreach (var c in h.All) c.Watch("roulette-" + c.Id % 3); h.For(1);
        long host = 0, local = 0; double ms = 0, worst = 0; const int frames = 2000; var w = new Stopwatch();
        for (int f = 0; f < frames; f++)
        {
            h.Now += 1 / 60.0; for (int i = 1; i <= 40; i++) h.Host.MoveFigure(i, new Stance { X = i + f * .01f, Yaw = f }); foreach (var c in h.All) c.Move(new Stance { X = f * .02f, Z = c.Id });
            for (int i = 1; i < 8; i++) h.All[i].Pump(h.Now); long a = GC.GetAllocatedBytesForCurrentThread(); w.Restart(); h.Host.Pump(h.Now); long b = GC.GetAllocatedBytesForCurrentThread(); h.All[0].Pump(h.Now); double t = w.Elapsed.TotalMilliseconds; long e = GC.GetAllocatedBytesForCurrentThread();
            host += b - a; local += e - b; ms += t; if (f > 200) worst = Math.Max(worst, t);
        }
        _say.WriteLine($"host {host / frames} bytes a frame, its own client {local / frames}, together {ms / frames:0.000} ms, worst {worst:0.00} ms");
        Assert.True(host / frames < 200, "host " + host / frames); Assert.True(local / frames < 200, "client " + local / frames);
    }
}
