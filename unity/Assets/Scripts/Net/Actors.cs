using System;
using System.Collections.Generic;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>Everybody whose movement comes over the net: the other players, and on a friend's computer also the crowd.</summary>
    internal static class Actors
    {
        internal sealed class Actor { public int Key, Look, Count = -1, Hold, Sign; public bool Player; public Person P; public RemoteFigure F; public string Name = ""; /// <summary>Free for jumping, climbing, crouching: high half of the pose byte.</summary>
            public int Moving; public Color Colour; public Crowd.Spot Spot; public GameObject Bat; }
        private static readonly List<Actor> _all = new List<Actor>(); private static readonly Dictionary<int, Actor> _by = new Dictionary<int, Actor>(); private static Transform _root; private static float _look; private static int _count; public static List<Actor> All => _all;
        private static readonly string[] Staff = { "person_dealer", "person_dealer2", "person_guard", "person_waitress", "person_pitboss", "person_cashier", "person_bartender" }; private static string[] _models;
        private static string[] Models { get { if (_models == null) { var l = new List<string>(Person.Guests); l.AddRange(Staff); _models = l.ToArray(); } return _models; } }

        public static void Begin() { End(); _root = new GameObject("Friends").transform; UnityEngine.Object.DontDestroyOnLoad(_root.gameObject); _look = 0; _count = -1; _kind = 15; _mood = 0; _n = 0; }
        public static void End() { foreach (var a in _all) a.P?.Remove(); _all.Clear(); _by.Clear(); if (_root != null) UnityEngine.Object.Destroy(_root.gameObject); _root = null; }
        public static void Gone(int key) { int i = _all.FindIndex(a => a.Key == key); if (i < 0) return; Crowd.Unseat(_all[i]); _all[i].P.Remove(); _all.RemoveAt(i); _by.Remove(key); }

        // ---- of a player the arms and the bat are not used: these five bits are the signal, 1 to 18 (see Signs.Into)
        // ---- the 16 free bits: arms 0-2, mood 3-5, movement of the hand 6-9 (15 = none), its count 10-11, seat height 12-13, bat of a guard 14-15 (see Guards.BatOf)

        public static ushort Code(Person p) { int g = p.GestureNow; return (ushort)((int)p.Arms & 7 | ((int)p.MoodNow & 7) << 3 | (g < 0 || g > 14 ? 15 : g) << 6 | (p.GestureCount & 3) << 10 | H(p.SeatHeight) << 12 | Guards.BatOf(p) << 14); }
        private static int H(float h) => h > .56f ? 0 : h > .465f ? 1 : h > .1f ? 2 : 3; private static readonly float[] Heights = { .62f, .48f, .44f, .62f };
        public static ushort Height(ushort s, float h) => (ushort)(s & ~(3 << 12) | H(h) << 12);
        /// <summary>Model, colours and jobs of somebody in one number.</summary>
        public static int LookOf(Person p, bool tray) { int m = Array.IndexOf(Models, p.Go.name); return Math.Max(0, m) | (tray ? 64 : 0) | (p.Seed & 0xFFFF) << 8; }

        private static int _kind, _mood, _n; private static float _moodT, _kindT;
        public static void Do(int hand, Mood mood, float seconds) { _kind = hand < 0 ? 15 : hand; _kindT = .8f; if (hand >= 0) _n++; _mood = (int)mood; _moodT = seconds; }
        public static ushort Mine() { if ((_moodT -= Time.deltaTime) < 0) _mood = 0; if ((_kindT -= Time.deltaTime) < 0) _kind = 15; return (ushort)(_mood << 3 | _kind << 6 | (_n & 3) << 10); }

        // ---- every frame

        public static IReadOnlyList<Actor> Everybody => _all; public static double Cost;
        public static void Tick(float dt)
        {
            var me = Friends.Me; if (me == null || _root == null) return; double from = Time.realtimeSinceStartupAsDouble;
            if ((_look -= dt) < 0 || _count != me.Figures.Count) { _look = .5f; _count = me.Figures.Count; foreach (var f in me.Figures) Find(f.Key, f.Value); }
            if (Friends.Remote) Crowd.SeatActors(_all, Time.frameCount % 16);
            if (Friends.Remote) { FrontDoor.Open = false; foreach (var a in _all) if (!a.Player && FrontDoor.At(a.P.T.position)) FrontDoor.Open = true; FrontDoor.Tick(dt); }
            for (int i = 0; i < _all.Count; i++)
            {
                var a = _all[i]; var at = a.F.At; var p = a.P; p.Drive = new Vector3(at.X, at.Y, at.Z); a.Moving = at.Pose >> 4; p.DriveYaw = at.Yaw; p.Gaze = a.Player && at.Looks ? new Vector2(at.Head, at.Nod) : (Vector2?)null; var pose = (Pose)Math.Min(at.Pose & 15, (int)Pose.Floor); int s = at.State; p.SeatHeight = Heights[s >> 12 & 3]; p.Pose = pose; if (!a.Player) p.Arms = (Arms)Math.Min(s & 7, (int)Arms.Hip);
                int mood = s >> 3 & 7; if (mood > 0 && mood <= (int)Mood.Talk) p.Feel((Mood)mood, .2f); int g = s >> 6 & 15, n = s >> 10 & 3; if (n != a.Count) { if (a.Count >= 0 && g < 15) p.Gesture(g); a.Count = n; }
                if (a.Player) { int sign = s & 7 | (s >> 14 & 3) << 3; if (sign != a.Sign) { a.Sign = sign; if (sign > 0) { p.Sign(sign); Signs.Saw(a, sign); } } }
                if (!a.Player && (s >> 14 & 3) is int bat && (bat != 0 || a.Bat != null)) Guards.ShowBat(a, bat);
                Crowd.Puppet(a, dt);
            }
            Cost += (Time.realtimeSinceStartupAsDouble - from) * 1000;
        }
        private static void Find(int key, RemoteFigure f)
        {
            _by.TryGetValue(key, out var a); int look = f.Look; string name = f.Name;
            if (f.IsPlayer) foreach (var pl in Friends.Me.Players) if (pl.Id == f.Id) { name = pl.Name; if (pl.Look.Length > 1) look = pl.Look[0] % Person.Guests.Length | pl.Look[1] << 8; }
            if (a != null && (a.Look != look || a.F != f)) { if (a.Look == look) a.F = f; else { Gone(key); a = null; } } if (a != null) { a.Name = name; return; }
            string model = Models[(look & 63) % Models.Length]; if (!Kit.Has(model)) model = model.StartsWith("person_dealer") ? "person_dealer" : "person_man"; bool tray = (look & 64) != 0; var black = Pal.Hex("#17151A"); var s = f.At;
            a = new Actor { Key = key, Look = look, F = f, Player = f.IsPlayer, Name = name, Colour = Friends.ColourOf(f.Id), P = Person.Make(model, _root, new Vector3(s.X, 0, s.Z), s.Yaw, look >> 8 & 0xFFFF, tray ? black : (Color?)null, tray ? black : (Color?)null) }; _all.Add(a); _by[key] = a;
            if (tray) a.P.Hold(Crowd.NewTray(), true, Vector3.up * .035f); else if (!f.IsPlayer && (Arms)(s.State & 7) == Arms.Glass) a.P.Hold(Kit.Model("glass", null), false, Vector3.down * .02f);
        }
        public static Vector3 Me_(GuestMode g) => g.At != null ? Friends.Chair(g.At, Friends.MySeat).at : g.Feet; public static Actor Of(int player) { foreach (var a in _all) if (a.Player && a.F.Id == player) return a; return null; }
    }

    public static partial class Crowd
    {
        private static int _figure; private static Dictionary<Member, int> _sent = new Dictionary<Member, int>(); private static readonly List<Member> _goneNow = new List<Member>(); private static object _sentTo;
        /// <summary>Host: tells the net where everybody of the crowd is.</summary>
        internal static void Publish(NetHost h)
        {
            if (_sentTo != h) { _sent.Clear(); _sentTo = h; } foreach (var g in _all)
            {
                if (g.P.Go == null) continue; var t = g.P.T; var p = t.position; var s = new Stance { X = p.x, Z = p.z, Yaw = t.eulerAngles.y, Pose = (byte)g.P.Pose, State = Actors.Code(g.P) };
                if (!_sent.TryGetValue(g, out int id)) { _sent[g] = id = _figure++ % 60000 + 1; h.AddFigure(id, Actors.LookOf(g.P, g.JobNo == (int)Job.Waitress), "", s); } else h.MoveFigure(id, s);
            }
            if (_sent.Count > _all.Count) { _goneNow.Clear(); foreach (var k in _sent) if (k.Key.P.Go == null || !_all.Contains(k.Key)) _goneNow.Add(k.Key); foreach (var g in _goneNow) { h.RemoveFigure(_sent[g]); _sent.Remove(g); } }
        }

        // ---- host: chairs that players use

        private static List<Spot> _kept = new List<Spot>(); private static List<Spot> _keep = new List<Spot>(); private static Member _nobody;
        internal static void Reserve(List<(Station s, int seat)> taken)
        {
            if (_nobody == null || _nobody.P.Go == null) { _nobody = new Member { P = Person.Make("nobody", _root, new Vector3(0, -50, 0), 0, 1), There = true }; _nobody.P.Go.SetActive(false); }
            _keep.Clear(); foreach (var (s, seat) in taken) { if (seat >= s.Chairs.Count || s.Chairs[seat] == null || !_tables.TryGetValue(s, out var l)) continue; var at = Floor(s.Chairs[seat].position); foreach (var p in l) if (Flat(p.Pos - at) < .04f) { _keep.Add(p); if (p.By != _nobody) { MakeRoom(p); p.By = _nobody; } } }
            foreach (var p in _kept) if (!_keep.Contains(p) && p.By == _nobody) p.By = null; _kept.Clear(); _kept.AddRange(_keep);
        }
        private static void MakeRoom(Spot p)
        {
            var g = p.By; if (g == null) return; bool on = !g.P.Walking && Flat(g.P.T.position - p.Pos) < 1; Leave(g); g.P.Stop(); g.Then = null; g.Asked = false; g.Wait = 0; if (!on) return; var to = Before(p, g, out int side); if (to.HasValue) { g.Wait = 3; g.P.GetUp(to.Value, side, () => { g.Wait = 2.5f; Guards.Sulks(g); }); } else { g.P.Pose = Pose.Stand; g.P.T.position = Free(p.Pos, 3); }
        }

        // ---- friend: people from the host sit at the games here, so that machines and tables live

        internal static GameObject NewTray() => Tray();
        internal static void Unseat(Actors.Actor a) { if (a.Spot == null) return; if (a.Spot.By?.P == a.P) a.Spot.By = null; (a.Spot.At as Games.Slot)?.GuestGone(); if (!a.Player && a.P.AtDesk) a.P.NoDesk(); a.Spot = null; }
        /// <summary>One of sixteen parts each frame: with a hundred people all at once would be a small stop.</summary>
        internal static void SeatActors(List<Actors.Actor> all, int part)
        {
            for (int i = part; i < all.Count; i += 16)
            {
                var a = all[i];                 bool sits = a.P.Pose != Pose.Walk && a.P.Pose != Pose.Floor && a.P.Velocity.sqrMagnitude < .01f; var p = a.P.T.position; if (a.Spot != null && (!sits || Flat(a.Spot.Pos - p) > .09f)) Unseat(a); if (a.Spot != null || !sits) continue;
                foreach (var s in _spots) if (s.At != null && s.By == null && Flat(s.Pos - p) < .04f) { a.Spot = s; if (a.Player) break; s.By = new Member { P = a.P, Seat = s, There = true }; if (s.Kind != "slot" && s.Kind != "moneywheel") Hands(a.P, s.Pos, s.Fwd, s.At, .045f, false); break; }
            }
        }
        /// <summary>A friend stands between the eyes of the one who sits and the middle of the table. Whoever plays at the same table is not meant.</summary>
        private static bool InTheWay(Actors.Actor a, Vector3 gap)
        {
            if (gap.sqrMagnitude > 5) return false; var seats = Table.Net == null ? null : Friends.Me.Table(Table.Plot.id)?.Seats; if (seats != null) for (int i = 0; i < seats.Count; i++) if (seats[i] == a.F.Id) return false;
            var to = Table.Root.position - Eye; to.y = 0; float far = to.magnitude; if (far < .1f) return false; to /= far; float along = Vector3.Dot(gap, to), aside = (gap - to * along).magnitude, more = a.P.Go.activeSelf ? 0 : .12f; return along > -.2f && along < far && aside < .5f + more;
        }
        internal static void Puppet(Actors.Actor a, float dt)
        {
            var p = a.P; var gap = p.T.position - Eye; gap.y = 0; bool near = Table != null && (gap.sqrMagnitude < (a.Player ? .3f : 1.45f) || a.Player && InTheWay(a, gap)) || a.Player && Friends.Blocks(p.T.position); if (p.Go.activeSelf == near) p.Go.SetActive(!near); p.Unseen = !Seen(p.T.position, 2.5f); p.Tick(dt);
            if (!a.Player && a.Spot?.At is Games.Slot slot && !slot.Seated) slot.GuestTick(p, dt);
        }
    }
}
