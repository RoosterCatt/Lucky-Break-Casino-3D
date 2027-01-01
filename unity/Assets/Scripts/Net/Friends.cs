using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// Playing together. Off (Me == null) in single player: then every call here ends at once and nothing touches the network.
    /// The host runs NetHost and is a player like the others; a friend has only the NetClient.
    /// </summary>
    public static partial class Friends
    {
        public static string Version = "3D-12";
        public static NetHost Host { get; private set; } public static NetClient Me { get; private set; }
        public static bool On => Me != null; public static bool Hosting => Host != null; /// <summary>The crowd comes from another computer.</summary>
        public static bool Remote => Me != null && Host == null;
        /// <summary>Why the last game together ended, for the menu.</summary>
        public static string Why = "", LastWhy = "";
        private static bool _entered; private static float _slow, _fast; private static Station _at; private static string _place; private static int _seat = -1; private static float _asked; private static bool _said;
        private static readonly Dictionary<string, Shared> _tables = new Dictionary<string, Shared>(); private static readonly List<Shared> _list = new List<Shared>(); public static IReadOnlyList<Shared> Tables => _list;

        public static readonly Color[] Colours = { Pal.Hex("#4FA3FF"), Pal.Hex("#FF6B5E"), Pal.Hex("#5FD97A"), Pal.Hex("#FFC53D"), Pal.Hex("#C58BFF"), Pal.Hex("#4FE0D8"), Pal.Hex("#FF8FC7"), Pal.Hex("#F2F2F2") };
        public static Color ColourOf(int player) => Colours[(player + Colours.Length - 1) % Colours.Length];
        public static string NameOf(int player) { if (Me != null) for (int i = 0; i < Me.Players.Count; i++) if (Me.Players[i].Id == player) return Me.Players[i].Name; return "Somebody"; }

        // ---- begin and end

        private static bool _warm; /// <summary>Gets the library ready beside the game, once: otherwise the first rounds stop the picture. Called as soon as somebody looks at the page.</summary>
        public static void Prepare() { if (_warm) return; _warm = true; System.Threading.Tasks.Task.Run(() => { try { Warm.Play(); } catch (Exception e) { Debug.LogWarning("Preparing the shared tables: " + e.Message); } }); }

        private static JoinInfo Card(string name, int look) => new JoinInfo { Name = name, GameVersion = Version, Look = new[] { (byte)look, (byte)(name.Length * 37 + (name.Length > 0 ? name[0] : 0)) }, Balance = Session.Balance };
        /// <summary>Opens the house. address = null listens to everybody (Windows asks about the firewall); null result = it worked.</summary>
        public static string Open(string name, int look, string password, int port, IPAddress address = null)
        {
            Stop(); Prepare(); var host = new NetHost(new HostOptions { GameVersion = Version, Password = password ?? "" }, Session.Rng);
            try { host.Listen(port, address); } catch (SocketException e) { host.Dispose(); return e.SocketErrorCode == SocketError.AddressAlreadyInUse || e.SocketErrorCode == SocketError.AccessDenied ? "Port " + port + " is taken by another program. Try another number" : "The port did not open: " + e.Message; }
            catch (ArgumentOutOfRangeException) { host.Dispose(); return "The port is a number from 1 to 65535"; }
            Host = host; host.RoomOf = Voice.RoomOf; foreach (var s in GameRoot.Stations) if (s is ISharedGame g) host.AddTable(Limited(g.NetMake(s.Plot.id), s)); host.TableFailed += (t, e) => Debug.LogError("Shared table " + t + ": " + e);
            Listen(host.LocalClient(Card(name, look))); return null;
        }
        public static void Join(string address, int port, string password, string name, int look) { Stop(); Prepare(); var me = Card(name, look); me.Password = password ?? ""; Listen(new NetClient(address.Trim(), port, me)); }
        private static void Listen(NetClient me)
        {
            Me = me; Why = LastWhy = ""; _entered = _said = false; _at = null; _place = null; _seat = -1; _slow = _fast = 0; Actors.Begin(); FriendsUi.Begin(); Voice.Begin(me);
            me.Settled += s => { if (_tables.TryGetValue(s.Table, out var t)) t.Booked(s); else Session.Round(s.Staked, s.Returned); };
            me.TableChanged += s => { foreach (var t in _list) if (t.Index == s.Index) t.Told(s); }; me.SeatsChanged += i => { if (_tables.TryGetValue(i.Id, out var t)) t.Index = i.Index; _slow = 0; }; me.Denied += t => { Hud.Toast(t, Pal.Lose); if (_seat >= 0 && _at?.Net != null && _at.Net.MySeat == null) _asked = 99; }; me.Chatted += FriendsUi.Hear; me.FigureGone += Actors.Gone; me.PlayersChanged += FriendsUi.People; me.StateChanged += Changed; me.PlacesChanged += Places;
        }
        private static void Changed(ClientState s)
        {
            if (s != ClientState.In) return; if (_entered) { Hud.Toast("Back in the game", Pal.Win); foreach (var t in _list) t.Again(); if (_place != null) Me.Claim(_place); return; }
            _entered = true; if (Host == null) Mayhem.Local = Me.Id; foreach (var x in GameRoot.Stations) if (x is ISharedGame g) { var t = new Shared(x, g) { Index = -1 }; x.Net = t; _tables[x.Plot.id] = t; _list.Add(t); } double from = Clock(); Shared.Prepare(); TeamPot.Begin(Me, Host); Watched.Begin(Me, Host); Gifts.Begin(Me, Host); GameRoot.Go("GuestMode"); Own(from, "walking in");
        }
        /// <summary>Ends the game together. Bets that can still be taken back come back first.</summary>
        public static void Stop()
        {
            if (Me == null) return; var me = Me; var host = Host; if (_at != null && _seat >= 0) me.GetUp(_at.Plot.id);
            if (me.State == ClientState.In) for (int i = 0; i < 40 && (i < 3 || me.OnTables > 0 || !TeamPot.Last()); i++) { double now = Time.realtimeSinceStartupAsDouble; host?.Pump(now); me.Pump(now); if (host == null || !TeamPot.Last()) System.Threading.Thread.Sleep(10); }
            foreach (var t in _list) t.Flush(); Voice.End(); me.Leave(); foreach (var t in _list) { t.Flush(); t.Close(); } Watched.End(); Gifts.End(); TeamPot.End(); _list.Clear(); _tables.Clear(); Me = null; host?.Dispose(); Host = null; Mayhem.Local = 1; Actors.End(); _at = null; _seat = -1; _place = null;
        }

        // ---- every frame

        /// <summary>Milliseconds and garbage by part (crowd, host, me, tables, seats), for tests.</summary>
        public static readonly double[] PartMs = new double[5], PartWorst = new double[5]; public static readonly long[] PartMem = new long[5]; private static double _pt; private static long _pm;
        private static void Part(int i) { if (!GameRoot.Testing) return; double t = _watch.Elapsed.TotalMilliseconds; long m = GC.GetTotalMemory(false); if (i >= 0) { PartMs[i] += t - _pt; PartWorst[i] = Math.Max(PartWorst[i], t - _pt); PartMem[i] += Math.Max(0, m - _pm); } _pt = t; _pm = m; }
        /// <summary>Totals for tests. Own = the game's own work that a message sets off (a round starts, a round is saved): it is there in single player too and is counted apart.</summary>
        public static double Clock() => GameRoot.Testing ? _watch.Elapsed.TotalMilliseconds : 0; private static double _own, _cpu; private static int _gc; public static Func<double> Cpu; public static readonly Dictionary<string, (int n, double sum, double worst)> OwnBy = new Dictionary<string, (int, double, double)>(); public static readonly List<string> Spikes = new List<string>();
        public static void Own(double from, string what) { if (!GameRoot.Testing) return; double ms = Clock() - from; _own += ms; OwnBy.TryGetValue(what, out var o); OwnBy[what] = (o.n + 1, o.sum + ms, Math.Max(o.worst, ms)); }
        private static string _steps = ""; public static void Step(double from, string what) { if (GameRoot.Testing && Clock() - from > 1) _steps += " " + what + " " + (Clock() - from).ToString("0.0"); }
        private static void Spike(double ms, string what) { if (GameRoot.Testing && ms > 2 && Spikes.Count < 40) Spikes.Add($"{what} {ms:0.0} ms (processor {(Cpu == null ? 0 : Cpu() - _cpu):0.0}, collections {GC.CollectionCount(0) - _gc}, at {Time.realtimeSinceStartup:0.0} s){_steps}"); }
        public static double Cost, CostWorst, CostNet; public static int Frames; private static readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        public static void Tick(float dt)
        {
            if (Me == null) return; if (_entered && !(GameRoot.Mode is GuestMode)) { Stop(); return; } _watch.Restart(); Part(-1); _own = 0; _steps = ""; if (GameRoot.Testing) { _cpu = Cpu?.Invoke() ?? 0; _gc = GC.CollectionCount(0); }
            double now = Time.realtimeSinceStartupAsDouble; if (Host != null) { if (_entered && (_fast -= dt) < 0) { _fast = .1f; double c = Clock(); Crowd.Publish(Host); Crowd.PublishOther(); Step(c, "crowd"); } Part(0); double h = Clock(); Host.Pump(now); Step(h, "host"); Part(1); }
            var g = GameRoot.Mode as GuestMode; if (_entered && g != null) { Myself(g, dt); double v = Clock(); Voice.Tick(dt); Step(v, "voice"); } double m = Clock(); Me.Pump(now); Step(m, "me"); if (Me == null) return; Part(2); CostNet += _watch.Elapsed.TotalMilliseconds;
            if (Me.State == ClientState.Ended) { LastWhy = Why = Me.Message == "" ? "The game together is over" : Me.Message; bool inside = _entered; Stop(); if (inside) GameRoot.Go("MenuMode"); return; }
            if (_entered) { decimal owed = 0; foreach (var t in _list) { t.Tick(dt); owed += t.Waiting; } Gifts.Tick(dt); TeamPot.Tick(dt); decimal d = Session.ToBet + owed - Me.Balance; if (d != 0) Me.ReportMoney(d); TeamPot.After(); GuestMob.FarTick(dt); Watched.Tick(dt); Part(3); if ((_slow -= dt) < 0) { _slow = .25f; double w = Clock(); Seats(); Step(w, "seats"); } Part(4); }
            _watch.Stop(); double ms = _watch.Elapsed.TotalMilliseconds - _own; Spike(ms, "net"); Cost += ms; CostWorst = Math.Max(CostWorst, ms); Frames++; if (_entered) { double was = Actors.Cost; Actors.Tick(dt); Spike(Actors.Cost - was, "people"); }
        }

        public static void ResetCost() { Cost = CostWorst = CostNet = 0; Frames = 0; OwnBy.Clear(); Spikes.Clear(); Array.Clear(PartMs, 0, 5); Array.Clear(PartWorst, 0, 5); Array.Clear(PartMem, 0, 5); FriendsUi.Cost = 0; Actors.Cost = 0; }

        // ---- where I am

        /// <summary>How my own body moves, 0 = normal, up to 15 (jump, climb, crouch ...). Whoever builds those sets it; others see it as Actor.Moving.</summary>
        public static int Moving;
        private static void Myself(GuestMode g, float dt)
        {
            if (g.At != _at)
            {
                if (_at != null) { if (_seat >= 0) Me.GetUp(_at.Plot.id); if (_place != null) Me.Claim(_place, false); } _at = g.At; _seat = -1; _place = null; _asked = 0;
                if (_at != null) { if (_at.Net != null) { _seat = FreeSeat(_at); if (_seat >= 0 && _seat < _at.Places.Count) _at.PlayerSeat = _seat; Me.Watch(_at.Plot.id); Me.Sit(_at.Plot.id, Math.Max(0, _seat)); } else { _place = _at.Plot.id; Me.Claim(_place); } }
            }
            if (_seat >= 0 && Me.State == ClientState.In) { if (_at.Net.MySeat != null) _asked = 0; else if ((_asked += dt) > 4) { Hud.Toast("Somebody was quicker", Pal.Lose); g.StandUp(); return; } }
            var s = new Stance { Pose = (byte)Pose.Stand, State = Actors.Mine() }; if (_at != null) { var (p, yaw, h) = Chair(_at, _seat); s.X = p.x; s.Z = p.z; s.Yaw = yaw; if (h > .1f) s.Pose = (byte)Pose.Sit; s.State = Actors.Height(s.State, h); } else { s.X = g.Feet.x; s.Y = g.Feet.y; s.Z = g.Feet.z; s.Yaw = g.Body; s.Pose |= (byte)(Moving << 4); } s.Looks = g.Looks; s.Head = g.Head.x; s.Nod = g.Head.y; s.State = Signs.Into(s.State);
            Me.Move(s);
        }
        /// <summary>Place of a seat in the room. More players than chairs stand beside the first one.</summary>
        public static (Vector3 at, float yaw, float height) Chair(Station s, int seat)
        {
            if (seat < 0) seat = s.PlayerSeat; if (seat < s.Places.Count && s.Places[seat] != null) return (s.Places[seat].position, s.Places[seat].eulerAngles.y, s.SeatHeight);
            int k = s.Places.Count == 0 ? seat : seat - s.Places.Count + 1; var at = s.Root.TransformPoint(s.StandAt + new Vector3((k % 2 == 0 ? -1 : 1) * ((k + 1) / 2) * .75f, 0, 0)); return (at, s.Root.eulerAngles.y, 0);
        }
        /// <summary>My eyes sit where my chair is, not always in the middle.</summary>
        public static Vector3 SeatShift(Station s)
        {
            if (Me == null || s != _at || _seat < 0 || _seat == s.PlayerSeat || _seat >= s.Places.Count || s.Places[_seat] == null || s.PlayerSeat >= s.Places.Count) return Vector3.zero;
            var d = s.Root.InverseTransformPoint(s.Places[_seat].position) - s.Root.InverseTransformPoint(s.Places[s.PlayerSeat].position); return new Vector3(Mathf.Clamp(d.x, -1.1f, 1.1f) * .7f, 0, Mathf.Clamp(d.z, -.1f, .35f) * .7f);
        }
        /// <summary>The game has one chair and I see through it although a friend sits there: that friend is not drawn.</summary>
        public static bool Blocks(Vector3 p) { if (_at == null || _seat < _at.Places.Count || _at.PlayerSeat >= _at.Places.Count || _at.Places[_at.PlayerSeat] == null) return false; var d = _at.Places[_at.PlayerSeat].position - p; d.y = 0; return d.sqrMagnitude < .5f; }
        private static int FreeSeat(Station s) { var t = Me.Table(s.Plot.id); if (t == null) return 0; if (s.PlayerSeat < t.Seats.Count && t.Seats[s.PlayerSeat] == 0) return s.PlayerSeat; int best = -1; for (int i = 0; i < t.Seats.Count; i++) if (t.Seats[i] == 0 && (best < 0 || Mathf.Abs(i - s.PlayerSeat) < Mathf.Abs(best - s.PlayerSeat))) best = i; return best; }
        public static int MySeat => _seat; /// <summary>A friend sits on this chair.</summary>
        public static bool Has(Station s, int seat) { var t = Me != null && s.Net != null ? Me.Table(s.Plot.id) : null; return t != null && seat < t.Seats.Count && t.Seats[seat] != 0 && t.Seats[seat] != Me.Id; }

        /// <summary>Asked by the walking part before sitting down.</summary>
        public static bool MaySit(Station s)
        {
            if (Me == null) return true; if (Me.State != ClientState.In) { Hud.Toast("Wait for the connection", Pal.Lose); return false; }
            if (s.Net != null) { if (FreeSeat(s) >= 0) return true; Hud.Toast("This table is full", Pal.Lose); return false; } if (Owner(s) == 0) return true; Hud.Toast(NameOf(Owner(s)) + " plays here", Pal.Lose); return false;
        }
        /// <summary>A friend plays at this table for one.</summary>
        public static bool Owned(Station s) => Me != null && Owner(s) != 0;
        private static int Owner(Station s) => Me.Places.TryGetValue(s.Plot.id, out int p) && p != Me.Id ? p : 0;
        /// <summary>Second line on the sign of a game: who plays there. null = nobody.</summary>
        public static string Note(Station s)
        {
            if (Me == null) return null; if (s.Net == null) return Owner(s) == 0 ? null : NameOf(Owner(s)) + " plays here"; var t = Me.Table(s.Plot.id); if (t == null) return null; string who = null; foreach (int p in t.Seats) if (p != 0 && p != Me.Id) who = who == null ? "With " + NameOf(p) : who + ", " + NameOf(p); return who;
        }
        private static void Places() { if (_place != null && _at != null && Me.Places.TryGetValue(_place, out int p) && p != Me.Id && GameRoot.Mode is GuestMode g && _at.CanLeave) { Hud.Toast(NameOf(p) + " was quicker", Pal.Lose); g.StandUp(); } }
        /// <summary>Players sit here: guests of the crowd make room and their own show stops.</summary>
        public static bool InUse(Station s) => Me != null && (s.Net != null ? s.Net.Anybody : Owner(s) != 0);
        private static readonly List<(Station s, int seat)> _taken = new List<(Station, int)>();
        /// <summary>Which chair somebody took at a table for one: my own is known, a friend is seen sitting on it.</summary>
        private static int SeatOf(Station s, int player)
        {
            var f = player == Me.Id ? null : Me.FigureOf(player); if (f == null) return s.PlayerSeat; int best = s.PlayerSeat; float near = .5f; for (int i = 0; i < s.Places.Count; i++) if (s.Places[i] != null) { var c = s.Places[i].position; float d = (c.x - f.At.X) * (c.x - f.At.X) + (c.z - f.At.Z) * (c.z - f.At.Z); if (d < near) { near = d; best = i; } } return best;
        }
        private static void Seats()
        {
            _taken.Clear(); foreach (var t in _list) { var i = Me.Table(t.Id); bool any = false; if (i != null) for (int k = 0; k < i.Seats.Count; k++) if (i.Seats[k] != 0) { any = true; _taken.Add((t.Station, k)); } t.Anybody = any; }
            foreach (var p in Me.Places) foreach (var s in GameRoot.Stations) if (s.Plot.id == p.Key) { _taken.Add((s, SeatOf(s, p.Value))); break; }
            if (Host != null) { Crowd.Reserve(_taken); Crowd.ReserveOther(); }
        }

        // ---- addresses of this computer, nothing is asked outside

        public static List<(string kind, string address)> Addresses()
        {
            var l = new List<(string, string)>(); try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; foreach (var a in n.GetIPProperties().UnicastAddresses) { if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue; var b = a.Address.GetAddressBytes(); if (b[0] == 127 || b[0] == 169 && b[1] == 254) continue; l.Add((b[0] == 25 ? "Hamachi" : b[0] == 192 && b[1] == 168 || b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] < 32 ? "Same house" : "Other", a.Address.ToString())); } }
            }
            catch (Exception e) { Debug.LogWarning("Addresses: " + e.Message); }
            return l.OrderBy(a => a.Item1 == "Hamachi" ? 0 : a.Item1 == "Same house" ? 1 : 2).ToList();
        }
    }
}
