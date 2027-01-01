using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// Several copies of the game play together over 127.0.0.1, without a window. Started by tools\quick.ps1 -Net "host,play,120;join,play,100".
    /// role,plan,seconds: play = robots walk, sit, bet, talk, leave, lose the connection. cuts = like play, the cable is pulled again and again. pics = both at the same places, pictures at the same
    /// moment of the host's clock. load = like play, with six more light players from this copy, who also bet, fill a table and the house. menu = pictures
    /// of the menu page. solo = the same rounds without friends, to compare the speed.
    /// </summary>
    public static partial class NetTest
    {
        private static System.Random R; private static string _role; private static int _bad; private static readonly List<string> _notes = new List<string>();
        private static void Bad(string s) { _bad++; Debug.LogError("FAILED NET " + _role + ": " + s); }
        private static void Note(string s) => Debug.Log("SOAK NET " + _role + ": " + s);
        private static double Now => Time.realtimeSinceStartupAsDouble;

        // time this thread really worked: other programs on the computer do not count
        [DllImport("kernel32.dll")] private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles); [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentThread(); private static double _perMs;
        private static double Cycles() { ulong c = (ulong)System.Diagnostics.Stopwatch.GetTimestamp(); if (Keys.Windows) QueryThreadCycleTime(GetCurrentThread(), out c); return c; }
        private static void Calibrate() { for (int k = 0; k < 5; k++) { var w = System.Diagnostics.Stopwatch.StartNew(); double c = Cycles(); while (w.Elapsed.TotalMilliseconds < 10) { } _perMs = Math.Max(_perMs, (Cycles() - c) / w.Elapsed.TotalMilliseconds); } Friends.Cpu = () => Cycles() / _perMs; }

        // every booking of this copy: at a shared table (the host's number) or alone (the game's own)
        private static decimal _start, _shared, _alone, _told; private static int _nShared, _nAlone, _nTold; private static readonly List<string> _book = new List<string>();
        private static void Ledger()
        {
            _start = Session.Balance; Friends.Me.Settled += x => { _told += x.Net; _nTold++; _book.Add($"{Now:0.0} s settled by the host, number {x.Number}: {x.Table} round {x.Round} {x.Staked} -> {x.Returned}"); };
            if (Friends.Host != null) Friends.Host.Booked += (who, x) => _book.Add($"{Now:0.0} s the host books for player {who}, number {x.Number}: {x.Table} round {x.Round} {x.Staked} -> {x.Returned}");
            Friends.Me.StateChanged += x => _book.Add($"{Now:0.0} s connection {x}, host reckons {Friends.Me?.Balance}, wallet {Session.Balance}, on tables {Friends.Me?.OnTables}, my bets: " + string.Join(", ", (Friends.Tables.FirstOrDefault(t => t.Station.Seated)?.MySeat?.Bets ?? new List<BetState>()).Select(b => b.A + "/" + b.B + " " + b.Amount + "+" + b.Extra)));
            Session.RoundDone += (a, b, c) => { var at = (GameRoot.Mode as GuestMode)?.At; bool alone = at != null && at.Net == null; if (alone) { _alone += b - a; _nAlone++; } else { _shared += b - a; _nShared++; } _book.Add($"{Now:0.0} s wallet, {(alone ? "alone " : "shared ")}{at?.Plot.id ?? "standing"} {a} -> {b}, wallet {Session.Balance}"); };
        }
        private static void Audit()
        {
            foreach (string b in _book) Debug.Log("BOOKED " + b); if (_told != _shared || _nTold != _nShared) Bad($"the host settled {_nTold} rounds for {_told}, here {_nShared} were booked for {_shared}");
            MobTest.NetReport(); _bad += MobTest.Bad; if (_start + _shared + _alone + Purse.Total != Session.Balance) Bad($"start {_start} + together {_shared} + alone {_alone} is not {Session.Balance}"); else Note($"start {_start}, {_nShared} rounds together {_shared}, {_nAlone} rounds alone {_alone}, wallet {Session.Balance}: adds up");
        }

        public static IEnumerator Run()
        {
            var v = GameRoot.Arg("-nettest").Split(','); _role = v[0]; string plan = v.Length > 1 ? v[1] : "play"; if (plan == "mob") { plan = "play"; MobTest.NetStart(); } float seconds = v.Length > 2 ? float.Parse(v[2]) : 60; int port = int.Parse(GameRoot.Arg("-netport") ?? "27399"); bool host = _role == "host"; Calibrate(); R = new System.Random(host ? 11 : _role.Length * 7 + _role[_role.Length - 1]);
            Application.targetFrameRate = 30; Ui.Robot = true; int w = int.Parse(GameRoot.Arg("-w") ?? "1280"), h = int.Parse(GameRoot.Arg("-h") ?? "540"); GameRoot.ShotTarget = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Stage.Cam.targetTexture = GameRoot.ShotTarget; yield return null; yield return null; Session.Choose(host ? 1 : 2); if (Session.Balance < 5000) Session.Wallet.ApplyRound(0, 5000);
            if (plan == "menu") { foreach (string p in new[] { "", "friends", "host", "join" }) { GameRoot.Go("MenuMode"); GameRoot.Mode.Demo(p); for (int i = 0; i < 40; i++) yield return null; yield return Picture("menu_" + (p == "" ? "start" : p)); } End(); yield break; }
            if (plan == "bjgs") { yield return BjApart(host, (int)seconds, port); End(); yield break; }
            if (plan.StartsWith("bjg")) { _bjTable = plan == "bjgb" ? 1 : plan == "bjgc" ? 2 : 0; yield return BjGuests(host, plan == "bjg2" ? 2 : 1, (int)seconds, port); End(); yield break; }
            if (plan == "pokers") { yield return PokerApart(host, (int)seconds, port); End(); yield break; } if (plan == "poker" || plan == "poker2") { yield return Poker(host, plan == "poker2" ? 2 : 1, (int)seconds, port); End(); yield break; }
            if (plan == "race") { yield return RaceAll(host, (int)seconds, port); End(); yield break; }
            if (plan == "bj" || plan == "bj2" || plan == "bjb" || plan == "bjc") { _bjTable = plan == "bjb" ? 1 : plan == "bjc" ? 2 : 0; yield return Bj(host, plan == "bj2" ? 2 : 1, (int)seconds, port); End(); yield break; }
            if (plan == "far" || plan.StartsWith("far:")) { yield return Far(plan.Length > 4 ? plan.Substring(4) : "", host, seconds, port); End(); yield break; } if (plan == "head") { yield return HeadPart(host, port); End(); yield break; } if (plan == "words") { yield return WordsAll(host, port); End(); yield break; } if (plan == "voice") { yield return VoiceAll(host, port); End(); yield break; } if (plan == "heads") { yield return HeadRow(); End(); yield break; } if (plan == "signalq") { yield return Quiet(host, port); End(); yield break; } if (plan == "signs") { yield return SignRow(); End(); yield break; } if (plan == "signal") { yield return SignalPart(host, port); End(); yield break; } if (plan.StartsWith("gaps:")) { yield return Gaps(plan.Substring(5), host, port); End(); yield break; } if (plan == "solo") { yield return Solo(); End(); yield break; }
            var addresses = Friends.Addresses(); Note(addresses.Count + " own addresses found, kinds: " + string.Join(", ", addresses.Select(a => a.kind).Distinct()));
            if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); End(); yield break; } var second = new NetHost(); try { second.Listen(port, IPAddress.Loopback); Bad("a taken port opened twice"); } catch (System.Net.Sockets.SocketException e) { Note("taken port says " + e.SocketErrorCode); } second.Dispose(); }
            else
            {
                Friends.Join("127.0.0.1", port, "wrong", "Vance", 0); yield return Ended(8); if (Friends.LastWhy != "Wrong password") Bad("wrong password says: " + Friends.LastWhy); else Note("wrong password: ok");
                Friends.Join("127.0.0.1", port + 1500, "x", "Vance", 0); yield return Ended(20); if (!Friends.LastWhy.StartsWith("Nobody")) Bad("empty address says: " + Friends.LastWhy); else Note("nobody there: ok");
                Friends.Join("no.such.name.invalid", port, "x", "Vance", 0); yield return Ended(20); Note("bad name says: " + Friends.LastWhy); string mine = Friends.Version; Friends.Version = "3D-0"; Friends.Join("127.0.0.1", port, "secret", "Vance", 0); yield return Ended(20); Friends.Version = mine; if (Friends.LastWhy != "The host plays version " + mine) Bad("wrong version says: " + Friends.LastWhy); else Note("wrong version: ok, " + Friends.LastWhy); Friends.Why = ""; Friends.Join("127.0.0.1", port, "secret", _role == "join" ? "Vance" : "Coco", _role == "join" ? 2 : 7);
            }
            double limit = Now + 25; while (Friends.On && !(GameRoot.Mode is GuestMode) && Now < limit) yield return null; if (!Friends.On || !(GameRoot.Mode is GuestMode)) { Bad("not in the game: " + Friends.LastWhy); End(); yield break; } Note("in the game, number " + Friends.Me.Id);

            Ledger();
            if (host) Friends.Me.Chatted += (who, t) => { if (!t.StartsWith("balance ")) return; decimal says = decimal.Parse(t.Substring(8), System.Globalization.CultureInfo.InvariantCulture), have = Friends.Host.AccountOf(who).Balance; if (says != have) Bad($"player {who} says {says}, the host reckons {have}"); else Note($"player {who}: {says} on both sides, adds up"); };
             
            if (plan == "pics") yield return Pictures(seconds); else yield return Play(seconds, plan == "load" && !host, port, plan == "cuts");
            double late = Now + 60; while (host && Friends.On && Friends.Me.Players.Count > 1 && Now < late) yield return null; var g = (GuestMode)GameRoot.Mode; double up = Now + 240; while (g.At != null && Friends.On && Now < up) { if (g.At.CanLeave) g.StandUp(); else { if (Press("Ready") || Press("No insurance") || Press("Stand") || Press("Fold") || Press("Check")) yield return Click(); /* an open hand has to end first */ for (int i = 0; i < 10; i++) yield return null; } } if (g.At != null && Friends.On) Bad("could not get up from " + g.At.Plot.id + " in 240 s, on tables " + Friends.Me.OnTables); for (int i = 0; i < 60 && Friends.On; i++) yield return null; double open = Now + 40; while (Friends.On && Friends.Me.OnTables > 0 && Now < open) yield return null; if (Friends.On && Friends.Me.OnTables > 0) Bad("money still on a table after 40 s: " + Friends.Me.OnTables); for (int i = 0; i < 30 && Friends.On; i++) yield return null;
            if (!Friends.On) Bad("thrown out: " + Friends.LastWhy); else
            {
                if (Friends.Me.Balance != Session.Balance) Bad($"net side {Friends.Me.Balance}, wallet {Session.Balance}"); Audit();
                Friends.Me.Chat("balance " + Session.Balance.ToString(System.Globalization.CultureInfo.InvariantCulture)); int f = Math.Max(1, Friends.Frames); Note($"cost: {Friends.Cost / f:0.000} ms a frame (library and crowd {Friends.CostNet / f:0.000}), worst {Friends.CostWorst:0.00} ms, interface {FriendsUi.Cost / f:0.000} ms, moving {Actors.All.Count} people {Actors.Cost / f:0.000} ms; parts crowd/host/me/tables/seats: average {string.Join(" ", Friends.PartMs.Select(x => (x / f).ToString("0.000")))}, worst {string.Join(" ", Friends.PartWorst.Select(x => x.ToString("0.00")))}, bytes a frame {string.Join(" ", Friends.PartMem.Select(x => x / f))}; {f} frames, {Friends.Me.Players.Count} players, {Friends.Me.Figures.Count} figures, {Actors.All.Count} drawn, delay {Friends.Me.Delay * 1000:0} ms"); foreach (var o in Friends.OwnBy) Note($"the game's own work, {o.Key}: {o.Value.n} times, {o.Value.sum / o.Value.n:0.0} ms, worst {o.Value.worst:0.0} ms"); foreach (string x in Friends.Spikes) Note("spike: " + x); for (int i = 0; i < 60; i++) yield return null;
            }
            Friends.Stop(); End();
        }
        private static void End() { if (_bad > 0) { Debug.LogError("SOAK NET " + _role + " " + _bad + " FAILED"); Debug.Log("TESTRUN finished with " + _bad + " failures"); Application.Quit(2); } else GameRoot.Done(); }
        private static IEnumerator Ended(double most) { double t = Now + most; while (Friends.On && Now < t) yield return null; if (Friends.On) { Bad("no answer in time"); Friends.Stop(); } }

        // ---- robots

        private static bool Press(string label) { var ui = GameRoot.Ui; foreach (var b in ui.Seen) if (b.label.StartsWith(label)) { Ui.RobotMouse = b.at; return true; } return false; }
        private static IEnumerator Click() { yield return null; Ui.RobotClick = true; yield return null; Ui.RobotClick = false; yield return null; }
        private static readonly string[] Lines = { "Hello everybody", "That wheel owes me money", "One more, then we go", "Who took my seat?", "Red. Always red." };
        private static IEnumerator Play(float seconds, bool load, int port, bool often)
        {
            var more = new List<NetClient>(); if (load) for (int i = 0; i < 6; i++) more.Add(Extra(i, port));
            if (load) yield return Crowded(more, port);
            double end = Now + seconds, act = 0, cut = _role == "join" ? Now + seconds * .4 : 1e9; var g = (GuestMode)GameRoot.Mode; int sat = 0, cuts = 0, chats = 0; var shared = GameRoot.Stations.Where(s => s.Net != null).ToList(); var alone = GameRoot.Stations.Where(s => s.Net == null).ToList(); double stay = 0, warm = Now + 8; int frame = 0; var played = new Dictionary<string, int>();
            while (Now < end)
            {
                if (!Friends.On) { Bad("lost the game: " + Friends.LastWhy); yield break; } frame++; if (warm > 0 && Now > warm) { warm = 0; Friends.ResetCost(); }
                if (MobTest.Net(_role == "host")) yield return Picture("mob_" + _role + "_" + frame); for (int i = 0; i < more.Count; i++) { double a = Now * .3 + i; if (i < 4) Bet(more[i], shared[i % 2].Plot.id, i + 2, i); more[i].Move(new Stance { X = (float)Math.Cos(a) * (3 + i), Z = -14 + (float)Math.Sin(a) * 3, Yaw = (float)(-a * 57.3), Pose = 1 }); more[i].Pump(Now); if (more[i].State == ClientState.Ended && more[i].Message != "") { Bad("extra player: " + more[i].Message); more.RemoveAt(i--); } }
                if ((cuts == 0 || often) && Now > cut && g.At?.Net != null && g.At.Busy) { cuts++; cut = Now + 14; var line = typeof(NetClient).GetField("_link", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Friends.Me); line.GetType().GetMethod("Close", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(line, new object[] { "test" }); Note("cable pulled in the middle of a round at " + g.At.Plot.id); }
                if (g.At == null)
                {
                    if (Now > act) { act = Now + .6; Ui.RobotHeld.Clear(); Ui.RobotHeld.Add(KeyCode.W); g.Turn(R.Next(-80, 80)); if (R.Next(6) == 0) { FriendsUi.Gesture(R.Next(6)); } if (R.Next(8) == 0) { FriendsUi.Say(Lines[R.Next(Lines.Length)]); chats++; } }
                    if (Now > stay) { Ui.RobotHeld.Clear(); var s = R.Next(7) == 0 && alone.Count > 0 ? alone[R.Next(alone.Count)] : shared[(sat + (_role == "host" ? 0 : 0)) % shared.Count]; if (_role != "host") { var where = shared.FirstOrDefault(x => x.Net.Anybody); if (where != null && R.Next(3) > 0) s = where; } g.StandBefore(s); yield return null; g.SitAt(s, 0); if (g.At != null) { sat++; } stay = Now + 14 + R.Next(12); }
                }
                else if (Now > stay && g.At.CanLeave) { played[g.At.Plot.id] = g.At.Rounds; g.StandUp(); stay = Now + 3 + R.Next(4); }
                else if (frame % 5 == 0)
                {
                    var seen = GameRoot.Ui.Seen; Chips.Selected = new[] { 1m, 5, 25 }[R.Next(3)]; if (g.At.Net == null) { if (!g.At.Busy) g.At.AutoPlay(); }
                    else { var pick = seen.Where(b => b.label.StartsWith("spot ") || b.label == "Ready" || b.label == "Hand it in" || b.label == "Quick pick" || b.label == "Play" || b.label == "Undo" || b.label == "Clear" && R.Next(6) == 0 || b.label == "Repeat").ToList(); if (pick.Count > 0) { var ready = pick.Where(b => b.label == "Ready").ToList(); var c = ready.Count > 0 && R.Next(5) == 0 ? ready[0] : pick[R.Next(pick.Count)]; Ui.RobotMouse = c.at; yield return Click(); } else if (g.At.Plot.kind == "craps" || g.At.Plot.kind == "keno") { Ui.RobotMouse = new Vector2((float)(.2 + R.NextDouble() * .6) * GameRoot.Ui.W, (float)(.3 + R.NextDouble() * .4) * GameRoot.Ui.H); yield return Click(); } }
                }
                yield return null;
            }
            Ui.RobotHeld.Clear(); foreach (var m in more) m.Dispose(); foreach (var s in shared) if (s.Rounds > 0) played[s.Plot.id] = s.Rounds; Note($"sat down {sat} times, {chats} lines said, {cuts} times cut off; own rounds: " + string.Join(", ", played.Select(p => p.Key + " " + p.Value)));
        }

        // ---- eight players: extra ones without a picture, from the copy of the friend

        private static NetClient Extra(int i, int port) => new NetClient("127.0.0.1", port, new JoinInfo { Name = "Extra " + (i + 1), GameVersion = Friends.Version, Password = "secret", Balance = 1000, Look = new[] { (byte)(i + 1), (byte)i } });
        private static IEnumerator While(List<NetClient> more, double most, Func<bool> done) { double t = Now + most; while (Now < t && !done()) { foreach (var m in more) m.Pump(Now); yield return null; } }
        private static readonly Dictionary<NetClient, int> _bets = new Dictionary<NetClient, int>();
        private static void Bet(NetClient m, string table, int seat, int kind)
        {
            var t = m.StateOf(table); if (t == null) { if (!_bets.ContainsKey(m)) { _bets[m] = -1; m.Sit(table, seat); } return; } if (m.MySeat(t) == null || t.Phase > TablePhase.Betting) return; if (_bets.TryGetValue(m, out int n) && n == t.Round + 1) return; _bets[m] = t.Round + 1; if (t.Kind == TableKind.Roulette) { int at = m.Id * 4; m.Bet(table, 0, at, 5); m.Bet(table, 7 + m.Id % 2, 0, 25); } else m.Bet(table, kind % 3, 0, 10); m.ReadyUp(table);
        }
        /// <summary>The house is full, a table is full, and what the ninth and the one without a chair are told.</summary>
        private static IEnumerator Crowded(List<NetClient> more, int port)
        {
            yield return While(more, 15, () => more.All(m => m.State == ClientState.In)); if (more.Any(m => m.State != ClientState.In)) { Bad("not all eight came in"); yield break; } Note("eight players are in: " + Friends.Me.Players.Count);
            var ninth = Extra(9, port); var one = new List<NetClient>(more) { ninth }; yield return While(one, 15, () => ninth.State == ClientState.Ended); if (ninth.Message != "The house is full") Bad("the ninth is told: " + ninth.Message); else Note("the ninth is told: The house is full"); ninth.Dispose();
            var s = GameRoot.Stations.Where(x => x.Net != null).OrderBy(x => Friends.Me.Table(x.Plot.id).Seats.Count).First(); int seats = Friends.Me.Table(s.Plot.id).Seats.Count; if (seats > more.Count) { Note("no table small enough to fill: " + seats); yield break; } int Free() => Friends.Me.Table(s.Plot.id).Seats.Count(x => x == 0);
            for (int i = 0; i < seats; i++) { more[i].Watch(s.Plot.id); more[i].Sit(s.Plot.id, i); } yield return While(more, 5, () => Free() == 0); var g = (GuestMode)GameRoot.Mode; g.StandBefore(s); yield return While(more, .5, () => false); g.SitAt(s, 0); yield return null; if (Free() > 0) Bad(s.Plot.id + " did not fill: " + Free() + " free, host there?"); else if (g.At != null) Bad("sat down at a full table"); else Note(s.Plot.id + " is full with " + seats + ", no chair for me: ok"); yield return Picture("full_" + _role);
            string no = null; more[more.Count - 1].Denied += t => no = t; more[0].GetUp(s.Plot.id); more[0].Sit(s.Plot.id, 1); yield return While(more, 1, () => false); Note("somebody asks for a taken seat: " + (no ?? "no answer to this one")); for (int i = 0; i < seats; i++) more[i].GetUp(s.Plot.id); yield return While(more, 5, () => Free() == seats); if (Free() < seats) Note("free again: " + Free() + " of " + seats);
        }

        /// <summary>Single player: how long the same steps stop the picture there.</summary>
        private static IEnumerator Solo()
        {
            GameRoot.Go("GuestMode"); var w = new System.Diagnostics.Stopwatch(); for (int i = 0; i < 240; i++) yield return null; var g = (GuestMode)GameRoot.Mode; var frames = new List<double>();
            foreach (var s in GameRoot.Stations.Where(x => x is ISharedGame)) { g.StandBefore(s); yield return null; g.SitAt(s, 0); for (int i = 0; i < 20; i++) yield return null; string line = ""; for (int k = 0; k < 4 && g.At == s; k++) { for (int i = 0; i < 2000 && s.Busy; i++) { frames.Add(Time.unscaledDeltaTime * 1000); yield return null; } w.Restart(); s.AutoPlay(); line += " " + w.Elapsed.TotalMilliseconds.ToString("0.0"); yield return null; } for (int i = 0; i < 3000 && !s.CanLeave; i++) yield return null; g.StandUp(); yield return null; Note("start of a round, " + s.Plot.id + ":" + line + " ms"); }
            string save = "", book = ""; for (int i = 0; i < 6; i++) { w.Restart(); Session.Save(); save += " " + w.Elapsed.TotalMilliseconds.ToString("0.0"); yield return null; w.Restart(); Session.Round(1, 1); Hud.Result(1, 1, false); book += " " + w.Elapsed.TotalMilliseconds.ToString("0.0"); yield return null; } Note("saving:" + save + " ms, booking a round:" + book + " ms"); double people = 0; for (int i = 0; i < 60; i++) { w.Restart(); Crowd.Tick(0, g.Place); people += w.Elapsed.TotalMilliseconds; yield return null; } Note($"the crowd of single player: {people / 60:0.000} ms a frame"); frames.Sort(); if (frames.Count > 100) Note($"frames in rounds: {frames.Count}, middle {frames[frames.Count / 2]:0} ms, 99 of 100 under {frames[frames.Count * 99 / 100]:0} ms, longest {frames[frames.Count - 1]:0} ms");
        }

        // ---- pictures


        private static IEnumerator Pictures(float seconds)
        {
            var g = (GuestMode)GameRoot.Mode; bool host = _role == "host"; double wait = Now + 20; while (Friends.Me.Players.Count < 2 && Now < wait) yield return null; for (int i = 0; i < 30; i++) yield return null; double t0 = Math.Ceiling(Friends.Me.HostMs / 5000) * 5000 + 5000; IEnumerator At(double s) { while (Friends.Me.HostMs < t0 + s * 1000) yield return null; }
            var foyer = World.Spawn.Pos; g.PutAt(foyer + new Vector3(host ? -.9f : .9f, 0, host ? 3 : 5.2f), host ? 15 : 200); yield return At(1); if (!host) FriendsUi.Gesture(0); FriendsUi.Say(host ? "There you are!" : "Nice place you have here"); yield return At(2); yield return Picture("walk_" + _role);
            double at = 5; foreach (var s in GameRoot.Stations.Where(x => x.Plot.id == "pazaak-x1" || x.Plot.id == "scoundrel-x1")) { g.PutAt(s.Root.TransformPoint(new Vector3(host ? -.9f : .9f, 0, -1.9f)), s.Root.eulerAngles.y + (host ? 22 : -22)); yield return At(at + 8); yield return Picture(s.Plot.id + "_" + _role); at += 9; }
            foreach (var s in GameRoot.Stations.Where(x => x.Net != null))
            {
                if (host) yield return At(at); else yield return At(at + 1); g.StandBefore(s); yield return null; g.SitAt(s, 0); yield return At(at + 2.5); for (int i = 0; i < 6; i++) { if (s is Games.Keno) { if (!Press("Quick pick") || i > 0) Press("Hand it in"); } else if (s is Games.Bingo) Press("Play"); else { Chips.Selected = i % 2 == 0 ? 25 : 5; var spots = GameRoot.Ui.Seen.Where(b => b.label.StartsWith("spot ")).ToList(); if (spots.Count > 0) Ui.RobotMouse = spots[R.Next(spots.Count)].at; else Ui.RobotMouse = new Vector2((.3f + .1f * i) * GameRoot.Ui.W, .55f * GameRoot.Ui.H); } yield return Click(); }
                yield return At(at + 5); yield return Picture(s.Plot.id + "_1bets_" + _role); Friends.Me.ReadyUp(s.Plot.id); yield return At(at + 7.5); yield return Picture(s.Plot.id + "_2runs_" + _role); double r = Now + 25; while (Now < r && !(s.Net.State?.Phase == TablePhase.Result && !s.Busy)) yield return null; yield return Picture(s.Plot.id + "_3result_" + _role); while (Now < r && !s.CanLeave) yield return null; g.StandUp(); at += 34;
            }

            // everybody at once: six more walk in, stand in a half circle and bet at one table
            var more = new List<NetClient>(); if (!host) for (int i = 0; i < 6; i++) more.Add(Extra(i, GameRoot.Arg("-netport") is string q ? int.Parse(q) : 27399)); g.PutAt(foyer + new Vector3(host ? 0 : 1.1f, 0, host ? 1 : 2.2f), 0);
            for (int i = 0; i < 6; i++) { float x = (i - 2.5f) * .95f; foreach (var m in more) if (more.IndexOf(m) == i) m.Move(new Stance { X = foyer.x + x, Z = foyer.z + 5.2f - Mathf.Abs(x) * .4f, Yaw = 180, Pose = 1, State = Actors.Height(15 << 6, .6f) }); }
            yield return While(more, 25, () => Friends.Me.Players.Count == 8 && Friends.Me.Figures.Count >= 7); yield return While(more, 6, () => false); foreach (var m in more) m.Chat("Good evening"); FriendsUi.Gesture(0); yield return While(more, 1, () => false); yield return Picture("eight_" + _role);
            yield return Key(more, Lbc.Keys.Of(Act.Wave).Now[0]); yield return Picture("ui_hands_" + _role); yield return Key(more, Lbc.Keys.Of(Act.Wave).Now[0]); yield return Key(more, Lbc.Keys.Of(Act.Chat).Now[0]); FriendsUi.RobotText = "Shall we try the roulette?"; yield return While(more, .3, () => false); yield return Picture("ui_talk_" + _role); yield return Key(more, Lbc.Keys.Of(Act.Chat).Now[0]); g.Demo("pause"); yield return While(more, .5, () => false); yield return Picture("ui_people_" + _role); g.Demo("");
            var table = GameRoot.Stations.FirstOrDefault(x => x is Games.Roulette && x.Net != null); if (table != null)
            {
                if (!host) yield return While(more, 2, () => false); g.StandBefore(table); yield return null; g.SitAt(table, 0); yield return While(more, 3, () => false); double r = Now + 4; while (Now < r) { for (int i = 0; i < more.Count; i++) Bet(more[i], table.Plot.id, FreeFor(table, i), i); yield return While(more, .05, () => false); } yield return Picture("eight_table_" + _role); Friends.Me.ReadyUp(table.Plot.id); double e = Now + 30; while (Now < e && !(g.At == null || g.At.CanLeave && table.Net.State?.Phase <= TablePhase.Waiting && Now > e - 24)) { foreach (var m in more) m.Pump(Now); yield return null; } g.StandUp();
            }
            yield return While(more, 2, () => false); foreach (var m in more) m.Dispose();
        }
        private static int FreeFor(Station s, int i) { var t = Friends.Me.Table(s.Plot.id).Seats; for (int k = 0; k < t.Count; k++) if (t[k] == 0 && i-- == 0) return k; return 0; }
        private static IEnumerator Key(List<NetClient> more, KeyCode k) { yield return While(more, .2, () => false); Ui.RobotKey = k; yield return null; Ui.RobotKey = KeyCode.None; yield return While(more, .2, () => false); }
        private static IEnumerator Picture(string name)
        {
            yield return new WaitForEndOfFrame(); Canvas.ForceUpdateCanvases(); foreach (var c in Camera.allCameras.Where(c => c != Stage.UiCam && c != Stage.Cam).OrderBy(c => c.depth)) c.Render(); UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Stage.Cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = GameRoot.ShotTarget }); string dir = GameRoot.Arg("-out"); Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, name + ".png"), GameRoot.Grab(GameRoot.ShotTarget.width, GameRoot.ShotTarget.height)); Debug.Log("SHOT " + name + (Friends.On ? " at " + (Friends.Me.HostMs / 1000).ToString("0.0") : ""));
        }
    }
}
