using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>Everybody and everything that sees, and what they do when the house gives an order.</summary>
    public static partial class GuestMob
    {
        /// <summary>One pair of eyes: a camera, a person of the crowd, or a person who stands still (dealer, cashier).</summary>
        private sealed class Watcher { public Observer O; public Person P; public Crowd.Member M; public Transform Barrel; public Renderer Lamp; public float Base, Yaw, Phase; public GoalKind Doing; public string Told = ""; public Suit By; }
        /// <summary>Somebody in a good suit. Walks, never runs.</summary>
        private sealed class Suit { public Crowd.Member M; public Vector3 To; public float Again, Near; public bool Leaves; }
        private static readonly List<Watcher> _eyes = new List<Watcher>(); private static readonly List<Suit> _suits = new List<Suit>(); private static GameObject _things; private static Material _red, _dim; private static int _order, _graves; private static bool _polite;

        // the ceiling cameras of the hall (tools\blender\hall_scene.py, small_things); every second one works: a small red light and a barrel that turns
        private static readonly float[] Domes = { 1.75f, 5.20f, -23.60f, -11.38f, 6.70f, -4.00f, -8.12f, 6.70f, 2.40f, -8.12f, 6.70f, -13.60f, -4.88f, 6.70f, 8.80f, -4.88f, 6.70f, -7.20f, -1.62f, 6.70f, -0.80f, -1.62f, 6.70f, -16.80f, 1.62f, 6.70f, 5.60f, 1.62f, 6.70f, -10.40f, 4.88f, 6.70f, -4.00f, 8.12f, 6.70f, 2.40f, 8.12f, 6.70f, -13.60f, 11.38f, 6.70f, 8.80f, 11.38f, 6.70f, -7.20f, -22.66f, 4.00f, -2.55f, -22.66f, 4.00f, -17.09f, -19.97f, 4.00f, 3.27f, -19.97f, 4.00f, -11.27f, -17.28f, 4.00f, 9.09f, -17.28f, 4.00f, -5.45f, -14.59f, 4.00f, 0.36f, -14.59f, 4.00f, -14.18f, 14.59f, 3.95f, -17.33f, 17.28f, 3.95f, -12.00f, 19.97f, 3.95f, -6.67f, 22.66f, 3.95f, -14.67f, 14.59f, 3.95f, -1.33f, 17.28f, 3.95f, 4.00f, 19.97f, 3.95f, 9.33f, 22.66f, 3.95f, 1.33f, -19.20f, 4.02f, 13.10f, -9.60f, 4.02f, 13.10f, 0.00f, 4.02f, 13.10f, 9.60f, 4.02f, 13.10f, 19.20f, 4.02f, 13.10f, -19.50f, 3.55f, 20.52f, -16.50f, 3.55f, 26.84f, -13.50f, 3.55f, 17.36f, -10.50f, 3.55f, 23.68f, -1.75f, 4.22f, 20.52f, 1.75f, 4.22f, 26.84f, 5.25f, 4.22f, 17.36f };
        private static readonly string[] Bosses = { "Mr. Hale", "Mrs. Dunn", "Mr. Pike", "Ms. Frost", "Mr. Abbott", "Mrs. Crane" }, Guards = { "Cole", "Webb", "Marsh", "Tate", "Boyd", "Finch", "Rudd" }, Waiters = { "Dora", "June", "Nell", "Faye" };

        /// <summary>Where the ways out are on the present floor. Those that are not here work anywhere.</summary>
        public static readonly Dictionary<string, Vector3> Spots = new Dictionary<string, Vector3>(); private static readonly (string id, float x, float z)[] Wished = { ("main_door", 0, -28.4f), ("side_door", -23.2f, 13), ("kitchen", 17.9f, 13.1f), ("laundry", 23.2f, -18.2f), ("lights", -23.2f, -19), ("driver", 5.6f, -28.2f), ("coats", -6.2f, -22), ("band", 23, -23), ("flowers", -23, 29), ("washroom", 8.1f, 13.1f), ("bag", 14.2f, -14) };

        private static void Watchers(bool more = false)
        {
            if (!more) { Unwatch(); _things = new GameObject("Mob"); Doors(); _eyesOn.Clear(); } if (!more) foreach (var (id, x, z) in Wished) { var want = new Vector3(x, 0, z); var best = want; float d = 1e9f; for (float a = -2; a <= 2; a += .25f) for (float b = -2; b <= 2; b += .25f) { var q = want + new Vector3(a, 0, b); if (World.ZoneAt(q) != null && World.Free(q) && a * a + b * b < d) { d = a * a + b * b; best = q; } } Spots[id] = best; }
            if (_red == null) { _red = new Material(Kit.Shader); _red.SetColor("_BaseColor", new Color(1, .06f, .03f)); if (_red.HasProperty("_EmissionColor")) _red.SetColor("_EmissionColor", new Color(4, .1f, .05f)); _dim = new Material(Kit.Shader); _dim.SetColor("_BaseColor", new Color(.03f, .03f, .035f)); }
            var old = _mob.Observers.Where(o => !more || _eyes.All(e => e.O != o)).ToList(); Watcher Take(EyeKind kind, string name, double skill, Vector3 at, float yaw, string plot = null) { var o = old.FirstOrDefault(x => x.Kind == kind && (plot == null || x.PlotId == plot)); if (o != null) old.Remove(o); else o = _mob.AddObserver(kind, name, skill, at.x, at.z, yaw, plot); var w = new Watcher { O = o, Yaw = yaw, Base = yaw }; _eyes.Add(w); return w; }
            var domes = Domes_(); for (int i = 0, n = 0; i < domes.Length / 3; i++) if (i % 2 == 0)
                { var at = new Vector3(domes[i * 3], domes[i * 3 + 1] - .1f, domes[i * 3 + 2]); if (Floors.Now > 1) Bit(PrimitiveType.Sphere, _things.transform, at + Vector3.up * .1f, new Vector3(.24f, .16f, .24f), _dim); var w = Take(EyeKind.Camera, "Camera " + ++n, .6, at, i * 137 % 360); w.Phase = i; var b = Bit(PrimitiveType.Cylinder, _things.transform, at, new Vector3(.05f, .07f, .05f), _dim); b.name = "barrel"; w.Barrel = new GameObject("camera " + n).transform; w.Barrel.SetParent(_things.transform); w.Barrel.position = at; b.transform.SetParent(w.Barrel, false); b.transform.localPosition = new Vector3(0, 0, .06f); b.transform.localRotation = Quaternion.Euler(90, 0, 0); var l = Bit(PrimitiveType.Sphere, w.Barrel, Vector3.zero, Vector3.one * .035f, _red); l.transform.localPosition = new Vector3(0, -.04f, .1f); w.Lamp = l.GetComponent<Renderer>(); }
            int bo = 0, gu = 0, wa = 0; foreach (var g in Crowd.Everybody) { string job = Crowd.JobOf(g); if (job == "guest") continue; var t = g.P.T; var w = job == "boss" ? Take(EyeKind.PitBoss, Bosses[bo++ % Bosses.Length], .72, t.position, t.eulerAngles.y) : job == "guard" ? Take(EyeKind.Guard, Guards[gu++ % Guards.Length], .5, t.position, t.eulerAngles.y) : job == "waitress" ? Take(EyeKind.Waiter, Waiters[wa++ % Waiters.Length], .3, t.position, t.eulerAngles.y) : null; if (w == null) continue; w.P = g.P; w.M = g; }
            foreach (var s in GameRoot.Stations) if (s.Dealer != null && World.FloorOf(s.Plot.Pos.x) == Floors.Now - 1) Take(EyeKind.Dealer, "The dealer", .4, s.Dealer.T.position, s.Dealer.T.eulerAngles.y, s.Plot.id).P = s.Dealer; if (_mode?.Door != null && Floors.Now == 1) Take(EyeKind.Doorman, "The doorman", .5, _mode.Door.T.position, _mode.Door.T.eulerAngles.y).P = _mode.Door;
            for (int i = 0; i < 2; i++) { var g = SomeGuest(); if (g != null) { var w = Take(EyeKind.Scout, "Somebody near you", .85, g.P.T.position, 0); w.P = g.P; w.M = g; } } foreach (var o in old) _mob.RemoveObserver(o.Id);
        }
        /// <summary>Who hunts has no figure yet when the hunt begins or a save is loaded. He must not reach the player from the place where he stood before.</summary>
        private static void SuitsAway() { foreach (var w in _eyes) if (w.By == null && (w.O.Goal.Kind == GoalKind.Approach || w.O.Goal.Kind == GoalKind.Search)) _mob.MoveObserver(w.O.Id, 9999, 9999, 0); }
        /// <summary>For the test: the suits were one step away when the game was saved.</summary>
        internal static void TestClose() { var me = _mode.Place; foreach (var o in Mob.Observers.Where(o => o.Goal.Kind == GoalKind.Approach || o.Goal.Kind == GoalKind.Search).ToList()) Mob.MoveObserver(o.Id, me.x + 1, me.z, -90); }
        private static GameObject Bit(PrimitiveType kind, Transform to, Vector3 at, Vector3 size, Material m) { var g = GameObject.CreatePrimitive(kind); UnityEngine.Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(to, false); g.transform.localPosition = at; g.transform.localScale = size; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g; }
        private static Crowd.Member SomeGuest() { var l = Crowd.Everybody.Where(g => Crowd.JobOf(g) == "guest" && !g.Extra && !g.Held && _eyes.All(e => e.M != g)).ToList(); return l.Count == 0 ? null : l[UnityEngine.Random.Range(0, l.Count)]; }
        private static void Unwatch() { foreach (var w in _eyes) if (w.M != null && w.Doing != GoalKind.Work) Crowd.Release(w.M, false); foreach (var s in _suits) if (s.M.P.Go != null) { s.M.P.Speed = 1.15f; Crowd.Dismiss(s.M); } _suits.Clear(); _eyes.Clear(); if (_things != null) UnityEngine.Object.Destroy(_things); _things = null; }

        private static void Cameras(float dt)
        {
            var me = _mode.Place; float t = Time.time; bool blink = t % .6f < .3f; for (int i = 0; i < _eyes.Count; i++)
            {
                var w = _eyes[i]; if (w.Barrel == null) continue; var at = w.Barrel.position; bool on = w.O.Goal.Kind == GoalKind.WatchPerson && (w.O.Goal.Player == Me || w.O.Goal.Player == 0) && Where == MobPlace.Floor; float want = on ? Mathf.Atan2(me.x - at.x, me.z - at.z) * Mathf.Rad2Deg : w.Base + Mathf.Sin(t * .22f + w.Phase) * 70; w.Yaw = Mathf.MoveTowardsAngle(w.Yaw, want, dt * (on ? 80 : 25)); if ((at - me).sqrMagnitude > 400) continue;
                float down = on ? Mathf.Clamp(Mathf.Atan2(at.y - 1.5f, Mathf.Max(.5f, new Vector2(me.x - at.x, me.z - at.z).magnitude)) * Mathf.Rad2Deg, 10, 80) : 32; w.Barrel.rotation = Quaternion.Euler(down, w.Yaw, 0); if (on && w.Lamp.enabled != blink) w.Lamp.enabled = blink; else if (!on && !w.Lamp.enabled) w.Lamp.enabled = true;
            }
        }

        /// <summary>Five times a second: the library learns where everybody stands, and everybody learns what the house wants of them.</summary>
        private static void Watch(Vector3 home, bool homeBusy)
        {
            var m = Mob; for (int i = 0; i < _eyes.Count; i++)
            {
                var w = _eyes[i]; int who = Aim(w, home, homeBusy, out var me, out bool busy); if (w.Barrel != null) { m.MoveObserver(w.O.Id, w.Barrel.position.x, w.Barrel.position.z, w.Yaw); continue; }
                var goal = w.O.Goal.Kind; bool hunting = (goal == GoalKind.Approach || goal == GoalKind.Search) && _mob.HuntFor(who) != null; if (hunting && w.By == null) { if (Time.frameCount == _fetched) { m.MoveObserver(w.O.Id, 9999, 9999, 0); /* his figure comes in the next picture; until then he is nowhere, or he would catch from the place of the guard he stands in for */ continue; } _fetched = Time.frameCount; _look = Mathf.Min(_look, .05f); MobClock.Lap("watchers"); Crowd.AtFloor(me, () => w.By = Fetch(me)); MobClock.Lap("a suit comes"); } else if (!hunting && w.By != null) { w.By.Leaves = true; w.By = null; }
                if (w.By != null) { if (w.By.M.P.Go == null) { _suits.Remove(w.By); w.By = null; continue; } Chase(w.By, w.O, me, busy); var p = w.By.M.P.T; var at = p.position; if (busy) { var d = at - me; d.y = 0; if (d.magnitude < 1.7f) at = me + (d.sqrMagnitude < .01f ? Vector3.forward : d.normalized) * 1.7f; /* they wait for the end of the round */ if (d.magnitude < 2.4f && who == Me && !_polite) { _polite = true; Note(Icon.Clock, "They let you finish your round. They are polite."); } } var to = me - at; m.MoveObserver(w.O.Id, at.x, at.z, Mathf.Abs(Mathf.DeltaAngle(p.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)) < 100 ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : p.eulerAngles.y); continue; }
                if (w.P?.Go == null) { if (w.O.Kind == EyeKind.Scout && SomeGuest() is Crowd.Member g) { w.M = g; w.P = g.P; w.Doing = GoalKind.Work; } else m.MoveObserver(w.O.Id, 9999, 9999, 0); continue; }
                var t = w.P.T; var stand = t.position; if (w.O.Kind == EyeKind.Guard) { var d = stand - me; d.y = 0; if (d.magnitude < 1.7f) stand = me + (d.sqrMagnitude < .01f ? Vector3.forward : d.normalized) * 1.7f; /* a guard beside the player would end a hunt in the moment it begins */ } m.MoveObserver(w.O.Id, stand.x, stand.z, t.eulerAngles.y); if (w.M != null) Job(w, goal, me);
            }
            if (!homeBusy) _polite = false; for (int i = _suits.Count - 1; i >= 0; i--) { var s = _suits[i]; if (!s.Leaves) continue; _suits.RemoveAt(i); if (s.M.P.Go != null) { s.M.P.Speed = 1.15f; Crowd.Dismiss(s.M); } }
        }
        /// <summary>Guards go to their door, scouts sit down near; with the work done they go back to their own.</summary>
        private static void Job(Watcher w, GoalKind goal, Vector3 me)
        {
            if (goal == w.Doing) return; if (w.Doing != GoalKind.Work) { w.Doing = GoalKind.Work; Crowd.Release(w.M, false); return; } if (w.M.Held) return;
            if (goal == GoalKind.GuardDoor && Spots.TryGetValue(w.O.Goal.ExitId, out var door)) { var at = Crowd.Beside(door, 0, .7f, w.M) ?? door; Crowd.Keep(w.M); if (Crowd.Send(w.M, at, () => { var d = Vector3.zero - at; w.P.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); w.P.Arms = Arms.Front; })) w.Doing = goal; else Crowd.Release(w.M, false); }
            else if (goal == GoalKind.SitNear) { w.Doing = goal; if (_aim != Me || _mode.At == null || !Crowd.SitBy(w.M, _mode.At)) { Crowd.Keep(w.M); var at = Crowd.Beside(me, _mode.Yaw, 2.2f, w.M); if (at.HasValue) Crowd.Send(w.M, at.Value, () => { var d = _mode.Place - w.P.T.position; w.P.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); w.P.LookAt(_mode.Place + Vector3.up * 1.6f, 4); }); } }
        }
        private static int _fetched; private static Suit Fetch(Vector3 me) { var g = Crowd.Bring("person_pitboss", 9100 + _suits.Count * 17, "The good suit", Pal.Hex("#15161C"), Pal.Hex("#15161C"), _suits.Count % 2 == 0 ? Pal.Hex("#1B1410") : Pal.Hex("#8C8A86"), me); g.P.T.position = Crowd.Far(me); g.P.Arms = Arms.Front; g.P.Speed = 1.5f; var s = new Suit { M = g }; _suits.Add(s); return s; }
        private static void Chase(Suit s, Observer o, Vector3 me, bool busy)
        {
            var at = s.M.P.T.position; s.Again -= Beat; s.M.P.Speed = 1.5f * Mayhem.SpeedAt(at); var d = me - at; d.y = 0; float far = d.magnitude; if (o.Goal.Kind == GoalKind.Approach)
            {
                if (far < 2.1f) { s.Near += Beat; s.M.P.LookAt(me + Vector3.up * 1.5f, 1); if (!busy && s.Near > 1.6f) { int whom = o.Goal.Player == 0 ? Me : o.Goal.Player; Do(m => { m.Caught(whom); return 0; }); return; } /* on a table or behind a chair: they do not climb, they wait with an open hand */ if (far > 1.1f && !busy) Crowd.Nudge(s.M, at + d.normalized * Mathf.Min(.8f, far - .9f)); return; }
                s.Near = 0; var to = new Vector3((float)o.Goal.X, 0, (float)o.Goal.Z); if (s.Again <= 0 && (!s.M.P.Walking || (to - s.To).sqrMagnitude > 1.4f)) { s.To = to; s.Again = far > 9 ? 2.6f : 1.1f; MobClock.Lap("watchers"); Crowd.Send(s.M, Crowd.Beside(to, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg, .8f, s.M) ?? to, null); MobClock.Lap("the way of a suit"); } return;
            }
            s.Near = 0; if (s.Again > 0 || s.M.P.Walking) return; s.Again = UnityEngine.Random.Range(2.5f, 5); if (o.Goal.Place == MobPlace.Washroom) { if ((at - Spots["washroom"]).sqrMagnitude > 3) Crowd.Send(s.M, Spots["washroom"], null); return; } for (int i = 0; i < 12; i++) { var q = new Vector3((float)o.Goal.X, 0, (float)o.Goal.Z) + new Vector3(UnityEngine.Random.Range(-7f, 7), 0, UnityEngine.Random.Range(-7f, 7)); if (World.ZoneAt(q) == null || !World.Free(q)) continue; MobClock.Lap("watchers"); Crowd.Send(s.M, q, null); MobClock.Lap("the way of a suit"); return; }
        }

        // ---- orders

        private enum Offer { None, Drink, Dinner } private static Offer _offer; private static float _offerT; private static Watcher _waiter; private static string _shuffle; public static decimal Limit = decimal.MaxValue;
        /// <summary>The dealer has been told to shuffle early at this table.</summary>
        public static bool WantsShuffle(string plot) { if (!On || _shuffle != plot) return false; _shuffle = null; return true; }
        private static Watcher Of(int id) => _eyes.FirstOrDefault(w => w.O.Id == id);
        private static void Orders()
        {
            if (!On) return; var m = Mob; for (int i = 0; i < m.Orders.Count; i++)
            {
                var o = m.Orders[i]; if (o.Number <= _order) continue; _order = o.Number; if (o.Player != Me && o.Player != 0) { FarOrder(o); continue; } Count(o.Kind); var w = o.ObserverId == 0 ? null : Of(o.ObserverId);
                switch (o.Kind)
                {
                    case OrderKind.TakeNote: if (w?.P?.Go != null && !w.P.Moving) { Turn(w.P); w.P.LookAt(_mode.Place + Vector3.up * 1.5f, 4); w.P.Gesture(2); } break;
                    case OrderKind.TurnCamera: if (w?.Barrel != null) Sound.Play("blip", w.Barrel.position, .5f, .6f); break;
                    case OrderKind.FreeDrink: if (Remote) { if (_offer == Offer.None && Where == MobPlace.Floor) { _offer = Offer.Drink; _offerT = 12; } break; } if (w?.M != null && !w.M.Held && w.P.Go != null && _offer == Offer.None && Where == MobPlace.Floor) { var at = Crowd.Beside(_mode.Place, _mode.At != null ? _mode.At.Root.eulerAngles.y + 120 : _mode.Yaw, 1.1f, w.M); if (at.HasValue) { Crowd.Keep(w.M); _waiter = w; if (!Crowd.Send(w.M, at.Value, () => { if (_waiter != w) return; Turn(w.P); w.P.Gesture(); if ((w.P.T.position - _mode.Place).sqrMagnitude < 9) { _offer = Offer.Drink; _offerT = 12; } else Send(); })) Send(); } } break;
                    case OrderKind.ShuffleEarly: _shuffle = o.PlotId; break;
                    case OrderKind.LowerLimit: if (_mode.At != null) Limit = Math.Max(10, Math.Ceiling(_most * (decimal)o.Factor)); break;
                    case OrderKind.LimitBack: Limit = decimal.MaxValue; break;
                    case OrderKind.Invite: _offer = Offer.Dinner; _offerT = 180; if (w?.P?.Go != null && !w.P.Moving) Turn(w.P); break;
                    case OrderKind.StopSmiling: Crowd.Heads(_mode.Place + Vector3.up * 1.5f, 9, .8); break;
                    case OrderKind.Approach: Sound.Play("door", null, .5f, .7f); Sound.Duck = .3f; break;
                    case OrderKind.BringDown: Bring(); break;
                    case OrderKind.LightsOut: Sound.Play("wheel_tick", null, 1, .4f); break;
                    case OrderKind.Caught: if (_offer != Offer.None) Send(); Sound.Play("door", null, .8f, .6f); break;
                }
                MobClock.Lap(o.Kind);
            }
            for (int i = 0; i < m.News.Count; i++) { var n = m.News[i]; if (n.Number <= _news) continue; _news = n.Number; if (n.Player == Me || n.Player == 0) Note(n.Icon, n.Text, n.Delta); } if (m.Graves.Count > _graves) { _graves = m.Graves.Count; if (m.Graves[_graves - 1].Player == Me) { _stone = 0; _card = Card.Stone; _must = true; } }
        }
        private static void Turn(Person p) { var d = _mode.Place - p.T.position; p.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); }
        private static void Send() { _offer = Offer.None; if (_waiter != null) { if (_waiter.P.Go != null) Crowd.Release(_waiter.M, true); _waiter = null; } }
        /// <summary>For the tests: how often each order came.</summary>
        public static readonly int[] Came = new int[32]; private static void Count(OrderKind k) => Came[(int)k]++;
        /// <summary>For the tests: distance to the nearest good suit, 99 when there is none.</summary>
        public static float Nearest { get { float d = 99; foreach (var s in _suits) if (s.M.P.Go != null) d = Mathf.Min(d, Vector3.Distance(s.M.P.T.position, _mode.Place)); return d; } } public static Vector3 SuitAt => _suits.Count == 0 ? Vector3.zero : _suits[0].M.P.T.position; public static int Suits => _suits.Count;
    }

    public static partial class Crowd
    {
        /// <summary>Free floor at the other end of the room, out of sight if there is any.</summary>
        internal static Vector3 Far(Vector3 from) { var best = from; float most = -99; for (int i = 0; i < 24; i++) { var q = Free(null); float d = (q - from).magnitude, s = (d < 13 ? d - 40 : d > 24 ? 10 - d : 0) - (Seen(q) ? 8 : 0); if (s > most) { most = s; best = q; } if (s == 0) break; } return best; }
        /// <summary>Somebody takes a free chair at this table and stays.</summary>
        internal static bool SitBy(Member g, Station s) { if (g.Held || g.P.Moving || !_tables.TryGetValue(s, out var l)) return false; foreach (var p in l) { if (p.By != null || (p.Pos - _player).sqrMagnitude < .5f) continue; var way = Before(p, g, out _); if (!way.HasValue) continue; bool sat = g.P.Pose == Pose.Sit; if (!sat) Leave(g); else { (g.Seat?.At as Games.Slot)?.GuestGone(); if (g.Seat != null && g.Seat.By == g) g.Seat.By = null; g.There = false; } p.By = g; g.Seat = p; g.Held = true; if (Go(g, way.Value, () => Arrive(g))) return true; g.Held = false; Leave(g); } return false; }
    }
}
