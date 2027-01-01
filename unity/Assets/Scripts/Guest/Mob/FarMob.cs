using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Casino.Mob;
using Casino.Net;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>
    /// The mob, the story and everything around them for friends. The host's GuestGame is the only one; a friend has a mirror of it to read from, and what
    /// the friend does goes to the host as an act (GuestGame.Far and Perform). See docs\friends.md.
    /// </summary>
    public static partial class GuestMob
    {
        // numbers of the messages: friend to host (Wish) and host to friend (Tell)
        private const int WAct = 20, WGot = 21, WAll = 22, WBusy = 23, TState = 20, TMoney = 21, TReply = 22; private const string AwayBoot = "away_boot";
        private static bool Remote => Friends.Remote;
        /// <summary>For tests: bytes of state sent and how often, acts done and refused.</summary>
        public static long StateBytes; public static int States, ActsDone, ActsRefused; public static double SnapMs;

        // ---- host

        private sealed class Visitor { public int Id, Act, Full = 1; public bool Busy, Fresh = true; public Dues Dues = new Dues(); public float Crowd, Allowance = 12; public readonly Queue<(int number, string act)> Acts = new Queue<(int, string)>(); }
        private static readonly Dictionary<int, Visitor> _visitors = new Dictionary<int, Visitor>(); private static readonly List<int> _left = new List<int>(); private static NetHost _host; private static Dictionary<string, string> _sent; private static int _sentNo; private static float _snapT; private static bool _snapNow; private static Task _snap; private static byte[] _delta, _whole; private static bool _wantWhole;
        /// <summary>After somebody else's save or an old evening: only the player at this computer is in the story.</summary>
        private static void OnlyMe() { foreach (int n in _mob.Players.Select(p => p.Number).Where(n => n != Me).ToList()) _mob.RemovePlayer(n); _visitors.Clear(); _sent = null; _sentNo++; }
        /// <summary>For the tests: all money that was sent to friends or taken from them, with the reason.</summary>
        internal static decimal FarSentSum; private static void FarSent(int id, decimal d, string why) { FarSentSum += d; if (GameRoot.Testing) Debug.Log($"DUES to {id}: {d} by {why}; {(_mob.News.Count > 0 ? _mob.News[_mob.News.Count - 1].Text : "")}"); }
        private static decimal PocketOf(Visitor v) => Math.Max(0, (TeamPot.OwnOf(v.Id) ?? _host.AccountOf(v.Id)?.Balance ?? 0) + v.Dues.Waiting);
        private static void Attach()
        {
            if (_host == Friends.Host) return; _host = Friends.Host; _visitors.Clear(); _left.Clear(); if (_host == null) return; _host.Gone += (id, why) => _left.Add(id);
            _host.Joined += id => { if (_visitors.TryGetValue(id, out var v)) { v.Full = 1; foreach (var d in v.Dues.Again()) _host.Tell(id, TMoney, d); } }; _host.Wished += Heard;
        }
        /// <summary>Everything a friend sends. Only read here; acts wait for the next beat.</summary>
        private static void Heard(int id, int code, byte[] data)
        {
            if (!On || !_visitors.TryGetValue(id, out var v)) return; try
            {
                switch (code)
                {
                    case WAct: { if (data.Length < 5) return; int n = BitConverter.ToInt32(data, 0); if (n <= v.Act || v.Acts.Count > 30) { ActsRefused++; return; } v.Act = n; v.Acts.Enqueue((n, Encoding.UTF8.GetString(data, 4, data.Length - 4))); _look = Mathf.Min(_look, .01f); break; }
                    case WGot: if (data.Length == 4) v.Dues.Confirmed(BitConverter.ToInt32(data, 0)); break;
                    case WAll: v.Full = Math.Max(v.Full, 1); break;
                    case WGuard: if (data.Length == 1 && data[0] <= 2) Lbc.Guards.FarAnswer(id, (Manner)data[0]); break;
                    case WBusy: v.Busy = data.Length == 1 && data[0] == 1; break;
                }
            }
            catch (Exception e) { ActsRefused++; Debug.LogWarning("Strange message of a friend: " + e.Message); }
        }
        /// <summary>Around everything that is done to the game: pockets of the friends before, what became of them after.</summary>
        private static void PocketsIn(GuestGame m) { if (_host == null || _visitors.Count == 0) return; foreach (var v in _visitors.Values) if (!v.Fresh) m.SetPocket(v.Id, PocketOf(v)); }
        private static void PocketsOut(GuestGame m)
        {
            if (_host == null || _visitors.Count == 0) return; foreach (var v in _visitors.Values)
            {
                if (v.Fresh) continue; var p = m.Player(v.Id); decimal d = p.Pocket - PocketOf(v); if (d == 0) continue; FarSent(v.Id, d, "house"); _host.Tell(v.Id, TMoney, v.Dues.New(d, p.Boot)); _snapNow = true;
            }
        }
        /// <summary>Five times a second at the host, before the time goes on: who is there, where they stand, what they asked for.</summary>
        private static void Visitors()
        {
            Attach(); if (_host == null) { if (_visitors.Count > 0) { OnlyMe(); } if (_hearers.Count > 0) NobodyHears(); if (_mob.Teamwork) { _mob.Teamwork = false; _mob.Rename(Me, Session.Player.Name); } return; } var m = Mob; m.Teamwork = _visitors.Count > 0; m.WhoLooks ??= Lookers; m.WhoHears ??= Listeners; if (m.Teamwork && My.Name != Friends.NameOf(Me)) m.Rename(Me, Friends.NameOf(Me)); /* friends know me by the name over my head */ foreach (int id in _left) if (_visitors.Remove(id)) { m.RemovePlayer(id); Note(Icon.Door, "One of your friends has gone home."); } _left.Clear();
            var list = _host.Players; for (int i = 0; i < list.Count; i++)
            {
                var info = list[i]; if (info.Id == Me || info.Host) continue; if (!_visitors.TryGetValue(info.Id, out var v)) _visitors[info.Id] = v = new Visitor { Id = info.Id };
                if (v.Fresh) { if (m.Players.All(p => p.Number != v.Id)) { m.AddPlayer(v.Id, info.Name, PocketOf(v)); m.Go(v.Id, MobPlace.Floor); m.StandsOn(v.Id, 1); } v.Fresh = false; _snapNow = true; Floors.FarAgain(v.Id); }
                v.Allowance = Mathf.Min(12, v.Allowance + 12 * Beat); if (info.Away) continue; if (m.Player(v.Id).Place == MobPlace.Floor && _host.Where(v.Id, out var at)) { var pos = new Vector3(at.X, 0, at.Z); int near = 0; foreach (var p in Person.All) if (p.Go != null) { var q = p.T.position - pos; if (q.x * q.x + q.z * q.z < 9) near++; } v.Crowd = Mathf.Lerp(v.Crowd, Mathf.Clamp01((near - 1) / 9f), .3f); m.Move(v.Id, at.X, at.Z, Mathf.Clamp01(Light(World.ZoneAt(pos)?.id)), v.Crowd); }
                while (v.Acts.Count > 0 && v.Allowance >= 1) { v.Allowance--; var (n, act) = v.Acts.Dequeue(); Reply r = Reply.No(""); try { r = May(v, act) ? Do(g => g.Perform(v.Id, act, BestAt(act))) : r; } catch (Exception e) { Debug.LogError("FAILED act of a friend: " + act.Split('\u001f')[0] + ", " + e); } if (r.Ok) ActsDone++; else ActsRefused++; if (GameRoot.Testing) Debug.Log($"ACT of {v.Id}: {act.Replace('\u001f', ' ')} -> {r.Ok} {r.Message}"); Answer(v.Id, n, r.Ok && act.StartsWith("Said") ? Reply.Yes() : r); /* who has heard it is shown in its own way */ _snapNow = true; }
            }
            Hearers(); FarGuards();
        }
        /// <summary>What the rules cannot know: how far away the friend really stands.</summary>
        private static bool May(Visitor v, string act)
        {
            var f = act.Split('\u001f'); if (f[0] is "JoinPot" or "LeavePot") return false; /* the shared money has its own way (TeamPot) */ if (f[0] == "WalkedOff") return WalkedFar(v.Id); if (!_host.Where(v.Id, out var at)) return false; if (f[0] == "Go" && f.Length > 1 && f[1] == "Floor" && Lbc.Guards.FarBarred(v.Id) > 0) { TellGuard(v.Id, 1, "They have shown you out. Wait a little"); return false; } if (f[0] == "Bribe") { var w = f.Length > 1 && int.TryParse(f[1], out int id) ? Of(id) : null; return w?.P?.Go != null && new Vector2(w.P.T.position.x - at.X, w.P.T.position.z - at.Z).sqrMagnitude < 25; }
            if (f[0] == "Met" && f.Length > 1) { var who = FigureOf(f[1]); return who == null || new Vector2(who.M.P.T.position.x - at.X, who.M.P.T.position.z - at.Z).sqrMagnitude < 36; } return true;
        }
        private static decimal BestAt(string act) { var f = act.Split('\u001f'); if (f[0] == "Round" && f.Length > 1) foreach (var s in GameRoot.Stations) if (s.Plot.id == f[1]) { decimal most = Floors.BetLimit(s); return most > 0 ? most : 1_000_000; } return 1_000_000; }
        private static void Answer(int id, int n, Reply r) { var t = Encoding.UTF8.GetBytes(r.Message ?? ""); var b = new byte[5 + t.Length]; BitConverter.GetBytes(n).CopyTo(b, 0); b[4] = (byte)(r.Ok ? 1 : 0); t.CopyTo(b, 5); _host.Tell(id, TReply, b); }
        /// <summary>The state goes out: worked out beside the game, sent in the next picture.</summary>
        private static void Snap(float dt)
        {
            if (_host == null || _visitors.Count == 0) return;
            if (_snap != null) { if (!_snap.IsCompleted) return; var t = _snap; _snap = null; if (t.IsFaulted) { Debug.LogError("FAILED state for friends: " + t.Exception); _sent = null; return; } foreach (var v in _visitors.Values) { if (v.Fresh) continue; if (v.Full > 0 && _whole == null) continue; var b = v.Full > 0 ? _whole : _delta; v.Full = 0; if (b != null) foreach (var p in Casino.Net.Mirror.Pieces(b)) { _host.Tell(v.Id, TState, p); StateBytes += p.Length; } } States++; }
            if ((_snapT -= dt) > 0 && !(_snapNow && _snapT < .5f) || _packing != null && !_packing.IsCompleted) return; if (_packing != null) _ = Mob; _snapT = .6f; _snapNow = false; var m = _mob; var old = _sent; int no = _sentNo; bool whole = _visitors.Values.Any(v => v.Full > 0) || old == null; _sentNo = no + 1;
            _snap = _packing = Aside(() => { var w = System.Diagnostics.Stopwatch.StartNew(); var now = m.Picture(); _delta = old == null ? null : Casino.Net.Mirror.Difference(old, now, no, no + 1); _whole = whole ? Casino.Net.Mirror.Difference(null, now, 0, no + 1) : null; _sent = now; SnapMs = Math.Max(SnapMs, w.Elapsed.TotalMilliseconds); });
        }
        private static int _aim;
        /// <summary>Who this pair of eyes is after, and where that is.</summary>
        private static int Aim(Watcher w, Vector3 home, bool homeBusy, out Vector3 at, out bool busy)
        {
            int who = w.O.Goal.Player; if (_host == null || who == 0 || who == Me || !_visitors.TryGetValue(who, out var v) || !_host.Where(who, out var s)) { at = home; busy = homeBusy; return _aim = Me; } at = new Vector3(s.X, s.Y, s.Z); busy = v.Busy; return _aim = who;
        }
        /// <summary>An order that concerns a friend: the people here do their part, the rest happens on the friend's screen.</summary>
        private static void FarOrder(HouseOrder o) { if (_host == null || !_host.Where(o.Player, out var s)) return; var w = o.ObserverId == 0 ? null : Of(o.ObserverId); if (w?.P?.Go == null || w.P.Moving) return; w.P.LookAt(new Vector3(s.X, 1.5f, s.Z), 4); if (o.Kind == OrderKind.TakeNote || o.Kind == OrderKind.FreeDrink) w.P.Gesture(2); }

        // ---- friend

        private static NetClient _line; private static Dictionary<string, string> _have; private static int _haveNo, _gotMoney, _confirm, _actNo, _askedNo; private static readonly MemoryStream _parts = new MemoryStream(); private static Task _making; private static GuestGame _new; private static readonly Queue<byte[]> _news2 = new Queue<byte[]>(); private static bool _toldBusy, _again2; private static float _castNext, _actAt;
        /// <summary>For tests: how long the friend waited for an answer, at most.</summary>
        public static float SlowestAct; public static string LastReply = ""; public static int Swaps;
        private static void FarBegin()
        {
            if (_line == Friends.Me) return; _line = Friends.Me; _have = null; _haveNo = _gotMoney = _confirm = _actNo = _askedNo = 0; _parts.SetLength(0); _making = null; _new = null; _news2.Clear(); _toldBusy = _again2 = false; _line.Told += Told; _line.StateChanged += s => { if (s == ClientState.In) { _parts.SetLength(0); _again2 = true; } };
        }
        private static void Told(int code, byte[] d)
        {
            if (_line == null) return; if (code == TMoney)
            {
                var (n, change, boot) = Dues.Read(d); if (n <= _gotMoney) { _confirm = _gotMoney; return; } _gotMoney = _confirm = n; if (_slot != null) { if (boot > 0) _slot.State[AwayBoot] = boot.ToString(System.Globalization.CultureInfo.InvariantCulture); else _slot.State.Remove(AwayBoot); } BookFar(change); Session.Save();
            }
            else if (code == TState) { if (d.Length < 1) return; _parts.Write(d, 1, d.Length - 1); if (_parts.Length > Casino.Net.Mirror.Most) { _parts.SetLength(0); return; } if (d[0] == 0) { _news2.Enqueue(_parts.ToArray()); _parts.SetLength(0); } }
            else if (code == THeard) FarHeard(d); else if (code == TGuard || code == TSay) { try { FarWords(code, d); } catch (Exception e) { Debug.LogWarning("Strange words from the host: " + e.Message); } }
            else if (code == TReply && d.Length >= 5) { int n = BitConverter.ToInt32(d, 0); if (n == _actNo) SlowestAct = Mathf.Max(SlowestAct, Time.unscaledTime - _actAt); string t = Encoding.UTF8.GetString(d, 5, d.Length - 5); if (t.Length > 0) { LastReply = t; Hud.Toast(t, d[4] == 1 ? Pal.Cream : Pal.Gold, 5); } }
        }
        private const string AwayShort = "away_short";
        /// <summary>What the host took while the same money was lost in a game here. It is made up for as soon as there is money: none is lost, none is made.</summary>
        public static decimal Missing { get => _slot != null && _slot.State.TryGetValue(AwayShort, out var s) && decimal.TryParse(s, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0; private set { if (_slot == null) return; if (value > 0) _slot.State[AwayShort] = value.ToString(System.Globalization.CultureInfo.InvariantCulture); else _slot.State.Remove(AwayShort); } }
        private static void BookFar(decimal change) { var (book, rest) = Dues.Settle(change, Missing, Session.Balance); Missing = rest; if (book != 0) Purse.Move(book, "mob", false); }
        /// <summary>Acts of the rules go out here instead of happening.</summary>
        private static void SendAct(string act) { if (_line == null || _line.State != ClientState.In) { Hud.Toast("Wait for the connection", Pal.Lose); return; } var t = Encoding.UTF8.GetBytes(act); if (t.Length > 1000) return; var b = new byte[4 + t.Length]; BitConverter.GetBytes(++_actNo).CopyTo(b, 0); t.CopyTo(b, 4); _actAt = Time.unscaledTime; _line.Wish(WAct, b); }
        /// <summary>Every picture, right after the wallet has been reported: money is confirmed in the same breath.</summary>
        internal static void FarTick(float dt)
        {
            if (!Remote) { if (On && Friends.Hosting) Snap(dt); return; } if (_mode == null || _line != Friends.Me) return; if (_confirm > 0 && _line.State == ClientState.In) { _line.Wish(WGot, BitConverter.GetBytes(_confirm)); _confirm = 0; }
            if (_again2 && _line.State == ClientState.In) { _again2 = false; _line.Wish(WAll, Array.Empty<byte>()); }
            if (_making != null) { if (!_making.IsCompleted) return; var t = _making; _making = null; if (t.IsFaulted) { Debug.LogError("FAILED state from the host: " + t.Exception?.InnerException?.Message); _have = null; _again2 = true; return; } if (_new != null) Swap(_new); _new = null; }
            if (_news2.Count == 0) return; var all = _news2.ToArray(); _news2.Clear(); _making = Aside(() => { bool any = false; foreach (var d in all) { var h = Casino.Net.Mirror.Add(_have, _haveNo, d, out int no); if (h == null) { _again2 = true; continue; } _have = h; _haveNo = no; any = true; } _new = any ? GuestGame.Mirror(_have) : null; });
        }
        /// <summary>A newer picture of the host's game takes the place of the old one.</summary>
        private static void Swap(GuestGame g)
        {
            if (g.Players.All(p => p.Number != Me) || g.Temper == HouseTemper.Quiet) return; bool first = _mob == null; g.Far = SendAct; g.Teamwork = true; /* asking is allowed, the host decides */ g.SetPocket(Me, Wallet); _mob = g; Swaps++;
            if (first) { _owned = -1; _down = null; _openT = 0; _card = Card.None; _news = g.News.Count == 0 ? 0 : g.News[g.News.Count - 1].Number; _order = g.Orders.Count == 0 ? 0 : g.Orders[g.Orders.Count - 1].Number; _graves = g.Graves.Count; _look = 0; _wasSeated = false; _again.Clear(); Limit = decimal.MaxValue; _shuffle = null; _offer = Offer.None; _word = null; ClearBar(); Watchers(); StoryBegin(); var side = World.Spawn.Pos + new Vector3((Me % 2 == 0 ? 1 : -1) * (.6f + Me / 2 * .5f), 0, 0); if (_mode.At == null && World.Free(side) && (_mode.Place - World.Spawn.Pos).sqrMagnitude < .1f) _mode.Put(side, _mode.Yaw); Keys.Ready(Act.Hat, Act.Journal); return; }
            // the figures of the house: whoever stands where the host says that somebody of the house stands
            for (int i = _eyes.Count - 1; i >= 0; i--) { var w = _eyes[i]; Observer o = null; foreach (var x in g.Observers) if (x.Id == w.O.Id) { o = x; break; } if (o != null) w.O = o; else if (w.Barrel == null && w != _word) _eyes.RemoveAt(i); }
            foreach (var o in g.Observers)
            {
                if (o.Kind != EyeKind.PitBoss && o.Kind != EyeKind.Guard) continue; Watcher w = null; foreach (var x in _eyes) if (x.O == o) { w = x; break; } if (w != null && w.P?.Go != null && Flat(w.P.T.position, o) < 4) continue; Person best = null; float d = 2.2f; foreach (var a in Actors.Everybody) if (!a.Player && a.P.Go != null) { float q = Flat(a.P.T.position, o); if (q < d) { d = q; best = a.P; } }
                if (w == null) { if (best != null) _eyes.Add(new Watcher { O = o, P = best }); } else w.P = best;
            }
        }
        private static float Flat(Vector3 p, Observer o) { float x = p.x - (float)o.X, z = p.z - (float)o.Z; return x * x + z * z; }
        /// <summary>Five times a second on the friend's computer, instead of the host's work.</summary>
        private static void FarBeat(float dt, bool busy)
        {
            if ((_look -= dt) > 0) return; _look = Beat; if (!busy && Missing > 0 && Session.Balance > 0) BookFar(0); _mob.SetPocket(Me, Wallet); if (busy != _toldBusy && _line?.State == ClientState.In) { _toldBusy = busy; _line.Wish(WBusy, new[] { (byte)(busy ? 1 : 0) }); } Orders();
        }
        /// <summary>The people of the story are figures of the host; they are known by their looks.</summary>
        private static void FarPeople()
        {
            if (Time.time < _castNext) return; _castNext = Time.time + .5f; var old = _actors.ToList(); _actors.Clear(); _wantKey = ""; StoryCast(); foreach (var r in _want)
            {
                var f = old.FirstOrDefault(x => x.R.Id == r.Id && x.M.P.Go != null); if (f == null) { int seed = 7300 + r.Name.Length * 31 + r.Name[0]; foreach (var a in Actors.Everybody) if (!a.Player && a.P.Go != null && (a.Look >> 8 & 0xFFFF) == seed && a.P.Go.name == r.Model) { f = new Actor { R = r, M = new Crowd.Member { P = a.P }, At = a.P.T.position }; break; } } if (f != null) { f.At = f.M.P.T.position; _actors.Add(f); }
            }
        }
        /// <summary>The visit is over, in whatever way: what lay in the car boot over there comes home. Also at the next start, when the computer went off in the middle.</summary>
        private static void BootHome() { if (_slot == null || !_slot.State.TryGetValue(AwayBoot, out var s)) return; _slot.State.Remove(AwayBoot); if (decimal.TryParse(s, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var m) && m > 0) { BookFar(m); Hud.Toast("What was in the car came home with you: " + Session.Money(m), Pal.Gold, 5); } Session.Save(); }
        private static void FarEnd() { if (_line != null) { _line.Told -= Told; _line = null; } _have = null; _making = null; _guard = null; NobodyHears(); _actors.Clear(); _mob = null; /* before anything is saved: the host's story must not get into my own save */ BootHome(); }
    }
}
