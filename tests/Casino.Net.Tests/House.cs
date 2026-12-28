using System.Diagnostics;
using System.Net;
using Casino.Core;
using Casino.Net;

namespace Casino.Net.Tests;

/// <summary>A host and its players in one test. Time is made up: nothing waits for a real clock except bytes on the loopback.</summary>
public sealed class House : IDisposable
{
    public readonly NetHost Host; public readonly List<NetClient> All = new(); public double Now = 1000; public readonly List<string> Failed = new();
    public House(int seed = 1, HostOptions? o = null, bool sockets = false)
    {
        Host = new NetHost(o, new SeededRng(seed)); Host.TableFailed += (t, e) => Failed.Add(t + ": " + e.Message); if (sockets) Host.Listen(0, IPAddress.Loopback);
    }
    public NetClient Tcp(string name, decimal money = 100, string password = "", string version = "1") { var c = new NetClient("127.0.0.1", Host.Port, new JoinInfo { Name = name, Balance = money, Password = password, GameVersion = version }); All.Add(c); return c; }
    public NetClient Here(string name, decimal money = 100) { var c = Host.LocalClient(new JoinInfo { Name = name, Balance = money }); All.Add(c); return c; }
    public void Step(double dt = .02) { Now += dt; foreach (var c in All.ToArray()) c.Pump(Now); Host.Pump(Now); }
    /// <summary>Goes on until something is true. Real time is limited, made-up time moves on by dt.</summary>
    public void Until(Func<bool> done, double dt = .02, double realSeconds = 8, string what = "")
    {
        var w = Stopwatch.StartNew(); while (!done()) { Step(dt); if (w.Elapsed.TotalSeconds > realSeconds) Assert.Fail("Did not happen: " + what + "  states " + string.Join(",", All.Select(c => c.State + "/" + c.Reason))); if (Host.Port != 0) Thread.Sleep(1); }
    }
    public void AllIn() => Until(() => All.All(c => c.State == ClientState.In && c.Players.Count == All.Count), what: "everybody in");
    public void For(double seconds, double dt = .05) { for (double t = 0; t < seconds; t += dt) { Step(dt); if (Host.Port != 0) Thread.Sleep(1); } }
    public void Dispose() { foreach (var c in All) c.Dispose(); Host.Dispose(); }
}
