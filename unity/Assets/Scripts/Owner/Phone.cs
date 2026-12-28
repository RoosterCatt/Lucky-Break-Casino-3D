using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>The owner in the own house: start on foot, the phone, the computer behind the cashier, debts in person, the question about the new rules.</summary>
    public sealed partial class OwnerMode
    {
        /// <summary>Name of the owner who gives the orders, for the day when several run one house. null = the only one.</summary>
        private string Who => null;
        private bool _phone, _desktop, _offer, _cardOpen; private float _up; private App _app; private Apps _apps; private readonly int[] _red = new int[13]; private int _redAll; private float _redT; private ManagerGame _hooked; private int _debtDay; private static readonly App[] FirstApps = { App.Messages, App.Bills, App.Debts };
        /// <summary>In test runs the question about the new rules stays away unless a test asks for it.</summary>
        public static bool OfferInTests;

        // ---- what the hall (Owner/Place*.cs) may fill in
        /// <summary>Things can be placed by hand: only then the shop sends crates.</summary>
        partial void PlacingReady(ref bool yes);
        /// <summary>From above: starts to build at once. what = "game:Roulette" or "good:palm". taken = true when it did.</summary>
        partial void BuildFromShop(string what, int variant, ref bool taken);
        private bool Placing { get { bool yes = false; PlacingReady(ref yes); return yes; } }

        /// <summary>Something on the screen has the mouse: nobody walks into things or picks them up meanwhile.</summary>
        private bool Busy => _phone || _desktop || _offer || _cardOpen || _footFile || _desk != Desk.None || _g.PendingDecision != null || _g.Phase == GamePhase.Closed || _g.Phase == GamePhase.Lost || _invite || FamilyCard || FamilyOver || Asking;
        private string TitleOf(PlotState p) => p.Kind == GameKind.Slot ? Casino.Core.Slots.SlotCatalog.All[p.Variant % Casino.Core.Slots.SlotCatalog.All.Count].Name : Catalog.Game(p.Kind).Name;

        // ---- begin and end

        private void PhoneBegin()
        {
            PhoneEnd(); _apps = new Apps(this); _hooked = _g; _g.DebtorAnswered += OnDebtor; _g.MessageAdded += OnMessage; _g.LevelReached += OnLevel; _debtDay = _g.Day; _redT = 0; var s = Saves.House; bool test = GameRoot.Testing && !OfferInTests;
            _offer = !_g.SecondVersion && !test && s != null && (_g.Phase == GamePhase.Preparing || _g.Phase == GamePhase.Closed) && !(s.State.TryGetValue("rules", out var r) && r == "old");
            if (!(GameRoot.Testing && !Ui.Robot && !OfferInTests) && !(s != null && s.State.TryGetValue("view", out var v) && v == "above")) { _walk = true; _pos = new Vector3(0, 0, World.Points.exit.Pos.z + 3.2f); _yaw = 0; _pitch = 2; _tab = Tab.None; Stage.ShowCeiling(true); } BuildDesk(); TutorialBegin();
        }
        private void PhoneEnd() { if (_hooked != null) { _hooked.DebtorAnswered -= OnDebtor; _hooked.MessageAdded -= OnMessage; _hooked.LevelReached -= OnLevel; _hooked = null; } _phone = _desktop = _offer = _cardOpen = false; _app = App.None; _up = 0; _scenes.Clear(); TutorialEnd(); }
        private void RememberView() { if (Saves.House != null) Saves.House.State["view"] = _walk ? "foot" : "above"; }
        private void OnMessage(PhoneMessage m) { _redT = 0; if (_phone || _desktop) return; Sound.Play("blip", null, .5f); if (m.App != PhoneApp.Money && m.Options.Count == 0) return; Hud.Toast(m.From + ": " + m.Title + "   (" + Keys.Name(Act.Phone) + ")", Pal.Gold, 5); }
        private void OnLevel(int l) { _redT = 0; Sound.Play("slot_win_small", null, .5f); Hud.Toast("Level " + l + ": " + string.Join(", ", Levels.All[l - 1].Opens), Pal.Gold, 7); }

        // ---- every frame

        private void PhoneFrame(float dt)
        {
            if ((_redT -= dt) <= 0) { _redT = .5f; _redAll = 0; if (_g.SecondVersion) for (int i = 0; i < 9; i++) { int n = _g.Waiting((PhoneApp)i); _red[1 + i] = n; if ((PhoneApp)i != PhoneApp.Marketing) _redAll += n; } _g.FamilyThere = _fam != null; }
            if (_debtDay != _g.Day) { _debtDay = _g.Day; if (_fam != null && _g.SecondVersion) { Still(); foreach (string t in FamilyHouse.CollectDebts(_g, _fam)) Hud.Toast(t, Pal.Gold, 6); _version++; } }
            for (int i = _scenes.Count - 1; i >= 0; i--) if ((_scenes[i].T += dt) > 7) _scenes.RemoveAt(i); _up = Mathf.MoveTowards(_up, _phone ? 1 : 0, dt * 5); MouseNow();
        }
        private bool PhoneFree => !_walk || Busy || _pick != null || _pickGuest != 0 || _paint != null;
        /// <summary>The one place that frees and catches the mouse on foot.</summary>
        private void MouseNow() { if (WatchTest.On || GameRoot.Testing || PauseMenu.IsOpen) return; bool free = PhoneFree; var want = free ? CursorLockMode.None : CursorLockMode.Locked; if (Cursor.lockState != want) Cursor.lockState = want; if (Cursor.visible != free) Cursor.visible = free; }

        /// <summary>Opens an app where the owner is: at the computer, else in the phone.</summary>
        private void Launch(App a)
        {
            if (a == App.Family) { _phone = _desktop = false; if (_fam == null) _invite = Saves.House != null; else Open(Desk.Office); return; }
            _app = a; if (!_desktop) _phone = true; if (Apps.Lib(a) is PhoneApp p && a != App.Messages) _g.Seen(p); _redT = 0; _apps.PageNo = 0; _apps.Letter = 0; _apps.Debtor = 0;
        }
        private void PhoneClose() { _phone = _desktop = false; }
        /// <summary>Escape goes back one step: app, home, away.</summary>
        private bool PhoneEscape() { if (_offer) return true; if (!_phone && !_desktop) return false; if (_app != App.None) _app = App.None; else PhoneClose(); return true; }

        private void PhoneScreen(Ui ui, float dt)
        {
            bool may = _g.PendingDecision == null && _g.Phase != GamePhase.Closed && _g.Phase != GamePhase.Lost && !_offer && !Asking && !_invite && !FamilyCard && !FamilyOver; if (_offer) { Offer(ui); return; } if (!may) return;
            if (ui.Key(Act.Phone)) { if (_desktop) PhoneClose(); else { _phone = !_phone; if (_phone) { _tab = Tab.None; _desk = Desk.None; Sound.Play("button", null, .4f); } } }
            Scenes(ui); if (_desktop) { Desktop(ui); return; } if (_up > .01f) Handset(ui); if (_phone) return;
            float bx = ui.W - 214, by = ui.H - (_build && !_walk ? 220 : 66); /* above the shelf in build mode */ if (_pick != null || _pickGuest != 0 || _who != 0 || _man != 0) { if (_walk) OnFoot(ui); return; } if (ui.Button(bx, by, 190, 48, "Phone", true)) { _phone = true; _tab = Tab.None; } ui.Text(Keys.Name(Act.Phone), bx + 14, by + 12, 17, Pal.Dim, 0, Face.Bold); Badge(ui, bx + 186, by + 2, _redAll); Glow(ui, Spot.PhoneButton, 0, bx, by, 190, 48); if (_walk) OnFoot(ui);
        }
        private static void Badge(Ui ui, float x, float y, int n) { if (n <= 0) return; ui.Circle(x, y, 15, Pal.Red); ui.Center(n > 99 ? "99" : n.ToString(), x, y, 19, Pal.Cream, Face.Bold, 26); }

        // ---- the phone in the hand

        private void Handset(Ui ui)
        {
            const float w = 520; float h = Mathf.Min(936, ui.H - 116), k = 1 - (1 - _up) * (1 - _up), x = ui.W - w - 22, y = Mathf.Lerp(ui.H + 10, ui.H - h - 14, k);
            ui.Round(x + 6, y + 10, w, h, 46, new Color(0, 0, 0, .45f)); ui.Round(x, y, w, h, 46, Pal.Hex("#0B0B0D")); ui.Outline(x, y, w, h, 46, Pal.Hex("#5B5348")); ui.Round(x + 10, y + 10, w - 20, h - 20, 38, Pal.Hex("#17130F")); ui.Panel(x + 10, y + 10, w - 20, h - 20, .01f); if (!_phone) return;
            ui.Text(_g.Phase == GamePhase.Open ? _g.Clock : "Closed", x + 36, y + 22, 20, Pal.Cream, 0, Face.Bold); ui.Round(x + w / 2 - 44, y + 22, 88, 18, 9, Color.black); ui.Text(Session.Money(Math.Round(_g.Finance.Cash)), x + w - 36, y + 22, 20, Pal.Gold, 1, Face.Bold);
            float top = y + 56, bottom = y + h - 72; if (_app == App.None) Home(ui, x + 24, top, w - 48, bottom, 3); else { AppHead(ui, x + 26, top, w - 52); _apps.Draw(ui, _app, x + 22, top + 54, w - 44, bottom); } if (!_phone) return;
            if (ui.Button(x + w / 2 - 130, y + h - 62, 124, 42, "Home", _app != App.None)) _app = App.None; Glow(ui, Spot.Home, 0, x + w / 2 - 130, y + h - 62, 124, 42); if (ui.Button(x + w / 2 + 6, y + h - 62, 124, 42, "Put away")) PhoneClose();
        }
        private void AppHead(Ui ui, float x, float y, float w) { ui.Text(Apps.NameOf(_app), x, y, 33, Pal.Gold, 0, Face.Serif); if (_g.SecondVersion) ui.Text("Level " + _g.Level, x + w, y + 10, 19, Pal.Dim, 1); ui.Rect(x, y + 44, w, 2, Pal.GoldDark); }

        /// <summary>The first page: the apps with their red numbers, and what else the owner does from here.</summary>
        private void Home(Ui ui, float x, float y, float w, float bottom, int cols)
        {
            string name = _g.HouseName != "" ? _g.HouseName : Saves.House?.Name ?? "Your house"; ui.Center(name, x + w / 2, y + 16, 26, Pal.Gold, Face.Serif, w - 20); ui.Center(_g.Weekday + ", day " + _g.Day + (_g.SecondVersion ? ", level " + _g.Level : ""), x + w / 2, y + 46, 19, Pal.Dim, Face.Text); if (_g.SecondVersion) ui.Bar(x + 40, y + 62, w - 80, 8, (float)_g.LevelProgress, Pal.Gold);
            float top = y + 86, foot = bottom - 132, cw = w / cols; int rows = (Apps.All.Length + cols - 1) / cols; float ch = Mathf.Min(150, (foot - top) / rows), s = Mathf.Min(92, ch - 40);
            for (int i = 0; i < Apps.All.Length; i++)
            {
                var (a, label, color) = Apps.All[i]; float cx = x + cw * (i % cols + .5f), cy = top + ch * (i / cols) + s / 2; bool dark = !_g.SecondVersion && Array.IndexOf(FirstApps, a) >= 0; if (Tile(ui, cx, cy, s, a, label, Pal.Hex(color), dark)) { Launch(a); return; } Badge(ui, cx + s / 2 - 2, cy - s / 2 + 2, _red[(int)a]); Glow(ui, Spot.Tile, (int)a, cx - s / 2, cy - s / 2, s, s);
            }
            if (cols > 3) { float under = top + ch * rows + 14; DeskCards(ui, x, under, w, foot - under - 6); if (_app != App.None) return; }
            float by = bottom - 120, bw = (w - 18) / 4; bool run = _g.Phase == GamePhase.Open; if (_g.Phase == GamePhase.Preparing) { bool games = AnyGame(); if (ui.Button(x, by, w, 56, "Open the doors", games, Act.None, true, games ? null : "Buy a game first")) { OpenUp(); return; } Glow(ui, Spot.OpenDoors, 0, x, by, w, 56); }
            else { if (ui.Button(x, by, bw, 50, _paused ? "Go" : "Pause", run, Act.None, _paused)) _paused = !_paused; for (int i = 0; i < 3; i++) { float sp = 1 << i; if (ui.Button(x + (i + 1) * (bw + 6), by, bw, 50, sp + "x", run, Act.None, !_paused && _speed == sp)) { _speed = sp; _paused = false; } } }
            if (ui.Button(x, by + 64, (w - 8) / 2, 48, _walk ? "View from above" : "Walk", true)) { PhoneClose(); ToggleWalk(); return; } if (ui.Button(x + (w + 8) / 2, by + 64, (w - 8) / 2, 48, "Next problem", Problems().Count > 0)) { PhoneClose(); if (_walk) ToggleWalk(); Next(); }
        }
        private bool AnyGame() { foreach (var p in _g.Plots) if (p.Owned && !p.Stored) return true; return false; }
        private void OpenUp() { Tell(_g.OpenDoors()); Sound.Play("door"); _paused = false; PhoneClose(); }

        private static bool Tile(Ui ui, float cx, float cy, float s, App a, string label, Color c, bool dark)
        {
            float x = cx - s / 2, y = cy - s / 2; bool over = ui.Hover(x, y, s, s + 28); if (dark) c = Color.Lerp(c, Pal.Hex("#2A2622"), .75f); ui.Round(x, y + 3, s, s, s * .24f, new Color(0, 0, 0, .5f)); ui.Round(x, y, s, s, s * .24f, over ? Color.Lerp(c, Pal.Cream, .2f) : c); if (over) ui.Outline(x - 3, y - 3, s + 6, s + 6, s * .26f, Pal.Gold); Glyph(ui, a, cx, cy, s / 92, dark ? Pal.Dim : Pal.Cream, c); ui.Center(label, cx, y + s + 17, 19, dark ? Pal.Dim : Pal.Cream, Face.Bold);
            if (Ui.Robot) ui.Seen.Add((label, new Vector2(cx, cy))); if (!over || !ui.Clicked) return false; ui.ClickSound?.Invoke(); return true;
        }
        /// <summary>Small signs made of simple shapes: i = ink, c = the colour behind.</summary>
        private static void Glyph(Ui u, App a, float x, float y, float k, Color i, Color c)
        {
            void Box(float l, float t, float w, float h, float r, Color q) => u.Round(x + l * k, y + t * k, w * k, h * k, r * k, q); void Dot(float px, float py, float r, Color q) => u.Circle(x + px * k, y + py * k, r * k, q); void Bar(float x0, float y0, float x1, float y1, float t, Color q) => u.Line(x + x0 * k, y + y0 * k, x + x1 * k, y + y1 * k, t * k, q);
            switch (a)
            {
                case App.Messages: Box(-26, -20, 52, 34, 10, i); Bar(-14, 10, -18, 24, 8, i); for (int n = -1; n < 2; n++) Dot(n * 13, -3, 4, c); break;
                case App.Shop: Box(-22, -8, 44, 32, 6, i); u.Ring(x, y - 8 * k, 15 * k, i); break;
                case App.Bills: Box(-19, -26, 38, 52, 4, i); for (int n = 0; n < 4; n++) Bar(-11, -14 + n * 10, n == 3 ? 2 : 11, -14 + n * 10, 3, c); break;
                case App.Staff: Dot(0, -12, 12, i); Box(-22, 4, 44, 24, 12, i); break;
                case App.Marketing: Bar(-20, 0, 16, 0, 16, i); Bar(16, -20, 16, 20, 9, i); Bar(-10, 6, -5, 24, 8, i); Bar(24, -8, 24, 8, 3, i); break;
                case App.Money: u.Center("$", x, y, 54 * k, i, Face.Bold); break;
                case App.Guests: Dot(-13, -9, 9, i); Dot(13, -9, 9, i); Box(-27, 4, 25, 18, 9, i); Box(2, 4, 25, 18, 9, i); break;
                case App.Debts: Dot(-6, -2, 21, i); u.Center("$", x - 6 * k, y - 2 * k, 28 * k, c, Face.Bold); Dot(17, 15, 12, c); Bar(17, 15, 17, 6, 3, i); Bar(17, 15, 24, 15, 3, i); break;
                case App.Goals: u.Center("★", x, y, 60 * k, i); break;
                case App.Games: Box(-20, -20, 40, 40, 8, i); Dot(-10, -10, 4.5f, c); Dot(10, 10, 4.5f, c); Dot(0, 0, 4.5f, c); Dot(10, -10, 4.5f, c); Dot(-10, 10, 4.5f, c); break;
                case App.Family: Box(-28, 4, 56, 9, 4, i); Box(-17, -16, 34, 24, 8, i); Bar(-17, 2, 17, 2, 4, c); break;
                default: u.Center("Aa", x, y, 40 * k, i, Face.Serif); break;
            }
        }

        // ---- the computer behind the cashier

        private static readonly Vector3 DeskAt = new Vector3(4.6f, 0, 25.4f); private static Pad _deskPad;
        private void BuildDesk()
        {
            if (_root == null || _root.Find("computer") != null) return; var t = new GameObject("computer").transform; t.SetParent(_root, false); t.position = DeskAt; if (_deskPad == null) { _deskPad = new Pad(512, 320); _deskPad.Draw(Pal.Hex("#101820"), g => { g.Center("LUCKY BREAK", 256, 120, 58, Pal.Gold, Face.Serif); g.Center("Office", 256, 190, 34, Pal.Cream); g.Rect(156, 224, 200, 3, Pal.GoldDark); }); }
            if (Kit.Has("office_chair")) Kit.Model("office_chair", t, new Vector3(-.05f, 0, -.66f), 20); // pushed back and turned, as if somebody just got up
            if (Kit.Has("office_desk")) { Kit.Canvas(Kit.Model("office_desk", t), "canvas_screen", _deskPad.Texture); return; }
            void Block(string n, Vector3 at, Vector3 size, Color c) { var b = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.Destroy(b.GetComponent<Collider>()); b.name = n; b.transform.SetParent(t, false); b.transform.localPosition = at; b.transform.localScale = size; var m = new Material(Kit.Shader); m.SetColor("_BaseColor", c); b.GetComponent<MeshRenderer>().sharedMaterial = m; }
            var wood = Pal.Hex("#4A2A18"); var black = Pal.Hex("#141416"); Block("top", new Vector3(0, .74f, 0), new Vector3(1.6f, .05f, .8f), wood); Block("left", new Vector3(-.72f, .36f, 0), new Vector3(.08f, .72f, .72f), wood); Block("right", new Vector3(.6f, .36f, 0), new Vector3(.34f, .72f, .72f), wood); Block("foot", new Vector3(0, .775f, .14f), new Vector3(.3f, .02f, .2f), black); Block("neck", new Vector3(0, .88f, .17f), new Vector3(.05f, .22f, .03f), black); Block("screen", new Vector3(0, 1.14f, .14f), new Vector3(.7f, .44f, .03f), black); Block("keys", new Vector3(0, .775f, -.18f), new Vector3(.46f, .02f, .15f), black);
            var face = Kit.Flat(t, Kit.Clear(Color.white, _deskPad.Texture), "face"); face.transform.localPosition = new Vector3(0, 1.14f, .122f); face.transform.localRotation = Quaternion.Euler(-90, 0, 0); face.transform.localScale = new Vector3(.66f, 1, .4f);
        }
        private void Desktop(Ui ui)
        {
            float w = Mathf.Min(1360, ui.W - 60), h = ui.H - 130, x = (ui.W - w) / 2, y = 104; ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, 0, .35f)); Solid(ui, x, y, w, h); ui.Text("Office", x + 28, y + 14, 30, Pal.Gold, 0, Face.Serif); if (ui.Button(x + w - 134, y + 14, 112, 42, "Get up")) { PhoneClose(); return; } ui.Rect(x + 24, y + 64, w - 48, 2, Pal.GoldDark);
            float yy = y + 78, step = Mathf.Min(64, (h - 90) / Apps.All.Length); foreach (var (a, label, _) in Apps.All) { if (ui.Button(x + 20, yy, 180, step - 8, label, true, Act.None, _app == a)) { Launch(a); return; } Badge(ui, x + 194, yy + 6, _red[(int)a]); Glow(ui, Spot.Tile, (int)a, x + 20, yy, 180, step - 8); yy += step; }
            if (_app == App.None) Home(ui, x + 230, y + 80, w - 260, y + h - 16, 6); else { ui.Text(Apps.NameOf(_app), x + 230, y + 14, 30, Pal.Cream, 0, Face.Serif); _apps.Draw(ui, _app, x + 226, y + 82, w - 250, y + h - 14); }
        }

        // ---- on foot: the computer, the staff door, people who owe

        private const float CounterIn = 19.62f, CounterOut = 21.05f;
        private void OnFoot(Ui ui)
        {
            if (Busy) return; string key = Keys.Name(Act.Use); var eye = Stage.Cam.transform; Guest who = null; float near = 3.2f; foreach (var q in _g.Guests) if (q.Debt > 0 && q.File != null && _figs.TryGetValue(q.Id, out var f)) { var h = f.P.T.position + Vector3.up * 1.3f - eye.position; float far = Vector3.Dot(eye.forward, h); if (far > .3f && far < near && Vector3.Cross(eye.forward, h).magnitude < .5f) { who = q; near = far; } }
            if (who != null && _g.SecondVersion) { ui.Prompt(key, "Talk to " + who.Name, "owes you " + Session.Money(Math.Round(who.Debt))); if (ui.Key(Act.Use)) { int id = who.File.Id; Launch(App.Debts); _apps.Debtor = id; } return; }
            var to = DeskAt - _pos; to.y = 0; if (to.magnitude < 1.7f) { ui.Prompt(key, "Sit down at the computer"); if (ui.Key(Act.Use)) { _desktop = true; _app = App.None; } return; }
            bool front = _pos.z > CounterIn - .9f && _pos.z < 20, back = _pos.z > 20.6f && _pos.z < CounterOut + .9f; if (Mathf.Abs(_pos.x) < 6.9f && Mathf.Abs(_pos.x) > 4.6f && (front || back)) { ui.Prompt(key, front ? "Behind the counter" : "Back to the hall", front ? "staff only" : null); if (ui.Key(Act.Use)) { _pos = new Vector3(Mathf.Sign(_pos.x) * 5.6f, 0, front ? CounterOut : CounterIn); Sound.Play("door", null, .5f); } }
        }

        // ---- debts in person

        private sealed class Scene { public int Guest; public string S; public Color C; public float T; } private readonly List<Scene> _scenes = new List<Scene>();
        private void OnDebtor(Debtor d, DebtAction a, DebtResult r, string text)
        {
            _redT = 0; Guest g = null; foreach (var q in _g.Guests) if (q.File != null && q.File.Id == d.Id) g = q; bool good = r == DebtResult.Paid || r == DebtResult.PaidPart || r == DebtResult.Agreed || r == DebtResult.Thanks || r == DebtResult.Promises; if (g == null) return;
            _scenes.Clear(); _scenes.Add(new Scene { Guest = g.Id, S = text, C = good ? Pal.Win : r == DebtResult.Cries || r == DebtResult.Lies ? Pal.Gold : Pal.Lose }); if (_figs.TryGetValue(g.Id, out var f)) { f.P.Gesture(good ? 0 : 1); if (_walk) { _yaw = Quaternion.LookRotation(f.P.T.position - _pos).eulerAngles.y; } }
        }
        private void Scenes(Ui ui)
        {
            if (_g.SecondVersion) foreach (var q in _g.Guests) if (q.Debt > 0 && q.File != null && q.File.Visits > 0 && _figs.TryGetValue(q.Id, out var f) && Screen(ui, f.P.T.position + Vector3.up * (f.P.Pose == Pose.Sit ? 1.65f : 2.05f), out var at)) { float far = (f.P.T.position - Stage.Cam.transform.position).magnitude; if (_walk && far > 16) continue; float r = Mathf.Clamp(150 / far, 9, 18); ui.Circle(at.x, at.y, r + 2, Pal.Ink); ui.Circle(at.x, at.y, r, Pal.Lose); ui.Center("$", at.x, at.y, r * 1.5f, Pal.Cream); }
            foreach (var s in _scenes) { if (!_figs.TryGetValue(s.Guest, out var f) || !Screen(ui, f.P.T.position + Vector3.up * 2.25f, out var p)) p = new Vector2(ui.W * .4f, ui.H * .42f); float w = Mathf.Min(460, Long(s.S, 22) + 44), h = Height(s.S, w - 36, 22) + 22, a = Mathf.Clamp01((7 - s.T) * 2); float x = Mathf.Clamp(p.x - w / 2, 10, ui.W - w - (_phone ? 560 : 10)), y = Mathf.Clamp(p.y - h - 10, 110, ui.H - h - 120); ui.Round(x, y, w, h, 14, Pal.A(Pal.Glass, a)); ui.Outline(x, y, w, h, 14, Pal.A(s.C, a)); Flow(ui, s.S, x + 18, y + 9, w - 36, 22, Pal.A(Pal.Cream, a), Face.Text, .5f); }
        }

        // ---- buying

        /// <summary>A game: a crate for the hall, or, while nothing can be placed by hand, the first free space of its kind.</summary>
        private void Buy(GameKind k, int variant)
        {
            if (_g.SecondVersion && Placing) { bool taken = false; if (!_walk) BuildFromShop("game:" + k, variant, ref taken); if (taken) { PhoneClose(); _tab = Tab.None; return; } Tell(_g.OrderGame(k, variant, Who)); return; }
            var plot = _g.Plots.FirstOrDefault(p => !p.Owned && p.Kind == k && (k != GameKind.Slot || p.Variant == variant)) ?? _g.Plots.FirstOrDefault(p => !p.Owned && p.Kind == k); if (plot == null) { Hud.Toast("No free space for one more", Pal.Lose); return; } Tell(_g.BuyGame(plot.Id, Who));
        }
        private void Buy(GoodInfo g) { bool taken = false; if (!_walk) BuildFromShop("good:" + g.Id, 0, ref taken); if (taken) { PhoneClose(); _tab = Tab.None; return; } Tell(_g.OrderGood(g.Id, Who)); }

        // ---- an old house: old or new rules

        private void Offer(Ui ui)
        {
            ui.Modal(.6f); float w = Mathf.Min(820, ui.W - 80), h = 500, x = (ui.W - w) / 2, y = (ui.H - h) / 2; ui.Panel(x, y, w, h); ui.Center("New rules for your house?", ui.W / 2, y + 52, 42, Pal.Gold, Face.Serif, w - 60);
            Flow(ui, "Levels that open new things, a phone with messages, bills with dates, campaigns with vouchers, and people who owe you money.\n\nYou keep everything you own. Your house starts at the level that fits. A copy of it as it is now is kept first.", x + 50, y + 100, w - 100, 24); if (ui.Button(x + 50, y + h - 168, w - 100, 68, "Yes, use the new rules", true, Act.Answer1, true)) { UseSecond(); return; } if (ui.Button(x + 50, y + h - 86, w - 100, 58, "No, keep it as it is", true, Act.Answer2)) { _offer = false; Saves.House.State["rules"] = "old"; Save(); }
        }
        private void UseSecond()
        {
            _offer = false; var s = Saves.House; Save(); string kept = null; try { var c = Saves.Copy(s); if (c != null) kept = "The copy is \"" + c.Name + "\"."; else { s.Pack().Write(s.PathOf("before")); kept = "The old state is in the list of older saves."; } } catch (Exception e) { Debug.LogException(e); }
            if (kept == null) { Hud.Toast("The copy could not be written. Nothing was changed.", Pal.Lose, 6); return; } var r = _g.StartSecondVersion(Who); s.State.Remove("rules"); _redT = 0; Save(); Hud.Toast(r.Message + " " + kept, Pal.Gold, 8);
        }

        // ---- the report of the day

        private void ReportMoney(Ui ui, DayReport r, float x, float yy, float w, float bottom)
        {
            var house = r.Money.HouseLines; var other = r.Money.OtherLines; float step = Mathf.Clamp((bottom - yy - 96) / Mathf.Max(1, house.Count + other.Count), 17, 27); 
            void Line(string a, decimal v, bool strong = false, bool sign = true) { ui.Text(a, x, yy, strong ? 22 : 20, strong ? Pal.Cream : Pal.Dim, 0, strong ? Face.Bold : Face.Text); ui.Text((sign && v > 0 ? "+" : "") + Session.Money(v), x + w, yy, strong ? 22 : 20, !sign ? Pal.Cream : v >= 0 ? Pal.Win : Pal.Lose, 1, Face.Digits); yy += strong ? 32 : step; }
            Line("In the safe before", r.SafeBefore, true, false); foreach (var l in house) Line(l.Name, l.Amount); Line("Profit", Math.Round(r.Profit, MidpointRounding.AwayFromZero), true); foreach (var l in other) Line(l.Name, l.Amount); Line("In the safe now", Math.Round(r.CashAfter, MidpointRounding.AwayFromZero), true, false);
        }

        /// <summary>Places for a tutorial to point at: name to rectangle on the screen (1080 high) or point in the hall.</summary>
        public static readonly Dictionary<string, Vector3> TutorialPlaces = new Dictionary<string, Vector3> { ["computer"] = DeskAt, ["counter"] = new Vector3(5.6f, 0, CounterIn), ["door"] = new Vector3(0, 0, -25.8f) };
        public string TutorialState => _offer ? "offer" : _desktop ? "computer/" + _app : _phone ? "phone/" + _app : _walk ? "foot" : "above";
    }
}
