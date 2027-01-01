using System.Net;
using System.Net.Sockets;
using Casino.Net;

namespace Casino.Net.Tests;

public class HostileTests
{
    private static Socket Raw(House h) { var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true }; s.Connect(IPAddress.Loopback, h.Host.Port); return s; }
    private static void Throw(Socket s, byte[] b) { try { s.Send(b); } catch (SocketException) { } }
    private static byte[] Msg(int type, byte[] body, int? length = null) { int n = length ?? body.Length; return new[] { (byte)n, (byte)(n >> 8), (byte)type }.Concat(body).ToArray(); }

    /// <summary>Garbage before joining: raw noise, right frames with random content, half messages, silence.</summary>
    [Fact] public void Noise_at_the_door()
    {
        using var h = new House(sockets: true); var good = h.Tcp("Good"); h.AllIn(); var r = new Random(3); var open = new List<Socket>(); int chats = 0; good.Chatted += (_, _) => chats++;
        for (int i = 0; i < 400; i++)
        {
            var s = Raw(h); open.Add(s); var noise = new byte[r.Next(1, 3000)]; r.NextBytes(noise);
            switch (i % 5) { case 0: Throw(s, noise); break; case 1: Throw(s, Msg(r.Next(256), noise)); break; case 2: Throw(s, Msg(1, noise, 65535)); break; case 3: Throw(s, Msg(1, new byte[] { 4, (byte)'L', (byte)'B', (byte)'C', (byte)'3', 1, 0, 1, (byte)'1' })); Throw(s, Msg(2, noise.Take(1300).ToArray())); break; case 4: break; }
            h.Step(.05); if (open.Count > 6) { open[0].Close(); open.RemoveAt(0); }
        }
        h.For(8); open.ForEach(s => s.Close()); Assert.Equal(ClientState.In, good.State); Assert.Single(h.Host.Players); good.Chat("still here"); h.Until(() => chats == 1); var late = h.Tcp("Late"); h.Until(() => late.State == ClientState.In);
    }

    /// <summary>A real member who sends broken, oversized, random and wrong-way messages: only its own connection ends.</summary>
    [Theory] [InlineData(1)] [InlineData(2)] [InlineData(3)] public void Fuzzing_from_inside(int seed)
    {
        using var h = new House(seed, sockets: true); var tables = Games.AddAll(h.Host); var good = h.Tcp("Good", 1000); h.AllIn(); good.Sit("roulette", 0); h.For(.3); good.Bet("roulette", (int)Core.Roulette.BetKind.Red, 0, 10); var r = new Random(seed); int broken = 0; h.Host.Gone += (_, _) => { };
        for (int round = 0; round < 60; round++)
        {
            var evil = h.Tcp("Evil", r.Next(0, 1000)); h.Until(() => evil.State == ClientState.In, what: "evil in"); var line = evil.Line!; var p = new Pack();
            for (int k = 0; k < 40 && !line.Closed; k++)
            {
                p.Write(); int type = r.Next(1, 13), n = r.Next(0, 60); if (type == 11 && r.Next(5) != 0) type = 8;
                if (type == 8 && r.Next(3) != 0) { var a = new TableAct { Table = r.Next(0, 12), Op = (TableOp)r.Next(0, 9), Step = r.Next(2) == 0 ? tables[r.Next(tables.Count)].Step : r.Next(), A = Few(r), B = r.Next(3) == 0 ? r.Next(65536) : Few(r), Amount = r.Next(4) == 0 ? Pack.MostMoney : r.Next(0, 100000) / 100m, List = Enumerable.Range(0, r.Next(17)).Select(_ => r.Next(256)).ToList() }; a.Io(p); }
                else if (type == 9 && r.Next(2) == 0) { decimal m = r.Next(2) == 0 ? -Pack.MostMoney : Pack.MostMoney; p.Exact(ref m, true); }
                else for (int i = 0; i < n; i++) p.Int(r.Next(256), 0, 255);
                if (r.Next(30) == 0) for (int i = 0; i < 1500; i++) p.Int(1, 0, 255);
                line.Send((byte)(r.Next(20) == 0 ? r.Next(256) : type), p); if (r.Next(4) == 0) { h.Step(.02); }
                foreach (var t in tables) foreach (var s in t.Seats) if (s.Taken) { Assert.True(s.Account.OnTables >= 0 && s.Account.Free >= 0 && s.Held >= 0); }
            }
            for (int i = 0; i < 6; i++) { h.Step(.02); Thread.Sleep(1); } if (line.Closed) broken++; evil.Dispose(); h.All.Remove(evil); h.Host.Kick(evil.Id); h.Step(.1);
        }
        Assert.True(broken > 20, "only " + broken + " were thrown out"); Assert.Empty(h.Failed); h.Until(() => h.Host.Players.Count == 1, .1); Assert.Equal(ClientState.In, good.State); h.Until(() => h.Host.AccountOf(good.Id)!.OnTables == 0, .5, what: "the good player's round ends"); h.For(.5); Assert.Equal(h.Host.AccountOf(good.Id)!.Balance, good.Balance);
    }
    private static int Few(Random r) => r.Next(5) == 0 ? r.Next(65536) : r.Next(12);

    [Fact] public void Flood_ends_the_flooder()
    {
        using var h = new House(sockets: true); var good = h.Tcp("Good"); var evil = h.Tcp("Evil"); h.AllIn(); var l = evil.Line!; h.All.Remove(evil); var p = new Pack(); p.Write(); uint t = 1; p.UInt(ref t); t = 0; p.UInt(ref t); p.UInt(ref t); for (int i = 0; i < 5000 && !l.Closed; i++) l.Send((byte)Net.Msg.Ping, p); l.Work(); h.For(.3); Assert.True(good.Players.Single(x => x.Id == evil.Id).Away); Assert.Equal(ClientState.In, good.State);
    }
    [Fact] public void Client_survives_a_broken_host()
    {
        var r = new Random(9); var door = new TcpListener(IPAddress.Loopback, 0); door.Start(); int port = ((IPEndPoint)door.LocalEndpoint).Port; double now = 0;
        for (int i = 0; i < 60; i++)
        {
            var c = new NetClient("127.0.0.1", port, new JoinInfo { Name = "A" }); for (int k = 0; k < 100 && !door.Pending(); k++) { c.Pump(now += .01); Thread.Sleep(1); } using var s = door.AcceptSocket(); s.Blocking = true;
            if (i % 2 == 0) { var w = new Pack(); w.Write(); w.Int(1, 1, 255); var token = new byte[16]; w.Bytes(ref token, 16); decimal m = 1; w.Exact(ref m, true); uint u = 5; w.UInt(ref u); Throw(s, Msg(66, w.ToArray())); }
            for (int k = 0; k < 20; k++) { var b = new byte[r.Next(0, 200)]; r.NextBytes(b); Throw(s, Msg(r.Next(64, 82), b)); c.Pump(now += .02); } Thread.Sleep(1); for (int k = 0; k < 5; k++) c.Pump(now += .02); Assert.NotEqual(ClientState.Joining, c.State); c.Dispose();
        }
        door.Stop();
    }
}
