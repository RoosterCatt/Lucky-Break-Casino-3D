using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>Playing as a guest: walk through the casino, sit down, borrow at the cashier.</summary>
    public sealed class GuestMode : IMode
    {
        private enum Panel { None, Cage, Bar, Map }
        /// <summary>The body of the player at this computer: height, breath, crouching. The floor position is _pos.</summary>
        public readonly Mover Me = new Mover { Player = 1 }; private float _wide; private Block _reach;
        private readonly Neck _neck = new Neck(); /* the head at a table, against the table: right, down */ private Vector2 _gaze; private bool _turns; private float _nod; private Keys.Spot _spot;
        private Vector3 _pos; private float _yaw, _pitch, _step, _bob, _zoneT = 99, _travel; private Station _at; private int _view; private Panel _panel; private string _zone; private Vector3 _camFrom; private Quaternion _rotFrom; private float _fovFrom; private Vector2 _lean; private float _tilt; private Person _cashier, _bartender, _guard; private float _hold;
        private static readonly string[] Drinks = { "Coffee", "Orange Fizz", "Cherry Cola", "Lemonade", "Ginger Ale" };
        private static readonly string[] Talk = { "The house always smiles. Mostly at itself.", "Craps is loud today. That means somebody is winning.", "Never chase a loss. It runs faster than you.", "The wheel by the cashier? Pretty. Expensive, but pretty.", "Blackjack with a clear head beats any lucky charm.", "Somebody won the Wheel jackpot last week. Tipped me a dollar." };
        private string _line = "";
        public Station At => _at; public Vector3 Feet => _at != null ? _pos : Me.Pos; public float Yaw => _yaw; /// <summary>Where the shoulders point (Yaw is where the eyes look), and the head against them: right, up.</summary>
        public float Body => _at != null ? _at.Root.eulerAngles.y : _neck.Body(_yaw); public Vector2 Head => _at != null ? new Vector2(_gaze.x, _nod) : new Vector2(_neck.Head(_yaw), -_pitch); /// <summary>At a table nobody turns the head unless the player does.</summary>
        public bool Looks => _at == null || _gaze != Vector2.zero; public bool Paused => PauseMenu.IsOpen;

        public void Enter()
        {
            GameRoot.Fill(_ => true); Stage.ShowCeiling(true); Hud.ShowMoney = true; Hud.ResetMoney(); _pos = World.Spawn.Pos; _yaw = 0; _pitch = 0; _at = null; _panel = Panel.None; _travel = 1; Crowd.Start(Mathf.RoundToInt(38 * Options.People)); Lock(true); Sound.PlayMusic("music_lounge"); if (Session.Player == null) Session.Choose(1); Move.Place(Me, _pos, _yaw); _pos = Me.Pos; Mayhem.Enter(); Move.Stepped += Step; Move.Landed += Land;
            var root = new GameObject("Staff").transform; _cashier = Person.Make("person_cashier", root, World.Points.cage.Clerk, 180, 5); _bartender = Person.Make("person_bartender", root, World.Points.bar.Clerk, -90, 11); _bartender.Pose = Pose.Serve; _guard = Person.Make("person_guard", root, new Vector3(3.2f, 0, -19.2f), 160, 3); Encounters.Start((_cashier, "cashier"), (_bartender, "bartender"), (_guard, "guard")); GuestMob.Enter(this); Guards.Enter(this); Floors.Enter(this);
        }
        public Person Door => _guard; public void Exit() { StandUp(); /* also in the middle of a round: a friend who is the host may close the room */ Floors.Exit(); Guards.Exit(); GuestMob.Exit(); Mayhem.Exit(); Move.Stepped -= Step; Move.Landed -= Land; Encounters.Stop(); Crowd.Stop(); if (_cashier != null) UnityEngine.Object.Destroy(_cashier.T.parent.gameObject); Hud.ShowMoney = false; Hud.Quiet(); Stage.KeyLight(null); Lock(false); Session.Save(); Jackpots.Save(); }
        public void Demo(string what) { StandUp(); if (Floors.Demo(what)) return; if (GuestShots.Show(this, what)) return; if (what.StartsWith("mob-")) { if (!GuestMob.Demo3D(what.Substring(4))) GuestMob.Demo(what.Substring(4)); return; } _panel = what == "cage" ? Panel.Cage : what == "bar" ? Panel.Bar : what == "map" ? Panel.Map : Panel.None; if (what.StartsWith("pause")) PauseMenu.Demo(what.Contains("-") ? what.Split('-')[1] : "pause"); if (what.StartsWith("table-")) { StandOn(GameRoot.Stations.First(s => s.Plot.id == what.Substring(6).TrimEnd('!'))); if (what.EndsWith("!")) _pitch = 58; } if (what.StartsWith("rules-")) { SitAt(GameRoot.Stations.First(s => s.Plot.id == what.Substring(6))); PauseMenu.Demo("rules"); } if (what == "bag") Ui.Robot = true; if (what == "cage") { _pos = World.Points.cage.Pos + Vector3.back * .4f; _yaw = 0; _pitch = 0; } }
        private static void Lock(bool on) { if (GameRoot.Testing || WatchTest.On) return; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

        // ---- sitting

        public void SitAt(Station s, int view = 0) { if (s.Shut > 0) { Hud.Toast(s.ShutWhy); return; } Me.Low = 0; if (!Friends.MaySit(s) || !Crowd.TakeChair(s, _pos, _yaw)) return; _camFrom = Stage.Cam.transform.position; _rotFrom = Stage.Cam.transform.rotation; _fovFrom = Stage.Cam.fieldOfView; _travel = GameRoot.Testing ? 1 : 0; _at = s; _view = view; s.Sit(); Lock(false); Crowd.FreeSeat(s); Crowd.Table = s; Crowd.Table = s; Stage.KeyLight(s.Root.position, s.LampHeight, s.LampPower); Sound.Play("chip_slide", null, .5f); }
        /// <summary>For tests: who made the player get up last.</summary>
        internal static string UpBy = "";
        public void StandUp()
        {
            if (_at == null) return; if (GameRoot.Testing) UpBy = new System.Diagnostics.StackTrace(1, false).ToString().Replace("\n", " <"); var s = _at; if (s.Seated) s.Leave(); _at = null; _gaze = Vector2.zero; _turns = false; Crowd.Table = null; Crowd.Table = null; decimal paid = Session.LeaveGame(); if (paid > 0) Hud.Toast("The house took back " + Session.Money(paid) + " of your debt", Pal.Gold, 5); Stage.KeyLight(null); _pos = s.GetUpAt; _pos.y = 0; _yaw = s.GetUpYaw; _pitch = 8; Lock(true); Hud.Quiet();
            Move.Place(Me, _pos, _yaw); _pos = Me.Pos;
        }
        public void Turn(float degrees) => _yaw = _neck.Turn(_yaw, degrees, Keys.Held(Act.LookAround), false, 0); public void PutAt(Vector3 at, float yaw) { Put(at, yaw); _pitch = 0; } /// <summary>Puts the player somewhere on the floor.</summary>
        /// <summary>Exactly there, also where no guest can walk (the cabin of the lift).</summary>
        public void Set(Vector3 at, float yaw) { at.y = 0; _yaw = yaw; _pos = at; Me.Pos = at; } public bool PanelOpen => _panel != Panel.None; public void Put(Vector3 at, float yaw) { _yaw = yaw; Move.Place(Me, at, yaw); _pos = Me.Pos; }
        /// <summary>For tests and pictures: on the table at once.</summary>
        public void StandOn(Station s) { StandUp(); StandBefore(s); Put(_pos, _yaw); Me.Pos = Move.Blocks.First(b => b.Station == s && b.Stand && !b.Chair).At + Vector3.up * Move.TableTop(s.Plot.kind); _pos = new Vector3(Me.Pos.x, 0, Me.Pos.z); _pitch = 24; Mayhem.Start(Me.Player, s, Me.Pos); } public Vector3 Place => _at != null ? Floor(_at) : _pos; public void PlaceAt(Vector3 p, float yaw) { Put(p, yaw); _pitch = 4; } public void LookAt(Vector3 p) { var a = Quaternion.LookRotation(p - _pos - Vector3.up * 1.66f).eulerAngles; _yaw = a.y; _pitch = Mathf.DeltaAngle(0, a.x); }
        private static Vector3 Floor(Station s) { var p = s.GetUpAt; p.y = 0; return p; }
        public void StandBefore(Station s) { _pos = s.Root.TransformPoint(s.StandAt); _pos.y = 0; _yaw = s.Root.eulerAngles.y; _pitch = 10; Put(_pos, _yaw); }

        // ---- every frame

        public void Tick(Ui ui, float dt)
        {
            Crowd.Tick(dt, _pos); Floors.Tick(ui, dt); foreach (var p in new[] { _cashier, _bartender, _guard }) p?.Tick(dt); Room(dt); if (GameRoot.FreeCam != null) { var f = GameRoot.FreeCam; Stage.Cam.transform.SetPositionAndRotation(new Vector3(f[0], f[1], f[2]), Quaternion.Euler(f[4], f[3], 0)); Stage.Cam.fieldOfView = f.Length > 5 ? f[5] : 62; Hud.ShowMoney = false; return; } if (GuestMob.Before(ui, dt)) { Encounters.ForFriends(ui, dt, Place, _yaw, _at); Guards.Wait(dt); return; } if (Guards.Outside(ui, dt)) { Encounters.ForFriends(ui, dt, Place, _yaw, _at); return; }
            Hud.ShowMoney = true; if (!Floors.Riding) Encounters.Tick(ui, dt, _at != null ? Floor(_at) : _pos, _at != null ? _at.GetUpYaw : _yaw, _at, _panel == Panel.None); else Encounters.ForFriends(ui, dt, Place, _yaw, _at); if (_at != null) Seated(ui, dt); else Walking(ui, dt); Panels(ui); Mayhem.Tick(ui, dt, Me, Put); GuestMob.After(ui, dt); if (!Floors.Riding) Guards.Tick(ui, dt); else Guards.Wait(dt);
        }

        private void Seated(Ui ui, float dt)
        {
            var views = _at.Views; _view %= views.Length; var (eye, look) = views[_view]; eye = _at.Root.TransformPoint(eye + Friends.SeatShift(_at)); look = _at.Root.TransformPoint(look); var want = new Vector2(Mathf.Clamp(ui.Mouse.x / ui.W * 2 - 1, -1, 1), Mathf.Clamp(ui.Mouse.y / ui.H * 2 - 1, -1, 1)); if (GameRoot.Testing) want = Vector2.zero; bool turns = _travel >= 1 && _panel == Panel.None && !ui.DialogOpen && !PauseMenu.IsOpen && Keys.Held(Act.LookAround); if (turns) want = _lean; TurnHead(turns, dt); _lean = Vector2.Lerp(_lean, want, 1 - Mathf.Exp(-dt * 3));
            _tilt = Mathf.Lerp(_tilt, Encounters.Asks ? 0 : Mathf.Max(0, -_lean.y - .62f) * 42, 1 - Mathf.Exp(-dt * 6)); // the table stays where it is while the mouse goes to the answers
            var rot = Quaternion.LookRotation(look - eye) * Quaternion.Euler(_lean.y * 2.4f - _tilt, _lean.x * 4f, 0); if (_gaze != Vector2.zero) { /* the eyes leave the table: the further to the side, the more level */ var to = rot.eulerAngles; float down = Mathf.Clamp(Mathf.LerpAngle(Mathf.DeltaAngle(0, to.x), 6, Mathf.Abs(_gaze.x) / Neck.End) + _gaze.y, -45, 70); _nod = -down; rot = Quaternion.Euler(down, to.y + _gaze.x, 0); } _travel = Mathf.Min(1, _travel + dt * 1.7f); float k = _travel * _travel * (3 - 2 * _travel); var cam = Stage.Cam; cam.transform.SetPositionAndRotation(Vector3.Lerp(_camFrom, eye, k), Quaternion.Slerp(_rotFrom, rot, k) * Quaternion.Euler(Encounters.Sway)); cam.fieldOfView = Mathf.Lerp(_fovFrom, _at.Fov, k);
            if (_travel < 1) return; bool free = _panel == Panel.None; if (free) _at.Play(ui, dt); if (!free) return;
            bool dialog = ui.DialogOpen, wants = ui.Button(ui.W - 206, 24, 180, 54, "Stand up", !dialog, Act.StandUp); if (views.Length > 1 && ui.Button(ui.W - 366, 24, 146, 54, "View", !dialog, Act.View)) { _view++; _camFrom = cam.transform.position; _rotFrom = cam.transform.rotation; _fovFrom = cam.fieldOfView; _travel = .25f; }
            Broke(ui, dt);
            if (wants) { if (_at.CanLeave) StandUp(); else if (ui.Clicked) Hud.Toast(_at.LeaveReason); else PauseMenu.Show(); } else if (!dialog && ui.Key(Act.Menu)) PauseMenu.Show();
        }

        private float _broke;
        /// <summary>No money for the smallest bet: the house lends right here, by the rules of the cashier. With shared money the way back into the game goes over the pot.</summary>
        private void Broke(Ui ui, float dt)
        {
            bool none = Session.ToBet < Casino.Core.CasinoRules.SmallestChip && _at.CanLeave && !Hud.Showing && _at.OnTable == 0; _broke = none ? _broke + dt : 0; if (!none || TeamPot.In && _broke < 1.5f) return; /* chips of the pot come by themselves after a round */
            bool lend = Session.CanBorrow, put = !lend && TeamPot.In && Purse.Balance >= Casino.Core.CasinoRules.SmallestChip; if (!lend && !TeamPot.In) return; string wait = put ? TeamPot.Wait : "";
            float w = put ? 700 : 660, x = ui.W / 2 - w / 2, y = Mathf.Max(192, Encounters.Low + 10); ui.Panel(x, y, w, 120); ui.Text(lend ? "You are out of money" : "You have no team chips left", x + 24, y + 20, 30, Pal.Gold, 0, Face.Bold);
            ui.Text(lend ? "The house lends you " + Session.Money(Loan.Amount) + ". Interest runs every round." + (TeamPot.In && TeamPot.Page.Free >= 1 ? " Or take more of the pot: key " + Keys.Name(Act.Team) + "." : "") : put ? wait != "" ? wait + "." : "There is " + Session.Money(Purse.Balance) + " in your own wallet. Put it into the pot to play." : TeamPot.Page.Free >= 1 ? Session.Money(TeamPot.Page.Free) + " still lies in the pot. Take more of it: key " + Keys.Name(Act.Team) + ", shared money." : "Your friends carry what is left of the pot, " + Session.Money(TeamPot.Page.Worth) + ".", x + 24, y + 70, 21, Pal.Dim);
            if (lend) { if (ui.Button(x + w - 170, y + 14, 146, 46, "Borrow", true, Act.Borrow, true)) Lend(); } else if (put && ui.Button(x + w - 230, y + 14, 206, 46, "Put in " + Session.Money(Purse.Balance), wait == "", Act.Borrow, true)) { if (TeamPot.Join(TeamPot.Most)) Sound.Play("chip_slide"); }
        }

        /// <summary>At a table: the pointer is put away while the mouse chooses on the wheel of signals.</summary>
        public void Grab(bool on) { if (_at == null || GameRoot.Testing || WatchTest.On) return; if (on) Keys.PointerAt(out _spot); Lock(on); if (!on) Keys.PointerTo(_spot); }
        /// <summary>With the key held at a table the mouse turns the head instead of moving over the felt; let go, the head comes back and the pointer lies where it was.</summary>
        private void TurnHead(bool on, float dt)
        {
            if (on != _turns && (on || !PauseMenu.IsOpen)) { _turns = on; bool mine = !GameRoot.Testing && !WatchTest.On; if (on && mine) Keys.PointerAt(out _spot); Lock(on); if (!on && mine) Keys.PointerTo(_spot); }
            if (on) { Ui.TurningAt = Time.frameCount; var m = Keys.Look(); _gaze = new Vector2(Mathf.Clamp(_gaze.x + m.x, -Neck.End, Neck.End), Mathf.Clamp(_gaze.y + m.y, -50, 30)); } else if (_gaze != Vector2.zero) { _gaze *= Mathf.Exp(-dt * 9); if (_gaze.sqrMagnitude < .1f) _gaze = Vector2.zero; }
        }

        private void Walking(Ui ui, float dt)
        {
            bool free = _panel == Panel.None && !Floors.Choosing; if (Floors.Choosing && Cursor.lockState == CursorLockMode.Locked) Lock(false); if (free && (!GameRoot.Testing || Ui.Robot))
            {
                if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused && !Ui.Robot && !PauseMenu.IsOpen) Lock(true); var look = Keys.Look(); _pitch = Mathf.Clamp(_pitch + look.y, -70, 75);
                var go = Keys.Walk(); _yaw = _neck.Turn(_yaw, look.x, Keys.Held(Act.LookAround) && !Mayhem.Carried, go.sqrMagnitude > .01f || !Me.Grounded, dt); var wish = new MoveWish { Yaw = _neck.Way }; if (!Mayhem.Carried) { wish.Go = new Vector2(go.x, go.z); wish.Sprint = Keys.Held(Act.Sprint); wish.Slow = Keys.Held(Act.Stroll); wish.Crouch = Keys.Held(Act.Crouch); wish.Jump = ui.Key(Act.Jump) && !Encounters.Holds; }
                _pos = new Vector3(_pos.x, Me.Pos.y, _pos.z); if ((Me.Pos - _pos).sqrMagnitude > .0001f) Move.Place(Me, _pos, _yaw); /* somebody else moved the player */ float before = Me.Speed; Move.Step(Me, wish, dt); Friends.Moving = Me.Climbing ? 3 : !Me.Grounded ? 1 : Me.Low > .5f ? 2 : 0; _pos = new Vector3(Me.Pos.x, 0, Me.Pos.z); if (Me.Grounded) _bob += Me.Speed * dt * 4.2f; if (Me.Sprinting > .3f && ui.Key(Act.Push)) Mayhem.PullChair(Me);
            }
            float back = Keys.Held(Act.LookBack) ? 180 : 0; float bob = Options.Bob ? Mathf.Sin(_bob) * .018f * (1 + Me.Sprinting) : 0; var cam = Stage.Cam; cam.transform.SetPositionAndRotation(_pos + Me.Snap + _neck.Eyes(_yaw) + Vector3.up * (Me.Pos.y + Me.Eye + bob), Quaternion.Euler(_pitch, _yaw + back, 0) * Quaternion.Euler(Encounters.Sway)); _wide = Me.Sprinting * 8; cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, Options.View + _wide, 1 - Mathf.Exp(-dt * 8)); if (GameRoot.Testing) cam.fieldOfView = 66; Breath(ui, dt);
            var zone = World.ZoneAt(_pos); if (zone == null || zone.id == _zone) _zoneNew = 0; else if ((_zoneNew += dt) > .7f || _zone == null) { _zoneNew = 0; _zone = zone.id; if (!_zoneSaid.TryGetValue(_zone, out float said) || Time.time - said > 25) { _zoneT = 0; _zoneSaid[_zone] = Time.time; } } _zoneT += dt; if (_zoneT < 3 && zone != null && free && zone.id == _zone && !GuestMob.AtDoor) { float a = Mathf.Min(1, Mathf.Min(_zoneT * 3, (3 - _zoneT) * 2)); float nw = Ui.Width(zone.name, 54, Face.Serif) + 70; ui.Round(ui.W / 2 - nw / 2, 52, nw, 78, 20, new Color(.055f, .043f, .035f, .97f * a)); ui.Center(zone.name, ui.W / 2 + 2, 92, 54, new Color(0, 0, 0, .7f * a), Face.Serif); ui.Center(zone.name, ui.W / 2, 90, 54, Pal.A(Pal.Gold, a), Face.Serif); }
            if (!free) return; ui.Circle(ui.W / 2, ui.H / 2, 3, new Color(1, .95f, .8f, .7f)); if (_hintFor != Keys.Version) { _hintFor = Keys.Version; string N(Act a) => Keys.Name(a); _hint = N(Act.Forward) + " " + N(Act.Left) + " " + N(Act.Back) + " " + N(Act.Right) + " walk   " + N(Act.Sprint) + " run   " + N(Act.Jump) + " jump   " + N(Act.Use) + " use   " + N(Act.Map) + " map   " + N(Act.Menu) + " menu"; } ui.Text(_hint, 30, ui.H - 44, 20, new Color(.9f, .85f, .75f, .55f)); if (Encounters.Holds || Encounters.Ate) return;
            bool up = Me.Pos.y > .3f || !Me.Grounded; if (!up && !Encounters.ItemNear && !GuestMob.StoryNear && !GuestMob.Whispered /* its page lies over the offers, and a click on it is no wish to sit down */) Offers(ui); if (_at != null || !(GameRoot.Mode is GuestMode)) return; if (ui.Key(Act.Map) && !up) Open(Panel.Map); else if (ui.Key(Act.Menu)) PauseMenu.Show();
        }
        private float _zoneNew; private readonly Dictionary<string, float> _zoneSaid = new Dictionary<string, float>(); private string _hint = ""; private int _hintFor = -1;
        /// <summary>What the player can use, sit at or talk to here.</summary>
        private void Offers(Ui ui)
        {
            if (Floors.Offer(ui)) return; var near = Nearest(); int who = Encounters.InFront(out string name); if (who != 0 && ui.Key(Act.Talk)) { Encounters.Talk(who); return; } string use = Keys.Name(Act.Use); bool E() => ui.Key(Act.Use); float cage = Flat(World.Points.cage.Pos), bar = Flat(World.Points.bar.Pos), exit = Flat(World.Points.exit.Pos);
            if (cage < 2.4f && Faces(World.Points.cage.Clerk)) { ui.Prompt(use, "Cashier", "Borrow money or pay it back"); if (E()) Open(Panel.Cage); }
            else if (bar < 2.2f && Faces(World.Points.bar.Clerk)) { ui.Prompt(use, "Talk to the bartender"); if (E()) { _line = Talk[UnityEngine.Random.Range(0, Talk.Length)]; Open(Panel.Bar); GuestMob.Did(Casino.Mob.Deed.SmallTalk, 1, 5); } }
            else if (exit < 1.6f && Mathf.Abs(Mathf.DeltaAngle(_yaw, 180)) < 70) { ui.Prompt(use, "Leave the casino"); if (E()) { if (GuestMob.Door() || !PauseMenu.MayGo()) return; decimal paid = Session.LeaveGame(); GameRoot.Go("MenuMode"); } }
            else if (near != null && near.Shut > 0) { ui.Prompt("-", near.Title, near.ShutWhy); if (who != 0 && E()) Encounters.Talk(who); }
            else if (near != null) { ui.Prompt(use, near.Title, Friends.Note(near) ?? (near.Info == null ? "" : near.Info + ".  ") + "Max bet: " + near.MaxBetText); if (E() || ui.Clicked && Me.Sprinting < .3f) { SitAt(near); return; } if (who != 0) ui.Center(Keys.Name(Act.Talk) + "  Talk to " + name, ui.W / 2, ui.H * .7f - 24, 22, Pal.Cream); }
            else if (who != 0) { ui.Prompt(use, "Talk to " + name); if (E()) Encounters.Talk(who); }
        }
        private float _air;
        /// <summary>The breath bar shows only while it is used.</summary>
        private void Breath(Ui ui, float dt) { _air = Mathf.MoveTowards(_air, Me.Breath < .995f ? 1 : 0, dt * 3); if (_air <= 0) return; float w = 260, x = ui.W / 2 - w / 2, y = ui.H - 74; ui.Round(x - 4, y - 4, w + 8, 16, 8, new Color(0, 0, 0, .5f * _air)); ui.Round(x, y, Mathf.Max(8, w * Me.Breath), 8, 4, Pal.A(Me.Tired ? Pal.Lose : Pal.Cream, .85f * _air)); }
        private int _foot; private int Foot() { int many = Sound.Clip("footstep_marble_9") != null ? 9 : 6; _foot = (_foot + UnityEngine.Random.Range(1, many)) % many; return _foot + 1; }
        private void Step(Mover b, Block on) { if (b != Me) return; if (on != null) { Sound.Play("chip_place", null, .25f, .7f); return; } var z = World.ZoneAt(b.Pos); bool soft = z != null && z.floor.StartsWith("carpet"); Sound.Play((soft && z.id != "corridor" ? "footstep_carpet_" : "footstep_marble_") + Foot(), null, (soft ? .5f : .3f) * (b.Low > .5f ? .35f : 1)); }
        private void Land(Mover b, Block on, float height) { if (b != Me) return; Step(b, on); Sound.Play("footstep_marble_" + Foot(), null, Mathf.Clamp(height * .5f, .15f, .7f), .7f); }
        private float Flat(Vector3 p) { p.y = 0; return Vector3.Distance(p, _pos); }
        private bool Faces(Vector3 p) { var d = p - _pos; d.y = 0; return Vector3.Angle(Quaternion.Euler(0, _yaw, 0) * Vector3.forward, d) < 60; }
        private Station Nearest()
        {
            Station best = null; float bs = 99; var fwd = Quaternion.Euler(0, _yaw, 0) * Vector3.forward; foreach (var s in GameRoot.Stations) { if (!s.Root.gameObject.activeInHierarchy) continue; var l = s.Root.InverseTransformPoint(_pos); var f = World.Footprint(s.Plot.kind) / 2; float dx = Mathf.Max(0, Mathf.Abs(l.x) - f.x), dz = Mathf.Max(0, Mathf.Abs(l.z) - f.y), d = Mathf.Sqrt(dx * dx + dz * dz); if (d > 1.35f || l.z > f.y * .6f && s.Dealer != null) continue; var to = s.Root.position - _pos; to.y = 0; float a = Vector3.Angle(fwd, to); if (a > 62) continue; float score = d + a / 40; if (score < bs) { bs = score; best = s; } }
            return best;
        }
        private int _opened; private void Open(Panel p) { _opened = Time.frameCount; _panel = p; Lock(false); Sound.Play("button", null, .5f); }
        private void Close() { _panel = Panel.None; if (_at == null) Lock(true); }
        private static void Lend() { if (Loan.Take(out var got)) { Sound.Play("register"); Hud.Toast("The house lent you " + Session.Money(got), Pal.Gold, 4); } }

        private void Panels(Ui ui)
        {
            if (_opened == Time.frameCount) return; /* the key that opened it must not close it */ float cx = ui.W / 2, cy = ui.H / 2; switch (_panel)
            {
                case Panel.Cage:
                    ui.Navigate(); ui.Modal(.45f); ui.Panel(cx - 330, cy - 230, 660, 470); ui.Center("Cashier", cx, cy - 180, 48, Pal.Gold, Face.Serif); var w = Session.Wallet; Row(ui, cx, cy - 122, "Your money", Session.Money(w.Balance), Pal.Cream); Row(ui, cx, cy - 78, "You owe the house", Session.Money(w.Debt), w.Debt > 0 ? Pal.Lose : Pal.Cream); Row(ui, cx, cy - 34, "Rounds played", w.RoundsPlayed.ToString("#,0"), Pal.Cream); Row(ui, cx, cy + 10, "Won / lost so far", Session.Money(w.LifetimeWon) + " / " + Session.Money(w.LifetimeLost), Pal.Cream);
                    ui.Paragraph(w.CanBorrow && !Session.CanBorrow ? "You can still play with " + Session.Money(TeamPot.Left) + " of the shared pot. We lend when less than " + Session.Money(Casino.Core.CasinoRules.SmallestChip) + " of it is left." : w.CanBorrow ? "We lend " + Session.Money(Loan.Amount) + ". Interest runs with every round you play." : w.Debt > 0 ? "Get up from a table you played at and your debt is paid first." : "We lend " + Session.Money(Loan.Amount) + " when you have less than $1. Every new floor makes the loan bigger.", cx - 280, cy + 54, 560, 20, Pal.Dim, Face.Text, .5f);
                    if (ui.Button(cx - 290, cy + 118, 280, 66, "Borrow " + Session.Money(Loan.Amount), Session.CanBorrow, Act.Borrow, true)) Lend(); if (ui.Button(cx + 10, cy + 118, 280, 66, "Pay back", w.Debt > 0 && w.Balance > 0, Act.PayBack, false, "as much as you can")) { decimal paid = w.SettleDebtOnLeave(); Session.Save(); if (paid > 0) { Sound.Play("register"); Hud.Toast("Paid back " + Session.Money(paid), Pal.Gold); } } if (ui.Button(cx - 90, cy + 194, 180, 40, "Close", true, Act.Menu)) Close(); break;
                case Panel.Bar:
                    ui.Navigate(); ui.Modal(.3f); ui.Panel(cx - 360, ui.H - 330, 720, 270); if (!string.IsNullOrEmpty(_line)) ui.Center("“" + _line + "”", cx, ui.H - 276, 27, Pal.Cream, Face.Serif, 660); ui.Center("On the house:", cx, ui.H - 226, 22, Pal.Dim, Face.Text); for (int i = 0; i < Drinks.Length; i++) if (ui.Choice(i + 1, cx - 340 + i * 137, ui.H - 200, 130, 58, Drinks[i])) { _line = i == 0 ? "Black, no sugar. Good luck out there." : "One " + Drinks[i] + ", ice cold."; Sound.Play("potion", null, .6f); _bartender.Gesture(1); GuestMob.Drank(i); } if (ui.Button(cx - 90, ui.H - 124, 180, 48, "Thanks", true, Act.Menu)) Close(); break;
                case Panel.Map: Map(ui); break;
            }
        }
        private static void Row(Ui ui, float cx, float y, string a, string b, Color c) { ui.Text(a, cx - 280, y, 27, Pal.Dim); ui.Text(b, cx + 280, y, 29, c, 1, Face.Digits); }

        /// <summary>Floor plan; a click walks you straight to a game.</summary>
        private void Map(Ui ui)
        {
            ui.Modal(.72f); float sc = Mathf.Min(15.2f, (ui.H - 170) / 61f), ox = ui.W / 2, oy = ui.H / 2 + 40; float dx = Floors.X; bool Of(Rect a) => World.FloorOf(a.center.x) == Floors.Now - 1; Vector2 P(float x, float z) => new Vector2(ox + (x - dx) * sc, oy - z * sc); ui.Center(Floors.Now > 1 ? Floors.Name(Floors.Now) : "Floor plan", ui.W / 2, 50, 46, Pal.Gold, Face.Serif);
            foreach (var z in World.Zones) if (Of(z.Area)) { var a = P(z.Area.xMin, z.Area.yMax); ui.Rect(a.x, a.y, z.Area.width * sc, z.Area.height * sc, z.id == "pit" ? Pal.Hex("#3A1620") : z.id == "slots" ? Pal.Hex("#26163A") : z.id == "bar" ? Pal.Hex("#3A2716") : z.id == "den" ? Pal.Hex("#2A2622") : z.id == "cantina" ? Pal.Hex("#123038") : z.id == "poker" ? Pal.Hex("#14301F") : Pal.Hex("#3B332A")); }
            foreach (var s in World.Solids) if (Of(s.Area)) { var a = P(s.Area.xMin, s.Area.yMax); ui.Rect(a.x, a.y, s.Area.width * sc, s.Area.height * sc, Pal.GoldDark); }
            Station hover = null; foreach (var s in GameRoot.Stations) if (World.FloorOf(s.Plot.Pos.x) == Floors.Now - 1) { var f = World.Footprint(s.Plot.kind) * sc; if (Mathf.Abs(Mathf.Sin(s.Plot.yaw * Mathf.Deg2Rad)) > .7f) f = new Vector2(f.y, f.x); var c = P(s.Plot.Pos.x, s.Plot.Pos.z); bool h = ui.Hover(c.x - f.x / 2 - 3, c.y - f.y / 2 - 3, f.x + 6, f.y + 6); if (h) hover = s; ui.Round(c.x - f.x / 2, c.y - f.y / 2, f.x, f.y, 4, h ? Pal.Cream : s.Plot.kind == "slot" ? Pal.Purple : Pal.Green); }
            foreach (var z in World.Zones) if (Of(z.Area)) { var c = P(z.Area.center.x, z.Area.yMin + 15 / sc); ui.Center(z.name, c.x, c.y, 19, new Color(1, .93f, .8f, .85f), Face.Bold, z.Area.width * sc - 4); } var cg = P(0, World.Points.cage.Pos.z); bool hc = Floors.Now == 1 && ui.Hover(cg.x - 60, cg.y - 14, 120, 40); if (Floors.Now == 1) { ui.Round(cg.x - 60, cg.y - 12, 120, 30, 8, hc ? Pal.Cream : Pal.Gold); ui.Center("Cashier", cg.x, cg.y + 3, 20, Pal.Ink); } var me = P(_pos.x, _pos.z); ui.Circle(me.x, me.y, 9, Pal.Ink); ui.Circle(me.x, me.y, 7, Pal.Cyan);
            GuestMob.OnMap(ui, P); string tip = hover != null ? hover.Title + (hover.Info != null ? ": " + hover.Info : "") : hc ? "Cashier" : "Click a game to go there"; ui.Center(tip, ui.W / 2, 100, 26, Pal.Cream);
            if (ui.Clicked && (hover != null || hc)) { if (_at != null) { if (!_at.CanLeave) { Hud.Toast(_at.LeaveReason); return; } StandUp(); } if (hover != null) StandBefore(hover); else { Put(World.Points.cage.Pos, 0); _pitch = 0; } Sound.Play("door", null, .5f); Close(); } if (ui.Button(ui.W - 226, 30, 200, 56, "Close", true, Act.Menu) || ui.Key(Act.Map)) Close();
        }

        private float _farT = 12, _pageT = 70; private int _farLast;
        /// <summary>Single sounds from somewhere else in the house, now and then.</summary>
        private void Far(float dt, float quiet)
        {
            if ((_pageT -= dt) < 0) { _pageT = UnityEngine.Random.Range(110f, 240f); Sound.Play("far_page", null, .3f * quiet * Sound.Room); return; } if ((_farT -= dt) > 0) return; _farT = UnityEngine.Random.Range(8f, 26f);
            int k = UnityEngine.Random.Range(0, 4); if (k == _farLast) k = (k + 1) % 4; _farLast = k; string kind = k == 0 ? "craps" : k == 1 ? "slot" : null; var from = kind == null ? null : GameRoot.Stations.Where(s => s.Plot.kind == kind && (s.Root.position - _pos).sqrMagnitude > 36).ToList(); if (from != null && from.Count == 0) return;
            var at = from != null ? from[UnityEngine.Random.Range(0, from.Count)].Root.position : k == 2 ? World.Points.bar.Clerk : _pos + Quaternion.Euler(0, UnityEngine.Random.value * 360, 0) * Vector3.forward * UnityEngine.Random.Range(9f, 18f); Sound.Play(k == 0 ? "far_cheer" : k == 1 ? "far_coins" : k == 2 ? "far_glass" : "far_laugh", at + Vector3.up, .8f * quiet, 1, 45);
        }
        private void Room(float dt)
        {
            float Near(string id, float reach) { var z = (World.Zones.FirstOrDefault(q => q.id == "f" + Floors.Now + "_" + id) ?? World.Zones.First(q => q.id == id)).Area; float dx = Mathf.Max(z.xMin - _pos.x, 0, _pos.x - z.xMax), dz = Mathf.Max(z.yMin - _pos.z, 0, _pos.z - z.yMax); return Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dz * dz) / reach); }
            float den = Near("den", 5), can = Near("cantina", 5), quiet = 1 - .8f * Mathf.Max(den, can); Sound.Loop("amb_crowd", .5f * quiet); Sound.Loop("amb_slots", .75f * Near("slots", 16) * quiet); Sound.Loop("amb_bar", .7f * Near("bar", 9) * quiet); Sound.Loop("amb_dungeon", .9f * den); Sound.Loop("amb_cantina", .8f * can); if (Sound.Clip("music_lounge") != null) Sound.Duck = quiet; Far(dt, quiet);
        }
    }
}
