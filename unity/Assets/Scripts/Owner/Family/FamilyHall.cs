using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using Casino.Mob;
using UnityEngine;

namespace Lbc
{
    /// <summary>The family in the hall: visitors on real chairs, the owner's people, and looking through the cameras.</summary>
    public sealed partial class OwnerMode
    {
        private sealed class Man { public Person P; public int Id; public bool Visitor; public string Aim = "", Plot = ""; public float Wait; public bool Leaving; }
        private readonly Dictionary<int, Man> _men = new Dictionary<int, Man>(); private readonly List<int> _gone = new List<int>(); private int _who, _man; private float _syncT;

        // ---- figures

        private static bool Shown(SoldierRole r) => r == SoldierRole.Guard || r == SoldierRole.Scout || r == SoldierRole.PitBoss || r == SoldierRole.Nephew;
        private Soldier SoldierOf(int id) { for (int i = 0; i < _fam.People.Count; i++) if (_fam.People[i].Id == id) return _fam.People[i]; return null; }
        private static Vector3 DoorAt(int id) => World.Points.exit.Pos + new Vector3((id % 5 - 2) * .6f, 0, 0);

        private void FamilyFigures(float dt)
        {
            if (_fam == null) return; FamilyClock.Begin(); bool one = false; /* at most one new way or figure in a picture */
            if ((_syncT -= Time.deltaTime) <= 0)
            {
                _syncT = .3f; for (int i = 0; i < _fam.Visitors.Count && !one; i++) { var v = _fam.Visitors[i]; if (v.Here && !_men.ContainsKey(v.Id)) { _men[v.Id] = new Man { Id = v.Id, Visitor = true, P = Body(v.Look, null, v.Name, DoorAt(v.Id)) }; one = true; } }
                for (int i = 0; i < _fam.People.Count && !one; i++) { var p = _fam.People[i]; if (Shown(p.Role) && !_men.ContainsKey(p.Id)) { _men[p.Id] = new Man { Id = p.Id, P = Body(p.Look, p.Role == SoldierRole.Guard ? "person_guard" : p.Role == SoldierRole.PitBoss ? "person_pitboss" : null, p.Name, DoorAt(p.Id)) }; one = true; } }
            }
            foreach (var m in _men.Values)
            {
                m.P.Speed = 2.5f; m.P.Tick(dt == 0 ? 0 : Mathf.Min(dt, .2f)); if (one || m.Leaving && m.P.Walking) continue; m.Wait -= dt;
                if (m.Visitor) { var v = _fam.Find(m.Id); if (v == null || !v.Here) { if (m.Leaving) _gone.Add(m.Id); else { m.Leaving = true; Go(m, DoorAt(m.Id), 180, 0); one = true; } } else { if (m.Leaving) { m.Leaving = false; m.Aim = ""; } if (m.Aim != v.PlotId) { m.Aim = m.Plot = v.PlotId; Sit(m, v); one = true; } else if (!m.P.Walking && m.Wait <= 0) { m.Wait = UnityEngine.Random.Range(5f, 14f); m.P.Gesture(UnityEngine.Random.Range(0, 4) == 0 ? 3 : 0); } } }
                else
                {
                    var p = SoldierOf(m.Id); if (p == null) { if (m.Leaving) _gone.Add(m.Id); else { m.Leaving = true; Go(m, DoorAt(m.Id), 180, 0); one = true; } continue; }
                    string aim = p.AtVault ? "vault" : p.Watches != 0 && _men.ContainsKey(p.Watches) ? "w" + p.Watches : "floor"; if (aim == m.Aim && (aim != "floor" || m.P.Walking || m.Wait > 0)) { if (aim[0] == 'w' && !m.P.Walking && m.Wait <= 0 && _men.TryGetValue(p.Watches, out var seen)) { m.Wait = 4; m.P.LookAt(seen.P.HeadAt, 4); } continue; }
                    m.Aim = aim; m.Wait = UnityEngine.Random.Range(8f, 20f); one = true;
                    if (aim == "vault") Go(m, World.Points.cage.Pos + new Vector3(4.5f + m.Id % 2, 0, 0), 180, 0);
                    else if (aim == "floor") Go(m, p.Role == SoldierRole.Nephew ? World.Points.bar.Pos : p.Role == SoldierRole.Guard && UnityEngine.Random.value < .4f ? DoorAt(m.Id) + new Vector3(0, 0, 2) : Beside(m.Id), UnityEngine.Random.Range(0, 360), 0);
                    else { var t = World.Plots.First(x => x.id == _fam.Find(p.Watches).PlotId); var f = World.Footprint(t.kind); var at = t.Pos + t.Rot * new Vector3((m.Id % 2 == 0 ? 1 : -1) * (f.x / 2 + .5f), 0, -f.y / 2 - 1.1f - m.Id % 3 * .4f); var to = Chair(_fam.Find(p.Watches), out _, out _); Go(m, at, Mathf.Atan2(to.x - at.x, to.z - at.z) * Mathf.Rad2Deg, 0); }
                }
            }
            for (int i = 0; i < _gone.Count; i++) if (_men.TryGetValue(_gone[i], out var g)) { g.P.Remove(); _men.Remove(_gone[i]); if (_who == _gone[i]) _who = 0; if (_man == _gone[i]) _man = 0; } _gone.Clear(); FamilyClock.End("figures");
        }
        private Person Body(int look, string body, string name, Vector3 at) { var p = Person.Make(body ?? ((look & 1) == 0 ? Men[(look >> 1) & 1] : Women[(look >> 1) & 1]), _root, at, 0, look); p.Name = name; return p; }
        private Vector3 Beside(int id) { int n = 0; foreach (var p in _g.Plots) if (p.Owned) n++; if (n == 0) return new Vector3(id % 5 - 2, 0, -8); int k = UnityEngine.Random.Range(0, n); foreach (var p in _g.Plots) if (p.Owned && k-- == 0) { var w = World.Plots.First(x => x.id == p.Id); return w.Pos + w.Rot * new Vector3(0, 0, -World.Footprint(w.kind).y / 2 - 1.6f); } return Vector3.zero; }
        /// <summary>The chair that the house keeps for a visitor, or a place behind the table when all are taken.</summary>
        private Vector3 Chair(Visitor v, out float yaw, out float seat)
        {
            seat = 0; var w = World.Plots.First(x => x.id == v.PlotId); var s = GameRoot.Stations.FirstOrDefault(x => x.Plot == w); int n = _g.HoldSeat(v.PlotId, v.Id); if (n >= 0 && s != null && n < s.Chairs.Count) { var c = s.Chairs[n]; yaw = c.eulerAngles.y; seat = s.SeatHeight; return c.position; }
            var f = World.Footprint(w.kind); yaw = w.Rot.eulerAngles.y; return w.Pos + w.Rot * new Vector3(n >= 0 ? (n - 2) * .7f : v.Id % 5 * .5f - 1, 0, -f.y / 2 - (n >= 0 ? .5f : 1.2f));
        }
        private void Sit(Man m, Visitor v) { var to = Chair(v, out float yaw, out float seat); Go(m, to, yaw, seat); }
        private static void Go(Man m, Vector3 to, float yaw, float seat)
        {
            m.P.Pose = Pose.Stand; var from = m.P.T.position; from.y = 0; var before = to; if (seat > 0) { before = to - Quaternion.Euler(0, yaw, 0) * Vector3.forward * .5f; before.y = 0; } var way = World.Path(from, before); void There() { if (m.P.Go == null) return; if (seat > .1f) m.P.SitDown(to, yaw, seat); else m.P.T.SetPositionAndRotation(to, Quaternion.Euler(0, yaw, 0)); } if (way == null) There(); else m.P.Walk(way, There);
        }

        // ---- signs over heads, clicking

        /// <summary>Somebody has begun to look at this person, or the owner has opened the file himself. Everybody else is only a guest at a table.</summary>
        private bool Noticed(Visitor v) => v.Proven || v.Clues.Count > 0 || _open.Contains(v.Id);
        private void OpenFile(int id) { _who = id; _man = 0; _open.Add(id); _pick = null; _pickGuest = 0; }

        /// <summary>Figures of the family under the mouse; true when the mouse is on one of them.</summary>
        private bool FamilyPick(Ui ui)
        {
            if (_fam == null) return false; FamilyClock.Begin(); Man hit = null; if (!ui.Over && _g.PendingDecision == null && !FamilyCard) { var ray = GameRoot.MouseRay(ui); float best = _cam >= 0 ? .4f : .32f, near = 1e9f; foreach (var m in _men.Values) { var h = m.P.T.position + Vector3.up * 1.05f; float d = Vector3.Cross(ray.direction, h - ray.origin).magnitude, far = Vector3.Dot(ray.direction, h - ray.origin); if (d < best && far < near) { hit = m; near = far; } } }
            if (hit != null) { var v = hit.Visitor ? _fam.Find(hit.Id) : null; Tip(ui, v != null ? v.Name + (v.Tonight >= 0 ? ", won " : ", lost ") + Session.Money(Math.Abs(v.Tonight)) + " tonight" : hit.P.Name + ", yours"); }
            if (ui.Clicked && !ui.Over) { if (hit == null) { if (_cam < 0) { _who = _man = 0; } } else if (_sending != 0) { if (hit.Visitor) { int s = _sending; Order(b => _fam.Watch(b, s, hit.Id)); _open.Add(hit.Id); } _sending = 0; } else { Sound.Play("button", null, .5f); if (hit.Visitor) OpenFile(hit.Id); else { _man = hit.Id; _who = 0; _pick = null; _pickGuest = 0; } } } FamilyClock.End("mouse"); return hit != null;
        }
        /// <summary>On foot: whoever stands in front of the owner can be looked up with E or a click. The mouse is free while the file is open.</summary>
        private void FamilyOnFoot(Ui ui)
        {
            if (_fam == null) return; FamilyClock.Begin(); if (!_footFile) _who = _man = 0; bool was = _who != 0 || _man != 0; if (_who != 0) FilePanel(ui); else if (_man != 0) ManCard(ui); if (!_walk) { FamilyClock.End("on foot"); return; } bool open = _who != 0 || _man != 0; if (_footFile && !open && _desk == Desk.None) MouseFree(false);
            if (!open && !was && _g.PendingDecision == null && !_invite && !FamilyCard && !FamilyOver) /* was: the click on x must not open the file again; not FamilyStops: to open a file is allowed while a save is being written */
            {
                var c = Stage.Cam.transform; Man hit = null; float near = 3.6f; foreach (var m in _men.Values) { var h = m.P.T.position + Vector3.up * (m.P.Pose == Pose.Sit ? 1.05f : 1.3f) - c.position; float far = Vector3.Dot(c.forward, h); if (far > .3f && far < near && Vector3.Cross(c.forward, h).magnitude < .55f) { hit = m; near = far; } }
                if (hit != null) { var v = hit.Visitor ? _fam.Find(hit.Id) : null; ui.Prompt(Keys.Name(Act.Use), hit.P.Name, v != null ? (v.Tonight >= 0 ? "won " : "lost ") + Session.Money(Math.Abs(v.Tonight)) + " tonight" : "yours, " + RoleName(SoldierOf(hit.Id)?.Role ?? SoldierRole.Guard).ToLowerInvariant()); if (ui.Key(Act.Use) || ui.Clicked) { Sound.Play("button", null, .5f); if (hit.Visitor) OpenFile(hit.Id); else _man = hit.Id; MouseFree(true); } }
            }
            Said(ui, Time.deltaTime); Ticker(ui); FamilyClock.End("on foot");
        }
        private bool _footFile; private void MouseFree(bool on) { _footFile = on; if (WatchTest.On || GameRoot.Testing) return; Cursor.lockState = on ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = on; }
        private static void Tip(Ui ui, string t) { float w = Ui.Width(t, 20, Face.Bold) + 26, x = Mathf.Min(ui.Mouse.x + 14, ui.W - w - 6); ui.Round(x, ui.Mouse.y - 46, w, 36, 10, Pal.Glass); ui.Center(t, x + w / 2, ui.Mouse.y - 28, 20); }
        /// <summary>A sign that would lie on the money bar, the buttons or an open panel. (The signs come after the panels, because every text after a list that grows has to be made again.)</summary>
        private bool Covered(Ui ui, Vector2 s) { bool open = _cam < 0 && (_desk != Desk.None || _tab != Tab.None); return s.y < 108 || _cam < 0 && s.x < (open ? 942 : 166) && s.y < (open ? ui.H - 92 : 834) || RightPanel && s.x > ui.W - 508 && s.y < (_man != 0 ? 460 : ui.H - 42); }
        private void Heads(Ui ui)
        {
            for (int last = 0; last < 2; last++) foreach (var m in _men.Values) // the chosen one last, so that nothing lies on the name
            {
                bool on = m.Id == _who || m.Id == _man; if (on != (last == 1)) continue; string t; Color c; if (m.Visitor) { var v = _fam.Find(m.Id); if (v == null || !v.Here || !Noticed(v)) continue; t = v.Proven ? "!" : "?"; c = v.Proven ? new Color(.7f, .12f, .08f, .95f) : new Color(.72f, .5f, .12f, .95f); } else { if (_cam >= 0) continue; var p = SoldierOf(m.Id); if (p == null) continue; t = p.Role == SoldierRole.Guard ? "G" : p.Role == SoldierRole.Scout ? "S" : p.Role == SoldierRole.PitBoss ? "P" : "N"; c = new Color(.12f, .28f, .42f, .92f); }
                if (!Screen(ui, m.P.T.position + Vector3.up * (m.P.Pose == Pose.Sit ? 1.75f : 2.1f), out var s) || Covered(ui, s)) continue; if (on) { ui.Circle(s.x, s.y, 17, Pal.Gold); string n = m.P.Name; float w = Ui.Width(n, 18, Face.Bold) + 20; ui.Round(s.x - w / 2, s.y - 48, w, 28, 8, Pal.Glass); ui.Center(n, s.x, s.y - 34, 18, Pal.Gold); } ui.Circle(s.x, s.y, 14, c); ui.Center(t, s.x, s.y, 19, Pal.Cream);
            }
        }

        // ---- the cameras

        private sealed class Eye { public string Name; public Vector3 At, Aim; public Eye(string n, float x, float y, float z, float ax, float az) { Name = n; At = new Vector3(x, y, z); Aim = new Vector3(ax, .9f, az); } }
        // places of the domes in the ceiling of the hall; the first four hang there from the beginning, the other eight are bought
        private static readonly Eye[] Eyes = { new Eye("Pit, card tables", -4.88f, 6.5f, -7.2f, -6.3f, -11.5f), new Eye("Pit, roulette", 1.62f, 6.5f, -10.4f, 5.8f, -11.5f), new Eye("Slot Alley", -17.28f, 3.85f, -5.45f, -18.5f, -10), new Eye("Cashier", 1.75f, 4.1f, 20.52f, 0, 17.5f), new Eye("Craps", -8.12f, 6.5f, 2.4f, -6.2f, 0), new Eye("Pit, north", 4.88f, 6.5f, -4, 6.2f, 1.5f), new Eye("Money wheel", 1.62f, 6.5f, 5.6f, 0, 11), new Eye("Foyer", 1.75f, 5.1f, -23.6f, 0, -27), new Eye("Keno and Bingo", 17.28f, 3.8f, -12, 20.5f, -12.5f), new Eye("The bar", 17.28f, 3.8f, 4, 20.5f, 3.5f), new Eye("Poker Room", -19.5f, 3.45f, 20.52f, -16.5f, 22), new Eye("Promenade", 9.6f, 4, 13.1f, 2, 13) };
        private int _cam = -1; private float _camYaw, _camPitch, _fov = 58, _study; private bool _follow; private string _line = ""; private int _studied; private double _nextLook;
        private int EyeCount => _fam.Owns(Gear.MoreCameras) ? 12 : 4;
        private void CameraOn(int n) { if (_fam == null) return; if (_walk) ToggleWalk(); int k = EyeCount; _cam = (n % k + k) % k; var e = Eyes[_cam]; Aim(e.At, e.Aim, out _camYaw, out _camPitch); _fov = 58; _follow = false; _study = 0; _desk = Desk.None; _tab = Tab.None; _pick = null; _pickGuest = 0; _ring.SetActive(false); Stage.ShowCeiling(true); Sound.Play("blip", null, .4f); }
        private void CameraOff() { if (_cam < 0) return; _cam = -1; _line = ""; if (Stage.Cam != null) Stage.ShowCeiling(_walk); }
        private static void Aim(Vector3 from, Vector3 to, out float yaw, out float pitch) { var d = to - from; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; pitch = Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; }
        /// <summary>How well camera n could show a point: distance, or a very large number when it is fixed and looks elsewhere.</summary>
        private float Reach(int n, Vector3 at) { var e = Eyes[n]; float far = (e.At - at).magnitude; if (World.ZoneAt(at) != World.ZoneAt(new Vector3(e.At.x, 0, e.At.z)) || far > 18) return 1e6f; Aim(e.At, at, out float y, out float p); Aim(e.At, e.Aim, out float ey, out float ep); return !_fam.Owns(Gear.TurningCameras) && (Mathf.Abs(Mathf.DeltaAngle(y, ey)) > 48 || Mathf.Abs(p - ep) > 35) ? 1e6f : far; }
        private int BestEye(Vector3 at) { int best = -1; float d = 1e5f; for (int i = 0; i < EyeCount; i++) { float r = Reach(i, at); if (r < d) { d = r; best = i; } } return best; }
        private void CameraTo(int visitor) { if (!_men.TryGetValue(visitor, out var m)) { Say("Not at a table yet", Pal.Cream); return; } int n = BestEye(m.P.T.position); if (n < 0) { Say(_fam.Owns(Gear.MoreCameras) ? "No camera can see this table from there" : "No camera sees this table. There are more to buy", Pal.Lose); return; } CameraOn(n); OpenFile(visitor); Aim(Eyes[n].At, m.P.HeadAt, out _camYaw, out _camPitch); _fov = 24; _follow = _fam.Owns(Gear.TurningCameras); }

        private bool FamilyCamera(Ui ui, float dt)
        {
            if (_cam < 0) return false; if (_fam == null || _g.Phase == GamePhase.Closed || _g.Phase == GamePhase.Lost) { CameraOff(); return false; }
            var e = Eyes[_cam]; Aim(e.At, e.Aim, out float ey, out float ep); bool turns = _fam.Owns(Gear.TurningCameras); float room = turns ? 180 : 45, up = turns ? 60 : 32; if (!FamilyStops && _g.PendingDecision == null) { var k = Keys.Camera(); if (k.sqrMagnitude > .01f) { _follow = false; _camYaw += k.x * _fov * 1.1f * dt; _camPitch -= k.z * _fov * .8f * dt; } if (!ui.Over) _fov *= 1 - Input.mouseScrollDelta.y * .09f; if (Keys.Held(Act.Closer)) _fov *= 1 - dt; if (Keys.Held(Act.Farther)) _fov *= 1 + dt; }
            if (_follow && _who != 0 && _men.TryGetValue(_who, out var m)) { Aim(e.At, m.P.HeadAt, out float y, out float p); _camYaw = Mathf.LerpAngle(_camYaw, y, dt * 4); _camPitch = Mathf.Lerp(_camPitch, p, dt * 4); } _fov = Mathf.Clamp(_fov, 9, 62); _camYaw = ey + Mathf.Clamp(Mathf.DeltaAngle(ey, _camYaw), -room, room); _camPitch = Mathf.Clamp(_camPitch, Mathf.Max(0, ep - up), Mathf.Min(88, ep + up)); var c = Stage.Cam; c.transform.SetPositionAndRotation(e.At, Quaternion.Euler(_camPitch, _camYaw, 0)); c.fieldOfView = _fov; return true;
        }

        /// <summary>Keeping somebody large and in the middle of the picture for a few seconds is what "looking closely" means.</summary>
        private void Study(Ui ui, float dt)
        {
            Vector3 at = default; bool there = false; string name = ""; if (_who != 0 && _men.TryGetValue(_who, out var m)) { at = m.P.HeadAt; there = true; name = m.P.Name; }
            var c = Stage.Cam.transform; bool good = there && _fov < 27 && Vector3.Angle(c.forward, at - c.position) < _fov * .3f; float cx = RightPanel ? (ui.W - 510) / 2 : ui.W / 2;
            if (_studied != _who) { _studied = _who; _study = 0; } if (!there) { Hint(ui, "Click somebody at a table, then come closer", cx, ui.H - 150, Pal.Cream); return; } if (!_fam.Owns(Gear.CameraRoom)) { Hint(ui, "Buy a camera room to study somebody", cx, ui.H - 150, Pal.Cream); return; }
            if (!good) { _study = Mathf.Max(0, _study - dt); Hint(ui, "Come closer to " + name + " and keep them in the middle", cx, ui.H - 150, Pal.Cream); return; } if (_g.Phase != GamePhase.Open) return; if (_g.Minute < _nextLook && _nextLook - _g.Minute <= 10) { Hint(ui, "Watching " + name + " ...", cx, ui.H - 150, Pal.Cream); return; }
            if (!_paused && !FamilyStops) _study += dt; Hint(ui, "Looking closely", cx, ui.H - 162, Pal.Gold); ui.Bar(cx - 130, ui.H - 136, 260, 10, _study / 2.5f, Pal.Gold); if (_study < 2.5f) return; _study = 0; _nextLook = _g.Minute + 10; Still(); var r = _fam.SitAndLook(Boss, _who); _version++; if (r.Message == "Rewinding.") return; _line = r.Message; Say(_line, Pal.Cream, 9, true); Sound.Play("blip", null, .4f);
        }
        private void CameraView(Ui ui, float dt)
        {
            Top(ui); var e = Eyes[_cam]; ui.Frame(16, 108, ui.W - 32, ui.H - 124, 3, new Color(1, 1, 1, .22f)); ui.Round(34, 126, 330, 74, 10, Pal.Glass); if (Time.unscaledTime % 1.2f < .7f) ui.Circle(56, 148, 7, Pal.Red); ui.Text("Camera " + (_cam + 1) + " of " + EyeCount, 74, 132, 24, Pal.Cream, 0, Face.Bold); ui.Text(e.Name + "   " + (58 / _fov).ToString("0.0") + "x", 74, 164, 20, Pal.Dim);
            float x = 34, y = ui.H - 88; if (ui.Button(x, y, 120, 54, "< Camera")) CameraOn(_cam - 1); if (ui.Button(x + 128, y, 120, 54, "Camera >", true, Act.Cameras)) CameraOn(_cam + 1); if (ui.Button(x + 264, y, 60, 54, "+")) _fov *= .75f; if (ui.Button(x + 332, y, 60, 54, "-")) _fov *= 1.33f; bool turns = _fam.Owns(Gear.TurningCameras); if (ui.Button(x + 408, y, 130, 54, "Follow", turns && _who != 0, Act.None, _follow, turns ? null : "cameras are fixed")) _follow = !_follow; if (ui.Button(x + 554, y, 130, 54, "Back", true, Act.Menu)) { CameraOff(); return; }
            if (_g.PendingDecision == null && !FamilyStops) { FamilyPick(ui); Study(ui, dt); } Heads(ui); if (_who != 0) FilePanel(ui); else if (_man != 0) ManCard(ui); Said(ui, dt); Ticker(ui); if (_g.PendingDecision != null) Decide(ui, _g.PendingDecision); else FamilyModal(ui);
        }
    }
}
