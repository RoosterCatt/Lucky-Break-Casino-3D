using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Casino.Core;

namespace Casino.Net
{
    public sealed class HostOptions
    {
        public string GameVersion = "1"; public string Password = ""; public int MostPlayers = NetRules.MostPlayers;
        /// <summary>Movement updates a second.</summary>
        public int Rate = 10;
        public int MostFromOneAddress = 8, MostHalfOpen = 8, MessagesPerSecond = 60, BytesPerSecond = 24000, WrongPasswords = 5; /// <summary>Pieces of speech a second (one speaker makes 25), and how many may come at once after a stop of the line. More are thrown away.</summary>
        public int VoicesPerSecond = 30, VoicesAtOnce = 25;
    }

    /// <summary>
    /// The one who decides. Owns the accounts, the shared tables and the crowd. Everything happens inside <see cref="Pump"/>, on
    /// the thread that calls it. Without <see cref="Listen"/> it needs no network: that is single player.
    /// </summary>
    public sealed class NetHost : ITableRoom, IDisposable
    {
        private sealed class Player
        {
            public int Id; public string Name = ""; public byte[] Look = Array.Empty<byte>(); public Account Account = new Account(); public byte[] Token = Array.Empty<byte>(); public Link? Link; public double LostAt; public bool Owner, Local; public string Address = "";
            public readonly Told Told = new Told(); public readonly HashSet<SharedTable> Fresh = new HashSet<SharedTable>(); public double Heard, Messages, Bytes, Chats, Voices; public uint Spoken; public readonly VoiceLine Voice = new VoiceLine(); public byte[]? Snapshot; public int SnapshotAt; /// <summary>Frames and table states on the way: sent, and seen by the client. The buffers of the system hide how slow a line is.</summary>
            public uint Sent, Seen; public bool Due; public int OnTheWay => (int)(Sent - Seen);
        }
        /// <summary>Connected, but not in the game yet.</summary>
        private sealed class Guest { public Link Link = null!; public double Since; public byte[] Nonce = Array.Empty<byte>(); public bool Greeted, Local; }

        private readonly HostOptions _o; private readonly Pack _in = new Pack(0), _out = new Pack(4096); private readonly List<Socket> _doors = new List<Socket>(); private readonly List<Guest> _guests = new List<Guest>(); private readonly List<Player> _players = new List<Player>();
        private readonly List<SharedTable> _tables = new List<SharedTable>(); private readonly Figures _figures = new Figures(); private readonly Dictionary<string, int> _places = new Dictionary<string, int>(); private readonly HashSet<string> _banned = new HashSet<string>(); private readonly Dictionary<string, (int n, double until)> _wrong = new Dictionary<string, (int, double)>();
        private readonly byte[] _salt = Secret.Random(16); private readonly Task<byte[]>? _key; private double _start = -1, _nextFrame, _nextOwner, _last; private bool _playersNew, _placesNew; private int _lastId; private IOwnerGame? _ownerGame;

        public IRng Rng { get; } public double Now { get; private set; }
        public int OwnerRate = 4;
        /// <summary>The port that was opened, 0 = nobody can join from outside.</summary>
        public int Port { get; private set; }
        public IReadOnlyList<SharedTable> Tables => _tables;

        /// <summary>A free message of a player (gestures, encounters): player, code, bytes. Check the bytes before using them.</summary>
        public event Action<int, int, byte[]>? Wished;
        public event Action<int>? Joined; /// <summary>The player is gone for good (left, kicked, or did not come back in time).</summary>
        public event Action<int, Refusal>? Gone;
        public event Action<int, Settlement>? Booked; /// <summary>A table had to give all stakes back because of an error.</summary>
        public event Action<string, Exception>? TableFailed;

        public NetHost(HostOptions? options = null, IRng? rng = null) { _o = options ?? new HostOptions(); Rng = rng ?? new SecureRng(); if (_o.Password != "") _key = Secret.KeyBeside(_o.Password, _salt); }

        // ---------------------------------------------------------------- for the game on the host

        /// <summary>Opens the port, for IPv4 and IPv6. address = null listens to everybody; tests pass IPAddress.Loopback. port 0 = any free one.</summary>
        public void Listen(int port = NetRules.DefaultPort, IPAddress? address = null)
        {
            var at = address ?? (Socket.OSSupportsIPv6 ? IPAddress.IPv6Any : IPAddress.Any); var s = new Socket(at.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try { if (at.Equals(IPAddress.IPv6Any)) s.DualMode = true; if (Environment.OSVersion.Platform == PlatformID.Win32NT) s.ExclusiveAddressUse = true; s.Bind(new IPEndPoint(at, port)); s.Listen(16); s.Blocking = false; } catch { s.Close(); throw; }
            _doors.Add(s); Port = ((IPEndPoint)s.LocalEndPoint!).Port;
        }
        public void StopListening() { foreach (var d in _doors) d.Close(); _doors.Clear(); Port = 0; }

        /// <summary>The host's own player, or the only one in single player: a client without sockets.</summary>
        public NetClient LocalClient(JoinInfo me)
        {
            var (a, b) = MemoryLink.Pair(); b.Accept = NetRules.ClientContent; _guests.Add(new Guest { Link = b, Since = double.MaxValue, Local = true }); me.Password = _o.Password; return new NetClient(a, me);
        }

        public T AddTable<T>(T table) where T : SharedTable { if (_tables.Count > 254) throw new InvalidOperationException("Too many tables"); table.Index = _tables.Count; table.Room = this; _tables.Add(table); return table; }

        /// <summary>Adds a crowd figure (id 1 to 65000) or gives it a new look or name.</summary>
        public void AddFigure(int id, int look, string name, in Stance at) { if (id < 1 || id > 65000) throw new ArgumentOutOfRangeException(nameof(id)); _figures.Add(id, look, Text.Clean(name, NetRules.NameLength), Small.Of(at)); }
        /// <summary>Moves a crowd figure. Call it as often as you like; only the newest place is sent.</summary>
        public void MoveFigure(int id, in Stance at) => _figures.Set(id, Small.Of(at));
        public void RemoveFigure(int id) => _figures.Remove(id);
        /// <summary>Where a player is now, as reported.</summary>
        public bool Where(int player, out Stance at) { bool ok = _figures.Get(Figures.PlayerBase + player, out var f); at = f.At.Full; return ok; }

        /// <summary>Somebody who is not on the floor (car park, washroom): 0 = on the floor, above 0 = everybody with the same number hears each other, below 0 = alone. Without it only the distance counts.</summary>
        public Func<int, int>? RoomOf;
        /// <summary>Could a word of this player reach that one?</summary>
        public bool Hears(int speaker, int listener)
        {
            int a = RoomOf?.Invoke(speaker) ?? 0, b = RoomOf?.Invoke(listener) ?? 0; if (a != b || a < 0) return false; if (a > 0) return true; if (!_figures.Get(Figures.PlayerBase + speaker, out var f) || !_figures.Get(Figures.PlayerBase + listener, out var g)) return false;
            double x = (f.At.X - g.At.X) / 100.0, z = (f.At.Z - g.At.Z) / 100.0; return x * x + z * z <= NetRules.VoiceReach * NetRules.VoiceReach;
        }
        /// <summary>Pieces of speech passed on, and thrown away because a line was slow or a player sent too many, for tests.</summary>
        public long VoicesSent, VoicesDropped, VoicesTooMany;

        /// <summary>A free message to one player, or to all with player = 0.</summary>
        public void Tell(int player, int code, byte[] data) { if (data.Length > 16000) throw new ArgumentException("Too long"); _out.Write(); _out.Int(code, 0, 255); _out.Bytes(ref data, 16000); Send(Msg.Told, player); }
        public IReadOnlyList<PlayerInfo> Players => _players.Select(Info).ToList();
        public Account? AccountOf(int player) => Find(player)?.Account;
        /// <summary>For the eyes of the host only.</summary>
        public string AddressOf(int player) => Find(player)?.Address ?? "";
        /// <summary>Whose place this is (a machine, a chair), 0 = free.</summary>
        public int PlaceOwner(string place) => _places.TryGetValue(place, out int p) ? p : 0;
        public void Kick(int player, string reason = "", bool ban = false)
        {
            var p = Find(player); if (p == null || p.Local) return; if (ban && p.Address != "") _banned.Add(p.Address);
            _out.Write(); string r = Text.Clean(reason, NetRules.ChatLength); _out.Str(ref r, NetRules.ChatLength); Send(Msg.Kicked, player); p.Link?.CloseAfter("Kicked"); if (p.Link != null) _leaving.Add(p.Link); p.Link = null; Remove(p, Refusal.Kicked);
        }
        public void UnbanAll() => _banned.Clear();
        /// <summary>Owner mode: the game that owners command.</summary>
        public void SetOwnerGame(IOwnerGame? game) { _ownerGame = game; foreach (var p in _players) if (p.Owner) p.Snapshot = game?.Snapshot(); }
        public void SetOwner(int player, bool owner) { var p = Find(player); if (p == null || p.Owner == owner) return; p.Owner = owner; _playersNew = true; p.Snapshot = owner ? _ownerGame?.Snapshot() : null; p.SnapshotAt = 0; }

        /// <summary>Bytes sent to a player since the connection was made.</summary>
        public long BytesTo(int player) => Find(player)?.Link?.BytesOut ?? 0;
        public long BytesFrom(int player) => Find(player)?.Link?.BytesIn ?? 0;

        // ---------------------------------------------------------------- the pump
        private readonly List<Link> _leaving = new List<Link>();

        /// <summary>Call once a frame. now = seconds of any steady clock.</summary>
        public void Pump(double now)
        {
            if (_start < 0) { _start = now - 1; _last = now; } double dt = Math.Max(0, now - _last); _last = Now = now;
            Accept(); for (int i = _guests.Count - 1; i >= 0; i--) if (!Greet(_guests[i])) _guests.RemoveAt(i);
            for (int i = _players.Count - 1; i >= 0; i--) { if (i >= _players.Count) continue; Listen(_players[i], dt); }
            for (int i = _leaving.Count - 1; i >= 0; i--) { _leaving[i].Work(); if (_leaving[i].Closed) _leaving.RemoveAt(i); }
            foreach (var t in _tables) t.Pump(); Owners(); Tables_(); if (_playersNew) { _playersNew = false; WritePlayers(); Send(Msg.Players, 0); } if (_placesNew) { _placesNew = false; WritePlaces(); Send(Msg.Places, 0); }
            if (now >= _nextFrame) { _nextFrame = Math.Max(_nextFrame + 1.0 / _o.Rate, now - .5 / _o.Rate); foreach (var p in _players) p.Due = true; }
            foreach (var p in _players) p.Link?.Work(); if (Frames()) foreach (var p in _players) p.Link?.Work();
        }

        private void Accept()
        {
            foreach (var d in _doors) for (int k = 0; k < 8; k++)
                {
                    Socket s; try { if (!d.Poll(0, SelectMode.SelectRead)) break; s = d.Accept(); } catch (SocketException) { break; }
                    Link l; try { l = new TcpLink(s) { Accept = NetRules.ClientContent }; } catch (SocketException) { s.Close(); continue; }
                    int same = 0; foreach (var g in _guests) if (g.Link.Address == l.Address) same++; foreach (var p in _players) if (p.Link != null && p.Address == l.Address) same++;
                    if (_banned.Contains(l.Address)) { Refuse(l, Refusal.Banned); continue; }
                    if (_guests.Count >= _o.MostHalfOpen || same >= _o.MostFromOneAddress + 1) { l.Close("Too many"); continue; }
                    _guests.Add(new Guest { Link = l, Since = Now });
                }
        }
        private void Refuse(Link l, Refusal why) { _out.Write(); _out.Enum(ref why, 63); string v = _o.GameVersion; _out.Str(ref v, 16); l.Send((byte)Msg.Refused, _out); l.CloseAfter(why.ToString()); if (_leaving.Count < 32) { l.Work(); if (!l.Closed) _leaving.Add(l); } else l.Close("Too many"); }

        /// <summary>False when this one is no guest any more.</summary>
        private bool Greet(Guest g)
        {
            var l = g.Link; l.Work(); if (!g.Local && _key != null && !_key.IsCompleted) { g.Since = Now; return true; } // the password is not worked out yet
            while (l.Next(out byte type, _in))
            {
                if (!g.Greeted)
                {
                    string magic = "", version = ""; int protocol = 0; if (type != (byte)Msg.Hello) { l.Close("Not a game"); return false; }
                    _in.Str(ref magic, 4); _in.Int(ref protocol, 0, 65535); if (_in.Bad || magic != "LBC3") { l.Close("Not a game"); return false; }
                    if (protocol != NetRules.Protocol) { Refuse(l, Refusal.WrongVersion); return false; }
                    _in.Str(ref version, 16); if (!_in.Clean) { l.Close("Broken message"); return false; } if (version != _o.GameVersion) { Refuse(l, Refusal.WrongVersion); return false; }
                    g.Greeted = true; g.Nonce = Secret.Random(16); _out.Write(); bool ask = _o.Password != ""; _out.Bool(ref ask); var salt = _salt; _out.Bytes(ref salt, 16); _out.Bytes(ref g.Nonce, 16); l.Send((byte)Msg.Challenge, _out); l.Work(); continue;
                }
                if (type != (byte)Msg.Join) { l.Close("Broken message"); return false; }
                var j = new JoinMessage(); j.Io(_in); if (!_in.Clean || j.Nonce.Length != 16) { l.Close("Broken message"); return false; }
                if (!g.Local)
                {
                    _wrong.TryGetValue(l.Address, out var w); if (w.n >= _o.WrongPasswords && Now < w.until) { Refuse(l, Refusal.TooMany); return false; }
                    if (_o.Password != "" && !Secret.Same(j.Proof, Secret.Proof(_key!.Result, g.Nonce, j.Nonce))) { if (_wrong.Count > 1000) _wrong.Clear(); _wrong[l.Address] = ((Now < w.until ? w.n : 0) + 1, Now + 60); Refuse(l, Refusal.WrongPassword); return false; }
                }
                var back = j.Token.Length == 16 ? _players.Find(p => !p.Local && Secret.Same(p.Token, j.Token)) : null;
                if (back != null) { if (back.Link != null) { back.Link.Close("Came back"); back.Link = null; } Welcome(back, l, j.Seen); return false; }
                if (j.Token.Length > 0) { Refuse(l, Refusal.Lost); return false; }
                string name = Text.Clean(j.Name, NetRules.NameLength); if (name == "") { Refuse(l, Refusal.BadName); return false; }
                if (_players.Count >= Math.Min(_o.MostPlayers, NetRules.MostPlayers)) { Refuse(l, Refusal.Full); return false; }
                string free = name; for (int n = 2; _players.Any(p => string.Equals(p.Name, free, StringComparison.OrdinalIgnoreCase)); n++) { string end = " " + n; free = Text.Clean(name, NetRules.NameLength - end.Length) + end; }
                do _lastId = _lastId % 250 + 1; while (_players.Any(p => p.Id == _lastId));
                var me = new Player { Id = _lastId, Name = free, Look = j.Look, Token = Secret.Random(16), Local = g.Local, Owner = g.Local, Address = l.Address }; me.Account.Balance = j.Balance; me.Account.Booked = s => { if (me.Link != null) { WriteSettled(s); me.Link.Send((byte)Msg.Settled, _out); } Booked?.Invoke(me.Id, s); };
                _players.Add(me); _figures.Add(Figures.PlayerBase + me.Id, 0, me.Name, default); Welcome(me, l, 0); Joined?.Invoke(me.Id); return false;
            }
            if (l.Closed) return false; l.Finish(); if (l.Closed) return false; if (Now - g.Since > NetRules.JoinTime) { l.Close("Too slow"); return false; } return true;
        }

        private void Welcome(Player p, Link l, int seen)
        {
            p.Link = l; p.LostAt = 0; p.Heard = Now; p.Messages = p.Bytes = p.Voices = 0; p.Sent = p.Seen = p.Spoken = 0; p.Voice.Forget(); p.Address = l.Address; p.Told.Forget(); p.Fresh.Clear(); foreach (var t in _tables) { t.SetAway(p.Id, false); if (t.Sees(p.Id)) p.Fresh.Add(t); }
            _out.Write(); _out.Int(p.Id, 1, 255); _out.Bytes(ref p.Token, 16); decimal b = p.Account.Balance - p.Account.Ledger.Where(s => s.Number > seen).Sum(s => s.Net); _out.Exact(ref b, true); // the rounds the player missed follow one by one
            uint ms = Ms(Now); _out.UInt(ref ms); l.Send((byte)Msg.Welcome, _out);
            foreach (var s in p.Account.Ledger) if (s.Number > seen) { WriteSettled(s); l.Send((byte)Msg.Settled, _out); }
            foreach (var t in _tables) { _out.Write(); t.Info().Io(_out); l.Send((byte)Msg.Seats, _out); } WritePlaces(); l.Send((byte)Msg.Places, _out); _playersNew = true; if (p.Owner) { p.Snapshot = _ownerGame?.Snapshot(); p.SnapshotAt = 0; }
        }

        private void Listen(Player p, double dt)
        {
            var l = p.Link; if (l == null) { if (Now - p.LostAt > NetRules.ReturnTime) Remove(p, Refusal.Lost); return; }
            l.Work(); p.Messages = Math.Max(0, p.Messages - dt * _o.MessagesPerSecond); p.Bytes = Math.Max(0, p.Bytes - dt * _o.BytesPerSecond); p.Chats = Math.Max(0, p.Chats - dt); p.Voices = Math.Max(0, p.Voices - dt * _o.VoicesPerSecond);
            while (l.Next(out byte type, _in))
            {
                p.Heard = Now; int size = _in.End - _in.Pos + Link.Head; bool extra = type == (byte)Msg.Voice && ++p.Voices > _o.VoicesAtOnce; if (extra) p.Voices--;
                if (!p.Local && (extra || type != (byte)Msg.Voice)) { p.Messages++; /* speech has a limit of its own; only what is above it counts here, so that a real flood still ends */ p.Bytes += size; if (p.Messages > _o.MessagesPerSecond * 4 || p.Bytes > _o.BytesPerSecond * 4) { l.Close("Too many messages"); break; } }
                if (extra) { p.Spoken++; VoicesTooMany++; continue; } if (type == (byte)Msg.Leave) { l.Close("Left"); p.Link = null; Remove(p, Refusal.Left); return; }
                if (!Hear(p, l, (Msg)type)) { l.Close("Broken message"); break; } if (p.Link != l) return; // kicked while listening
            }
            l.Finish(); if (!l.Closed && !p.Local && Now - p.Heard > NetRules.Timeout) l.Close("Connection lost");
            if (l.Closed) { p.Link = null; p.LostAt = Now; _playersNew = true; foreach (var t in _tables) t.SetAway(p.Id, true); if (p.Local) Remove(p, Refusal.Left); }
        }

        private void Remove(Player p, Refusal why)
        {
            if (!_players.Remove(p)) return; p.Account.Booked = s => Booked?.Invoke(p.Id, s); foreach (var t in _tables) { t.Watchers.Remove(p.Id); var s = t.Of(p.Id); if (s != null) t.GetUp(s); }
            foreach (var k in _places.Where(x => x.Value == p.Id).Select(x => x.Key).ToList()) { _places.Remove(k); _placesNew = true; } _figures.Remove(Figures.PlayerBase + p.Id); _playersNew = true; Gone?.Invoke(p.Id, why);
        }

        /// <summary>One message of a player. False = broken, the connection ends.</summary>
        private bool Hear(Player p, Link l, Msg type)
        {
            switch (type)
            {
                case Msg.Ping: { uint t = 0, seen = 0, heard = 0; _in.UInt(ref t); _in.UInt(ref seen); _in.UInt(ref heard); if (!_in.Clean || seen > p.Sent || seen < p.Seen || !p.Voice.Seen(heard, Now)) return false; p.Seen = seen; _out.Write(); _out.UInt(ref t); uint h = Ms(Now); _out.UInt(ref h); _out.UInt(ref p.Spoken); l.Send((byte)Msg.Pong, _out); return true; }
                case Msg.Voice: { int at = _in.Pos, n = _in.End - at; if (n != 2 + VoiceCodec.Bytes || _in.Data[at + 4] > 88) return false; p.Spoken++; _out.Write(); _out.Int(p.Id, 1, 255); _out.Copy(_in.Data, at, n); PassOn(p); return true; }
                case Msg.Move: { var s = default(Small); s.Io(_in); if (!_in.Clean) return false; _figures.Set(Figures.PlayerBase + p.Id, s); return true; }
                case Msg.Chat:
                    {
                        string t = ""; _in.Str(ref t, NetRules.ChatLength); if (!_in.Clean) return false; t = Text.Clean(t, NetRules.ChatLength); if (t == "") return true; if (p.Chats > 6) { Deny(l, "Not so fast"); return true; } p.Chats += 1.5;
                        _out.Write(); _out.Int(p.Id, 1, 255); _out.Str(ref t, NetRules.ChatLength); Send(Msg.Chatted, 0); return true;
                    }
                case Msg.Wish: { int c = 0; var d = Array.Empty<byte>(); _in.Int(ref c, 0, 255); _in.Bytes(ref d, NetRules.FreeBytes); if (!_in.Clean) return false; Wished?.Invoke(p.Id, c, d); return true; }
                case Msg.Claim:
                    {
                        string place = ""; bool on = false; _in.Str(ref place, NetRules.PlaceLength); _in.Bool(ref on); if (!_in.Clean) return false; int now = PlaceOwner(place);
                        if (!on) { if (now == p.Id) { _places.Remove(place); _placesNew = true; } return true; }
                        if (now == p.Id) return true; if (now != 0) { Deny(l, "This place is taken"); return true; } if (place == "" || _places.Count(x => x.Value == p.Id) >= 4) { Deny(l, "Not possible now"); return true; } _places[place] = p.Id; _placesNew = true; return true;
                    }
                case Msg.OwnMoney: { decimal m = 0; _in.Exact(ref m, true); if (!_in.Clean) return false; var a = p.Account; a.Balance = Math.Min(Pack.MostMoney / 2, Math.Max(a.OnTables, a.Balance + m)); return true; }
                case Msg.Table: { var a = new TableAct(); a.Io(_in); if (!_in.Clean) return false; var no = Table(p, a); if (no != null) Deny(l, no); return true; }
                case Msg.Owner:
                    {
                        var c = new OwnerCommand(); c.Io(_in); if (!_in.Clean) return false; if (!p.Owner || _ownerGame == null) { Deny(l, "Only owners can do this"); return true; }
                        var (ok, text) = _ownerGame.Run(p.Id, c); var x = new OwnerAnswer { Player = p.Id, Command = c, Ok = ok, Message = Text.Clean(text, 300) }; _out.Write(); x.Io(_out);
                        if (!ok) l.Send((byte)Msg.OwnerAnswer, _out); else foreach (var o in _players) if (o.Owner) o.Link?.Send((byte)Msg.OwnerAnswer, _out); return true;
                    }
                default: return false;
            }
        }
        private string? Table(Player p, TableAct a)
        {
            if (a.Table >= _tables.Count) return "No such table"; var t = _tables[a.Table]; var s = t.Of(p.Id);
            switch (a.Op)
            {
                case TableOp.Watch: if (t.Watchers.Count < 64 && t.Watchers.Add(p.Id)) p.Fresh.Add(t); return null;
                case TableOp.Unwatch: t.Watchers.Remove(p.Id); return null;
                case TableOp.Sit: { if (_tables.Any(x => x.Of(p.Id) != null)) return "You sit at a table already"; var no = t.Sit(a.A, p.Id, p.Name, p.Account); if (no == null) p.Fresh.Add(t); return no; }
                case TableOp.Leave: if (s != null) { t.GetUp(s); t.Watchers.Add(p.Id); } return null;
                default: return s == null ? "Sit down first" : t.Act(s, a);
            }
        }

        // ---------------------------------------------------------------- sending
        private void Send(Msg m, int player) { foreach (var p in _players) if (player == 0 || p.Id == player) p.Link?.Send((byte)m, _out); }
        /// <summary>Speech goes only to those who can hear it, and only onto a free line: it is thrown away rather than let bets or steps wait. Nothing is kept.</summary>
        private void PassOn(Player from)
        {
            foreach (var p in _players)
            {
                if (p == from || !(p.Link is { Closed: false } l) || !Hears(from.Id, p.Id)) continue; if (!p.Local && (!p.Voice.Free(l, Now) || p.Due && !l.Idle)) { VoicesDropped++; continue; } // Due: a step waits for an empty line, and goes first
                l.Send((byte)Msg.Voiced, _out); p.Voice.Sent(Now); VoicesSent++;
            }
        }
        private void Deny(Link l, string why) { _out.Write(); _out.Str(ref why, NetRules.ChatLength); l.Send((byte)Msg.Denied, _out); }
        private void WriteSettled(Settlement s) { _out.Write(); s.Io(_out); }
        private PlayerInfo Info(Player p) => new PlayerInfo { Id = p.Id, Name = p.Name, Look = p.Look, Away = p.Link == null, Owner = p.Owner, Host = p.Local };
        private void WritePlayers() { var list = _players.Select(Info).ToList(); _out.Write(); _out.List(ref list, NetRules.MostPlayers, PlayerInfo.Io); }
        private void WritePlaces() { var list = _places.ToList(); _out.Write(); _out.List(ref list, 64, PlaceIo); }
        internal static void PlaceIo(Pack p, ref KeyValuePair<string, int> x) { string k = x.Key; int v = x.Value; p.Str(ref k, NetRules.PlaceLength); p.Int(ref v, 1, 255); x = new KeyValuePair<string, int>(k, v); }

        private void Tables_()
        {
            foreach (var t in _tables)
            {
                if (t.SeatsDirty) { t.SeatsDirty = false; _out.Write(); t.Info().Io(_out); Send(Msg.Seats, 0); }
                bool dirty = t.Dirty; t.Dirty = false;
                foreach (var p in _players) if (t.Sees(p.Id))
                    {
                        if (dirty) p.Fresh.Add(t); if (p.Link == null || !p.Fresh.Contains(t) || p.Link.Waiting > 16000 || p.OnTheWay > 30) continue; // a slow connection gets the newest state later instead of every one
                        p.Fresh.Remove(t); _out.Write(); t.State(p.Id).Io(_out); p.Link.Send((byte)Msg.State, _out); p.Sent++;
                    }
            }
        }
        /// <summary>Movement goes only onto a free line, and is made up at that moment: so it is always the newest, never a queue.</summary>
        private bool Frames()
        {
            bool any = false; foreach (var p in _players) if (p.Due && p.Link is { Idle: true } l && p.OnTheWay < 10) { p.Due = false; if (p.Told.Frame(_out, _figures, Ms(Now), Figures.PlayerBase + p.Id, !p.Local)) { l.Send((byte)Msg.Frame, _out); p.Sent++; any = true; } } return any;
        }
        private void Owners()
        {
            if (_ownerGame == null) return;
            foreach (var p in _players) while (p.Snapshot != null && p.Link != null && p.Link.Waiting < 32000)
                {
                    int all = p.Snapshot.Length, n = Math.Min(16000, all - p.SnapshotAt); var part = new byte[n]; Buffer.BlockCopy(p.Snapshot, p.SnapshotAt, part, 0, n); _out.Write(); _out.Int(all, 0, NetClient.MostSnapshot); _out.Int(p.SnapshotAt, 0, NetClient.MostSnapshot); _out.Bytes(ref part, 16000); p.Link.Send((byte)Msg.OwnerPart, _out); p.SnapshotAt += n; if (p.SnapshotAt >= all) { p.Snapshot = null; p.SnapshotAt = 0; }
                }
            if (Now < _nextOwner) return; _nextOwner = Now + 1.0 / OwnerRate;
            var c = _ownerGame.Changes(); if (c == null) return; _out.Write(); _out.Bytes(ref c, 48000); foreach (var p in _players) if (p.Owner) p.Link?.Send((byte)Msg.OwnerChange, _out);
        }

        // ---------------------------------------------------------------- small things
        internal Link? LineTo(int player) => Find(player)?.Link;
        private Player? Find(int id) { foreach (var p in _players) if (p.Id == id) return p; return null; }
        public uint Ms(double seconds) => (uint)Math.Max(1, (seconds - _start) * 1000);
        void ITableRoom.Failed(SharedTable t, Exception e) => TableFailed?.Invoke(t.Id, e);
        /// <summary>Ends the evening: everybody is told that the host has closed.</summary>
        public void Dispose()
        {
            StopListening(); foreach (var p in _players) if (p.Link != null) { _out.Write(); string s = ""; _out.Str(ref s, NetRules.ChatLength); p.Link.Send((byte)Msg.Kicked, _out); p.Link.CloseAfter("Host left"); p.Link.Work(); if (!p.Local) p.Link.Close("Host left"); } foreach (var g in _guests) g.Link.Close("Host left"); _players.Clear(); _guests.Clear();
        }
    }

    internal sealed class JoinMessage
    {
        public string Name = ""; public byte[] Look = Array.Empty<byte>(), Nonce = Array.Empty<byte>(), Proof = Array.Empty<byte>(), Token = Array.Empty<byte>(); public decimal Balance; public int Seen;
        public void Io(Pack p) { p.Str(ref Name, NetRules.NameLength * 2); p.Bytes(ref Look, NetRules.LookBytes); p.Bytes(ref Nonce, 16); p.Bytes(ref Proof, 32); p.Bytes(ref Token, 16); p.Exact(ref Balance); p.Int(ref Seen, 0, int.MaxValue); }
    }
}
