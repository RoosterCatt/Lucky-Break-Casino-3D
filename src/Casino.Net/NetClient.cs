using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace Casino.Net
{
    public sealed class JoinInfo { public string Name = "", GameVersion = "1", Password = ""; public byte[] Look = Array.Empty<byte>(); /// <summary>The money the player has now.</summary>
        public decimal Balance; }
    public enum ClientState { Connecting, Joining, In, /// <summary>The connection broke; coming back is tried for a minute.</summary>
        Lost, Ended }

    /// <summary>
    /// One player, on their own computer or on the host's (NetHost.LocalClient). The game only talks to this class, also in single
    /// player. All events come out of <see cref="Pump"/>, on the thread that calls it.
    /// </summary>
    public sealed class NetClient : IDisposable
    {
        public const int MostSnapshot = 4 << 20;
        private readonly JoinInfo _me; private readonly string _address = ""; private readonly int _port; private readonly Pack _in = new Pack(0), _out = new Pack(1024); private Link? _link; private Socket? _trying; private Task<IPAddress[]>? _asking; private IPAddress[] _ways = Array.Empty<IPAddress>(); private int _way; private byte[] _token = Array.Empty<byte>(), _salt = Array.Empty<byte>(); private Task<byte[]>? _key; private JoinMessage? _join; private byte[] _nonce = Array.Empty<byte>();
        private double _now, _since, _heard, _nextPing, _nextTry, _lostAt, _nextMove; private double _offset; private readonly Queue<(double rtt, double offset)> _clock = new Queue<(double, double)>(); private Small _at, _sentAt; private bool _hasAt, _sent, _started; private int _seen; private readonly Dictionary<int, RemoteFigure> _figures = new Dictionary<int, RemoteFigure>(); private byte[]? _part; private uint _got, _voiced; private double _talkAt = -9; private readonly VoiceLine _voice = new VoiceLine(); private readonly List<byte[]> _early = new List<byte[]>();

        public ClientState State { get; private set; } = ClientState.Connecting; public Refusal Reason { get; private set; } public string Message { get; private set; } = ""; public int Id { get; private set; }
        /// <summary>Movement messages a second.</summary>
        public int Rate = 10;
        public IReadOnlyList<PlayerInfo> Players { get; private set; } = Array.Empty<PlayerInfo>(); public IReadOnlyDictionary<int, RemoteFigure> Figures => _figures; public IReadOnlyDictionary<string, int> Places { get; private set; } = new Dictionary<string, int>();
        public IReadOnlyList<TableInfo> Tables => _tables; private readonly List<TableInfo> _tables = new List<TableInfo>(); private readonly Dictionary<int, TableState> _states = new Dictionary<int, TableState>();
        /// <summary>What the host reckons this player has: joined with this much, plus every round and every <see cref="ReportMoney"/> since.</summary>
        public decimal Balance { get; private set; }
        /// <summary>Money of this player on shared tables. While it is above 0 leaving means losing it.</summary>
        public decimal OnTables { get { decimal m = 0; foreach (var t in _states.Values) foreach (var s in t.Seats) if (s.Player == Id) m += s.Stake; return m; } }
        /// <summary>Seconds a message needs there and back.</summary>
        public double Delay { get; private set; }

        public event Action<ClientState>? StateChanged; public event Action? PlayersChanged, PlacesChanged; public event Action<int, string>? Chatted; public event Action<int, byte[]>? Told; /// <summary>A shared table changed: what this player may see of it.</summary>
        public event Action<TableState>? TableChanged; public event Action<TableInfo>? SeatsChanged; /// <summary>A round is over: book it with Session.Round. Comes exactly once for each round, also after a lost connection.</summary>
        public event Action<Settlement>? Settled; /// <summary>The host said no; the text can be shown.</summary>
        public event Action<string>? Denied; public event Action<int>? FigureGone; public event Action<OwnerAnswer>? OwnerAnswered; public event Action<byte[]>? OwnerSnapshot, OwnerChanged; /// <summary>Somebody near speaks: player, number of the piece, and where the bytes lie (only valid until the handler returns).</summary>
        public event Action<int, int, byte[], int>? Voiced;

        /// <summary>Joins a host. Nothing happens before the first Pump.</summary>
        public NetClient(string address, int port, JoinInfo me) { _address = address; _port = port; _me = me; }
        internal NetClient(Link link, JoinInfo me) { _link = link; _me = me; }

        // ---------------------------------------------------------------- wishes
        private bool Ready => State == ClientState.In && _link != null;
        private void Send(Msg m) => _link!.Send((byte)m, _out);
        public void Chat(string text) { if (!Ready) return; text = Text.Clean(text, NetRules.ChatLength); if (text == "") return; _out.Write(); _out.Str(ref text, NetRules.ChatLength); Send(Msg.Chat); }
        /// <summary>A free message to the host's game: gestures, words in a quarrel.</summary>
        public void Wish(int code, byte[] data) { if (!Ready) return; _out.Write(); _out.Int(code, 0, 255); _out.Bytes(ref data, NetRules.FreeBytes); Send(Msg.Wish); }
        /// <summary>Take or free a machine or chair that only one can use. Look into <see cref="Places"/> for the answer.</summary>
        public void Claim(string place, bool on = true) { if (!Ready) return; _out.Write(); _out.Str(ref place, NetRules.PlaceLength); _out.Bool(ref on); Send(Msg.Claim); }
        /// <summary>Call this every frame with where the player is; it is sent when it changed and the line is free.</summary>
        public void Move(in Stance at) { _at = Small.Of(at); _hasAt = true; }
        /// <summary>Sends 40 ms of speech (see VoiceCodec). Goes up by one with every piece, also with those that are not sent. False = not sent, the line has more important things to do.</summary>
        public bool Speak(int number, byte[] piece)
        {
            if (!Ready || piece.Length != VoiceCodec.Bytes || !_voice.Free(_link!, _now) || _hasAt && _now >= _nextMove && !_link!.Idle && !_at.Equals(_sentAt)) return false; _out.Write(); _out.Int(number & 0xFFFF, 0, 65535); _out.Copy(piece, 0, piece.Length); Send(Msg.Voice); _voice.Sent(_now); _talkAt = _now; return true;
        }
        /// <summary>Money that changed away from the shared tables (slots, loans, paying a debt).</summary>
        public void ReportMoney(decimal change) { if (change == 0) return; Balance += change; if (!Ready) { _me.Balance = Id == 0 ? _me.Balance + change : _me.Balance; if (Id != 0) _later += change; return; } SendMoney(change); }
        private decimal _later; private void SendMoney(decimal m) { _out.Write(); _out.Exact(ref m, true); Send(Msg.OwnMoney); }
        public void Owner(OwnerCommand c) { if (!Ready) return; _out.Write(); c.Io(_out); Send(Msg.Owner); }

        public TableInfo? Table(string id) { foreach (var t in _tables) if (t.Id == id) return t; return null; }
        /// <summary>The last state of a table this player watches or sits at, or null.</summary>
        public TableState? StateOf(string id) => Table(id) is { } t && _states.TryGetValue(t.Index, out var s) ? s : null;
        /// <summary>This player's seat at a table, or null.</summary>
        public SeatState? MySeat(TableState t) { foreach (var s in t.Seats) if (s.Player == Id && !s.Leaving) return s; return null; }
        /// <summary>Time left in the phase or turn of a table.</summary>
        public double SecondsLeft(TableState t) => t.Until == 0 ? 0 : Math.Max(0, (t.Until - HostMs) / 1000);
        public double HostMs => (_now + _offset) * 1000;
        public void Watch(string table, bool on = true) { if (Table(table) is { } t) { Act(t, on ? TableOp.Watch : TableOp.Unwatch); if (!on && !(_states.TryGetValue(t.Index, out var s) && MySeat(s) != null)) _states.Remove(t.Index); } }
        public void Sit(string table, int seat) => Do(table, TableOp.Sit, seat);
        public void GetUp(string table) => Do(table, TableOp.Leave);
        /// <summary>Sets the money on a spot; 0 takes it away.</summary>
        public void Bet(string table, int a, int b, decimal amount, IEnumerable<int>? numbers = null) => Do(table, TableOp.Bet, a, b, amount, numbers);
        public void ClearBets(string table) => Do(table, TableOp.Clear);
        public void ReadyUp(string table, bool ready = true) => Do(table, TableOp.Ready, ready ? 1 : 0);
        public void Act(string table, int action, int b = 0, decimal amount = 0) => Do(table, TableOp.Act, action, b, amount);
        public void SideDeck(string table, IEnumerable<int> catalog) => Do(table, TableOp.Deck, 0, 0, 0, catalog);
        private void Do(string table, TableOp op, int a = 0, int b = 0, decimal amount = 0, IEnumerable<int>? list = null) { if (Table(table) is { } t) Act(t, op, a, b, amount, list); }
        private void Act(TableInfo t, TableOp op, int a = 0, int b = 0, decimal amount = 0, IEnumerable<int>? list = null) { if (!Ready) return; Send(new TableAct { Table = t.Index, Op = op, Step = _states.TryGetValue(t.Index, out var s) ? s.Step : 0, A = a, B = b, Amount = amount, List = list?.ToList() ?? new List<int>() }); }
        internal void Send(TableAct a) { _out.Write(); a.Io(_out); Send(Msg.Table); }
        internal Link? Line => _link;

        /// <summary>Leaves for good. Money still on a shared table is lost and comes as a last Settled.</summary>
        public void Leave()
        {
            if (State == ClientState.Ended) return; decimal left = OnTables; if (Ready) { _out.Write(); Send(Msg.Leave); var l = _link!; l.CloseAfter("Left"); for (int i = 0; i < 25 && !l.Closed; i++) { l.Work(); if (!l.Closed) System.Threading.Thread.Sleep(10); } /* hanging up with unread news would destroy the goodbye */ } End(Refusal.Left, ""); if (left > 0) { Balance -= left; Settled?.Invoke(new Settlement { Number = _seen + 1, Staked = left }); }
        }
        public void Dispose() => Leave();

        // ---------------------------------------------------------------- the pump
        /// <summary>Call once a frame, with the same clock as NetHost.Pump if there is one here.</summary>
        public void Pump(double now)
        {
            _now = now; if (!_started) { _started = true; _since = now; } if (State == ClientState.Ended) return;
            if (_link == null) { Connect(); if (_link == null) return; }
            if (State == ClientState.Connecting || State == ClientState.Lost && !_greeting) Greet();
            var l = _link; Answer(); l.Work(); while (l.Next(out byte type, _in)) { _heard = now; if (!Hear((Msg)type)) { l.Close("Broken message"); break; } if (State == ClientState.Ended || _link != l) return; }
            l.Finish(); if (!l.Closed && now - _heard > NetRules.Timeout) l.Close("Connection lost"); if (l.Closed) { Broken(); return; }
            if (State == ClientState.In)
            {
                if (now >= _nextPing) { _nextPing = now + (now - _talkAt < 1 ? .1 : .25); /* while somebody speaks the two sides watch the line closely */ _out.Write(); uint t = (uint)(ulong)(now * 1000); _out.UInt(ref t); _out.UInt(ref _got); _out.UInt(ref _voiced); Send(Msg.Ping); }
                if (_hasAt && now >= _nextMove && l.Idle && (!_sent || !_at.Equals(_sentAt))) { _nextMove = now + 1.0 / Rate; _sent = true; _sentAt = _at; _out.Write(); _at.Io(_out); Send(Msg.Move); }
                double show = HostMs - NetRules.Smoothing * 1000; foreach (var f in _figures.Values) f.Step(show);
            }
            l.Work();
        }

        private bool _greeting;
        private void Greet() { _greeting = true; _heard = _now; _join = null; _nonce = Array.Empty<byte>(); if (State == ClientState.Connecting) Go(ClientState.Joining); _out.Write(); string magic = "LBC3", v = _me.GameVersion; _out.Str(ref magic, 4); _out.Int(NetRules.Protocol, 0, 65535); _out.Str(ref v, 16); Send(Msg.Hello); }
        private void Go(ClientState s) { if (State == s) return; State = s; StateChanged?.Invoke(s); }
        private void End(Refusal why, string text) { Reason = why; Message = text; _link?.Close("Left"); _link = null; _trying?.Close(); _trying = null; Go(ClientState.Ended); }

        private void Connect()
        {
            if (_address == "") { End(Refusal.HostLeft, "The host has closed the game"); return; }
            if (_id0 && _now - _since > 15) { End(Refusal.Unreachable, "Nobody answers at this address"); return; } if (!_id0 && _now - _lostAt > NetRules.ReturnTime) { End(Refusal.Lost, "The connection is lost"); return; }
            if (_trying != null)
            {
                try { bool no = _trying.Poll(0, SelectMode.SelectError); /* first: in Unity's Mono a refused connection counts as ready to write too */ if (!no && _trying.Poll(0, SelectMode.SelectWrite)) { if (_trying.Connected) { var s = _trying; _trying = null; _link = new TcpLink(s); return; } no = true; } if (!no && _now < _nextTry) return; } catch (SocketException) { } catch (ObjectDisposedException) { }
                _trying?.Close(); _trying = null; _way++; if (_way >= _ways.Length) { if (_id0) { End(Refusal.Unreachable, "Nobody answers at this address"); return; } _way = 0; _nextTry = _now + 2; _wait = true; return; }
            }
            if (_wait && _now < _nextTry) return; _wait = false;
            if (_ways.Length == 0)
            {
                if (_asking == null) { if (IPAddress.TryParse(_address, out var ip)) _ways = new[] { ip }; else _asking = Dns.GetHostAddressesAsync(_address); }
                if (_ways.Length == 0) { if (!_asking!.IsCompleted) return; if (_asking.IsFaulted || _asking.Result.Length == 0) { End(Refusal.Unreachable, "This address does not exist"); return; } _ways = _asking.Result; }
            }
            var way = _ways[Math.Min(_way, _ways.Length - 1)]; var n = new Socket(way.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { Blocking = false }; _trying = n; _nextTry = _now + 5;
            try { n.Connect(new IPEndPoint(way, _port)); } catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock || e.SocketErrorCode == SocketError.InProgress || e.SocketErrorCode == SocketError.IOPending) { } catch (SocketException) { _nextTry = _now; }
        }
        private bool _wait; private bool _id0 => Id == 0;

        private void Broken()
        {
            var l = _link!; _link = null; _greeting = false; if (Id == 0) { End(Refusal.Unreachable, l.BytesIn == 0 ? "Nobody answers at this address" : "The host hung up"); return; } if (_address == "") { End(Refusal.HostLeft, "The host has closed the game"); return; }
            if (State != ClientState.Lost) { _lostAt = _now; _nextTry = _now + .5; _wait = true; _way = 0; Go(ClientState.Lost); } else { _nextTry = _now + 2; _wait = true; }
        }

        /// <summary>Answers the host's question as soon as the password is worked out.</summary>
        private void Answer()
        {
            if (_join == null || _nonce.Length > 0 && !_key!.IsCompleted) return; var j = _join; if (_nonce.Length > 0) j.Proof = Secret.Proof(_key!.Result, _nonce, j.Nonce); _join = null; _out.Write(); j.Io(_out); Send(Msg.Join);
        }

        private bool Hear(Msg m)
        {
            var p = _in;
            switch (m)
            {
                case Msg.Challenge:
                    {
                        bool ask = false; byte[] salt = _salt, nonce = Array.Empty<byte>(); p.Bool(ref ask); p.Bytes(ref salt, 16); p.Bytes(ref nonce, 16); if (!p.Clean || State == ClientState.In) return false; var j = new JoinMessage { Name = Text.Clean(_me.Name, NetRules.NameLength), Look = _me.Look, Nonce = Secret.Random(16), Balance = Math.Max(0, _me.Balance), Token = _token, Seen = _seen };
                        if (ask) { if (_key == null || !salt.SequenceEqual(_salt)) { _salt = salt; _key = Secret.KeyBeside(_me.Password, salt); } _nonce = nonce; }
                        _join = j; Answer(); return true;
                    }
                case Msg.Refused: { Refusal why = default; string v = ""; p.Enum(ref why, 63); p.Str(ref v, 16); if (!p.Clean) return false; bool back = Id != 0; End(back && why != Refusal.Banned ? Refusal.Lost : why, Words(why, v)); return true; }
                case Msg.Welcome:
                    {
                        int id = p.Int(0, 1, 255); var token = Array.Empty<byte>(); decimal b = 0; uint ms = 0; p.Bytes(ref token, 16); p.Exact(ref b, true); p.UInt(ref ms); if (!p.Clean) return false; if (Id != 0 && id != Id) { End(Refusal.Lost, "The place is gone"); return true; }
                        Id = id; _token = token; Balance = b; _offset = ms / 1000.0 - _now; _clock.Clear(); _figures.Clear(); _states.Clear(); _tables.Clear(); _sent = false; _nextPing = 0; _got = _voiced = 0; _voice.Forget(); _part = null; _early.Clear(); Go(ClientState.In); if (_later != 0) { decimal m2 = _later; _later = 0; Balance += m2; SendMoney(m2); } return true;
                    }
                case Msg.Pong:
                    {
                        uint sent = 0, host = 0, heard = 0; p.UInt(ref sent); p.UInt(ref host); p.UInt(ref heard); if (!p.Clean) return false; _voice.Seen(heard, _now); double rtt = unchecked((uint)(ulong)(_now * 1000) - sent) / 1000.0; if (rtt > 60) return true; Delay = rtt; _clock.Enqueue((rtt, host / 1000.0 + rtt / 2 - _now)); if (_clock.Count > 20) _clock.Dequeue();
                        double best = double.MaxValue; foreach (var c in _clock) if (c.rtt < best) { best = c.rtt; _offset = c.offset; } return true; // the quickest answer has the smallest error
                    }
                case Msg.Players: { var list = new List<PlayerInfo>(); p.List(ref list, NetRules.MostPlayers, PlayerInfo.Io); if (!p.Clean) return false; Players = list; PlayersChanged?.Invoke(); return true; }
                case Msg.Places: { var list = new List<KeyValuePair<string, int>>(); p.List(ref list, 64, NetHost.PlaceIo); if (!p.Clean) return false; var d = new Dictionary<string, int>(); foreach (var x in list) d[x.Key] = x.Value; Places = d; PlacesChanged?.Invoke(); return true; }
                case Msg.Frame: _got++; return Frame(p);
                case Msg.Chatted: { int who = p.Int(0, 1, 255); string t = ""; p.Str(ref t, NetRules.ChatLength); if (!p.Clean) return false; Chatted?.Invoke(who, t); return true; }
                case Msg.Voiced: { int who = p.Int(0, 1, 255), number = p.Int(0, 0, 65535), at = p.Pos; if (p.Bad || p.End - at != VoiceCodec.Bytes) return false; _voiced++; _talkAt = _now; Voiced?.Invoke(who, number, p.Data, at); return true; }
                case Msg.Told: { int c = p.Int(0, 0, 255); var d = Array.Empty<byte>(); p.Bytes(ref d, 16000); if (!p.Clean) return false; Told?.Invoke(c, d); return true; }
                case Msg.Seats: { var t = new TableInfo(); t.Io(p); if (!p.Clean) return false; int i = _tables.FindIndex(x => x.Index == t.Index); if (i < 0) _tables.Add(t); else _tables[i] = t; SeatsChanged?.Invoke(t); return true; }
                case Msg.State: { var t = new TableState(); t.Io(p); if (!p.Clean) return false; _got++; _states[t.Index] = t; TableChanged?.Invoke(t); return true; }
                case Msg.Settled: { var s = new Settlement(); s.Io(p); if (!p.Clean) return false; if (s.Number <= _seen) return true; _seen = s.Number; Balance += s.Net; Settled?.Invoke(s); return true; }
                case Msg.Denied: { string t = ""; p.Str(ref t, NetRules.ChatLength); if (!p.Clean) return false; Denied?.Invoke(t); return true; }
                case Msg.Kicked: { string t = ""; p.Str(ref t, NetRules.ChatLength); End(t == "" ? Refusal.HostLeft : Refusal.Kicked, t == "" ? "The host has closed the game" : t); return true; }
                case Msg.OwnerAnswer: { var a = new OwnerAnswer(); a.Io(p); if (!p.Clean) return false; OwnerAnswered?.Invoke(a); return true; }
                case Msg.OwnerPart:
                    {
                        int all = p.Int(0, 0, MostSnapshot), at = p.Int(0, 0, MostSnapshot); var d = Array.Empty<byte>(); p.Bytes(ref d, 16000); if (!p.Clean || at + d.Length > all) return false; if (at == 0) { _part = new byte[all]; _early.Clear(); } if (_part == null || _part.Length != all) return false;
                        Buffer.BlockCopy(d, 0, _part, at, d.Length); if (at + d.Length == all) { var whole = _part; _part = null; OwnerSnapshot?.Invoke(whole); foreach (var e in _early) OwnerChanged?.Invoke(e); _early.Clear(); } return true;
                    }
                case Msg.OwnerChange: { var d = Array.Empty<byte>(); p.Bytes(ref d, 48000); if (!p.Clean) return false; if (_part != null) _early.Add(d); else OwnerChanged?.Invoke(d); return true; }
                default: return false;
            }
        }
        private static string Words(Refusal r, string version) => r switch
        {
            Refusal.WrongVersion => "The host plays version " + version, Refusal.WrongPassword => "Wrong password", Refusal.Full => "The house is full", Refusal.Banned => "The host does not let you in", Refusal.TooMany => "Too many tries, wait a minute", Refusal.BadName => "Please choose a name", _ => "The host said no"
        };

        private bool Frame(Pack p)
        {
            uint time = 0, before = 0; p.UInt(ref time); p.UInt(ref before); int n = p.Int(0, 0, 255);
            for (int i = 0; i < n && !p.Bad; i++)
            {
                int id = p.Int(0, 0, 65535), f = p.Int(0, 0, 31); if (p.Bad) return false; if (f == 16) { if (_figures.Remove(id)) FigureGone?.Invoke(id); continue; }
                bool player = id >= Net.Figures.PlayerBase; if (!_figures.TryGetValue(id, out var fig)) { if (f != 15) return false; _figures[id] = fig = new RemoteFigure { IsPlayer = player, Id = player ? id - Net.Figures.PlayerBase : id }; }
                var s = fig.Last; if ((f & 1) != 0) s.Where(p); if ((f & 2) != 0) s.Turn(p, player); if ((f & 4) != 0) s.How(p); if ((f & 8) != 0) { fig.Look = p.Int(0, int.MinValue, int.MaxValue); string name = ""; p.Str(ref name, NetRules.NameLength); fig.Name = name; }
                if (!p.Bad) fig.Add(time, before, s);
            }
            return p.Clean;
        }
        /// <summary>The figure of another player, or null.</summary>
        public RemoteFigure? FigureOf(int player) => _figures.TryGetValue(Net.Figures.PlayerBase + player, out var f) ? f : null;
    }
}
