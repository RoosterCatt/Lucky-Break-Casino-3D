using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Casino.Mob;
using Casino.Net;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>
    /// Floors with friends. The host decides about every ride and keeps the people of each floor on which somebody is: Crowd's static state is one floor,
    /// each other one lies in a Crowd.Kept and is swapped in for its turn. A friend loads only the own floor. See docs\friends.md.
    /// </summary>
    public static partial class Floors
    {
        private const int WRide = 30, WOwn = 31, TRide = 30, TOpen = 31;
        private static IEnumerator<int> _for, _people; private static readonly Dictionary<int, int> _on = new Dictionary<int, int>(); private static readonly Dictionary<int, decimal> _owns = new Dictionary<int, decimal>(); private static readonly Dictionary<int, float> _odd = new Dictionary<int, float>();
        private static NetHost _farHost; private static NetClient _farLine; private static int _told2, _granted, _asked2; private static float _askedAt, _farBeat, _idle, _ownAt; private static decimal _ownTold;
        /// <summary>Friend: the highest floor that is open in the host's house. Rides given and refused, for tests.</summary>
        public static int FarOpen { get; private set; } = 1; public static int RidesGiven, RidesRefused; public static double OtherMs, OtherWorst; public static int OtherFrames;
        /// <summary>For tests: a floor of a friend is being built, its people are coming.</summary>
        internal static bool Building => _for != null; internal static bool Peopling => _people != null;
        internal static int Lend(int floor) { int was = Now; Now = floor; return was; }
        /// <summary>Somebody who is not at this computer stands on this floor, or rides there.</summary>
        internal static bool FriendOn(int floor) => _on.ContainsValue(floor);
        internal static int FloorOfFriend(int player) => _on.TryGetValue(player, out int f) ? f : 1;
        private static byte[] Text(string s) => Encoding.UTF8.GetBytes(s ?? "");

        /// <summary>Before a ride. Friend: asks the host, the ride begins with the answer. Host: whoever stands in the same cabin comes along.</summary>
        private static bool FarAsk(int floor)
        {
            if (!Friends.On) return true; if (Friends.Remote)
            {
                if (_granted == floor) { _granted = 0; return true; } if (_asked2 != 0 && Time.unscaledTime - _askedAt < 4 || Friends.Me.State != ClientState.In) return false; _asked2 = floor; _askedAt = Time.unscaledTime; _panel = false; Friends.Me.Wish(WRide, new[] { (byte)floor }); return false;
            }
            Along(_g.Feet, floor, Mayhem.Local); return true;
        }
        private static bool Together(Vector3 a, Vector3 b) => World.FloorOf(a.x) == World.FloorOf(b.x) && Cabin(a) && Cabin(b);
        private static void Along(Vector3 at, int floor, int not)
        {
            foreach (var p in Friends.Host.Players.ToList()) if (p.Id != not && p.Id != Mayhem.Local && !p.Away && Friends.Host.Where(p.Id, out var s) && Together(at, new Vector3(s.X, 0, s.Z)) && FloorOfFriend(p.Id) != floor) Give(p.Id, floor);
        }
        /// <summary>Host: may this friend ride there? If so it is written down, and the friend is told.</summary>
        private static bool Give(int id, int floor)
        {
            var r = Reply.No("Not now"); if (floor < 1 || floor > HouseRules.Built || !Friends.Host.Where(id, out var s) || !Cabin(new Vector3(s.X, 0, s.Z))) r = Reply.No("Stand in the lift"); else if (floor == FloorOfFriend(id)) r = Reply.No("You are here"); else if (Lbc.Guards.FarBusy(id)) r = Reply.No("A guard wants a word first"); else if (Encounters.HoldsFriend(id)) r = Reply.No("Somebody is talking to you"); else r = HouseRules.FarRide(id, floor);
            if (r.Ok) { _on[id] = floor; _odd[id] = 0; RidesGiven++; Lbc.Guards.FarOnFloor(id, floor); } else RidesRefused++; var t = Text(r.Ok ? "" : r.Message.Length > 0 ? r.Message : "Not now"); var b = new byte[2 + t.Length]; b[0] = (byte)(r.Ok ? 1 : 0); b[1] = (byte)floor; t.CopyTo(b, 2); Friends.Host.Tell(id, TRide, b); return r.Ok;
        }
        private static void FarHeard(int id, int code, byte[] d)
        {
            if (_g == null) return; if (code == WRide && d.Length == 1) { if (!Friends.Host.Where(id, out var s)) return; var at = new Vector3(s.X, 0, s.Z); if (!Give(id, d[0])) return; Along(at, d[0], id); if (_ride == 0 && _g.At == null && d[0] != Now && Together(at, _g.Feet) && !Encounters.Holds && _rules.Why(d[0]) == "") { _hostAlong = true; Go(d[0]); _hostAlong = false; } }
            else if (code == WOwn && d.Length < 40 && decimal.TryParse(Encoding.UTF8.GetString(d), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var own) && own >= 0) { var a = Friends.Host.AccountOf(id); if (a == null) return; own = Math.Min(own, (TeamPot.OwnOf(id) is decimal wallet ? wallet + TeamPot.PartOf(id) + 1 : a.Balance) + GuestMob.BootOf(id)); if (_owns.TryGetValue(id, out var was) && was == own) return; _owns[id] = own; HouseRules.FarOwns(id, own); _told2 = 0; }
        }
        /// <summary>A friend is new in the story (just came, or the host loaded an evening): the story hears of the money and the floor that were told before.</summary>
        internal static void FarAgain(int id) { if (_owns.TryGetValue(id, out var own)) GuestMob.FarOwns(id, own); if (FloorOfFriend(id) > 1) GuestMob.FarStands(id, FloorOfFriend(id)); }
        private static bool _hostAlong;
        private static void FarTold(int code, byte[] d)
        {
            if (_g == null) return; if (code == TOpen && d.Length == 1) { FarOpen = Mathf.Clamp(d[0], 1, 6); return; }
            if (code != TRide || d.Length < 2) return; _asked2 = 0; if (d[0] == 0) { Hud.Toast(Encoding.UTF8.GetString(d, 2, d.Length - 2), Pal.Gold, 4); return; } if (d[1] < 1 || d[1] > HouseRules.Built || d[1] == Now || _ride > 0 || !Cabin(_g.Feet)) return; if (_g.At != null) return; _granted = d[1]; Go(d[1]);
        }
        /// <summary>Friend: own money is what a floor costs; the host reckons with it.</summary>
        internal static void TellOwn(decimal own) { if (_farLine == null || _farLine.State != ClientState.In || own == _ownTold || Time.unscaledTime < _ownAt) return; _ownAt = Time.unscaledTime + 1; _ownTold = own; _farLine.Wish(WOwn, Text(own.ToString(CultureInfo.InvariantCulture))); }

        /// <summary>Every picture, right after the people of the own floor.</summary>
        private static void FarTick(float dt)
        {
            if (!Friends.On) return; if (Friends.Remote) { if (_farLine != Friends.Me) { _farLine = Friends.Me; _farLine.Told += FarTold; _farLine.StateChanged += _ => { _ownTold = -1; _asked2 = 0; }; _ownTold = -1; FarOpen = 1; } if (_asked2 != 0 && Time.unscaledTime - _askedAt > 4) _asked2 = 0; return; }
            if (_farHost != Friends.Host) { _farHost = Friends.Host; _farHost.Wished += FarHeard; _farHost.Joined += _ => _told2 = 0; _farHost.Gone += (id, why) => { _on.Remove(id); _owns.Remove(id); _odd.Remove(id); HouseRules.FarGone(id); _told2 = 0; }; }
            if ((_farBeat -= dt) < 0) { _farBeat = .5f; Who(.5f); int open = HouseRules.OpenNow; if (open != _told2) { _told2 = open; foreach (var p in _farHost.Players) if (p.Id != Mayhem.Local) _farHost.Tell(p.Id, TOpen, new[] { (byte)open }); } }
            // the floor of a friend: first the house, then its people; one small step a picture, never beside an own ride
            if (_ride == 0 || _for != null || _people != null)
            {
                if (_for != null) { if (Advance(ref _for)) return; } else if (_people != null) { if (Advance(ref _people)) return; }
                else
                {
                    int want = 0, empty = 0; for (int f = HouseRules.Built; f > 0; f--) if (f != Now) { bool friend = FriendOn(f), has = Crowd.Keeps(f); if (friend && (!has || f > 1 && Plan(f) == null)) want = f; if (!friend && has) empty = f; }
                    if (want > 1 && Plan(want) == null) _for = Load(want, true); else if (want > 0) _people = Crowd.BeginOther(want, People(want)).GetEnumerator(); else if (empty == 0) _idle = 0; else if ((_idle += dt) > 20) { _idle = 0; _people = Crowd.EndOther(empty).GetEnumerator(); }
                }
            }
            if (Crowd.OtherFloor == 0) return; double t = Time.realtimeSinceStartupAsDouble; Crowd.TickOther(dt); if (_people == null) GuestMob.EyesOn(); double ms = (Time.realtimeSinceStartupAsDouble - t) * 1000; OtherMs += ms; OtherWorst = Math.Max(OtherWorst, ms); OtherFrames++;
        }
        private static bool Advance(ref IEnumerator<int> work) { try { if (!work.MoveNext()) work = null; } catch (Exception e) { Debug.LogException(e); work = null; } return work != null; }
        /// <summary>Who is where. A ride that was given but did not happen (a lost connection), or a friend who left the house from upstairs, is put right after a while.</summary>
        private static void Who(float dt)
        {
            foreach (var p in _farHost.Players)
            {
                if (p.Id == Mayhem.Local) continue; if (!_on.ContainsKey(p.Id)) _on[p.Id] = 1; if (p.Away || !_farHost.Where(p.Id, out var s)) continue; int real = s.X > World.Apart ? 1 : World.FloorOf(s.X) + 1; /* the places outside stand far to the east */ if (real == _on[p.Id]) { _odd[p.Id] = 0; continue; } _odd.TryGetValue(p.Id, out float t); _odd[p.Id] = t += dt; if (t < (real == 1 && GuestMob.Outside(p.Id) ? 1 : 25)) continue; _odd[p.Id] = 0; _on[p.Id] = Mathf.Min(real, HouseRules.Built); HouseRules.FarStands(p.Id, _on[p.Id]); Lbc.Guards.FarOnFloor(p.Id, _on[p.Id]);
            }
        }
        private static void FarExit() { if (_farLine != null) _farLine.Told -= FarTold; if (_farHost != null) _farHost.Wished -= FarHeard; _farLine = null; _farHost = null; _for = _people = null; _on.Clear(); _owns.Clear(); _odd.Clear(); _told2 = _granted = _asked2 = 0; FarOpen = 1; foreach (int f in Crowd.OtherFloors) foreach (var _ in Crowd.EndOther(f)) { } }
    }

    public static partial class Crowd
    {
        /// <summary>Everything Crowd knows about one floor.</summary>
        private sealed class Kept { public List<Member> All = new List<Member>(); public List<Spot> Spots = new List<Spot>(), K1 = new List<Spot>(), K2 = new List<Spot>(); public Dictionary<Station, List<Spot>> Tables = new Dictionary<Station, List<Spot>>(); public List<Tables> Shows = new List<Tables>(); public Dictionary<Member, int> Sent = new Dictionary<Member, int>(); public Transform Root; public System.Random R = new System.Random(3); public int Made, Evening; public Vector3 Player, PlayerV; public bool Walks; public Surface Top; public Member Nobody; public object SentTo; public Station Table; public Vector3 Bar; }
        private static readonly Dictionary<int, Kept> _more = new Dictionary<int, Kept>(); private static int _lentTo; private static float _owed;
        /// <summary>Host: the lowest other floor that has people, 0 = none.</summary>
        internal static int OtherFloor => _more.Count == 0 ? 0 : _more.Keys.Min();
        internal static void Forget(Station s) => _tops.Remove(s);
        internal static List<int> OtherFloors => _more.Keys.OrderBy(f => f).ToList(); internal static bool Keeps(int floor) => _more.ContainsKey(floor);
        private static void Swap(Kept k)
        {
            (_all, k.All) = (k.All, _all); (_spots, k.Spots) = (k.Spots, _spots); (_kept, k.K1) = (k.K1, _kept); (_keep, k.K2) = (k.K2, _keep); (_tables, k.Tables) = (k.Tables, _tables); (_shows, k.Shows) = (k.Shows, _shows); (_sent, k.Sent) = (k.Sent, _sent); (_root, k.Root) = (k.Root, _root); (R, k.R) = (k.R, R); (_made, k.Made) = (k.Made, _made); (_evening, k.Evening) = (k.Evening, _evening);
            (_player, k.Player) = (k.Player, _player); (_playerV, k.PlayerV) = (k.PlayerV, _playerV); (_playerWalks, k.Walks) = (k.Walks, _playerWalks); (_hallTop, k.Top) = (k.Top, _hallTop); (_nobody, k.Nobody) = (k.Nobody, _nobody); (_sentTo, k.SentTo) = (k.SentTo, _sentTo); (Table, k.Table) = (k.Table, Table); _nearOld = true;
        }
        private static int _wasNow;
        private static void Over(int floor) { Swap(_more[floor]); _lentTo = floor; _wasNow = Floors.Lend(floor); Table = null; } private static void Back() { Floors.Lend(_wasNow); Swap(_more[_lentTo]); _lentTo = 0; }
        /// <summary>Does this with the people of the floor on which that place is.</summary>
        internal static void AtFloor(Vector3 at, Action what) { int to = at.x < World.Apart ? World.FloorOf(at.x) + 1 : 0, was = _lentTo; if (!_more.ContainsKey(to)) to = 0; if (to == was) { what(); return; } if (was != 0) Back(); try { if (to != 0) Over(to); try { what(); } finally { if (to != 0) Back(); } } finally { if (was != 0) Over(was); } }
        /// <summary>Does this once for each other floor.</summary>
        internal static void Elsewhere(Action what) { if (_more.Count == 0 || _lentTo != 0) return; foreach (int f in OtherFloors) { Over(f); try { what(); } finally { Back(); } } }
        /// <summary>Every second picture: nobody at this computer sees them.</summary>
        internal static void TickOther(float dt) { _owed += dt; if ((Time.frameCount & 1) == 0) return; dt = _owed; _owed = 0; foreach (int f in OtherFloors) { Over(f); try { Step(dt, new Vector3(0, 0, 999)); } finally { Back(); } } }
        internal static IEnumerable<int> BeginOther(int floor, int count) { _more[floor] = new Kept(); Over(floor); var l = Begin(count).GetEnumerator(); Back(); while (true) { bool more; if (!_more.ContainsKey(floor)) yield break; Over(floor); try { more = l.MoveNext(); } finally { Back(); } if (!more) yield break; yield return l.Current; } }
        /// <summary>The people of another floor go, a few a picture. The net hears of it from Publish.</summary>
        internal static IEnumerable<int> EndOther(int gone)
        {
            while (_more.TryGetValue(gone, out var k) && k.All.Count > 0) { Over(gone); try { for (int i = 0; i < 3 && _all.Count > 0; i++) { var g = _all[_all.Count - 1]; Leave(g); g.P.Remove(); _all.RemoveAt(_all.Count - 1); } } finally { Back(); } yield return 1; }
            if (!_more.ContainsKey(gone)) yield break; Over(gone); try { if (Friends.Host != null) Publish(Friends.Host); Stop(); } finally { Back(); } _more.Remove(gone); GuestMob.EyesOff(gone);
        }
        /// <summary>The host changes the floor. Whoever has friends around keeps the living; alone it is Begin, as always.</summary>
        internal static IEnumerable<int> Ride(int count)
        {
            if (Friends.Hosting)
            {
                int from = _spots.Count == 0 ? Floors.Now : World.FloorOf(_spots[0].Pos.x) + 1; if (from != Floors.Now)
                {
                    if (_more.TryGetValue(Floors.Now, out var k)) { _more.Remove(Floors.Now); Swap(k); _more[from] = k; yield return 20; yield break; } if (Floors.FriendOn(from)) { k = new Kept(); Swap(k); _more[from] = k; }
                }
            }
            foreach (int i in Begin(count)) yield return i;
        }
        private static readonly Action _publish = () => Publish(Friends.Host), _reserve = () => Reserve(Friends.Taken);
        internal static void PublishOther() => Elsewhere(_publish); internal static void ReserveOther() => Elsewhere(_reserve);
    }

    public static partial class Friends
    {
        internal static List<(Station s, int seat)> Taken => _taken;
        /// <summary>The tables of a floor that has just been built are played together like all others.</summary>
        internal static void FloorTables()
        {
            if (Me == null || !_entered) return; foreach (var x in GameRoot.Stations) if (x is ISharedGame g && !_tables.ContainsKey(x.Plot.id)) { if (Host != null && Host.Tables.All(t => t.Id != x.Plot.id)) { var made = g.NetMake(x.Plot.id); made.Limit = Floors.BetLimit(x); Host.AddTable(made); } var t2 = new Shared(x, g) { Index = Me.Table(x.Plot.id)?.Index ?? -1 }; x.Net = t2; _tables[x.Plot.id] = t2; _list.Add(t2); }
        }
        internal static SharedTable Limited(SharedTable t, Station s) { t.Limit = Floors.BetLimit(s); return t; }
    }

    public sealed partial class HouseRules
    {
        /// <summary>The highest floor anybody may use now: earned in this house, or paid for by the money of a visitor who is here.</summary>
        internal static int OpenNow => _now == null ? 1 : Math.Max(_now._book.Open, GuestMob.On && GuestMob.Mob.FloorsOn ? GuestMob.Mob.Floors.Open : 1);
        internal static Reply FarRide(int id, int floor) { if (_now == null) return Reply.No("Not now"); _now.Report(); if (floor > OpenNow) return Reply.No("Opens at " + Session.Money(FloorBook.All[floor - 1].Price)); if (GuestMob.On) { var r = GuestMob.FarRide(id, floor); if (r.Ok) _now._book.Ride(id, floor); return r; } return _now._book.Ride(id, floor); }
        internal static void FarOwns(int id, decimal own) { if (_now == null) return; _now._book.Visitor(id); _now._book.Own(id, own); if (GuestMob.On) GuestMob.FarOwns(id, own); for (int i = 0; i < 7; i++) _now._asked[i] = -9; }
        internal static void FarGone(int id) => _now?._book.Forget(id);
        internal static void FarStands(int id, int floor) { if (_now == null) return; if (!_now._book.Ride(id, floor).Ok) _now._book.Down(id); GuestMob.FarStands(id, floor); }
    }

    public static partial class GuestMob
    {
        private static readonly HashSet<int> _eyesOn = new HashSet<int>();
        /// <summary>Host: the eyes of every other floor join those of the own one.</summary>
        internal static void EyesOn() { if (!On || _mob == null) return; Crowd.Elsewhere(() => { if (_eyesOn.Add(Lbc.Floors.Now)) Watchers(true); }); }
        /// <summary>The people of that floor went home: their eyes go too, so that the next visit gets new ones.</summary>
        internal static void EyesOff(int floor) { _eyesOn.Remove(floor); if (!On || _mob == null) return; for (int i = _eyes.Count - 1; i >= 0; i--) { var w = _eyes[i]; if (w.By != null || World.FloorOf((float)w.O.X) != floor - 1) continue; if (w.Barrel != null) UnityEngine.Object.Destroy(w.Barrel.gameObject); Mob.RemoveObserver(w.O.Id); _eyes.RemoveAt(i); } }
        internal static decimal BootOf(int id) => On && _mob.Players.Any(p => p.Number == id) ? _mob.Player(id).Boot : 0;
        private static bool Knows(int id) => On && _visitors.TryGetValue(id, out var v) && !v.Fresh && _mob.Players.Any(p => p.Number == id);
        internal static Reply FarRide(int id, int floor) { if (!Knows(id)) return Reply.No("Not now"); _snapNow = true; return Do(m => floor == 1 && m.MustGoDown(id) ? m.BroughtDown(id) : m.Ride(id, floor)); }
        internal static void FarOwns(int id, decimal own) { if (!Knows(id)) return; Do(m => { m.Floors.Visitor(id); m.OwnMoney(id, own); return 0; }); _snapNow = true; }
        internal static void FarStands(int id, int floor) { if (!Knows(id)) return; Do(m => { m.StandsOn(id, floor); return 0; }); _snapNow = true; }
        private static readonly Dictionary<int, float> _fetchT = new Dictionary<int, float>();
        /// <summary>Host, five times a second: a friend upstairs whom the house wants down there is fetched by a guard.</summary>
        private static void FarDown() { foreach (var v in _visitors.Values) { if (v.Fresh) continue; if (!_mob.MustGoDown(v.Id)) { _fetchT.Remove(v.Id); continue; } _fetchT.TryGetValue(v.Id, out float t); _fetchT[v.Id] = t + Beat; if (t > 45) { _fetchT[v.Id] = Beat; TellGuard(v.Id, 3, ""); continue; } /* no guard got there: the friend goes all the same, as somebody alone does */ if (t == 0 && !Lbc.Guards.FarCome(v.Id, null, true)) _fetchT.Remove(v.Id); /* no guard is free: again in the next beat */ } }
        /// <summary>Friend: the guard stands before me and asks me to come along.</summary>
        internal static string DownWhy => $"{DownNow} for {_down?.T:0} s, pause {PauseMenu.IsOpen}, talking {Encounters.Holds}, seat {_mode?.At?.Plot.id}, may leave {_mode?.At?.CanLeave}, camera {GameRoot.FreeCam != null}, card {_card}, guard asks {_guard != null}, must {_mob?.MustGoDown(Me)}, why {Lbc.Floors.Rules.Why(1)}";
        internal static void FarAlong() { if (_down == null && _mob != null) _down = new Escort(); if (_down != null && _down.At == 0) _down.T = 99; }
    }
}
