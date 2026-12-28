using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// The other people of guest mode. Guests arrive, play, watch, talk, drink, queue and leave; waitresses, pit bosses and guards work.
    /// Every place (chair or spot to stand) belongs to one person at a time, and walkers keep clear of everybody.
    /// </summary>
    public static partial class Crowd
    {
        private const int Guests = 88; private const float Body = .44f; // nearest distance of two walking bodies
        private enum Job { Guest, Waitress, Boss, Guard, Dealer }
        /// <summary>A chair or a place to stand.</summary>
        internal sealed class Spot { public string Kind, Id; public Vector3 Pos; public float Yaw, H; public Station At; public Member By; public Vector3 Fwd => Quaternion.Euler(0, Yaw, 0) * Vector3.forward; }
        internal sealed class Member { public Person P; internal int JobNo; public Spot Seat; public bool There; public float Wait, Next, Stuck, Luck; public Vector3 Last; public int Tries; public Action Then; public Vector3 Goal; public bool Asked; public Spot Home; public string Told; /* Slow: the way may take a few frames; Held: an encounter has this person; Extra: a named guest nobody replaces */ public bool Held, Extra, Slow, Fan; public int Seed; }
        private static List<Member> _all = new List<Member>(); private static List<Spot> _spots = new List<Spot>(); private static Dictionary<Station, List<Spot>> _tables = new Dictionary<Station, List<Spot>>(); private static List<Tables> _shows = new List<Tables>(); private static readonly List<Vector3> _still = new List<Vector3>();
        private static Transform _root; private static System.Random R = new System.Random(3); private static int _made, _paths, _evening; private static Vector3 _player, _playerV; private static bool _playerWalks;
        private static string[] Models => Person.Guests;
        private static float Rnd(float a, float b) => a + (float)R.NextDouble() * (b - a); private static bool Chance(double p) => R.NextDouble() < p; private static T Any<T>(List<T> l) => l.Count == 0 ? default : l[R.Next(l.Count)];
        private static Vector3 Eye => Stage.Cam.transform.position;
        private static bool Seen(Vector3 p, float near = 0) { var d = p - Eye; d.y = 0; float m = d.magnitude; return m < near || m < 45 && Vector3.Dot(d, Stage.Cam.transform.forward) > m * .35f; }

        // ---- begin and end

        public static void Start(int count) { foreach (var _ in Begin(count)) { } }
        private static bool Here(Vector3 p) => World.FloorOf(p.x) == Floors.Now - 1; private static List<Station> Tables_ => GameRoot.Stations.Where(s => Here(s.Root.position)).ToList();
        /// <summary>The people of the floor the player is on, one or two at a time so that the picture never stops.</summary>
        public static IEnumerable<int> Begin(int count)
        {
            foreach (var s in _shows) s.Clear(); _shows.Clear(); for (int k = 1; _all.Count > 0; k++) { var g = _all[_all.Count - 1]; Leave(g); g.P.Remove(); _all.RemoveAt(_all.Count - 1); if (k % 3 == 0) yield return 1; } /* all at once stopped the picture for 60 ms */ Stop(); FansBegin(); _hallTop = null; yield return 2; R = new System.Random(GameRoot.Testing ? GameRoot.Seed : Environment.TickCount); _evening = R.Next(1, 9999); _made = 0; _root = new GameObject("Guests").transform; _spots.Clear(); _tables.Clear();
            foreach (var s in Tables_) { var l = new List<Spot>(); for (int i = 0; i < s.Chairs.Count; i++) if (s.Chairs[i] != null && (i != s.PlayerSeat || s.Plot.kind == "slot" || Alone(s) || s.Open)) l.Add(new Spot { Kind = s.Plot.kind, Pos = Floor(s.Chairs[i].position), Yaw = s.Chairs[i].eulerAngles.y, H = s.SeatHeight, At = s }); _tables[s] = l; _spots.AddRange(l); if (s.Dealer != null && Tables.Knows(s.Plot.kind)) _shows.Add(new Tables(s, l)); }
            var w = System.Diagnostics.Stopwatch.StartNew(); yield return 3; foreach (var s in Tables_) if (s.Plot.kind != "slot" && s.Plot.kind != "moneywheel") Top(s); Top(null); if (GameRoot.Testing) Debug.Log($"SOAK COST table heights {w.Elapsed.TotalMilliseconds:0} ms while loading");
            yield return 4; foreach (var s in Tables_) if (s.Dealer != null && s.Plot.kind != "moneywheel") Hands(s.Dealer, s.Dealer.T.position, s.Root.TransformDirection(Vector3.back), s, .05f, true);
            foreach (var p in World.Seats.Concat(World.Stands).Where(x => Here(x.Pos))) _spots.Add(new Spot { Kind = p.kind, Id = p.id, Pos = p.Pos, Yaw = p.Rot.eulerAngles.y, H = p.h });
            if (Friends.Remote) yield break; /* the people come from the host */ yield return 5;
            foreach (var s in _spots.Where(x => x.Kind == "dealer").ToList()) { var m = Staff(Job.Dealer, Chance(.5) ? "person_dealer" : "person_dealer2", s); m.P.Pose = Pose.Deal; Hands(m.P, s.Pos, s.Fwd, null, .05f, true); var near = _spots.Where(x => x.Kind == "poker" && (x.Pos - s.Pos).sqrMagnitude < 9).ToList(); if (near.Count > 0) _shows.Add(new Tables(m.P, s, near, _root)); yield return 6; }
            foreach (var s in _spots.Where(x => x.Kind == "pitboss").ToList()) { Staff(Job.Boss, "person_pitboss", s).P.Arms = Chance(.5) ? Arms.Back : Arms.Front; yield return 7; }
            foreach (var s in _spots.Where((x, i) => x.Kind == "security").Where((x, i) => i % 2 == 0 || Floors.Now > 1 /* two are needed to lead somebody away */).ToList()) { Staff(Job.Guard, "person_guard", s).P.Arms = Chance(.6) ? Arms.Front : Arms.Back; yield return 8; }
            foreach (var s in _spots.Where(x => x.Kind == "waitress").Where((x, i) => i % 2 == 0).ToList()) { var m = Staff(Job.Waitress, "person_waitress", s); m.P.Arms = Arms.Tray; m.P.Hold(Tray(), true, Vector3.up * .035f); yield return 9; }
            int guests = _spots.Count(x => x.H > 0 || x.At != null) < 60 || Floors.Now > 1 ? count : Guests; foreach (var s in _spots.Where(x => x.At != null && Alone(x.At)).ToList()) if (Chance(.85)) { guests--; Take(Guest(World.Spawn.Pos), x => x == s, true); } for (int i = 0; i < guests; i++) { var g = Guest(World.Spawn.Pos); double r = R.NextDouble(); if (!(r < .58 ? Take(g, Game, true) : r < .75 ? Take(g, Rest, true) : r < .82 ? Take(g, Chat, true) : r < .85 && Take(g, Line, true))) { g.P.T.position = Free(null); g.Wait = Rnd(0, 6); } else g.Wait *= Rnd(.05f, 1); yield return 10; }
        }
        public static void Stop() { FansEnd(); foreach (var g in _all) Leave(g); foreach (var s in _shows) s.Clear(); _shows.Clear(); foreach (var g in _all) g.P.Remove(); _all.Clear(); _spots.Clear(); if (_root != null) UnityEngine.Object.Destroy(_root.gameObject); _root = null; }
        /// <summary>A second table of a game for one player: guests play there, and get up when the player comes.</summary>
        /// <summary>The guests who sit at a game now.</summary>
        internal static IEnumerable<Person> Sitting(Station s) { if (_tables.TryGetValue(s, out var l)) foreach (var x in l) if (x.By != null && x.By.There) yield return x.By.P; }
        private static bool Alone(Station s) => s.Plot.extra && (s.Plot.kind == "pazaak" || s.Plot.kind == "scoundrel");
        private static void Shows(Vector3 eye) { foreach (var t in _tables) if (Alone(t.Key)) { var s = t.Key; var d = Floor(s.Root.position - eye); bool on = s.Visitor != null; float reach = on ? 14 : 11; var by = t.Value.Count > 0 ? t.Value[0].By : null; s.ShowFor(!s.Seated && by != null && by.There && by.P.AtDesk && !by.Held && !Friends.Owned(s) && d.sqrMagnitude < reach * reach && (on || Vector3.Dot(d, Stage.Cam.transform.forward) > 0) ? by.P : null); } }
        private static Vector3 Floor(Vector3 p) { p.y = 0; return p; }
        private static Member New(string model, Vector3 at, float yaw, Job job, Color? top = null, Color? legs = null) { int seed = _made++ * 31 + 7 + _evening * 4096; var m = new Member { Seed = seed, P = Person.Make(model, _root, at, yaw, seed, top ?? (job == Job.Guest ? Floors.Evening(seed, false) : null), legs ?? (job == Job.Guest ? Floors.Evening(seed, true) : null)), JobNo = (int)job, Wait = Rnd(1, 9), Luck = Rnd(.2f, 1) }; m.P.Guide = Steer; m.Last = at; _all.Add(m); return m; }
        private static Member Staff(Job job, string model, Spot s, Color? top = null, Color? legs = null) { var m = New(model, s.Pos, s.Yaw, job, top, legs); s.By = m; m.Seat = m.Home = s; m.There = true; return m; }
        private static Member Guest(Vector3 at) { var g = New(Models[R.Next(Models.Length)], at, Rnd(0, 360), Job.Guest); double r = R.NextDouble(); g.P.Arms = r < .5 ? Arms.Hang : r < .68 ? Arms.Glass : r < .8 ? Arms.Phone : r < .9 ? Arms.Front : Arms.Hip; g.P.Easy = true; if (g.P.Arms == Arms.Glass) g.P.Hold(Kit.Model("glass", null), false, Vector3.down * .02f); return g; }
        private static Mesh _disc;
        private static GameObject Tray()
        {
            var t = new GameObject("tray"); var d = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(d.GetComponent<Collider>()); d.transform.SetParent(t.transform, false); d.transform.localScale = new Vector3(.36f, .008f, .36f); var m = new Material(Kit.Shader); m.SetColor("_BaseColor", Pal.Hex("#2A2422")); d.GetComponent<MeshRenderer>().sharedMaterial = m;
            for (int i = 0; i < 3; i++) Kit.Model("glass", t.transform, Quaternion.Euler(0, i * 120, 0) * new Vector3(0, .008f, .1f)); return t;
        }

        // ---- places

        /// <summary>One chair of every table stays free for the player.</summary>
        private static bool Spare(Station s) { if (!s.Open || !_tables.TryGetValue(s, out var l)) return true; int n = 0; foreach (var p in l) if (p.By == null) n++; foreach (var p in l) if (p.By == null && s is Games.Blackjack && Playered(s, p)) n--; return n > 1; }
        private static bool Playered(Station s, Spot p) { int k = s.Chairs.FindIndex(c => c != null && Flat(c.position - p.Pos) < .04f); return s.Seated && k == s.PlayerSeat || Friends.Has(s, k); }
        private static bool Game(Spot s) => s.At != null && (!s.At.Seated || s.At is Games.Blackjack) && Spare(s.At) && !(s.At is Games.Blackjack && Playered(s.At, s)) && s.At.Root.gameObject.activeInHierarchy; private static bool Rest(Spot s) => s.H > .1f && s.At == null; private static bool Line(Spot s) => s.Kind == "queue"; private static bool Chat(Spot s) => s.Kind == "chat";
        private static bool Take(Member g, Func<Spot, bool> which, bool now = false)
        {
            for (int n = 0; n < 8; n++)
            {
                var all = _spots.Where(s => s.By == null && which(s)).ToList(); if (all.Count == 0) return false; if (which == Game && Chance(.2)) { var side = all.Where(s => Alone(s.At)).ToList(); if (side.Count > 0) all = side; } Spot pick; if (which == Game && Chance(.5)) { var m = all.Where(s => s.Kind == "slot").ToList(); if (m.Count > 0) all = m; }
                if (all[0].Kind == "queue") pick = all.OrderBy(s => (s.Pos - World.Points.cage.Clerk).sqrMagnitude).First();
                else { var mates = all.Where(s => s.Kind != "slot" && _spots.Any(o => o.By != null && o != s && o.At == s.At && o.Kind == s.Kind && (o.Pos - s.Pos).sqrMagnitude < 1.4f)).ToList(); pick = mates.Count > 0 && Chance(.45) ? Any(mates) : Any(all); /* people like company */ }
                if (now) { pick.By = g; g.Seat = pick; g.There = true; g.P.T.SetPositionAndRotation(pick.Pos, Quaternion.Euler(0, pick.Yaw, 0)); Settle(g); return true; }
                var before = Before(pick, g, out _); if (!before.HasValue) continue; pick.By = g; g.Seat = pick; if (Go(g, before.Value, () => Arrive(g))) return true; Leave(g); return false;
            }
            return false;
        }
        private static void Leave(Member g) { if (g.There) (g.Seat?.At as Games.Slot)?.GuestGone(); var at = g.Seat?.At; if (at != null && at.Visitor == g.P) at.ShowFor(null); /* before the body goes, or the game at the side table plays on with nobody */ if (g.Seat != null && g.Seat.By == g) g.Seat.By = null; g.Seat = null; g.There = false; }
        /// <summary>The free floor from which a chair is reached (or where to go after getting up), and the side with room for the turn.</summary>
        private static Vector3? Before(Spot s, Member g, out int side)
        {
            side = 0; if (s.H < .1f) return s.Pos; var f = s.Fwd; var r = Quaternion.Euler(0, 90, 0) * f; float best = 0; foreach (int k in new[] { -1, 1 }) { var q = s.Pos + r * (k * .4f) - f * .12f; float d = 9; foreach (var o in Person.All) if (o != g?.P && o.Go != null) d = Mathf.Min(d, (o.T.position - q).sqrMagnitude); if (World.Inside(q)) d = 0; if (d > .3f && d > best) { best = d; side = k; } }
            if (s.Kind == "lounge" || s.Kind == "slotwait") foreach (var t in new[] { s.Pos + f * .62f, s.Pos + f * .5f + r * .4f, s.Pos + f * .5f - r * .4f, s.Pos + f * .85f, s.Pos + f * .35f + r * .8f, s.Pos + f * .35f - r * .8f }) if (World.Free(t) && !Crowded(t, g?.P, .5f)) { side = 0; return t; } /* a sofa is reached from the front */
            foreach (var t in new[] { s.Pos - f * .62f + r * side * .2f, s.Pos - f * .62f, s.Pos - f * .8f, s.Pos - f * .5f + r * .5f, s.Pos - f * .5f - r * .5f, s.Pos + r * .75f, s.Pos - r * .75f }) if (World.Free(t) && !Crowded(t, g?.P, .5f)) return t; return null;
        }
        private static bool Crowded(Vector3 p, Person me, float reach) { foreach (var o in Person.All) if (o != me && o.Go != null && o.Go.activeInHierarchy && !o.Walking && Flat(o.T.position - p) < reach * reach) return true; foreach (var g in _all) if (g.P != me && g.P.Walking && (g.Goal - p).sqrMagnitude < reach * reach) return true; return false; }
        private static float Flat(Vector3 d) => d.x * d.x + d.z * d.z;
        /// <summary>A free piece of floor where nobody stands in the way, near a point or anywhere.</summary>
        private static Vector3 Free(Vector3? near, float reach = 2)
        {
            for (int i = 0; i < 60; i++) { Vector3 p; if (near.HasValue) p = near.Value + new Vector3(Rnd(-reach, reach), 0, Rnd(-reach, reach)); else { var zs = Floors.Zones; var z = zs[R.Next(zs.Length)]; if (z.id == "corridor" && Chance(.7)) continue; p = new Vector3(Rnd(z.Area.xMin + 1, z.Area.xMax - 1), 0, Rnd(z.Area.yMin + 1, z.Area.yMax - 1)); if (z.id == "cage" && p.z > 19.3f || z.id == "bar" && p.x > 19.2f) continue; } if (World.Free(p) && !Crowded(p, null, .75f) && !Behind(p)) return p; } return Floor(near ?? Floors.Door);
        }
        /// <summary>Inside a pit, on the dealers' side of a table: not for guests.</summary>
        private static bool Behind(Vector3 p) { foreach (var s in GameRoot.Stations) if (s.Dealer != null && (s.Root.position - p).sqrMagnitude < 9) { var l = s.Root.InverseTransformPoint(p); if (l.z > .2f && l.z < 2.4f && Mathf.Abs(l.x) < 2) return true; } return false; }

        private static bool Go(Member g, Vector3 to, Action then)
        {
            if (g.Slow && g.P.Pose != Pose.Sit && Flat(to - g.P.T.position) > 16) { Later(g, to, then); return true; } if (_paths > 0) { g.Asked = true; g.Goal = to; g.Then = then; g.Wait = 0; return true; } g.Asked = false; g.Goal = to; g.Then = then; g.Last = g.P.T.position; g.Stuck = 0; if (g.P.Pose == Pose.Sit) { Rise(g, () => Go(g, to, then)); return true; }
            _paths++; _still.Clear(); foreach (var o in Person.All) if (o != g.P && o.Go != null && !o.Walking && o.Pose != Pose.Sit) _still.Add(Floor(o.T.position)); if (Table != null && g.Seat?.At != Table) _still.AddRange(View()); Clocks[3].Start(); var way = World.Path(g.P.T.position, to, _still); Clocks[3].Stop(); if (way == null) { g.Then = null; return false; } g.P.Walk(way, () => { var t = g.Then; g.Then = null; g.Tries = 0; t?.Invoke(); }); return true;
        }
        // ways that are looked for over several frames, one after the other: people of the guards (Guards.cs) walk through the whole house
        private static readonly List<Member> _searches = new List<Member>(); private static World.Slow _slow; private static Member _slowFor; private static Vector3 _slowTo;
        private static void Later(Member g, Vector3 to, Action then) { if (_slowFor == g && Flat(to - _slowTo) > 1) _slowFor = null; if (!_searches.Contains(g)) _searches.Add(g); g.Asked = true; g.Goal = to; g.Then = then; }
        /// <summary>Goes on with the search. Cells: how many squares of floor in this frame.</summary>
        internal static void Search(int cells)
        {
            if (_searches.Count == 0) return; var g = _searches[0]; if (g.P.Go == null || !g.Asked) { _searches.RemoveAt(0); _slowFor = null; return; } _slow ??= new World.Slow();
            if (_slowFor != g) { _slowFor = g; _slowTo = g.Goal; _still.Clear(); foreach (var o in Person.All) if (o != g.P && o.Go != null && !o.Walking && o.Pose != Pose.Sit) _still.Add(Floor(o.T.position)); if (Table != null && g.Seat?.At != Table) _still.AddRange(View()); _slow.Begin(g.P.T.position, g.Goal, _still); return; }
            _slow.Step(cells); if (!_slow.Done) return; _searches.RemoveAt(0); _slowFor = null; g.Asked = false; var way = _slow.Way; if (way == null || g.P.Pose == Pose.Sit) { g.Then = null; return; } g.Last = g.P.T.position; g.Stuck = 0; way[0] = Floor(g.P.T.position); g.P.Walk(way, () => { var t = g.Then; g.Then = null; g.Tries = 0; t?.Invoke(); });
        }
        internal static void SearchReady() { _slow ??= new World.Slow(); _searches.Clear(); _slowFor = null; }
        private static void Rise(Member g, Action then) { var s = new Spot { Pos = Floor(g.P.T.position), Yaw = g.P.T.eulerAngles.y, H = g.P.SeatHeight }; var to = Before(s, g, out int side); if (!to.HasValue) { g.Wait = 1; g.Goal = Vector3.zero; g.Then = null; return; } g.P.GetUp(to.Value, side, then); }
        private static void Arrive(Member g)
        {
            var s = g.Seat; if (s == null) { g.Wait = 1; return; } if (s.At != null && s.At.Seated && s.At.Plot.kind == "slot") { Leave(g); g.Wait = 0; return; }
            if (s.H > .1f) { Before(s, g, out int side); g.P.SitDown(s.Pos, s.Yaw, s.H, side, () => { g.There = true; Settle(g); }); g.Wait = 99; return; } g.P.Face(s.Yaw); g.There = true; Settle(g);
        }
        /// <summary>The person is where it wanted to be: posture and how long to stay.</summary>
        private static void Settle(Member g)
        {
            var s = g.Seat; g.P.SeatHeight = s.H; g.Next = Rnd(1, 6); if (g.JobNo != (int)Job.Guest) { g.Wait = g.JobNo == (int)Job.Waitress ? Rnd(3, 9) : Rnd(25, 80); return; }
            if (s.H > .1f) g.P.Pose = Pose.Sit; else if (s.At != null) g.P.Pose = s.Kind == "craps" ? Pose.Lean : Pose.Stand; else g.P.Pose = Pose.Stand; if (s.At != null && s.Kind != "slot" && s.Kind != "moneywheel" || s.Kind == "poker" || s.Kind == "bar") Hands(g.P, s.Pos, s.Fwd, s.At, .045f, false); g.Wait = s.At != null ? Rnd(90, 320) : s.Kind == "queue" ? Rnd(8, 18) : s.Kind == "chat" ? Rnd(20, 60) : Rnd(80, 240);
        }

        private static readonly Dictionary<Station, Surface> _tops = new Dictionary<Station, Surface>(); private static readonly Dictionary<string, Surface> _shapes = new Dictionary<string, Surface>(); private static Surface _hallTop, _groundTop;
        /// <summary>Chairs stand so near to the table that arms reach it and knees just fit under the edge.</summary>
        internal static void PullIn(Station s)
        {
            if (s.SeatHeight < .1f || s.Plot.kind == "slot" || s.Plot.kind == "poker" || s.Plot.kind == "keno" || s.Plot.kind == "bingo") return;
            foreach (var c in s.Chairs) if (c != null) { var e = Top(s).Edge(c.position, c.forward, 0); if (e.HasValue) c.position += c.forward * Mathf.Clamp(Mathf.Sqrt(Flat(e.Value - c.position)) - .46f, 0, .18f); }
        }
        /// <summary>The shape of a table of the same kind that was worked out before, also of one on another floor.</summary>
        private static bool Like(string kind, out Surface like) { if (_shapes.TryGetValue(kind, out like)) return true; foreach (var t in _tops) if (t.Key.Plot.kind == kind) { like = t.Value; return true; } return false; }
        private static Surface Top(Station at) { if (at == null) return _hallTop ??= Floors.Now == 1 ? _groundTop ??= new Surface(Stage.Hall.transform, _ => false) : new Surface(Floors.House, f => !f.name.StartsWith("bartop")); if (!_tops.TryGetValue(at, out var top)) { if (Like(at.Plot.kind, out var like) && !FreshTops) return _tops[at] = new Surface(at.Root, like); _tops[at] = top = new Surface(at.Root, t => at.Chairs.Any(c => c != null && t.IsChildOf(c)) || t.GetComponentInParent<SkinnedMeshRenderer>() != null || at.Dealer != null && t.IsChildOf(at.Dealer.T), at.Plot.kind == "craps" ? 1.3f : 1.12f); if (FreshTops && like != null) Debug.Log($"SHAPE {at.Plot.id} {at.Plot.kind}: {top.Unlike(like)}"); /* only while it is being built, later chips may lie on it */ if (like == null && !GameRoot.Stations.Contains(at)) _shapes[at.Plot.kind] = top; } return top; }
        internal static readonly bool FreshTops = Environment.GetEnvironmentVariable("LBC_FRESHTOPS") == "1"; // a check: works every table out and compares it with the shared shape
        /// <summary>Half the way along the edge to the next chair: nobody lays a hand on the hands of the neighbour.</summary>
        private static float Room(Vector3 edge, Vector3 forward, Vector3 body, Station at) { float half = .34f; var r = Vector3.Cross(Vector3.up, forward); foreach (var s in _spots) { float far = Flat(s.Pos - body); if (s.At != at || far < .01f || far > 2.2f || s.H < .1f && s.At == null) continue; var e = Top(at).Edge(s.Pos, s.Fwd, .045f); if (e.HasValue) half = Mathf.Min(half, Mathf.Abs(Vector3.Dot(e.Value - edge, r)) / 2 - .05f); } return Mathf.Max(.1f, half); }
        /// <summary>Lays the hands of somebody on the edge of the table in front.</summary>
        internal static void Hands(Person p, Vector3 body, Vector3 forward, Station at, float inside, bool staff)
        {
            var e = Top(at).Edge(body, forward, inside); if (GameRoot.Testing) Debug.Log($"DESK {(at != null ? at.Plot.id : "hall")} {(staff ? "dealer" : "guest")} edge {(e.HasValue ? $"{(e.Value - Floor(body)).magnitude:0.00} high {e.Value.y:0.000} felt {Top(at).Felt(e.Value, forward):0.00}" : "none")}"); if (!e.HasValue) return; float felt = Top(at).Felt(e.Value, forward); p.Desk(e.Value, forward, staff, felt, at != null && at.Plot.kind == "craps", Room(e.Value, forward, body, at)); if (staff || p.Arms != Arms.Glass) return;
            foreach (float side in new[] { -.24f, -.19f }) { var g = p.OnDesk(side, .06f); g.y = Top(at).At(g); if (g.y > .6f && Mathf.Abs(g.y - e.Value.y) < .12f) { p.PutGlass(Kit.Model("glass", _root), g); return; } }
        }

        // ---- the player

        /// <summary>The player wants to sit here: whoever has the player's chair gets up.</summary>
        public static void FreeSeat(Station s) { if (!_tables.TryGetValue(s, out var l)) return; foreach (var p in l) if (p.By != null && (s.Plot.kind == "slot" || Alone(s) || s.Open && Flat(p.Pos - s.Chairs[s.PlayerSeat].position) < .04f)) { var g = p.By; bool on = !g.P.Walking && (g.P.T.position - p.Pos).sqrMagnitude < 1; Leave(g); g.P.Stop(); if (on) { var at = Before(p, g, out _); g.P.Pose = Pose.Stand; g.P.T.position = at ?? Free(p.Pos, 3); } g.Then = null; g.Asked = false; g.Wait = 0; if (on && !s.Open) Kicked?.Invoke(g); } }
        /// <summary>Chooses the chair the player sits down on: the free one nearest to where the player stands and looks. False if there is none.</summary>
        private static int _only = -1; private static bool _real; /* a test of the rule as players get it */ internal static bool TestOnly(Station s, int seat) { _only = seat; return true; }
        public static bool TakeChair(Station s, Vector3 at, float yaw)
        {
            if (s.Home < 0) s.Home = s.PlayerSeat; if (!s.Open) return true; _tables.TryGetValue(s, out var l); var ahead = Quaternion.Euler(0, yaw, 0) * Vector3.forward; int best = -1; float most = 999; for (int i = 0; i < s.Chairs.Count; i++)
            {
                var c = s.Chairs[i]; if (c == null || Friends.Has(s, i) || _only >= 0 && i != _only) continue; var p = Floor(c.position); Member by = null; if (l != null) foreach (var q in l) if (q.By != null && Flat(q.Pos - p) < .04f) by = q.By; bool sits = by != null && (by.There || by.P.Pose == Pose.Sit); if (!sits) foreach (var o in Person.All) if (o.Go != null && o.Go.activeInHierarchy && !o.Walking && Flat(o.T.position - p) < .06f) sits = true;
                if (sits && (!GameRoot.Testing || _real)) continue; var d = p - Floor(at); float far = d.magnitude, score = far + (far > .3f ? Vector3.Angle(ahead, d) / 60 : 0) + (sits ? 100 : by != null ? 4 : 0); if (score < most) { most = score; best = i; }
            }
            _only = -1; if (best < 0) { Hud.Toast(s.SeatHeight > .1f ? "All chairs are taken. Somebody gets up soon" : "No room at the table. Somebody leaves soon"); Member g = null; if (l != null) foreach (var q in l) if (q.By != null && q.By.There && !q.By.Held && (g == null || q.By.Wait < g.Wait)) g = q.By; if (g != null) g.Wait = Mathf.Min(g.Wait, 4); return false; }
            s.PlayerSeat = best; if (GameRoot.Testing) Debug.Log($"SOAK CHAIR {s.Plot.id} takes {best} of {s.Chairs.Count}, {Mathf.Sqrt(Flat(s.Chairs[best].position - at)):0.0} m away"); return true;
        }
        /// <summary>Guests at a table look up and cheer, others near by turn their heads.</summary>
        public static void Cheer(Station s) { foreach (var g in _all) if (g.Seat?.At == s && g.There) g.P.Feel(Chance(.6) ? Mood.Cheer : Mood.Clap, Rnd(1.4f, 2.6f)); Heads(s.Root.position + Vector3.up * 1.3f, 7, .7); }
        /// <summary>People near a noise look there.</summary>
        internal static void Heads(Vector3 at, float reach, double how) { foreach (var g in _all) if ((g.P.T.position - at).sqrMagnitude < reach * reach && Chance(how)) g.P.LookAt(at, Rnd(1.2f, 3.5f)); }
        /// <summary>The table the player sits at. Guests right beside the player step out of the picture, so nobody blocks the view.</summary>
        public static Station Table; private static Vector3[] _view = new Vector3[0]; private static Station _viewOf; private static int _viewSeat;
        /// <summary>The floor under what the seated player looks through: from the eye to the table and once round it. Nobody walks there.</summary>
        private static Vector3[] View()
        {
            if (_viewOf == Table && _viewSeat == Table.PlayerSeat) return _view; _viewOf = Table; _viewSeat = Table.PlayerSeat; var (eye, look) = Table.Views[0]; var f = World.Footprint(Table.Plot.kind) / 2; Vector3 At(float x, float z) => Floor(Table.Root.TransformPoint(new Vector3(x, 0, z)));
            var l = new List<Vector3> { At(eye.x, eye.z - .3f), At(eye.x, eye.z), At(eye.x - .5f, eye.z), At(eye.x + .5f, eye.z) }; float w = f.x + .35f, d = f.y + .35f; int nx = Mathf.CeilToInt(w * 2 / .7f), nz = Mathf.CeilToInt(d * 2 / .7f);
            for (int i = 0; i <= nx; i++) { float x = -w + 2 * w * i / nx; l.Add(At(x, -d)); l.Add(At(x, d)); } for (int i = 1; i < nz; i++) { float z = -d + 2 * d * i / nz; l.Add(At(-w, z)); l.Add(At(w, z)); } return _view = l.ToArray();
        }

        // ---- walking among people

        /// <summary>Turns the wanted velocity so that nobody is touched: early to the side, slower behind somebody, and never into a body or a table.</summary>
        // everybody's place once a frame: asking the engine for each pair of people was half the cost of the crowd
        private struct Near { public Person P; public Vector3 At, V; public float Room; }
        private static Near[] _near = new Near[160]; private static int _nears, _nearFrame = -1; private static bool _nearOld = true;
        private static void Look() { if (!_nearOld && _nearFrame == Time.frameCount) return; _nearOld = false; _nearFrame = Time.frameCount; _nears = 0; foreach (var o in Person.All) { if (o.Go == null || !o.Go.activeInHierarchy || !Here(o.T.position)) continue; if (_nears == _near.Length) Array.Resize(ref _near, _nears * 2); _near[_nears++] = new Near { P = o, At = o.T.position, V = o.Velocity, Room = o.Pose == Pose.Sit ? .5f : .68f }; } }
        private static Vector3 Steer(Person me, Vector3 want, float dt) { Clocks[2].Start(); try { return Steered(me, want, dt); } finally { Clocks[2].Stop(); } }
        private static readonly Dictionary<Person, (Vector3 at, float t)> _hang = new Dictionary<Person, (Vector3, float)>();
        private static Vector3 Steered(Person me, Vector3 want, float dt)
        {
            var pos = me.T.position; float speed = want.magnitude; if (speed < .001f) return want; var dir = want / speed; var right = new Vector3(dir.z, 0, -dir.x); float push = 0, slow = 1;
            void Mind(Vector3 at, Vector3 v, float room) { var d = at - pos; d.y = 0; float m = d.sqrMagnitude; if (m > 6) return; float ahead = Vector3.Dot(d, dir); if (ahead < -.1f) return; var rel = want - v; float rr = rel.sqrMagnitude, t = rr < .01f ? 0 : Mathf.Clamp(Vector3.Dot(d, rel) / rr, 0, 1.8f); var close = d - rel * t; float miss = close.magnitude; float to = Vector3.Dot(d, right); if (miss < room) { float k = (room - miss) / room * (1.15f - t / 1.8f); push += (to > .06f ? -1 : 1) * k; /* somebody straight ahead is passed on the right */ } if (ahead > 0 && ahead < 1 && Mathf.Abs(to) < .34f && Vector3.Dot(v, dir) > .15f) slow = Mathf.Min(slow, Mathf.Clamp01((ahead - .5f) / .45f)); }
            Look(); int mine = -1; for (int i = 0; i < _nears; i++) { ref var o = ref _near[i]; if (o.P == me) { mine = i; o.At = pos; continue; } if (Escort.Count > 0 && Escort.Contains(o.P) && Escort.Contains(me)) continue; float x = o.At.x - pos.x, z = o.At.z - pos.z; if (x * x + z * z <= 6 && o.P.Go != null) Mind(o.At, o.V, o.Room); } if (_playerWalks) Mind(_player, _playerV, .85f); else if (Table != null && _all.Find(g => g.P == me)?.Seat?.At != Table) foreach (var v in View()) Mind(v, Vector3.zero, .75f);
            if (!_hang.TryGetValue(me, out var h) || Flat(h.at - pos) > .25f) { if (_hang.Count > 300) _hang.Clear(); _hang[me] = (pos, Time.time); } else if (Time.time - h.t > 3 && !Touches(me, pos, pos + want * dt)) { if (mine >= 0) _near[mine].At = pos + want * dt; return want; } // three seconds on one spot, to and fro at the corner of a table: straight along the way now
            var go = (dir + right * Mathf.Clamp(push * 1.5f, -1.3f, 1.3f)).normalized * speed * slow; if (go.sqrMagnitude < .0004f) return Vector3.zero; bool boxed = !World.Free(pos);
            for (int i = 0; i < 9; i++) { float a = (i + 1) / 2 * 28 * (i % 2 == 0 ? 1 : -1) * (push < 0 ? 1 : -1); var v = Quaternion.Euler(0, a, 0) * go * (i > 4 ? .6f : 1); var next = pos + v * dt; if (!boxed && !World.Free(next + v.normalized * .04f)) continue; if (Touches(me, pos, next)) continue; if (mine >= 0) _near[mine].At = next; return v; } return Vector3.zero;
        }
        private static bool Touches(Person me, Vector3 from, Vector3 to)
        {
            for (int i = 0; i < _nears; i++) { ref var o = ref _near[i]; float x = o.At.x - to.x, z = o.At.z - to.z, a = x * x + z * z; if (a < Body * Body && o.P != me && o.P.Go != null && a < Flat(o.At - from) && !(Escort.Count > 0 && Escort.Contains(o.P) && Escort.Contains(me))) return true; } if (_playerWalks) { float a = Flat(_player - to); if (a < .3f && a < Flat(_player - from)) return true; } return false;
        }

        // ---- every frame

        private static void Step(float dt, Vector3 player)
        {
            if (Freeze || GuardTest.Hold) dt = 0; Desks(dt); _paths = 0; _nearOld = true; _playerWalks = Table == null && GameRoot.FreeCam == null; if (dt > 0) _playerV = Vector3.ClampMagnitude((player - _player) / dt, 6); _player = player; var eye = Eye;
            for (int i = 0; i < _all.Count; i++)
            {
                var g = _all[i]; var p = g.P; var at = p.T.position; var gap = at - eye; gap.y = 0; bool near = gap.sqrMagnitude < 1.45f && (Table != null || GameRoot.Mode is MenuMode /* nobody stands in front of the camera of the main menu */); if (p.Go.activeSelf == near) p.Go.SetActive(!near); p.Unseen = !Seen(at, 2.5f); Clocks[1].Start(); p.Tick(dt); Clocks[1].Stop(); if (p.Go == null) continue;
                if (p.Walking) { if ((g.Stuck += dt) > 2.4f) { g.Stuck = 0; float went = Flat(p.T.position - g.Last); g.Last = p.T.position; if (went < .3f) Around(g); /* square metres: less than 55 cm in 2.4 s */ } continue; }
                if (p.Moving) continue; if (g.Asked) { if (_searches.Contains(g)) continue; if (_paths == 0) { var then = g.Then; if (!Go(g, g.Goal, then)) { Leave(g); g.Wait = 1; } } continue; }
                if (g.There && g.Seat?.At is Games.Slot slot) slot.GuestTick(p, dt); if (g.Held || g.Fan) continue; Live(g, dt); g.Wait -= dt; if (g.Wait > 0 || p.Moving || g.Asked) continue; if (g.JobNo == (int)Job.Guest) { if (Playing(g)) g.Wait = .5f; else Decide(g); } else Work(g);
            }
            for (int i = 0; i < _shows.Count; i++) _shows[i].Tick(dt, eye); Shows(eye); Fans();
        }
        /// <summary>Somebody stands in the way for too long: another way, and after three tries another wish.</summary>
        private static void Around(Member g) { if (++g.Tries < 3) { var then = g.Then; if (Go(g, g.Goal, then)) return; } g.P.Stop(); g.Then = null; g.Tries = 0; if (g.JobNo == (int)Job.Guest || g.Seat != g.Home) Leave(g); g.Wait = Rnd(.5f, 2); }

        /// <summary>Small things people do while they stay where they are.</summary>
        private static void Live(Member g, float dt)
        {
            var p = g.P; var s = g.Seat; if (g.JobNo == (int)Job.Guest && _playerWalks && (s == null || s.H < .1f) && s?.At == null && Flat(p.T.position - _player) < .5f) { Leave(g); g.Wait = 2; var to = Aside(p.T.position); if (to.HasValue) Go(g, to.Value, () => g.Wait = Rnd(3, 8)); return; } // makes room for the player
            if ((g.Next -= dt) > 0) return; g.Next = Rnd(2.5f, 8);
            if (g.JobNo == (int)Job.Guest && s != null && g.There)
            {
                if (s.At == null) { var mate = Mate(g); if (mate != null) { bool me = Chance(.5); var a = me ? p : mate.P; var b = me ? mate.P : p; float len = Rnd(2.5f, 6); a.Feel(Mood.Talk, len); a.LookAt(b.HeadAt, len * Rnd(.6f, 1.1f)); b.LookAt(a.HeadAt, len); g.Next = len + Rnd(.2f, 1.2f); mate.Next = g.Next + .3f; if (Chance(.12)) b.Feel(Mood.Clap, 1); } if (p.Arms == Arms.Glass && Chance(.35)) p.Gesture(3); return; }
                if (p.Arms == Arms.Glass && Chance(.2)) p.Gesture(3); if (s.Kind == "keno" || s.Kind == "bingo") p.Gesture(2); if (s.At.Dealer != null && Chance(.3)) p.LookAt(s.At.Dealer.HeadAt, Rnd(1, 3)); else if (Chance(.25)) { var m = Mate(g); if (m != null) { p.LookAt(m.P.HeadAt, 2.5f); p.Feel(Mood.Talk, 2); m.P.LookAt(p.HeadAt, 2); } } return;
            }
            if (g.JobNo == (int)Job.Boss || g.JobNo == (int)Job.Guard) { var o = Any(_all); if (o != g && Flat(o.P.T.position - p.T.position) < 60) p.LookAt(o.P.HeadAt, Rnd(2, 5)); }
        }
        private static Member Mate(Member g) { Member best = null; float d = 1.8f; foreach (var o in _all) if (o != g && o.JobNo == (int)Job.Guest && o.There && o.Seat != null && o.Seat.Kind == g.Seat.Kind && !o.P.Moving) { float q = Flat(o.P.T.position - g.P.T.position); if (q < d) { d = q; best = o; } } return best; }
        private static Vector3? Aside(Vector3 at) { Vector3? best = null; float most = 0; for (int i = 0; i < 12; i++) { var q = at + Quaternion.Euler(0, i * 30, 0) * Vector3.forward * 1.3f; if (!World.Free(q) || Crowded(q, null, .5f)) continue; float d = Flat(q - _player) - Mathf.Abs(Vector3.Dot((q - _player).normalized, Quaternion.Euler(0, Stage.Cam.transform.eulerAngles.y, 0) * Vector3.forward)); if (d > most) { most = d; best = q; } } return best; }

        private static void Decide(Member g)
        {
            var was = g.Seat; if (was != null && was.Kind == "queue") { int at = _spots.Count(s => s.Kind == "queue" && s.By != null && s.Id.Substring(0, 7) == was.Id.Substring(0, 7) && (s.Pos - World.Points.cage.Clerk).sqrMagnitude < (was.Pos - World.Points.cage.Clerk).sqrMagnitude); if (at > 0) { var ahead = _spots.Where(s => s.Kind == "queue" && s.By == null && s.Id.Substring(0, 7) == was.Id.Substring(0, 7) && (s.Pos - World.Points.cage.Clerk).sqrMagnitude < (was.Pos - World.Points.cage.Clerk).sqrMagnitude).OrderByDescending(s => (s.Pos - World.Points.cage.Clerk).sqrMagnitude).FirstOrDefault(); if (ahead == null) { g.Wait = 1; return; } Leave(g); ahead.By = g; g.Seat = ahead; if (!Go(g, ahead.Pos, () => Arrive(g))) Leave(g); g.Wait = 1; return; } if (g.P.Pose == Pose.Stand && !Chance(.7)) { g.P.Gesture(); g.Wait = Rnd(2, 5); return; } }
            if (was != null && was.H > .1f && g.P.Pose == Pose.Sit) { var stand = Before(was, g, out _); if (!stand.HasValue || Person.All.Exists(o => o != g.P && o.Go != null && o.Walking && Flat(o.T.position - stand.Value) < 1)) { g.Wait = 2; return; } /* somebody is walking past: a moment later */ g.Wait = .3f; g.There = false; Rise(g, () => { Leave(g); g.Wait = 0; }); return; } Leave(g); g.Wait = 1.5f; double r = R.NextDouble();
            if (r < .46 && Take(g, Game) || r >= .46 && r < .6 && Take(g, Rest) || r >= .6 && r < .72 && Watch(g) || r >= .72 && r < .78 && Pair(g) || r >= .78 && r < .84 && Take(g, Line) || r >= .97 && Home(g)) return; Go(g, Free(null), () => g.Wait = Rnd(5, 22));
        }
        /// <summary>Looks at a table over the shoulders of the players.</summary>
        private static bool Watch(Member g)
        {
            var busy = _tables.Where(t => t.Key.Plot.kind != "slot" && (t.Key.Seated || t.Value.Count(s => s.By != null && s.By.There) > (Alone(t.Key) ? 0 : 1))).ToList(); if (busy.Count == 0) return false; var pick = Any(busy); var s = Any(pick.Value); if (s == null) return false; var at = s.Pos - s.Fwd * Rnd(.95f, 1.25f) + Quaternion.Euler(0, 90, 0) * s.Fwd * Rnd(-.4f, .4f); if (!World.Free(at) || Crowded(at, g.P, .7f) || (at - Floor(pick.Key.Root.TransformPoint(pick.Key.StandAt))).sqrMagnitude < .8f) return false;
            var look = pick.Key.Root.position + Vector3.up * .9f; g.Tries = 0; return Go(g, at, () => { var d = look - g.P.T.position; g.P.Face(Quaternion.LookRotation(new Vector3(d.x, 0, d.z)).eulerAngles.y); g.P.LookAt(look, 14); g.Wait = Rnd(12, 40); });
        }
        /// <summary>Joins somebody who waits at a chat place, or waits there for company.</summary>
        private static bool Pair(Member g) => Take(g, s => Chat(s) && _spots.Any(o => o != s && Chat(o) && o.By != null && (o.Pos - s.Pos).sqrMagnitude < 2)) || Take(g, Chat);
        /// <summary>Leaves the casino; somebody new comes in. Both only while the player does not watch the door.</summary>
        private static bool Home(Member g) { var door = Floors.Door + new Vector3(Rnd(-1.5f, 1.5f), 0, .6f); if (!World.Free(door)) return false; return Go(g, door, () => { if (Seen(door, 6)) { g.Wait = 0; Leave(g); Go(g, Free(null), () => g.Wait = 2); return; } _all.Remove(g); g.P.Remove(); if (g.Extra) return; var n = Guest(door); n.Wait = .5f; }); }

        private static void Work(Member g)
        {
            g.Wait = Rnd(6, 20); if (g.JobNo == (int)Job.Dealer) return;
            if (g.JobNo == (int)Job.Waitress)
            { // to somebody who sits, then on or back to the station
                Leave(g); if (Chance(.72)) { var who = Any(_all.Where(o => o.JobNo == (int)Job.Guest && o.There && o.Seat?.H > .1f && Flat(o.P.T.position - g.P.T.position) < 200).ToList()); if (who != null) { var s = who.Seat; foreach (float side in new[] { .62f, -.62f, 0 }) { var at = s.Pos - s.Fwd * .72f + Quaternion.Euler(0, 90, 0) * s.Fwd * side; if (!World.Free(at) || Crowded(at, g.P, .5f)) continue; if (Go(g, at, () => { if (who.P.Go == null) { g.Wait = 1; return; } /* the guest went home meanwhile */ var d = who.P.T.position - g.P.T.position; g.P.Face(Quaternion.LookRotation(new Vector3(d.x, 0, d.z)).eulerAngles.y); g.P.LookAt(who.P.HeadAt, 5); g.P.Gesture(); g.P.Feel(Mood.Talk, 2); who.P.LookAt(g.P.HeadAt, 3); g.Wait = Rnd(3, 6); })) return; break; } } } if (Take(g, s => s.Kind == "waitress")) return; g.Wait = 3; return;
            }
            if (g.JobNo == (int)Job.Boss) { if (g.Seat == g.Home && g.There && Chance(.6)) { var at = Free(g.Home.Pos, 2.2f); if ((at - g.Home.Pos).sqrMagnitude > .3f) { g.There = false; Go(g, at, () => { g.P.Face(g.Home.Yaw + Rnd(-70, 70)); g.Wait = Rnd(6, 18); }); } return; } g.Seat = g.Home; g.There = false; Go(g, g.Home.Pos, () => Arrive(g)); return; }
            if (Chance(.4)) { var old = g.Seat; if (Take(g, s => s.Kind == "security" && s != old)) { if (old != null && old.By == g) old.By = null; g.Home = g.Seat; } } else if (g.Seat == null) Take(g, s => s.Kind == "security");
        }

        /// <summary>For test pictures: guests on all free chairs near a point.</summary>
        public static void Fill(Vector3 at, float reach) { if (Person.Always == 20) foreach (var m in _all) if (m.There && m.Seat?.H > .1f && Flat(m.Seat.Pos - at) < reach * reach) { m.P.Arms = Arms.Glass; Settle(m); m.Wait = 999; } foreach (var s in _spots.Where(x => x.By == null && (x.H > .1f || x.At != null) && Flat(x.Pos - at) < reach * reach && x.Kind != "dealer").ToList()) { var g = _all.FirstOrDefault(m => m.JobNo == 0 && !m.Held && !m.Fan && !m.P.Moving && (m.Seat == null || Flat(m.Seat.Pos - at) > reach * reach)); if (g == null) return; Leave(g); g.P.Stop(); g.Then = null; g.Asked = false; g.Seat = s; s.By = g; g.There = true; if (Person.Always == 20) g.P.Arms = Arms.Glass; g.P.T.SetPositionAndRotation(s.Pos, Quaternion.Euler(0, s.Yaw, 0)); Settle(g); g.Wait = 999; } }
        // ---- the check of the test run "-robot life:180"

        private static Member _model;
        /// <summary>For test pictures: a place beside somebody who walks.</summary>
        public static float[] BesideWalker(bool pick) { if (pick || _model?.P.Go == null || !_model.P.Walking) _model = _all.Where(g => g.JobNo == 0 && g.P.Walking && g.P.Velocity.magnitude > .8f && Clear(g.P.T)).OrderBy(g => (g.P.T.position - new Vector3(0, 0, 0)).sqrMagnitude).FirstOrDefault() ?? _model; if (_model == null) return new float[] { 0, 1, 0, 0, 0 }; var t = _model.P.T; var c = t.position + t.right * 2.3f; return new[] { c.x, .95f, c.z, t.eulerAngles.y - 90, 0, 52 }; }
        private static bool Clear(Transform t) { for (float k = .8f; k < 2.6f; k += .3f) if (!World.Free(t.position + t.right * k) || Person.All.Any(o => o.Go != null && o.T != t && Flat(o.T.position - t.position - t.right * k) < .4f)) return false; return true; }
        private static readonly Dictionary<Person, (Vector3 at, float t)> _track = new Dictionary<Person, (Vector3, float)>(); private static readonly HashSet<string> _bad = new HashSet<string>(); private static int _touch, _inside, _stuck, _frames, _most; private static float _walked; private static readonly Dictionary<string, int> _seen = new Dictionary<string, int>();
        public static void Watch(bool first)
        {
            if (first) { _track.Clear(); _bad.Clear(); _touch = _inside = _stuck = _frames = _most = 0; _walked = 0; _seen.Clear(); } _frames++; float dt = Time.deltaTime; var l = Person.All.Where(p => p.Go != null && p.Go.activeInHierarchy).ToList(); _most = Mathf.Max(_most, l.Count);
            for (int i = 0; i < l.Count; i++)
            {
                var p = l[i]; var at = p.T.position; _walked += p.Velocity.magnitude * dt; for (int k = i + 1; k < l.Count; k++) if (Flat(l[k].T.position - at) < .34f * .34f) { _touch++; if (_bad.Count < 12) _bad.Add($"touch {p.Go.name} {p.Pose}{(p.Moving ? "*" : "")} / {l[k].Go.name} {l[k].Pose}{(l[k].Moving ? "*" : "")} at {at.x:0.0},{at.z:0.0}"); }
                if (p.Walking && World.Inside(at)) { _inside++; if (_bad.Count < 12) _bad.Add($"inside furniture at {at.x:0.00},{at.z:0.00}"); }
                if (!p.Walking) { _track.Remove(p); continue; } if (!_track.TryGetValue(p, out var o) || Flat(o.at - at) > .25f) _track[p] = (at, 0); else { float t = o.t + dt; _track[p] = (o.at, t); if (t > 9 && t - dt <= 9) { _stuck++; _bad.Add($"stuck at {at.x:0.0},{at.z:0.0} {p.Go.name} {p.Velocity.magnitude:0.00} m/s, near {string.Join(", ", l.Where(q => q != p && Flat(q.T.position - at) < 1).Select(q => q.Go.name + " " + q.Pose + (q.Walking ? " walks" : "") + (q.T.position - at).ToString("0.0")))}"); } }
            }
            if (_frames % 30 == 0) foreach (var g in _all.Where(x => x.JobNo == 0)) { string k = g.P.Moving ? "on the way" : g.Seat != null && g.There ? g.Seat.Kind : "standing"; _seen[k] = _seen.TryGetValue(k, out int n) ? n + 1 : 1; }
        }
        public static int Report()
        {
            float s = Mathf.Max(1, _frames / 30); Debug.Log($"SOAK LIFE {s:0} seconds, {_all.Count} people of the crowd, {_most} with all staff, {_walked:0} m walked; overlaps {_touch} (person pairs x pictures), in furniture {_inside}, stuck {_stuck}"); Debug.Log("SOAK LIFE on average: " + string.Join(", ", _seen.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value / s:0.0}"))); foreach (var b in _bad) Debug.Log("SOAK LIFE " + b);
            var far = _tables.SelectMany(t => t.Value).Concat(_spots.Where(x => x.At == null && x.Kind != "dealer")).Where(x => World.FloorOf(x.Pos.x) == Floors.Now - 1 && (Before(new Spot { Pos = x.Pos, Yaw = x.Yaw, H = x.H, Kind = x.Kind }, null, out _) is Vector3 b ? World.Path(Floors.Door, b) == null : x.By == null)).ToList(); if (far.Count > 0) Debug.Log($"SOAK LIFE {far.Count} places cannot be reached: " + string.Join(", ", far.Select(x => (x.At != null ? x.At.Plot.id : x.Id) + (Before(new Spot { Pos = x.Pos, Yaw = x.Yaw, H = x.H, Kind = x.Kind }, null, out _) == null ? " (no floor)" : " (no way)")))); return (_touch > 0 ? 1 : 0) + (_inside > 0 ? 1 : 0) + (_stuck > 0 ? 1 : 0);
        }
    }
}
