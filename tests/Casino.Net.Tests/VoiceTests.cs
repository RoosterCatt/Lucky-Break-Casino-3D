using System.Diagnostics;
using Casino.Net;
using Xunit.Abstractions;

namespace Casino.Net.Tests;

public class VoiceTests
{
    private readonly ITestOutputHelper _say; public VoiceTests(ITestOutputHelper say) => _say = say;
    /// <summary>Something like speech: a deep tone with overtones, in syllables.</summary>
    private static short[] Talk(int piece, double loud = .3, double tone = 140)
    {
        var s = new short[VoiceCodec.Samples]; for (int i = 0; i < s.Length; i++) { double t = (piece * s.Length + i) / 16000.0, v = 0; for (int h = 1; h < 16; h++) v += Math.Sin(t * tone * h * 2 * Math.PI) / h; s[i] = (short)(v / 2 * loud * 32767 * Math.Pow(Math.Sin(t * 4 * Math.PI), 2)); } return s;
    }
    private static byte[] Piece(int n, ref int step) { var b = new byte[VoiceCodec.Bytes]; VoiceCodec.Pack(Talk(n), b, ref step); return b; }
    private static readonly byte[] Some = One(); private static byte[] One() { int s = 0; return Piece(3, ref s); }

    [Fact] public void Small_error_and_every_piece_by_itself()
    {
        int step = 0; double signal = 0, error = 0; var back = new short[VoiceCodec.Samples]; var packed = Enumerable.Range(0, 50).Select(i => Piece(i, ref step)).ToList();
        foreach (int i in Enumerable.Range(0, 50).Reverse()) { var t = Talk(i); Assert.True(VoiceCodec.Unpack(packed[i], 0, packed[i].Length, back)); for (int k = 0; k < t.Length; k++) { signal += (double)t[k] * t[k]; error += Math.Pow(t[k] - back[k], 2); } }
        double db = 10 * Math.Log10(signal / error); _say.WriteLine($"MEASURED codec: {db:0.0} dB between speech and error, {VoiceCodec.Bytes} bytes for 40 ms, {VoiceCodec.Bytes * 25 * 8 / 1000.0:0.0} kbit/s"); Assert.True(db > 20, db + " dB");
        var hard = new short[VoiceCodec.Samples]; for (int k = 0; k < hard.Length; k++) hard[k] = k / 20 % 2 == 0 ? short.MaxValue : short.MinValue; var b = new byte[VoiceCodec.Bytes]; step = 88; VoiceCodec.Pack(hard, b, ref step); Assert.True(VoiceCodec.Unpack(b, 0, b.Length, back)); Assert.True(back[19] > 20000 && back[39] < -20000);
    }
    [Fact] public void Any_bytes_are_no_error()
    {
        var r = new Random(5); var pcm = new short[VoiceCodec.Samples]; var e = new VoiceStream(); var ear = new float[500]; for (int i = 0; i < 3000; i++) { var b = new byte[r.Next(3) == 0 ? r.Next(400) : VoiceCodec.Bytes]; r.NextBytes(b); int at = r.Next(4) == 0 ? r.Next(-5, 400) : 0; bool ok = VoiceCodec.Unpack(b, at, b.Length - at, pcm); Assert.Equal(at == 0 && b.Length == VoiceCodec.Bytes && b[2] <= 88, ok); e.Push(r.Next(-70000, 70000), b, at, b.Length - at, r.NextDouble() * 10); e.Read(ear, r.Next(500), 48000); Assert.All(ear, v => Assert.True(Math.Abs(v) < 3)); }
    }

    private static (House h, NetClient a, NetClient b) Two() { var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); return (h, a, b); }
    [Theory] [InlineData(0, 1, 0, true)] [InlineData(0, 13.9, 0, true)] [InlineData(0, 14.1, 0, false)] [InlineData(0, 10, 10, false)] [InlineData(-300, -297, 2, true)] [InlineData(-300, -450, 0, false)] [InlineData(600, 600, 0, true)]
    public void Only_who_is_near(float ax, float bx, float bz, bool hears)
    {
        var (h, a, b) = Two(); using var _ = h; int self = 0, got = 0, wrong = 0; a.Voiced += (_, _, _, _) => self++; b.Voiced += (who, n, d, at) => { got++; if (who != a.Id || n != got - 1 || !d.Skip(at).Take(VoiceCodec.Bytes).SequenceEqual(Some)) wrong++; };
        a.Move(new Stance { X = ax }); b.Move(new Stance { X = bx, Z = bz }); h.For(.5); for (int i = 0; i < 20; i++) { Assert.True(a.Speak(i, Some)); h.Step(.04); Thread.Sleep(1); } h.For(.3); Assert.Equal((0, hears ? 20 : 0, 0), (self, got, wrong));
    }
    [Fact] public void Rooms_away_from_the_floor()
    {
        var (h, a, b) = Two(); using var _ = h; int ra = 0, rb = 0; h.Host.RoomOf = p => p == a.Id ? ra : rb; b.Move(new Stance { X = 5 }); h.For(.3); Assert.True(h.Host.Hears(a.Id, b.Id)); ra = 1; Assert.False(h.Host.Hears(a.Id, b.Id)); Assert.False(h.Host.Hears(b.Id, a.Id)); rb = 2; Assert.False(h.Host.Hears(a.Id, b.Id)); rb = 1; Assert.True(h.Host.Hears(a.Id, b.Id)); b.Move(new Stance { X = 50 }); h.For(.3); Assert.True(h.Host.Hears(a.Id, b.Id)); ra = rb = -3; Assert.False(h.Host.Hears(a.Id, b.Id)); Assert.False(h.Host.Hears(a.Id, 99));
    }
    [Fact] public void Broken_speech_ends_only_the_speaker()
    {
        foreach (int n in new[] { 0, 1, 2, 300, VoiceCodec.Bytes + 1, VoiceCodec.Bytes + 3, 1390 }) { var (h, a, b) = Two(); using var _ = h; var p = new Pack(); p.Write(); for (int i = 0; i < n; i++) p.Int(7, 0, 255); var line = a.Line!; line.Send((byte)Msg.Voice, p); h.For(.3); Assert.True(line.Closed, n + " bytes"); Assert.Equal(ClientState.In, b.State); }
        { var (h, a, b) = Two(); using var _ = h; var bad = (byte[])Some.Clone(); bad[2] = 89; var line = a.Line!; a.Speak(0, bad); h.For(.3); Assert.True(line.Closed); Assert.Equal(ClientState.In, b.State); }
    }
    /// <summary>Twice as much as one mouth can say is cut down and nobody is thrown out; a real flood ends like every other.</summary>
    [Fact] public void Flood_of_speech()
    {
        var (h, a, b) = Two(); using var _ = h; int got = 0; b.Voiced += (_, _, _, _) => got++; var p = new Pack(); void Raw(int n) { p.Write(); p.Int(n & 0xFFFF, 0, 65535); p.Copy(Some, 0, Some.Length); a.Line?.Send((byte)Msg.Voice, p); }
        for (int i = 0; i < 500; i++) { Raw(i); h.Step(.02); if (i % 4 == 0) Thread.Sleep(1); } h.For(.3); _say.WriteLine($"MEASURED flood: 500 pieces in 10 s, {got} passed on, {h.Host.VoicesTooMany} thrown away"); Assert.Equal(ClientState.In, a.State); Assert.InRange(got, 300, 335); Assert.Equal(500, got + h.Host.VoicesTooMany + h.Host.VoicesDropped);
        var line = a.Line!; for (int i = 0; i < 3000 && !line.Closed; i++) Raw(i); h.For(.3); Assert.True(line.Closed); Assert.Equal(ClientState.In, b.State);
    }

    /// <summary>A line with its own speed between the host and one player: bytes go through at so many a second, in both directions, late by half the way.</summary>
    private sealed class SlowLine : IDisposable
    {
        private readonly System.Net.Sockets.TcpListener _door = new(System.Net.IPAddress.Loopback, 0); private System.Net.Sockets.Socket? _a, _b; private readonly int _to; private readonly double _down, _up, _way; private double _last = -1; private readonly Queue<(double at, byte[] d)> _ab = new(), _ba = new(); private double _ta, _tb; private int _inAb, _inBa; public int Port;
        public SlowLine(int to, double down, double up, double way) { _to = to; _down = down; _up = up; _way = way; _door.Start(); Port = ((System.Net.IPEndPoint)_door.LocalEndpoint).Port; }
        public void Step(double now)
        {
            if (_a == null) { if (!_door.Pending()) return; _a = _door.AcceptSocket(); _b = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp) { NoDelay = true }; _b.Connect(System.Net.IPAddress.Loopback, _to); _a.NoDelay = true; } _last = now;
            One(_b!, _a!, _ba, ref _tb, ref _inBa, _down, now); One(_a!, _b!, _ab, ref _ta, ref _inAb, _up, now);
        }
        /// <summary>At most 32 KB lie in the line, like in the buffers of a system; the rest stays with the sender.</summary>
        private void One(System.Net.Sockets.Socket from, System.Net.Sockets.Socket to, Queue<(double, byte[])> q, ref double free, ref int inside, double speed, double now)
        {
            try { while (from.Available > 0 && inside < 32768) { var d = new byte[Math.Min(Math.Min(from.Available, 200), 32768 - inside + 200)]; int n = from.Receive(d); Array.Resize(ref d, n); inside += n; free = Math.Max(free, now) + n / speed; q.Enqueue((free + _way, d)); } while (q.Count > 0 && q.Peek().Item1 <= now) { var d = q.Dequeue().Item2; inside -= d.Length; to.Send(d); } } catch (System.Net.Sockets.SocketException) { } catch (ObjectDisposedException) { }
        }
        public void Dispose() { _a?.Close(); _b?.Close(); _door.Stop(); }
    }

    /// <summary>Five players talk all the time around a sixth, whose line is good, poor or bad. Steps and rounds of a table must arrive as if nobody spoke; the speech goes instead.</summary>
    [Theory] [InlineData(200000, .03, true)] [InlineData(30000, .05, true)] [InlineData(12000, .06, true)] [InlineData(12000, .06, false)] [InlineData(200000, .03, false)]
    public void Steps_and_bets_are_on_time_while_five_talk(double speed, double way, bool talk)
    {
        using var h = new House(sockets: true); h.Host.AddTable(new SharedRoulette("roulette")); var five = Enumerable.Range(0, 5).Select(i => h.Tcp("P" + i, 1000)).ToList(); h.AllIn(); using var line = new SlowLine(h.Host.Port, speed, speed, way); var me = new NetClient("127.0.0.1", line.Port, new JoinInfo { Name = "Slow", Balance = 1000 }); h.All.Add(me);
        void Step() { h.Now += .01; line.Step(h.Now); foreach (var c in h.All) c.Pump(h.Now); h.Host.Pump(h.Now); line.Step(h.Now); Thread.Sleep(talk ? 1 : 0); } for (int i = 0; i < 3000 && me.Players.Count < 6; i++) Step(); Assert.Equal(6, me.Players.Count); me.Watch("roulette"); five[0].Sit("roulette", 0); for (int i = 0; i < 100; i++) Step();
        int heard = 0, said = 0; me.Voiced += (_, _, _, _) => heard++; double t0 = h.Now, worstStep = 0, lastSeen = h.Now, worstBet = 0, sumBet = 0, sumBack = 0; int bets = 0, mine = 0; double betAt = 0; decimal want = 0; float was = float.NaN; var steps = new List<double>(); double backWorst = 0, chatAt = 0; int chats = 0; five[1].Chatted += (who, _) => { if (who == me.Id && chatAt > 0) { backWorst = Math.Max(backWorst, h.Now - chatAt); sumBack += h.Now - chatAt; chats++; chatAt = 0; } };
        for (int i = 0; i < 2000; i++)
        {
            for (int k = 0; k < 5; k++) { five[k].Move(new Stance { X = (float)((h.Now - t0) * .5 % 5), Z = k }); if (talk && i % 4 == 0) { said++; five[k].Speak(i / 4, Some); } } me.Move(new Stance { X = 1, Z = (float)((h.Now - t0) * .5 % 5) }); if (talk && i % 4 == 0) me.Speak(i / 4, Some);
            if (i % 200 == 50) { bets++; want = bets; betAt = h.Now; five[0].Bet("roulette", (int)Core.Roulette.BetKind.Red, 0, want); } if (i % 200 == 120) { mine++; chatAt = h.Now; me.Chat("x" + mine); }
            Step(); if (betAt > 0 && me.StateOf("roulette") is { } s && s.Seats.Any(x => x.Bets.Any(b => b.Amount == want))) { worstBet = Math.Max(worstBet, h.Now - betAt); sumBet += h.Now - betAt; betAt = 0; }
            if (me.FigureOf(five[2].Id) is { } f && f.Last.X / 100f is var x && x != was) { was = x; if (i > 20) { worstStep = Math.Max(worstStep, h.Now - lastSeen); steps.Add(h.Now - lastSeen); } lastSeen = h.Now; }
        }
        _say.WriteLine($"MEASURED line {speed / 1000:0} KB/s, {way * 2000:0} ms there and back, talking {talk}: steps every {steps.Average() * 1000:0} ms, worst {worstStep * 1000:0}; a bet is seen after {sumBet / bets * 1000:0} ms, worst {worstBet * 1000:0}; my word after {sumBack / Math.Max(1, chats) * 1000:0}, worst {backWorst * 1000:0}; speech {heard} of {said} ({h.Host.VoicesDropped} thrown away by the host)");
        Assert.Equal(0, betAt); Assert.Equal(ClientState.In, me.State); Assert.Equal(10, chats); if (speed > 100000 && talk) Assert.True(heard > said * .97, heard + " of " + said); Assert.True(worstBet < (speed > 20000 ? .5 : .8), "bet " + worstBet); Assert.True(worstStep < (speed > 20000 ? .5 : .8), "step " + worstStep);
    }

    // ---- the ear

    private static (double delay, double silence, double jump, VoiceStream e) Listen(Func<int, double> late, Func<int, bool> lost, int pieces = 100, double clock = 1)
    {
        var e = new VoiceStream(); int step = 0; var all = Enumerable.Range(0, pieces).Select(i => { var b = new byte[VoiceCodec.Bytes]; var s = new short[640]; for (int k = 0; k < 640; k++) s[k] = (short)(9000 * Math.Sin((i * 640 + k) * 2 * Math.PI * 200 / 16000)); VoiceCodec.Pack(s, b, ref step); return b; }).ToList(); var due = Enumerable.Range(0, pieces).Where(i => !lost(i)).Select(i => (at: .04 * (i + 1) + late(i), i)).ToList(); for (int i = 1; i < due.Count; i++) due[i] = (Math.Max(due[i].at, due[i - 1].at), due[i].i);
        int next = 0; var b2 = new float[480]; double first = -1, jump = 0, quiet = 0; float last = 0; int run = 0; for (double t = 0; t < pieces * .04 + .6; t += .01) { while (next < due.Count && due[next].at <= t) { e.Push(due[next].i, all[due[next].i], 0, VoiceCodec.Bytes, due[next].at); next++; } Array.Clear(b2); e.Read(b2, 480, 48000 * clock); for (int k = 0; k < 480; k++) { float v = b2[k]; jump = Math.Max(jump, Math.Abs(v - last)); last = v; if (Math.Abs(v) > .02) { _ended = t + k / 48000.0; if (first < 0) first = t + k / 48000.0; run = 0; } else if (first >= 0 && t < pieces * .04 && ++run > 400) quiet += 1 / 48000.0; } } return (first, quiet, jump, e);
    }
    private static double _ended;
    /// <summary>The picture of a friend stands still for 400 ms, then everything comes at once: soon the voice is as quick as before.</summary>
    [Fact] public void Ear_after_a_stop() { var (d, q, j, e) = Listen(i => .03 + (i >= 40 && i < 50 ? .4 - (i - 40) * .04 : 0), _ => false); _say.WriteLine($"MEASURED ear, a stop of 400 ms: two seconds later {(_ended - 4) * 1000:0} ms after it was said, {e.Skipped} pieces left out, silence {q * 1000:0} ms, jump {j:0.000}"); Assert.InRange(_ended, 4, 4.24); Assert.True(e.Skipped > 3); Assert.True(j < .05); }
    [Fact] public void Ear_even_line() { var (d, q, j, e) = Listen(_ => .03, _ => false); _say.WriteLine($"MEASURED ear, even line: heard {d * 1000:0} ms after it was said, biggest jump {j:0.000}"); Assert.InRange(d, .14, .17); Assert.Equal((100, 0, 0), (e.Played, e.Lost, e.Late)); Assert.True(q < .01); Assert.True(j < .03); Assert.False(e.Active); }
    [Fact] public void Ear_uneven_line()
    {
        var r = new Random(4); var (d, q, j, e) = Listen(_ => .03 + r.NextDouble() * .12, _ => false, 400); _say.WriteLine($"MEASURED ear, up to 120 ms uneven: waits {e.Target} ms, {e.Dry} times empty, silence {q * 1000:0} ms of 16 s, jump {j:0.000}"); Assert.InRange(e.Target, 110, 200); Assert.Equal(0, e.Lost); Assert.True(q < .4, "silence " + q); Assert.True(j < .05, "jump " + j); Assert.True(e.Dry < 12);
    }
    [Fact] public void Ear_with_holes() { var (d, q, j, e) = Listen(_ => .03, i => i % 10 == 5 || i is 51 or 52); _say.WriteLine($"MEASURED ear, every tenth piece lost: {e.Lost} missing, jump {j:0.000}, silence {q * 1000:0} ms"); Assert.Equal(12, e.Lost); Assert.True(j < .05, "a click: " + j); Assert.InRange(q, .05, .4); }
    [Theory] [InlineData(.995)] [InlineData(1.005)] public void Ear_with_a_wrong_clock(double clock) { var (d, q, j, e) = Listen(_ => .03, _ => false, 1500, clock); _say.WriteLine($"MEASURED ear, clock {clock}: played {e.Played}, empty {e.Dry} times, jump {j:0.000}"); Assert.Equal(0, e.Lost); Assert.True(e.Played > 1490); Assert.True(e.Dry < 6, e.Dry + " times empty"); Assert.True(j < .05); }
    [Fact] public void Gate()
    {
        var g = new VoiceGate(); int sent = 0; for (int i = 0; i < 250; i++) if (g.Step(.001f + i % 3 * .0005f)) sent++; Assert.Equal(0, sent); for (int i = 0; i < 25; i++) Assert.True(g.Step(.05f)); int tail = 0; while (g.Step(.001f)) tail++; Assert.InRange(tail, 5, 15); sent = 0; for (int i = 0; i < 1500; i++) if (g.Step(.02f)) sent++; _say.WriteLine($"MEASURED gate: an even noise of .02 is taken for speech for {sent * .04:0.0} s"); Assert.True(sent < 1000); Assert.True(g.Step(.15f));
    }
    /// <summary>"Always on", one syllable of 250 ms at the beginning of every second: each is heard once, soon, and nothing else between them.</summary>
    [Theory] [InlineData(true)] [InlineData(false)] public void Syllables_through_the_gate(bool gate)
    {
        var g = new VoiceGate(); var e = new VoiceStream(); int step = 0, sent = 0; bool open = false; var pcm = new[] { new short[640], new short[640] }; var b = new byte[VoiceCodec.Bytes]; var ear = new float[480]; double quiet = -1; var on = new List<double>(); void Send(short[] s, int n, double at) { VoiceCodec.Pack(s, b, ref step); e.Push(n, b, 0, b.Length, at); sent++; }
        for (int i = 0; i < 1000; i++)
        {
            if (i % 4 == 3) { int n = i / 4; var s = pcm[n & 1]; for (int k = 0; k < 640; k++) { double t = (n * 640 + k) / 16000.0, c = t - Math.Floor(t), v = 0; if (c < .25) for (int h = 1; h < 9; h++) v += Math.Sin(c * 180 * h * 2 * Math.PI) / h; s[k] = (short)(v * 9000 * Math.Min(1, Math.Min(c, .25 - c) * 200)); } bool talk = g.Step(VoiceGate.Loudness(s)) || !gate; if (talk) { if (!open && n > 0) Send(pcm[1 - (n & 1)], n - 1, i * .01 + .01); Send(s, n, i * .01 + .01); } open = talk; }
            Array.Clear(ear); e.Read(ear, 480, 48000); for (int k = 0; k < 480; k++) if (Math.Abs(ear[k]) > .0015f) { double t = i * .01 + .01 + k / 48000.0; if (t - quiet > .3) on.Add(t - Math.Floor(t)); quiet = t; }
        }
        _say.WriteLine($"MEASURED ear, gate {gate}: {sent} of 250 pieces sent, a syllable is heard after {string.Join(" ", on.Select(x => (x * 1000).ToString("0")))} ms"); Assert.Equal(10, on.Count); Assert.True(on.Max() < .2);
    }
    /// <summary>What the host pays for eight players who stand together, five of them talking.</summary>
    [Fact] public void Host_cost()
    {
        using var h = new House(sockets: true); h.Here("Host"); for (int i = 1; i < 8; i++) h.Tcp("P" + i); h.AllIn(); h.For(1); long mem = 0; double ms = 0; var w = new Stopwatch(); for (int f = 0; f < 1500; f++) { h.Now += 1 / 60.0; if (f % 60 is var q && q * 25 / 60 != (q + 59) % 60 * 25 / 60) for (int i = 1; i < 6; i++) h.All[i].Speak(f, Some); foreach (var c in h.All) c.Pump(h.Now); long a = GC.GetAllocatedBytesForCurrentThread(); w.Restart(); h.Host.Pump(h.Now); ms += w.Elapsed.TotalMilliseconds; mem += GC.GetAllocatedBytesForCurrentThread() - a; if (f % 3 == 0) Thread.Sleep(1); }
        _say.WriteLine($"MEASURED host, five of eight talk: {ms / 1500:0.000} ms a frame, {mem / 1500} bytes a frame, {h.Host.VoicesSent} passed on, {h.Host.VoicesDropped} thrown away"); Assert.True(h.Host.VoicesSent > 10000); Assert.True(mem / 1500 < 200);
    }
}
