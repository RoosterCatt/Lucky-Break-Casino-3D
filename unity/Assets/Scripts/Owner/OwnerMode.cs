using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Casino.Core;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>Owning the casino: the floor from above (or on foot), with the simulation of Casino.Manager underneath.</summary>
    public sealed partial class OwnerMode : IMode, IDisposable
    {
        private ManagerGame _g; private FloorPlan _plan; private Vector3 _focus = new Vector3(0, 0, -4); private float _dist = 27, _turn, _tilt = 56; private bool _walk; private Vector3 _pos; private float _yaw, _pitch; private float _speed = 1; private bool _paused; private string _pick; private int _pickGuest; private float _saveT, _ambT; private bool _dirty;
        private sealed class Fig { public Person P; public string Aim = ""; public float Slot; } private readonly Dictionary<int, Fig> _figs = new Dictionary<int, Fig>(); private readonly List<Person> _crew = new List<Person>(); private string _crewKey = ""; private Transform _root;
        private readonly Dictionary<string, GameObject> _signs = new Dictionary<string, GameObject>(); private static readonly Dictionary<string, Texture> _signPics = new Dictionary<string, Texture>(); private GameObject _ring; private Material _ringMat;
        private sealed class Pop { public Vector3 At; public string S; public Color C; public float T; } private readonly List<Pop> _pops = new List<Pop>();

        // ---- begin and end

        public void Enter()
        {
            _plan = FloorPlan.FromWorldJson(World.OwnerText); _g = null; _tab = Tab.None; _pick = null; _pickGuest = 0; _walk = false; _paused = false; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; Sound.PlayMusic("music_owner"); Sound.Duck = 1; Stage.ShowCeiling(false); Stage.KeyLight(null); _root = new GameObject("Owner").transform;
            _ringMat = Kit.Clear(new Color(1, .8f, .3f, .35f)); _ring = Kit.Flat(_root, _ringMat, "ring"); _ring.SetActive(false); GameRoot.Fill(p => false);
            if (Saves.House == null) Saves.House = Saves.Houses.FirstOrDefault() ?? Saves.NewHouse("My casino", "Normal", Options.Mob); Saves.Playing(Saves.House); Saves.Saving += Keep; Saves.Loaded += Again; Begin();
        }
        public string TabName => _tab.ToString(); public static FloorPlan Floor() => FloorPlan.FromWorldJson(World.OwnerText);
        public void Exit() { Save(); PhoneEnd(); FamilyEnd(); Saves.Saving -= Keep; Saves.Loaded -= Again; Unhook(); foreach (var f in _figs.Values) f.P.Remove(); _figs.Clear(); foreach (var c in _crew) c.Remove(); _crew.Clear(); _crewKey = ""; _signs.Clear(); if (_root != null) UnityEngine.Object.Destroy(_root.gameObject); foreach (var s in GameRoot.Stations) if (s.Dealer != null) s.Dealer.Go.SetActive(true); Stage.ShowCeiling(true); _pops.Clear(); _g = null; Saves.House = null; }
        public void Dispose() => Save();
        private void Save() { if (_g != null && Saves.House != null) Saves.Auto(Saves.House); }
        /// <summary>Puts the running house into its slot.</summary>
        private void Keep(SaveSlot s) { if (_g == null || s != Saves.House) return; s.State["house"] = _g.Save(); FamilyKeep(s); s.Day = _g.Day; s.Cash = _g.Finance.Cash; s.Stars = _g.Reputation; s.Level = _g.Difficulty.ToString(); s.Over = _g.Phase == GamePhase.Lost; s.Owned = string.Join(",", _g.Plots.Where(p => p.Owned).Select(p => p.Id)); }
        private void Again(SaveSlot s) { if (s == Saves.House) { PhoneEnd(); FamilyEnd(); Unhook(); _g = null; } }
        private void Begin()
        {
            var s = Saves.House; if (!s.State.TryGetValue("house", out string text)) { Begin(ManagerGame.New(_plan, GameRoot.Testing ? Session.Rng : new SecureRng(), Enum.TryParse<Difficulty>(s.Level, out var d) ? d : Difficulty.Normal, true)); return; }
            try { Begin(ManagerGame.Load(text, _plan)); } catch (Exception e) { Debug.LogException(e); _g = null; SaveFile.Notes.Add("The house \"" + s.Name + "\" can not be opened. Nothing was changed. Try one of its older saves."); }
        }
        private void Begin(ManagerGame g)
        {
            _g = g; _g.WalkSpeed = 2.2; _g.RoundPlayed += OnRound; _g.GuestGone += OnGone; _tab = _g.Day == 1 && _g.Phase == GamePhase.Preparing ? Tab.Goals : Tab.None; Refill(); foreach (var p in World.Plots) if (!p.extra && Kit.Has("plot_marker")) { float turn = p.Rot.eulerAngles.y; if (Mathf.Cos(turn * Mathf.Deg2Rad) < -.1f) turn += 180; /* the sign should face the owner */ var m = Kit.Model("plot_marker", _root, p.Pos, turn); var f = World.Footprint(p.kind); m.transform.localScale = new Vector3(f.x / 2f, Mathf.Min(1, f.x / 1.6f), f.y / 1.4f); Kit.Canvas(m, "canvas_sign", SignPic(p.kind)); _signs[p.id] = m; } Refill(); PlaceBegin(); FamilyBegin(); PhoneBegin();
        }
        private void Unhook() { PlaceEnd(); if (_g == null) return; _g.RoundPlayed -= OnRound; _g.GuestGone -= OnGone; }
        private static Texture SignPic(string kind)
        {
            if (_signPics.TryGetValue(kind, out var t)) return t; var info = Catalog.Games.First(x => x.Kind.ToString().Equals(kind, StringComparison.OrdinalIgnoreCase)); var pad = new Pad(480, 304); pad.Draw(Pal.Hex("#1A120C"), g => { g.Outline(8, 8, 464, 288, 24, Pal.Gold); g.Center("FREE SPACE", 240, 62, 40, Pal.Dim); g.Center(info.Name, 240, 142, 62, Pal.Gold, Face.Serif, 430); g.Center(Session.Money(info.Price), 240, 228, 64, Pal.Cream, Face.Digits); }); return _signPics[kind] = pad.Texture;
        }
        private void Refill() { GameRoot.Fill(p => Stands(p.id)); foreach (var s in _signs) { bool on = _g.Plot(s.Key)?.Owned != true; if (s.Value.activeSelf != on) s.Value.SetActive(on); } _dirty = false; }

        private void OnRound(string plot, int guest, decimal stake, decimal back)
        {
            var p = World.Plots.FirstOrDefault(x => x.id == plot); if (p == null) return; decimal net = stake - back; if (net == 0 || _pops.Count > 40) return; bool big = Math.Abs(net) >= 200; if (!big && _dist > 32 && !_walk) return; _pops.Add(new Pop { At = p.Pos + Vector3.up * (p.kind == "slot" ? 2.2f : 1.5f) + new Vector3(UnityEngine.Random.Range(-.5f, .5f), 0, 0), S = (net > 0 ? "+" : "-") + Session.Money(Math.Abs(Math.Round(net))), C = net > 0 ? Pal.Win : Pal.Lose }); var s = GameRoot.Stations.FirstOrDefault(x => x.Plot == p); s?.Dealer?.Gesture(UnityEngine.Random.Range(0, 2)); if (_figs.TryGetValue(guest, out var f)) f.P.Gesture(back > stake * 3 ? 1 : 0); if (big && net < 0) Sound.Play("slot_win_small", p.Pos, .6f);
        }
        private void OnGone(int id) { if (_figs.TryGetValue(id, out var f)) { f.P.Remove(); _figs.Remove(id); } if (_pickGuest == id) _pickGuest = 0; }

        /// <summary>States for test pictures: start, new, day, games, staff, money, plot, report ...</summary>
        public void Demo(string what)
        {
            if (what == "start") return; if (what.StartsWith("ph-")) { PhoneDemo(what.Substring(3)); return; } if (what.StartsWith("tut-")) { TutorialDemo(what.Substring(4)); return; } if (what.StartsWith("fam-")) { FamilyDemo(what.Substring(4)); return; } if (what.StartsWith("place-")) { PlaceDemo(what.Substring(6)); return; } FamilyEnd(); Unhook(); foreach (var m in _signs.Values) UnityEngine.Object.Destroy(m); _signs.Clear(); Begin(ManagerGame.New(_plan, new SeededRng(5))); _tab = Tab.None; _pick = null;
            if (_g.Plots.Count(p => p.Owned) < 3) { foreach (string id in new[] { "blackjack-1", "roulette-1", "slot-1", "slot-2", "slot-3", "slot-4" }) Tell(_g.BuyGame(id)); foreach (var role in new[] { StaffRole.Dealer, StaffRole.Dealer, StaffRole.Bartender, StaffRole.Cleaner }) { var c = _g.Candidates.FirstOrDefault(x => x.Role == role); if (c != null) Tell(_g.Hire(c.Id)); } Refill(); }
            if (what == "busy") { if (_g.Finance.Loan < 58000) _g.Borrow(8000); for (int day = 0; day < 14; day++) { foreach (var p in _g.Plots.Where(x => !x.Owned).OrderBy(x => Catalog.Game(x.Kind).Price).ToList()) if (_g.Finance.Cash > 14000 + Catalog.Game(p.Kind).Price) _g.BuyGame(p.Id); while (_g.Staff.Count(m => m.Role == StaffRole.Dealer) < _g.Plots.Count(p => p.Owned && Catalog.Game(p.Kind).NeedsDealer) + 1) { var c = _g.Candidates.FirstOrDefault(x => x.Role == StaffRole.Dealer); if (c == null) break; _g.Hire(c.Id); } foreach (var r in new[] { StaffRole.Clerk, StaffRole.Technician, StaffRole.Guard, StaffRole.PitBoss }) if (_g.Staff.All(m => m.Role != r) && _g.Candidates.FirstOrDefault(x => x.Role == r) is StaffMember n) _g.Hire(n.Id); if (_g.Phase == GamePhase.Preparing) _g.OpenDoors(); while (_g.Phase == GamePhase.Open && !(day == 13 && _g.Minute > 700)) { if (_g.PendingDecision != null) _g.Decide(0); foreach (var q in _g.Guests.ToList()) if (!q.Arrived) _g.Arrived(q.Id); _g.Tick(.5); } if (day < 13 && _g.Phase == GamePhase.Closed) _g.StartNextDay(); } Refill(); _dist = 30; _speed = 1; Debug.Log($"SOAK owner busy: day {_g.Day}, {_g.Phase}, cash {_g.Finance.Cash}, {_g.Plots.Count(p => p.Owned)} games, {_g.Guests.Count} guests, {_g.Staff.Count} staff"); }
            GameRoot.Ui.ClearToasts(); if (what == "report") { if (_g.Phase == GamePhase.Preparing) _g.OpenDoors(); for (int i = 0; i < 4000 && _g.Phase == GamePhase.Open; i++) { if (_g.PendingDecision != null) _g.Decide(0); _g.Tick(.5); } return; }
            if (what != "new" && _g.Phase == GamePhase.Preparing) { _g.OpenDoors(); for (int i = 0; i < 700; i++) { if (_g.PendingDecision != null) _g.Decide(0); _g.Tick(.5); } _speed = 2; }
            if (what == "decision") { for (int i = 0; i < 3000 && _g.PendingDecision == null && _g.Phase == GamePhase.Open; i++) _g.Tick(.25); } if (what == "plot") _pick = "blackjack-1"; if (what == "empty") _pick = "craps-1"; if (what == "near") { _pick = "blackjack-1"; _focus = World.Plots.First(p => p.id == "blackjack-1").Pos; _dist = 8; _tilt = 38; } if (what == "walk") { _walk = true; _pos = new Vector3(-6, 0, -18); _yaw = 0; } if (Enum.TryParse<Tab>(what, true, out var t)) _tab = t;
        }

        // ---- every frame

        public void Tick(Ui ui, float dt)
        {
            if (_g == null) { GameRoot.Go("MenuMode"); return; } FamilyFrame(dt); PhoneFrame(dt); TutorialFrame(dt); bool stop = _paused || _offer || Asking || FamilyStops || _g.PendingDecision != null || _tab == Tab.Words; if (_g.Phase == GamePhase.Open && !stop && !TutorialHolds) { double left = dt * _speed; double was = _g.Minute; _g.Tick(left); FamilyTick(_g.Minute - was); } else FamilyTick(0); if (_dirty) Refill();
            Camera(ui, dt, _g.PendingDecision == null && !_desktop && !_offer && !Asking && !Ui.Typing); PlaceFrame(ui, dt); Figures(stop ? 0 : dt * Mathf.Max(1, _speed)); Crew(dt); FamilyFigures(stop ? 0 : dt * Mathf.Max(1, _speed)); Pops(ui, dt); Interface(ui, dt); if ((_saveT += dt) > 150 && (!GameRoot.Testing || FamilyInTests)) { _saveT = 0; Save(); }
            if ((_ambT += dt) > .1f) { _ambT = 0; float n = Mathf.Clamp01(_figs.Count / 45f), close = Mathf.InverseLerp(48, 10, _walk ? 10 : _dist); Sound.Loop("amb_crowd", n * (.25f + .5f * close)); Sound.Loop("amb_slots", _g.Phase == GamePhase.Open ? .4f * close * Mathf.Clamp01(_g.Plots.Count(p => p.Owned && p.Kind == GameKind.Slot) / 6f) : 0); }
        }

        private void Camera(Ui ui, float dt, bool free)
        {
            if (FamilyCamera(ui, dt)) return; var c = Stage.Cam; if (free && _g != null && ui.Key(Act.OnFoot)) ToggleWalk();
            if (_walk)
            {
                if (free && Cursor.lockState == CursorLockMode.Locked) { var look = Keys.Look(); _yaw += look.x; _pitch = Mathf.Clamp(_pitch + look.y, -70, 75); } if (free) _pos = World.Slide(_pos, Quaternion.Euler(0, _yaw, 0) * Keys.Walk() * (Keys.Held(Act.Sprint) ? 5.5f : Keys.Held(Act.Stroll) ? 1.4f : 3) * PlaceSpeed * dt); c.transform.SetPositionAndRotation(_pos + Vector3.up * 1.68f, Quaternion.Euler(_pitch, _yaw + (Keys.Held(Act.LookBack) ? 180 : 0), 0)); c.fieldOfView = Options.View; return;
            }
            if (free && (!GameRoot.Testing || Ui.Robot)) { _focus += Quaternion.Euler(0, _turn, 0) * Keys.Camera() * _dist * .9f * dt; if (Input.GetMouseButton(2)) _focus += Quaternion.Euler(0, _turn, 0) * new Vector3(-Input.GetAxisRaw("Mouse X"), 0, -Input.GetAxisRaw("Mouse Y")) * _dist * .035f; if (Keys.Held(Act.TurnLeft)) _turn += 80 * dt; if (Keys.Held(Act.TurnRight)) _turn -= 80 * dt; if (Keys.Held(Act.Closer)) _dist = Mathf.Max(6, _dist * (1 - dt)); if (Keys.Held(Act.Farther)) _dist = Mathf.Min(46, _dist * (1 + dt)); if (!ui.Over) _dist = Mathf.Clamp(_dist * (1 - Input.mouseScrollDelta.y * .09f), 6, 46); _tilt = Mathf.Lerp(34, 62, Mathf.InverseLerp(6, 30, _dist)); }
            _focus.x = Mathf.Clamp(_focus.x, -23, 23); _focus.z = Mathf.Clamp(_focus.z, -29, 29); if (_g == null) _turn = Mathf.Sin(Time.time * .05f) * 25; var rot = Quaternion.Euler(_tilt, _turn, 0); c.transform.SetPositionAndRotation(_focus - rot * Vector3.forward * _dist, rot); c.fieldOfView = 46;
        }
        private void ToggleWalk() { HoldEnd(); _build = false; _paint = null; _walk = !_walk; if (_walk) { _pos = World.Free(_focus) ? _focus : new Vector3(0, 0, -18); _yaw = _turn; _pitch = 5; _pick = null; _pickGuest = 0; _tab = Tab.None; } Stage.ShowCeiling(_walk); RememberView(); if (WatchTest.On) return; Cursor.lockState = _walk ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !_walk; }

        // ---- the people

        private static string[] Men => Person.Men; private static string[] Women => Person.Women;
        private void Figures(float dt)
        {
            for (int i = 0; i < _g.Guests.Count; i++)
            {
                var q = _g.Guests[i]; if (!_figs.TryGetValue(q.Id, out var f)) { var from = q.State == GuestState.Entering || q.Arrived == false && q.State != GuestState.Leaving ? World.Points.exit.Pos + new Vector3(UnityEngine.Random.Range(-2f, 2), 0, 0) : Vector3.zero; if (from == Vector3.zero) from = Place(q, out _, out _); from.y = 0; string body = (q.Look & 1) == 0 ? Men[(q.Look >> 1) & 1] : Women[(q.Look >> 1) & 1]; f = new Fig { P = Person.Make(body, _root, from, 0, q.Look), Slot = (q.Id * .618f) % 1 }; f.P.Name = q.Name; _figs[q.Id] = f; }
                string aim = q.Target + "/" + q.TargetPlotId + "/" + q.Seat; if (aim != f.Aim) { f.Aim = aim; Send(q, f); }
                f.P.Speed = 2.5f; f.P.Tick(dt == 0 ? 0 : Mathf.Min(dt, .2f));
            }
        }
        private void Send(Guest q, Fig f)
        {
            int id = q.Id; var to = Place(q, out float yaw, out float seat); var from = f.P.T.position; from.y = 0; f.P.Pose = Pose.Stand; if (q.Arrived && (from - to).sqrMagnitude > 1f || (from - to).sqrMagnitude < .04f) { Settle(id, f, to, yaw, seat); return; } var before = to; if (seat > 0) { before = to - Quaternion.Euler(0, yaw, 0) * Vector3.forward * .5f; before.y = 0; } var way = World.Path(from, before);
            if (way == null) { Settle(id, f, to, yaw, seat); return; } f.P.Walk(way, () => Settle(id, f, to, yaw, seat));
        }
        private void Settle(int id, Fig f, Vector3 to, float yaw, float seat) { if (f.P.Go == null) return; if (seat > .1f && (f.P.T.position - to).sqrMagnitude < 2) f.P.SitDown(to, yaw, seat); else { f.P.T.SetPositionAndRotation(to, Quaternion.Euler(0, yaw, 0)); f.P.SeatHeight = seat; f.P.Pose = seat > .1f ? Pose.Sit : Pose.Stand; } var q = _g?.FindGuest(id); if (q != null && !q.Arrived) _g.Arrived(id); }
        /// <summary>Where a guest wants to be: chair, place in the line, bar, cashier or door.</summary>
        private Vector3 Place(Guest q, out float yaw, out float seat)
        {
            seat = 0; float r = (q.Id * .618f) % 1, r2 = (q.Id * .755f) % 1;
            if (q.Target == TargetKind.Plot && q.TargetPlotId != null)
            {
                var p = World.Plots.First(x => x.id == q.TargetPlotId); var s = GameRoot.Stations.FirstOrDefault(x => x.Plot == p); if (q.Seat >= 0 && s != null && q.Seat < s.Chairs.Count) { var c = s.Chairs[q.Seat]; yaw = c.eulerAngles.y; seat = s.SeatHeight; return c.position; }
                var f = World.Footprint(p.kind); var l = q.Seat >= 0 ? new Vector3((q.Seat - 2) * .7f, 0, -f.y / 2 - .5f) : new Vector3((r - .5f) * (f.x + .8f), 0, -f.y / 2 - 1.35f - r2 * .7f); yaw = p.Rot.eulerAngles.y; return p.Pos + p.Rot * l;
            }
            if (q.Target == TargetKind.Bar) { yaw = 90; return new Vector3(19.45f, 0, 8f * r + -.2f + .4f) is var b && World.Free(b) ? b : World.Points.bar.Pos; } if (q.Target == TargetKind.Cage) { yaw = 0; return new Vector3((r - .5f) * 8, 0, 19.2f + 0) is var k && World.Free(k) ? k : World.Points.cage.Pos; } yaw = 180; return World.Points.exit.Pos + new Vector3((r - .5f) * 3, 0, 0);
        }
        private void Crew(float dt)
        {
            foreach (var s in GameRoot.Stations) if (s.Dealer != null && s.Root.gameObject.activeSelf && s != _hold?.S && _g.Plot(s.Plot.id) != null) { bool on = !Catalog.Game(_g.Plot(s.Plot.id).Kind).NeedsDealer || _g.Plot(s.Plot.id).DealerId > 0; if (s.Dealer.Go.activeSelf != on) s.Dealer.Go.SetActive(on); }
            string key = string.Join(",", _g.Staff.Where(m => m.Role != StaffRole.Dealer).Select(m => m.Id)); if (key != _crewKey) { _crewKey = key; foreach (var c in _crew) c.Remove(); _crew.Clear(); int n = 0; foreach (var m in _g.Staff) { if (m.Role == StaffRole.Dealer) continue; string body = m.Role == StaffRole.Guard ? "person_guard" : m.Role == StaffRole.Bartender ? "person_bartender" : m.Role == StaffRole.Clerk ? "person_cashier" : m.Role == StaffRole.PitBoss ? "person_pitboss" : "person_man2"; int same = _crew.Count(c => (StaffRole)((object[])c.Tag)[0] == m.Role); Vector3 at = m.Role == StaffRole.Bartender ? World.Points.bar.Clerk + new Vector3(0, 0, same * 1.8f) : m.Role == StaffRole.Clerk ? World.Points.cage.Clerk + new Vector3(same * 2.4f, 0, 0) : new Vector3(-3 + n * 1.3f, 0, 1); var p = Person.Make(body, _root, at, m.Role == StaffRole.Bartender ? -90 : m.Role == StaffRole.Clerk ? 0 : 180, m.Look); p.Name = m.Name; p.Tag = new object[] { m.Role, 0f }; if (m.Role == StaffRole.Bartender) p.Pose = Pose.Serve; if (m.Role == StaffRole.Clerk) p.T.rotation = Quaternion.Euler(0, 180, 0); _crew.Add(p); n++; } }
            foreach (var p in _crew) { p.Tick(dt); var tag = (object[])p.Tag; var role = (StaffRole)tag[0]; if (role == StaffRole.Bartender || role == StaffRole.Clerk || p.Walking) continue; float w = (float)tag[1] - dt; tag[1] = w; if (w > 0) continue; tag[1] = UnityEngine.Random.Range(4f, 12f); var owned = _g.Plots.Where(x => x.Owned && !x.Stored && (role != StaffRole.Technician || x.Broken || x.Condition < 60)).ToList(); string aim = owned.Count > 0 ? owned[UnityEngine.Random.Range(0, owned.Count)].Id : null; Vector3 goal = aim != null ? World.Plots.First(x => x.id == aim) is var pl ? pl.Pos + pl.Rot * new Vector3(World.Footprint(pl.kind).x / 2 + .6f, 0, 0) : Vector3.zero : new Vector3(UnityEngine.Random.Range(-6f, 6), 0, UnityEngine.Random.Range(-16f, 8)); var way = World.Path(p.T.position, goal); if (way != null) p.Walk(way); }
        }
        private void Pops(Ui ui, float dt)
        {
            for (int i = _pops.Count - 1; i >= 0; i--) { var p = _pops[i]; p.T += dt; if (p.T > 1.5f) { _pops.RemoveAt(i); continue; } if (Screen(ui, p.At + Vector3.up * p.T * .6f, out var s)) ui.Center(p.S, s.x, s.y, Mathf.Clamp(420 / (_walk ? 14 : _dist), 15, 34), Pal.A(p.C, Mathf.Min(1, (1.5f - p.T) * 2))); }
        }
        private static bool Screen(Ui ui, Vector3 world, out Vector2 at) { var v = Stage.Cam.WorldToViewportPoint(world); at = new Vector2(v.x * ui.W, (1 - v.y) * ui.H); return v.z > 0 && v.x > -.05f && v.x < 1.05f && v.y > -.05f && v.y < 1.05f; }
        private void Tell(CommandResult r) { Sound.Play(r.Ok ? "register" : "button_back", null, .6f); if (!string.IsNullOrEmpty(r.Message)) Hud.Toast(r.Message, r.Ok ? Pal.Gold : Pal.Lose, 4); _dirty = true; }
    }
}
