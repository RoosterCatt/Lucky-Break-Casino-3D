using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Lbc
{
    /// <summary>The upper floors and the lift that goes there. Everything of a floor is loaded in small steps while the doors are shut.</summary>
    public static partial class Floors
    {
        private sealed class Lift { public int Floor; public Transform Root, L, R, Rope; public float Open; public Vector3 In(Vector3 p) => Root.InverseTransformPoint(p); }
        private static readonly List<UpperFloor> _plans = new List<UpperFloor>(); private static readonly List<Lift> _lifts = new List<Lift>(); private static GuestMode _g; private static Transform _root; private static IFloorRules _rules; private static Person _doorman, _barman, _pianist;
        private static IEnumerator<int> _work; private static int _to; private static float _ride, _told; private static bool _moved, _panel, _rang, _press, _leaves; private static Point _hallBar; private static string _error; private static bool _hooked;
        public static int Now { get; private set; } = 1; public static float X => -(Now - 1) * World.Apart; public static bool Riding => _ride > 0; public static IFloorRules Rules => _rules;
        public static string Name(int floor) => PlainFloorRules.Names[floor]; private static UpperFloor Plan(int floor) => _plans.FirstOrDefault(p => p.floor == floor); public static Zone[] Zones => Plan(Now)?.zones ?? World.Zones.Where(z => World.FloorOf(z.Area.center.x) == 0).ToArray();
        public static Transform House => Plan(Now)?.Model.transform ?? Stage.Hall.transform; public static int HighestBet(Plot p) => Plan(World.FloorOf(p.Pos.x) + 1)?.maxBet ?? 500;
        /// <summary>The same for a betting place; 0 = no limit of its own.</summary>
        public static decimal BetLimit(Station s) => s.Plot.kind == "scoundrel" || s.Plot.kind == "pazaak" ? 0 : HighestBet(s.Plot);
        /// <summary>Every upper floor has its own cloth, written in its plan: midnight blue in the lounge, deep teal in the gallery. As bright as before, so that lines and numbers stay readable.</summary>
        public static Color Cloth(Plot p, Color c) { var on = Plan(World.FloorOf(p.Pos.x) + 1); if (on == null) return c; Color.RGBToHSV(c, out float h, out float s, out float v); var n = Color.HSVToRGB(on.cloth[h > .52f ? 1 : 0], Mathf.Min(1, s * .9f), v); n.a = c.a; return n; }
        /// <summary>Where the guests of this floor come and go.</summary>
        public static Vector3 Door { get { if (Now == 1) { var e = World.Points.exit.Pos; e.y = 0; return e; } var q = Plan(Now).spawn.Pos; q.y = 0; return q; } }
        /// <summary>Upstairs people dress for the evening: black, midnight, wine, bottle green, silver. Null on the ground floor: as always.</summary>
        public static Color? Evening(int seed, bool legs) { if (Now == 1) return null; string[] c = { "#101014", "#141A2C", "#3A0F1A", "#0F2A22", "#1C1C20", "#6E6A66", "#2A1436", "#0E1420" }; return legs ? Pal.Hex(seed % 5 == 0 ? "#141A2C" : "#0F0F12") : Pal.Hex(c[(seed / 31) % c.Length]); }

        /// <summary>Inside a lift or its doorway: no room of the plan, but a place to stand.</summary>
        public static bool Cabin(Vector3 p) { foreach (var l in _lifts) { var q = l.In(p); if (Mathf.Abs(q.x) < 1.2f && q.z > -.7f && q.z < 2.5f) return true; } return false; }

        // ---- begin and end of guest mode

        public static void Enter(GuestMode g)
        {
            _g = g; Now = 1; _ride = 0; _panel = false; _work = null; _root = new GameObject("Lifts").transform; _hallBar = World.Points.bar; decimal best = 0; int at = 1; var t = Session.Slot?.State != null && Session.Slot.State.TryGetValue("floors", out var s) ? s.Split(';') : null;
            if (t != null && t.Length == 2) { decimal.TryParse(t[0], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out best); int.TryParse(t[1], out at); }
            if (!_hooked) { _hooked = true; Saves.NoWayBack.Add(() => Riding ? "Not in the lift" : ""); } _rules = new HouseRules(best); Saves.Saving += Write; Saves.Loaded += Loaded; if (!Kit.Has("lift")) return; LiftSound.Make(); Make(1, new Vector3(24, 0, 13), 90); _doorman = Person.Make("person_guard", _root, new Vector3(23.35f, 0, 11.75f), -90, 41); _doorman.Arms = Arms.Front;
            if (at > 1 && at <= HouseRules.Built && _rules.Open(at) && HouseRules.MayStand) Jump(at); else HouseRules.Arrived(1);
        }
        /// <summary>Set by the mob: the bar stands at "Watched" or higher.</summary>
        public static Func<bool> Watched = () => GuestMob.On && GuestMob.Mob.StageOf(GuestMob.Me) >= Casino.Mob.Stage.Watched;
        private static void Write(SaveSlot s) { if (s == Session.Slot && _rules != null) s.State["floors"] = _rules.Best.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";" + Now; }
        public static void Exit()
        {
            if (_g == null) return; FarExit(); Saves.Saving -= Write; Saves.Loaded -= Loaded; _slip = null; if (Session.Slot != null) Write(Session.Slot); _work = null; bool upper = _plans.Count > 0; foreach (var p in _plans.ToList()) Close(p); if (upper) Resources.UnloadUnusedAssets(); /* felts and screens of the tables upstairs */ World.Points.bar = _hallBar; Now = 1; _lifts.Clear(); if (_root != null) UnityEngine.Object.Destroy(_root.gameObject); _doorman = _barman = _pianist = null; _clerks.Clear(); _g = null; _rules = null; _ride = 0; LiftSound.Stop(); GameRoot.Regrid();
        }
        /// <summary>How many people a floor has.</summary>
        private static int People(int floor) => Mathf.RoundToInt((Plan(floor)?.people ?? (floor > 1 ? 60 : 38)) * Options.People);
        /// <summary>Barman and pianist of the floor one comes to. Those of the floor before go.</summary>
        private static void House2(UpperFloor up)
        {
            if (_staffOf == up.floor && _barman != null) return; _staffOf = up.floor; _barman?.Remove(); _pianist?.Remove(); _pianist = null; Clerks(up.floor); bool two = up.floor == 2; _barman = Person.Make(up.floor != 3 ? "person_bartender" : "person_dealer2", _root, up.bar.Clerk, 90, 20 + up.floor); _barman.Pose = Pose.Serve; if (up.piano == null || up.piano.z == 0) return;
            _pianist = Person.Make(two ? "person_man5" : up.floor == 4 ? "person_woman4" : "person_woman2", _root, up.piano.Pos, -up.piano.yaw, 77, Pal.Hex(two ? "#0F0F12" : up.floor == 4 ? "#0E3A2C" : "#5A1420"), Pal.Hex("#0F0F12")); _pianist.SeatHeight = .48f; _pianist.Pose = Pose.Sit;
        }
        /// <summary>Those who count: they sit at their places on floor 5 and look at nobody.</summary>
        private static readonly (string who, float x, float z, float turn, string coat)[] Desks = { ("person_woman3", -13.5f, 9.68f, 0, "#3C4A44"), ("person_man3", -11.4f, 5.08f, 0, "#4A4F4C"), ("person_woman4", -13.5f, -3.52f, 0, "#59625C"), ("person_man5", 15.42f, -10.2f, 90, "#2A3430"), ("person_man2", 15.42f, -17.2f, 90, "#2A3430"), ("person_woman2", -15.6f, -9.98f, 0, "#46554E"), ("person_man4", -10.8f, -14.18f, 0, "#3A3F3D"), ("person_woman", -10.8f, -18.38f, 0, "#5C6660") };
        private static readonly List<Person> _clerks = new List<Person>();
        private static void Clerks(int floor)
        {
            foreach (var c in _clerks) c.Remove(); _clerks.Clear(); if (floor != 5) return;
            foreach (var d in Desks) { var p = Person.Make(d.who, _root, new Vector3(d.x - 4 * World.Apart, 0, d.z), d.turn, 500 + _clerks.Count, Pal.Hex(d.coat), Pal.Hex("#1C211F")); p.SeatHeight = .46f; p.Pose = Pose.Sit; p.Arms = Arms.Front; _clerks.Add(p); }
        }
        private static int _staffOf;
        /// <summary>One table a picture, then the walls, then the memory. The loader fetches the house again on the next ride.</summary>
        private static IEnumerator<string> TakeDown(UpperFloor p)
        {
            foreach (var s in p.Tables.ToList()) { GameRoot.Stations.Remove(s); p.Tables.Remove(s); Crowd.Forget(s); UnityEngine.Object.Destroy(s.Root.gameObject); yield return "table"; }
            foreach (var l in _lifts.Where(l => l.Floor == p.floor)) UnityEngine.Object.Destroy(l.Root.gameObject); Close(p); Kit.Forget("floor" + p.floor); yield return "house"; GameRoot.Regrid(); yield return "ways"; var free = Resources.UnloadUnusedAssets(); while (!free.isDone && _ride > 0 /* Jump does all in one picture: it would never be done */) yield return "memory";
        }
        private static void Close(UpperFloor p) { foreach (var s in p.Tables) { GameRoot.Stations.Remove(s); Crowd.Forget(s); UnityEngine.Object.Destroy(s.Root.gameObject); } Kit.ForgetPads(); World.Remove(p); if (p.Lamps != null) UnityEngine.Object.Destroy(p.Lamps.gameObject); UnityEngine.Object.Destroy(p.Model); _plans.Remove(p); _lifts.RemoveAll(l => l.Floor == p.floor); }

        // ---- loading, one small step a picture

        private static Lift Make(int floor, Vector3 at, float turn)
        {
            var m = Kit.Model("lift", _root, at, turn); Stage.Dress(m); var l = new Lift { Floor = floor, Root = m.transform, L = Kit.Find(m, "door_l"), R = Kit.Find(m, "door_r"), Rope = Kit.Find(m, "rope") }; foreach (var part in new[] { l.L, l.R, l.Rope }) if (part != null) foreach (var r in part.GetComponentsInChildren<Renderer>()) r.renderingLayerMask = Stage.RoomLayer; if (floor > 1 && l.Rope != null) l.Rope.gameObject.SetActive(false);
            Stage.Lamps(m.transform, new[] { new RoomLight { pos = W(m.transform.TransformPoint(0, 2.35f, 1.4f)), color = new[] { 1, .8f, .56f }, intensity = 9 }, new RoomLight { pos = W(m.transform.TransformPoint(0, 2.5f, -1.1f)), color = new[] { 1, .8f, .56f }, intensity = 5 } }); _lifts.Add(l); return l;
        }
        private static float[] W(Vector3 v) => new[] { v.x, v.y, -v.z };
        internal static readonly List<(string what, float ms)> Steps = new List<(string, float)>(); internal static float LoadTime;
        private static IEnumerator<int> Load(int floor, bool only = false)
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); void Note(string what) { Steps.Add((what, (float)w.Elapsed.TotalMilliseconds)); } float began = Time.realtimeSinceStartup; string name = "floor" + floor; while (!only && (_for != null || _people != null)) { if (_ride == 0 && !Friends.On) break; yield return 0; }
            if (floor > 1 && Plan(floor) == null)
            {
                var f = World.ReadFloor(Resources.Load<TextAsset>(name).text); Note("plan"); yield return 0; var think = Task.Run(() => World.WorkOut(f));
                if (!Kit.Loaded(name) && !(_ride == 0 && !only && Kit.Has(name)) /* a saved game upstairs: at once. Waiting for the loader in one go would never end */) { var ask = Resources.LoadAsync<GameObject>("models/" + name); while (!ask.isDone && !_rush) yield return 0; /* in a rush .asset waits for the loader */ Kit.Known(name, ask.asset as GameObject); }
                w.Restart(); f.Model = Kit.Model(name, null, new Vector3(-(floor - 1) * World.Apart, 0, 0)); Note("house"); yield return 0; w.Restart(); Stage.Dress(f.Model); if (floor == 4) FishTank.Fill(f.Model.transform); if (floor == 6) Weather.Fill(f.Model.transform); f.Lamps = new GameObject("Lamps " + name).transform; f.Lamps.SetParent(Stage.LampRoot); Stage.Lamps(f.Lamps, f.lights); Note("lamps"); yield return 0;
                while (!think.IsCompleted) yield return 0; if (think.IsFaulted) throw think.Exception; w.Restart(); World.Add(f); _plans.Add(f); Make(floor, f.lift.Pos, -f.lift.yaw); Note("walls"); yield return 0;
                foreach (var p in f.plots) { w.Restart(); Station.InHalves = true; Station s; try { s = GameRoot.BuildStation(p); } finally { Station.InHalves = false; } if (s?.Rest != null) { f.Tables.Add(s); GameRoot.Stations.Remove(s); /* nobody sees half a table */ Note(p.id); yield return 0; w.Restart(); try { s.Rest(); } finally { s.Rest = null; GameRoot.Stations.Add(s); } } if (s != null) { if (!f.Tables.Contains(s)) f.Tables.Add(s); foreach (var c in s.Chairs) if (c != null) Kit.Tint(c.gameObject, "tint_primary", Pal.Hex(f.chairs)); } Note(p.id); yield return 0; }
                w.Restart(); GameRoot.Regrid(); Friends.FloorTables(); Note("ways"); yield return 0;
            }
            if (only) yield break;
            // everything stands: the cabin changes the floor behind shut doors, and the people of the new floor take their places
            while (_ride > 0 && _ride < 1.6f) yield return 0;
            w.Restart(); var from = _lifts.First(l => l.Floor == Now); var to = _lifts.First(l => l.Floor == floor); var at = _g.Feet; if (_ride > 0) { float yaw = _g.Yaw - from.Root.eulerAngles.y + to.Root.eulerAngles.y; at = to.Root.TransformPoint(from.In(at)); Now = floor; _g.Set(at, yaw); } else { Now = floor; var sp = Plan(floor)?.spawn; _g.Put(sp != null ? sp.Pos : new Vector3(22.6f, 0, 13), sp != null ? 0 : -90); }
            _moved = true; HouseRules.Arrived(Now); var up = Plan(Now); var dark = new List<Renderer>(); if (_ride > 0 && up != null && !up.Seen) { foreach (var p in new[] { up.Model.transform }.Concat(up.Tables.Select(s => s.Root))) dark.AddRange(p.GetComponentsInChildren<Renderer>().Where(r => !r.forceRenderingOff)); foreach (var r in dark) r.forceRenderingOff = true; } World.Points.bar = up?.bar ?? _hallBar; if (up != null) House2(up); Note("move"); yield return 0;
            // the first picture of a new floor sends every mesh and picture to the graphics card: a few things a frame, still behind shut doors
            for (int i = 0; i < dark.Count;) { w.Restart(); for (int end = Mathf.Min(dark.Count, i + Mathf.Max(6, dark.Count / 60)); i < end; i++) if (dark[i] != null) dark[i].forceRenderingOff = false; Note("draw " + i * 10 / dark.Count); yield return 0; } if (up != null) { up.Seen = true; Stage.FloorRooms(up.zones); yield return 0; }
            w.Restart(); foreach (int part in Crowd.Ride(People(Now))) { Note("people " + part); yield return 0; w.Restart(); }
            w.Restart(); GuestMob.OnFloor(); Note("eyes"); yield return 0;
            // two upper floors at once cost too much memory: the one left behind is taken down, still behind shut doors. With friends all stay, their tables are played together
            if (floor > 1 && !Friends.On) foreach (var old in _plans.Where(p => p.floor != floor).ToList()) { var t = TakeDown(old); while (true) { w.Restart(); if (!t.MoveNext()) break; Note("away " + t.Current); yield return 0; } }
            while (_ride > 0 && up != null && !Stage.RoomsReady) yield return 0; LoadTime = Time.realtimeSinceStartup - began;
        }
        /// <summary>An older save was loaded while playing: its floor, its money.</summary>
        private static void Loaded(SaveSlot s)
        {
            if (_g == null || s != Session.Slot || !(GameRoot.Mode is GuestMode)) return; decimal best = 0; int at = 1; var t = s.State.TryGetValue("floors", out var f) ? f.Split(';') : null; if (t != null && t.Length == 2) { decimal.TryParse(t[0], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out best); int.TryParse(t[1], out at); }
            _work = null; _slip = null; _ride = 0; _rang = _moved = false; _rules = new HouseRules(best); if (at > HouseRules.Built || !_rules.Open(at) || !HouseRules.MayStand) at = 1; if (at != Now) Jump(at); else HouseRules.Arrived(at);
        }
        private static IEnumerator<int> _slip; public static bool Has => _lifts.Count > 0; private static Transform Here => _lifts.First(l => l.Floor == Now).Root;
        /// <summary>A place on the middle line of the lift: before the doors below 0, in the cabin above .4.</summary>
        internal static Vector3 LiftAt(float z) { var p = Here.TransformPoint(0, 0, z); p.y = 0; return p; } internal static float LiftYaw => Here.eulerAngles.y + 180; internal static bool DoorsShut => _lifts.First(l => l.Floor == Now).Open < .55f; internal static bool Inside => _lifts.First(l => l.Floor == Now).In(_g.Feet).z > .4f && Mathf.Abs(_lifts.First(l => l.Floor == Now).In(_g.Feet).x) < 1.05f;
        /// <summary>Back to the hall while the player sees something else: one small step a picture.</summary>
        internal static void Slip() { if (Now == 1 && _slip == null) return; _slip ??= Load(1); if (!_slip.MoveNext()) _slip = null; }
        internal static void SlipNow() { if (Now == 1 && _slip == null) return; Finish(); while (Now > 1 || _slip != null) Slip(); }
        /// <summary>The floor of a friend that is just being built gets done first. The loader waits for it, and in one picture nobody else would work on it.</summary>
        private static void Finish() { _rush = true; try { while (_for != null) Advance(ref _for); while (_people != null) Advance(ref _people); } finally { _rush = false; } }
        private static bool _rush;
        /// <summary>At once, for a saved game and for tests.</summary>
        public static void Jump(int floor) { if (floor == Now) return; _ride = 0; Finish(); var l = Load(floor); while (l.MoveNext()) { } var stay = _lifts.First(x => x.Floor == Now); stay.Open = 0; }

        // ---- every frame

        public static void Tick(Ui ui, float dt)
        {
            if (_g == null || _lifts.Count == 0) return; FarTick(dt); _doorman?.Tick(dt); if (Now > 1) { _barman?.Tick(dt); _pianist?.Tick(dt); foreach (var c in _clerks) c.Tick(dt); } LiftSound.Motor(_ride > 1 && !_rang); if (_g.At != null) return; var here = _lifts.First(l => l.Floor == Now); var me = here.In(_g.Feet); bool inside = Mathf.Abs(me.x) < 1.05f && me.z > .40f && me.z < 2.5f; // the model's front is local -Z in the engine
            _leaves = inside || _leaves && Mathf.Abs(me.x) < 1.2f && me.z > -1.45f && me.z < 2.5f; bool free = Now > 1 || _leaves /* who comes out of the cabin always gets out, also when the house watches: doors open, no rope, until the doorway is behind them */ || Best2(); if (here.Rope != null && Now == 1) here.Rope.gameObject.SetActive(!free);
            if (_ride > 0)
            {
                _ride += dt; if (_ride > 1.2f && _work != null) { try { if (!_work.MoveNext()) _work = null; } catch (Exception e) { Debug.LogException(e); _error = e.Message; _work = null; if (!_moved) Now = here.Floor; } }
                if (!_rang && _work == null && _ride > 6) { _rang = true; Sound.Play("lift_bell", null, .5f); Sound.Play("lift_door", null, .5f); if (Now > 1) Sound.PlayMusic(Plan(Now).music); }
                if (_rang && here.Open > .97f) { _ride = 0; _rang = _moved = false; }
            }
            bool open = _ride > 0 ? _rang : free && (inside || new Vector2(me.x, me.z).magnitude < 2.3f); float was = here.Open; here.Open = Mathf.MoveTowards(here.Open, open ? 1 : 0, dt / 1.1f); if (_ride == 0 && was == 0 && here.Open > 0) Sound.Play("lift_door", null, .4f); float k = here.Open * here.Open * (3 - 2 * here.Open); here.L.localPosition = new Vector3(-.62f * k, 0, .22f); here.R.localPosition = new Vector3(.62f * k, 0, .22f);
            // shut doors and the rope hold a body
            if (GameRoot.FreeCam == null && Mathf.Abs(me.x) < 1.1f) { float z = me.z; if (here.Open < .55f) { if (inside) z = Mathf.Max(z, .74f); else if (z > -.32f && z < .4f) z = -.32f; } if (here.Rope != null && here.Rope.gameObject.activeSelf && z > -1.32f && z < 0) z = -1.32f; if (z != me.z) _g.Set(here.Root.TransformPoint(new Vector3(me.x, 0, z)), _g.Yaw); }
            if (_ride > 0) { float a = Mathf.Clamp01(Mathf.Min(_ride, 1)); ui.Center(_to > 1 || Now > 1 && _to > Now ? "Going up" : "Going down", ui.W / 2, 74, 24, Pal.A(Pal.Dim, a)); ui.Center(Name(_to), ui.W / 2, 116, 46, Pal.A(Pal.Gold, a), Face.Serif); for (int i = 0; i < 3; i++) ui.Circle(ui.W / 2 - 22 + i * 22, 156, 4, Pal.A(Pal.Gold, (int)(_ride * 2.5f) % 3 == i ? 1 : .25f)); }
            if (_panel) Panel(ui); if (!inside && _ride == 0) _panel = false; if (_error != null) { Hud.Toast("The lift is out of order"); _error = null; }
        }
        /// <summary>The player has earned this floor, whether the lift goes right now or not.</summary>
        public static bool Earned(int floor) => _g != null && _rules != null && _rules.Open(floor);
        private static bool Best2() { for (int f = 2; f <= HouseRules.Built; f++) if (_rules.Why(f) == "") return true; return false; }

        /// <summary>What the lift offers to somebody who stands before or in it. True: nothing else is asked here.</summary>
        public static bool Offer(Ui ui)
        {
            if (_lifts.Count == 0) return false; if (_ride > 0) return true; var here = _lifts.First(l => l.Floor == Now); var me = here.In(_g.Feet); if (Mathf.Abs(me.x) > 1.2f || me.z > 2.5f || me.z < -2.4f) return false; string use = Keys.Name(Act.Use);
            if (me.z > .4f) { if (!_panel) { ui.Prompt(use, "Lift", "Choose a floor"); if (ui.Key(Act.Use)) _panel = _press = true; } return true; }
            if (Now == 1 && here.Rope != null && here.Rope.gameObject.activeSelf) { bool earned = _rules.Open(2); ui.Prompt("-", Name(2), _rules.Why(2)); if (Time.time - _told > 40 && me.z > -1.8f) { _told = Time.time; _doorman?.Gesture(); Hud.Toast(earned && Watched() ? "Doorman: “Not while your bar says " + GuestMob.StageWord + ". Change clothes, hair and glasses in the car, or play small.”" : earned ? "Doorman: “Not tonight. Let things cool down first.”" : "Doorman: “Come back when you own " + Session.Money(PlainFloorRules.Price[2]) + ".”", Pal.Cream, 5); } return true; }
            return false;
        }
        /// <summary>The list of floors is open, or was shut in this very picture: feet and eyes rest, the mouse is free, and the key that shut it does nothing else.</summary>
        public static bool Choosing => _panel || Time.frameCount == _shut; private static int _shut = -1; private static void Shut() { _panel = false; _shut = Time.frameCount; }
        private static void Panel(Ui ui)
        {
            float w = 620, h = 96 + 6 * 66, x = ui.W - w - 70, y = (ui.H - h) / 2; ui.Navigate(); ui.Panel(x, y, w, h); ui.Center("Choose a floor", x + w / 2, y + 44, 34, Pal.Gold, Face.Serif); int near = 0; for (int f = 1; f <= 6; f++) if (f != Now && f <= HouseRules.Built && _rules.Why(f) == "" && (near == 0 || Mathf.Abs(f - Now) <= Mathf.Abs(near - Now))) near = f;
            for (int f = 6; f >= 1; f--)
            {
                float yy = y + 84 + (6 - f) * 66; string why = _rules.Why(f); bool can = f != Now && f <= HouseRules.Built && why == "" && !Encounters.Holds; if ((ui.Button(x + 24, yy, w - 48, 58, f + "   " + Name(f), can, KeyCode.Alpha0 + f, f == near && can, f == Now ? "You are here" : why == "" ? null : why) || f == near && can && ui.Key(Act.Use)) && !_press) { Shut(); Go(f); return; }
            }
            if (!_press && ui.Key(Act.Menu)) Shut(); _press = false; ui.Center(near > 0 ? Keys.Name(Act.Use) + " for the bright one, or the number, or the mouse" : "No other floor is open to you yet.  " + Keys.Name(Act.Menu) + " to close", x + w / 2, y + h + 26, 20, Pal.Dim);
        }
        /// <summary>Starts a ride. The cabin is shut first; the rest comes from Load.</summary>
        public static void Go(int floor) { if (_ride > 0 || floor == Now || !FarAsk(floor)) return; _panel = false; _to = floor; _ride = .001f; _rang = _moved = false; Encounters.Hush(); Steps.Clear(); _work = Load(floor); Sound.Play("button", null, .5f); Sound.Play("lift_door", null, .5f); }

        // ---- for tests

        public static bool Demo(string what)
        {
            if (what.StartsWith("floor-")) { if (Session.Balance < 20000) Session.Wallet.ApplyRound(0, 20000); Jump(int.Parse(what.Substring(6))); return true; }
            if (what == "lift-closed") { _g.PlaceAt(new Vector3(20.2f, 0, 12.4f), 80); return true; } if (what == "lift-open") { if (Session.Balance < 20000) Session.Wallet.ApplyRound(0, 20000); _g.PlaceAt(new Vector3(22.2f, 0, 12.8f), 90); return true; }
            if (what == "lift-watched") { if (Session.Balance < 20000) Session.Wallet.ApplyRound(0, 20000); GuestMob.Demo("bar"); _g.StandUp(); _g.PlaceAt(new Vector3(22.55f, 0, 13), 90); _told = -99; return true; }
            if (what == "lift-panel") { if (Session.Balance < 20000) Session.Wallet.ApplyRound(0, 20000); _g.Set(new Vector3(25.7f, 0, 13), -90); _panel = true; return true; } return false;
        }
    }
}
