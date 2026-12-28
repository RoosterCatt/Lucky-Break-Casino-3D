using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>The places of the mob story as real rooms (MobSets.cs) with the texts and buttons laid over them. A place without a model stays a drawn page.</summary>
    public static partial class GuestMob
    {
        private static readonly Dictionary<string, Person> _cast = new Dictionary<string, Person>(); private static readonly List<Figure> _figures = new List<Figure>(); private static Transform _lid; private static float _lidAt; private static GameObject _stoneNode; private static Material _tip; private static Pad _stonePad; private static int _stoneFor = -1;
        /// <summary>Loads all places behind the loading picture and puts them in the place of the drawn pages.</summary>
        public static IEnumerator WarmRooms()
        {
            yield return MobSet.Warm(Furnish); if (GameRoot.Arg("-peek") != null) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; } if (MobSet.Has("road")) { _stonePad = new Pad(512, 782); Carve(null); }
            void In(MobPlace at, string set, Func<string> view, Action<Ui> draw, bool dark = false) { if (MobSet.Has(set)) Rooms[at] = new Room3D(set, view, draw); }
            In(MobPlace.CarPark, "carpark", () => My.Talk == null ? "walk" : My.Talk.ScriptId == "smoker" ? "smoker" : "door", CarParkWalk); In(MobPlace.Car, "carpark", () => My.Talk == null ? "car" : "door", Car3D); In(MobPlace.BackRoom, "backroom", () => "room", GoOn); In(MobPlace.Road, "road", () => "drive", GoOn); In(MobPlace.Washroom, "washroom", () => "room", Washroom3D); In(MobPlace.Kitchen, "kitchen", () => "room", Kitchen3D); In(MobPlace.Home, "home", () => "room", Home3D);
        }
        private static readonly Dictionary<string, (string model, string top, string legs)> Talkers = new Dictionary<string, (string, string, string)> { ["pym"] = ("person_pitboss", null, null), ["lavender"] = ("person_woman4", "#5E5470", "#2A2A32"), ["otis"] = ("person_guard", null, null), ["desmond"] = ("person_man3", "#6E1F3A", "#6E1F3A"), ["sunday"] = ("person_man4", "#26282E", "#1C1D22") };
        private static Color? Hex(string s) => s == null ? (Color?)null : Pal.Hex(s);
        private static void Furnish(MobSet s)
        {
            switch (s.Name)
            {
                case "carpark":
                    _lid = Kit.Find(s.Model, "boot_lid"); s.Mirror(-7.03f + .03f * Mathf.Sin(48 * Mathf.Deg2Rad), .98f, 6.3f + .03f * Mathf.Cos(48 * Mathf.Deg2Rad), 48, .62f, 1.6f);
                    var sm = s.Add("person_man", 3.10f, .62f, 205, 5, Pal.Hex("#3A3630"), Pal.Hex("#23252C")); sm.Arms = Arms.Glass; _tip = Kit.Clear(new Color(3, .7f, .15f, 1)); var hand = Kit.Flat(s.Root, _tip, "cigarette"); hand.transform.localScale = Vector3.one * .012f; _cast["tip"] = sm; _tipAt = hand.transform;
                    s.Add("person_man4", 5.3f, 4.55f, 232, 11, Pal.Hex("#4A4436"), Pal.Hex("#26262B")).Arms = Arms.Hip; s.Add("person_woman3", 1.75f, -10.4f, 170, 21).Arms = Arms.Glass; s.Add("person_man2", 2.5f, -10.2f, 235, 22).Arms = Arms.Front; s.Add("person_guard", -1.9f, -12.2f, 180, 23, y: .14f).Arms = Arms.Front; foreach (var p in s.People) if (Mathf.Abs(p.T.localPosition.z - 10.3f) < .3f) p.T.localPosition += Vector3.up * .14f;
                    YardPeople(s); _figures.Add(new Figure(s, -5.92f, 6.72f, 158)); break;
                case "washroom": s.Mirror(-.9f, 1.695f, -2.07f, 0, 3.4f, 1.15f); _figures.Add(new Figure(s, -.9f, -1.12f, 0)); break;
                case "backroom": foreach (var t in Talkers) { var p = s.Add(t.Value.model, 0, -.72f, 180, 31, Hex(t.Value.top), Hex(t.Value.legs), true); p.Pose = Pose.Sit; p.SeatHeight = .47f; _cast[t.Key] = p; } break;
                case "road": var d = s.Add("person_guard", -1.15f, .25f, 150, 41, y: .02f); d.Arms = Arms.Front; _cast["drive"] = d; _stoneNode = Kit.Find(s.Model, "stone")?.gameObject; if (_stoneNode != null) _stoneNode.SetActive(false); break;
                case "kitchen": var cook = s.Add("person_bartender", 1.28f, -2.4f, 100, 51, Pal.Hex("#D8D4CA")); cook.Arms = Arms.Front; break;
            }
        }
        private static Transform _tipAt; private static bool _stay;
        /// <summary>Messages wait while somebody talks and while the headstone is shown.</summary>
        public static bool Quiet => On && !PauseMenu.IsOpen && (_card == Card.Stone || My.Talk != null);

        private sealed class Room3D : IMobPlace
        {
            private readonly string _set; private readonly Func<string> _view; private readonly Action<Ui> _draw; private float _t; private string _was;
            public Room3D(string set, Func<string> view, Action<Ui> draw) { _set = set; _view = view; _draw = draw; }
            private static float _dressMs, _drawMs; private static int _gc; private string _log = ""; private double _at; private float _worst; private int _n; private void Pace() { if (GameRoot.Arg("-peek") == null || _n < 0) return; double now = Time.realtimeSinceStartupAsDouble; if (_n++ > 0) { float ms = (float)(now - _at) * 1000; if (ms > 12 && _log.Length < 400) _log += $" [{_n}: {ms:0} ms, dress {_dressMs:0.0} draw {_drawMs:0.0} gc {GC.CollectionCount(0) - _gc}]"; _worst = Mathf.Max(_worst, ms); } _at = now; _gc = GC.CollectionCount(0); _dressMs = _drawMs = 0; if (_t > 2) { Debug.Log($"PEEK entry {_set} {_view()}: worst picture {_worst:0.0} ms, {_n / _t:0} pictures a second in the first two seconds{_log}"); _log = ""; _n = -1; } }
            public void Open() { _t = 0; _n = 1; _worst = 0; _at = Time.realtimeSinceStartupAsDouble; _was = null; if (MobSet.Now?.Name != _set) MobSet.Get(_set).Leave(); }
            public void Close() { _leftFrame = Time.frameCount; _leftView = _was ?? ""; _was = null; MobSet.Use(null); }
            public void Backdrop(Ui ui, float dt)
            {
                if (!_onFoot) Mouse(false); _onFoot = false; MobSet.Use(_set); var s = MobSet.Now; _t += dt; Pace(); string v = _view(); bool cut = _was == null; _was = v; if (_stoneNode != null) _stoneNode.SetActive(false);
                if (_set == "backroom" && My.Talk != null) foreach (var k in Talkers.Keys) _cast[k].Go.SetActive(k == My.Talk.ScriptId || k == "pym" && !Talkers.ContainsKey(My.Talk.ScriptId));
                var m = new Vector2(Mathf.Clamp(ui.Mouse.x / ui.W * 2 - 1, -1, 1), Mathf.Clamp(1 - ui.Mouse.y / ui.H * 2, -1, 1)); if (ui.Mouse.x < 0) m = Vector2.zero; if (v == "walk") { if (cut && !_stay) YardStart(); _stay = false; YardEye(s, cut, dt); } else s.Aim(v, cut ? 1 : 1 - Mathf.Exp(-dt * 5), m);
                foreach (var p in s.People) if (p.Go.activeSelf) p.Tick(dt); foreach (var f in _figures) if (f.Set == s) f.Tick(dt); if (_set == "carpark") { Yard(v, dt); YardLife(s, dt); } if (_pick != null || v == "car" || v == "walk" || _set == "washroom") foreach (var f in _figures) if (f.Set == s) { var w = System.Diagnostics.Stopwatch.StartNew(); f.Wear(_pick ?? Worn, dt); _dressMs = Mathf.Max(_dressMs, (float)w.Elapsed.TotalMilliseconds); }
                if (_set == "carpark" && _mob.Raining) for (int i = 0; i < 70; i++) { float far = 1 + i % 3, rx = (i * 97.3f + _t * 40) % ui.W, ry = (i * 173.7f + _t * 1700 / far) % ui.H; ui.Rect(rx, ry, 1.4f, 44 / far, new Color(.75f, .82f, 1, .20f / far), 4); }
                if (_t < .45f) ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, 0, 1 - _t / .45f));
            }
            public void Draw(Ui ui, float dt) { var w = System.Diagnostics.Stopwatch.StartNew(); _draw(ui); _drawMs = (float)w.Elapsed.TotalMilliseconds; }
        }
        private static void Yard(string view, float dt)
        {
            float want = view == "car" ? 1 : 0; _lidAt = Mathf.MoveTowards(_lidAt, want, dt * 1.5f); if (_lid != null) _lid.localRotation = Quaternion.Euler(76 * Mathf.SmoothStep(0, 1, _lidAt), 0, 0); foreach (var f in _figures) if (f.Set.Name == "carpark") { if (view == "walk") f.Walk(_foot, _footNeck.Body(_footYaw), new Vector2(_footNeck.Head(_footYaw), -_footPitch), _footUp); else f.Show(view == "car"); }
            var sm = _cast["tip"]; var hand = Kit.Find(sm.Go, "hand_r"); if (hand != null && _tipAt != null) { _tipAt.position = hand.position + hand.rotation * new Vector3(0, -.12f, -.03f); _tipAt.rotation = Quaternion.LookRotation(Vector3.up, Stage.Cam.transform.position - _tipAt.position); float g = 1.4f + 1.1f * Mathf.Max(0, Mathf.Sin(Time.time * .8f)); _tip.SetColor("_BaseColor", new Color(g, g * .25f, g * .05f, 1)); }
        }

        // ---- the texts and buttons, at the edges so that the room is seen

        private static void GoOn(Ui ui) { if (ui.Button(ui.W / 2 - 100, ui.H - 120, 200, 56, "Go on")) Enter(MobPlace.CarPark); }
        private static void Remark(Ui ui, float cx, float y) { var look = My.Person.Look; if (_pick != null && !new HashSet<string>(_pick).SetEquals(Worn)) return; string key = string.Join(",", Worn); if (_drawn != key) { _drawn = key; _drawnLine = Disguises.Remark(look) ?? Disguises.CostumeLine(look) ?? ""; } if (_drawnLine != "") ui.Center(_drawnLine, cx, y, 21, Pal.Cream, Face.Text, 420); }
        private static void Car3D(Ui ui)
        {
            _pick ??= Worn; var p = My; float x = 24, y = ui.H - 270; ui.Text("The car", x + 6, y - 62, 46, Pal.Gold, 0, Face.Serif); ui.Panel(x, y, 380, 246); ui.Text("On you", x + 20, y + 14, 23, Pal.Dim); ui.Text(Session.Money(Wallet), x + 358, y + 12, 27, Pal.Cream, 1, Face.Digits); ui.Text("In the boot", x + 20, y + 46, 23, Pal.Dim); ui.Text(Session.Money(p.Boot), x + 358, y + 44, 27, Pal.Win, 1, Face.Digits); decimal have = Math.Floor(Wallet), boot = Math.Floor(p.Boot); decimal[] step = { 100, 500, 0 };
            for (int i = 0; i < 3; i++) { decimal a = step[i] == 0 ? have : step[i], b = step[i] == 0 ? boot : step[i]; if (ui.Button(x + 14 + i * 118, y + 82, 112, 42, step[i] == 0 ? "All in" : "In " + step[i], a > 0 && a <= have)) { Say(Do(m => m.ToBoot(Me, a))); Orders(); } if (ui.Button(x + 14 + i * 118, y + 128, 112, 42, step[i] == 0 ? "All out" : "Out " + step[i], b > 0 && b <= boot)) { Say(Do(m => m.FromBoot(Me, b))); Orders(); } }
            if (ui.Button(x + 14, y + 180, 170, 56, "Get out", true, Act.Menu)) Enter(MobPlace.CarPark); if (ui.Button(x + 192, y + 180, 170, 56, "Drive home", !p.Gone, Act.None, false, "Ends the evening")) { Do(m => m.DriveHome(Me)); Orders(); return; }
            Remark(ui, x + 190, y - 90); Wardrobe(ui, ui.W - 1030, 150, true);
        }
        private static void Washroom3D(Ui ui)
        {
            _pick ??= Worn; float x = 24, y = ui.H - 200; ui.Text("The washroom", x + 6, y - 62, 46, Pal.Gold, 0, Face.Serif); ui.Panel(x, y, 380, 176); ui.Paragraph("Only what you wear and what is in your bag. No cameras: even they have manners.", x + 20, y + 14, 340, 20, Pal.Dim); if (ui.Button(x + 14, y + 104, 352, 58, "Back to the floor", true, Act.Menu)) { if (Enter(MobPlace.Floor)) _mode.Put(Spots["washroom"], 180); return; }
            Remark(ui, x + 190, y - 90); Wardrobe(ui, ui.W - 1030, 150, false);
        }
        private static void Kitchen3D(Ui ui)
        {
            if ((_wayT -= Time.deltaTime) <= 0) { _wayT = .5f; Ways(); } float w = Mathf.Min(760, ui.W * .42f), x = ui.W - w - 24, h = 130 + (_ways.Count + 1) * 62, y = ui.H - h - 24; ui.Panel(x, y, w, h); ui.Text("The kitchen", x + 26, y + 12, 42, Pal.Gold, 0, Face.Serif); ui.Text("Steam, noise, and nobody asks. Not for long.", x + 28, y + 64, 20, Pal.Dim); y += 104;
            foreach (var way in _ways) { if (ui.Button(x + 20, y, w - 40, 54, way.Name + ":  " + way.Hint, way.Can)) { Try(way.Id); return; } y += 62; } if (ui.Button(x + 20, y, w - 40, 54, "Back to the floor", true, Act.Menu)) { if (Enter(MobPlace.Floor)) _mode.Put(Spots["kitchen"], 180); }
        }
        private static void Home3D(Ui ui)
        {
            string last = ""; for (int i = _mob.News.Count - 1; i >= 0; i--) if (_mob.News[i].Player == Me) { last = _mob.News[i].Text; break; } float cx = ui.W / 2, y = ui.H - 290; ui.Panel(cx - 420, y, 840, 266); ui.Center("Home", cx, y + 34, 40, Pal.Gold, Face.Serif); ui.Center(last, cx, y + 88, 23, Pal.Cream, Face.Serif, 760); ui.Center("In the boot: " + Session.Money(My.Boot), cx, y + 150, 27, Pal.Win, Face.Digits); if (ui.Button(cx - 390, y + 184, 380, 60, "The next evening", true, Act.Confirm, true)) Next(); if (ui.Button(cx + 10, y + 184, 380, 60, "Main menu", true, Act.Menu)) Leave();
        }
        /// <summary>The headstone in the light of the car. False when there is no model: then the drawn one comes.</summary>
        private static bool Stone3D(Ui ui)
        {
            if (!MobSet.Has("road") || _stoneNode == null) return false; var g = _mob.Graves[_mob.Graves.Count - 1]; if (_stoneFor != _mob.Graves.Count) { _stoneFor = _mob.Graves.Count; Carve(g); }
            Mouse(false); var s = MobSet.Get("road"); if (MobSet.Now != s) { MobSet.Use("road"); s.Leave(); } _stoneNode.SetActive(true); foreach (var p in s.People) p.Go.SetActive(false); s.Aim("stone", 1, Vector2.zero); ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, 0, 1 - Mathf.Clamp01((_stone - 2.2f) / 2.5f))); float cx = ui.W / 2; if (_stone < 5) return true;
            ui.Center(_mob.OneLife ? "One life: the car is gone as well. Your saved game is still there." : "In the boot of the car: " + Session.Money(My.Boot) + ". Your saved game is still there.", cx, 955, 24, Pal.Cream); if (ui.Button(cx - 170, 985, 340, 60, "The next face", true, Act.Confirm, true)) { foreach (var p in s.People) p.Go.SetActive(true); _stoneNode.SetActive(false); _card = Card.None; MobSet.Use(null); Next(); } return true;
        }
        private static void Carve(Headstone g)
        {
            _stonePad.Draw(new Color(.40f, .39f, .37f), ui => { var ink = new Color(.10f, .095f, .09f); var lit = new Color(.62f, .60f, .56f, .5f); void Cut(string t, float y, float size, Face f, float w = 440) { ui.Center(t, 257, y + 2, size, lit, f, w); ui.Center(t, 256, y, size, ink, f, w); } for (int i = 0; i < 260; i++) ui.Circle((i * 211.7f) % 512, (i * 389.3f) % 782, 1 + i % 5, i % 2 == 0 ? new Color(0, 0, 0, .06f) : new Color(1, 1, 1, .045f)); if (g == null) return;
                Cut(g.Name, 200, 50, Face.Serif); Cut("known as \"" + g.Face + "\"", 262, 27, Face.Serif); string[] r = { "Evenings", g.Evenings.ToString(), "Best win", Session.Money(g.BestWin), "Took along", Session.Money(g.MoneyBuried) }; for (int i = 0; i < 3; i++) { ui.Text(r[i * 2], 66, 310 + i * 40, 26, ink); ui.Text(r[i * 2 + 1], 446, 310 + i * 40, 27, ink, 1, Face.Bold); } Cut(g.Epitaph, 470, 29, Face.Serif); Cut("Last words: \"" + g.LastWords + "\"", 556, 27, Face.Serif); });
            Kit.Canvas(MobSet.Get("road").Model, "canvas_stone", _stonePad.Texture);
        }
        /// <summary>Test pictures that MobTest does not know: mob-home, mob-road, mob-cams, mob-smoker.</summary>
        internal static bool Demo3D(string what)
        {
            if (what == "cams") { if (Where != MobPlace.Floor) { TestHome(); _card = Card.None; } MobSet.Use("cameras"); if (MobSet.Now == null) return true; MobSet.Now.Aim("room", 1, Vector2.zero); var c = Stage.Cam.transform; GameRoot.FreeCam = new[] { c.position.x, c.position.y, c.position.z, c.eulerAngles.y, c.eulerAngles.x, Stage.Cam.fieldOfView }; _camsTest = true; return true; } if (_camsTest) { _camsTest = false; MobSet.Use(null); }
            if (what == "hall") { if (!On) Demo("park"); if (Where != MobPlace.Floor || My.Talk != null || _card != Card.None) { _card = Card.None; for (int i = 0; i < 40 && My.Talk != null; i++) TestAnswer(true); TestHome(); } _room?.Close(); _room = null; _mode.PutAt(new Vector3(0, 0, -25.5f), 0); HallLight("now"); return true; }
            if (what.StartsWith("row_")) { Row(what.Split('_', 6)); return true; }
            if (what == "again") { Stage.RefreshProbes(); return true; } if (what == "yard") { Demo("park"); YardTest(); return true; }
            if (what.StartsWith("walk")) { if (Where == MobPlace.Car) Enter(MobPlace.CarPark); if (Where != MobPlace.CarPark || My.Talk != null) Demo("park"); var f = what.Substring(4).Split('_').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); YardAt(f[0], f[1], f[2], f.Length > 3 ? f[3] : 3); _stay = true; if (f.Length > 4) { _goAt = f[4]; _goesOut = false; } return true; }
            if (what == "home") { Demo("car"); _pick = null; Do(m => m.DriveHome(Me)); Orders(); for (int i = 0; i < 40 && My.Talk != null; i++) TestAnswer(true); return true; }
            if (what == "smoker") { Demo("park"); Say(Do(m => m.TalkTo(Me, "smoker"))); Orders(); return true; }
            if (what == "road") { Demo("talk"); for (int n = 0; n < 900 && Where != MobPlace.Road; n++) { if (My.Talk != null) TestAnswer(false); else if (Hunted) { Do(m => { m.Caught(Me); return 0; }); Orders(); } else { TestHome(); Demo("talk"); } } return true; }
            return false;
        }
        private static bool _camsTest;
        /// <summary>Test picture of figures side by side: mob-row_turn_far_height_wide_item+item|item+item.</summary>
        private static void Row(string[] v)
        {
            float F(string q) => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture); if (Where != MobPlace.CarPark || My.Talk != null) Demo("park"); MobSet.Use("carpark"); var s = MobSet.Now; if (_row != null) UnityEngine.Object.Destroy(_row); var all = v[5].Split('|'); float mid = -1, z = 8; _row = new GameObject("row"); _row.transform.SetParent(s.Root, false);
            var li = _row.AddComponent<Light>(); li.type = LightType.Point; li.range = 9; li.intensity = 9; li.renderingLayerMask = 1; _row.transform.localPosition = MobSet.P(mid + .6f, 2.4f, z + 2.4f);
            for (int i = 0; i < all.Length; i++) { var f = new Figure(s, mid + (i - (all.Length - 1) / 2f) * F(v[4]), z, F(v[1])); f.Wear(all[i].Split('+').ToList(), .01f); f.Wear(all[i].Split('+').ToList(), 5); f.Under(_row.transform); }
            var at = s.Root.position + MobSet.P(mid, F(v[3]), z + F(v[2])); GameRoot.FreeCam = new[] { at.x, at.y, at.z, 0, 0, 34 }; _stay = true;
        }
        private static GameObject _row;

        /// <summary>
        /// What the player looks like, as a person in the room: the clothes choose one of the finished people of the game and its colours, hat, glasses, beard and bag are pieces on head and hand.
        /// Not possible with these models: other hair shapes (only the colour changes, wigs are colours), another way to walk, and the face changes a little with the clothes.
        /// </summary>
        private sealed class Figure
        {
            public readonly MobSet Set; private readonly Dictionary<string, Person> _men = new Dictionary<string, Person>(); private readonly Dictionary<string, Transform> _pieces = new Dictionary<string, Transform>(); private readonly float _turn; private Person _on; private string _key; private float _swing; private readonly Vector3 _home;
            public Figure(MobSet s, float x, float z, float turn)
            {
                Set = s; _turn = turn; _home = MobSet.P(x, 0, z); foreach (var m in new[] { "person_man", "person_man3", "person_man5", "person_bartender" }) { var p = s.Add(m, x, z, turn, 61); p.Go.SetActive(false); s.People.Remove(p); /* nobody has to walk round himself */ p.FaceOf("person_man"); /* worked out while loading */ _men[m] = p; } if (!Kit.Has("mob_wear")) return; var w = Kit.Model("mob_wear", s.Root); foreach (Transform t in w.transform.Cast<Transform>().ToList()) { if (!t.name.Contains("_") || t.name.StartsWith("main")) { t.gameObject.SetActive(false); continue; } _pieces[t.name] = t; foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = Stage.RoomLayer; t.gameObject.SetActive(false); }
            }
            internal void Under(Transform t) { for (int i = 0; i < 40; i++) _on.Tick(.03f); foreach (var m in _men.Values) { Set.People.Remove(m); m.T.SetParent(t, true); } }
            public void Tick(float dt) { if (_on != null && _on.Go.activeSelf) _on.Tick(dt); } public Person Now => _on;
            /// <summary>The player goes about in these clothes: only the mirrors show him, at the place of the eye and moving as it moves.</summary>
            public void Walk(Vector2 foot, float yaw, Vector2 head, float up)
            {
                if (_on == null) return; if (!_walks) { _walks = true; _swing = 0; _on.Go.SetActive(true); _on.T.localPosition = MobSet.P(foot.x, up, foot.y); Layer(); } var turn = Quaternion.Euler(0, yaw, 0); _on.Drive = Set.Root.position + MobSet.P(foot.x, up, foot.y) - turn * Vector3.forward * .12f; _on.DriveYaw = yaw; _on.Gaze = head;
            }
            private bool _walks; private void Layer() { foreach (var t in _on.Go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _walks ? Person.SelfLayer : 0; }
            public void Show(bool on) { if (_walks && _on != null) { _walks = false; _on.Drive = null; _on.Gaze = null; _on.T.localPosition = _home; _on.T.localRotation = Quaternion.Euler(0, _turn, 0); Layer(); } if (_on != null && _on.Go.activeSelf != on) { _on.Go.SetActive(on); if (!on) _key = null; } }
            public void Wear(List<string> items, float dt)
            {
                string key = string.Join(",", items); if (key != _key) { _key = key; Dress(items); _swing = _walks ? 0 : 1; } if (_swing > 0) { _swing = Mathf.Max(0, _swing - dt * 1.6f); _on.T.localRotation = Quaternion.Euler(0, _turn + 38 * Mathf.SmoothStep(0, 1, _swing), 0); }
            }
            /// <summary>How a hat sits on this head: so much lower than it was made, its size, and the room inside (height above the neck, half width, half depth).</summary>
            private const float HeadZ = .044f; private static readonly (float y, float x, float z)[] Brim = { (.264f, .098f, .128f), (.36f, .088f, .118f), (.372f, .066f, .094f), (.374f, 0, 0) };
            private static readonly Dictionary<string, (float Up, float Wide, float High, (float y, float x, float z)[] Shape)> Hats = new Dictionary<string, (float, float, float, (float, float, float)[])>
            {
                ["fedora"] = (-.030f, .97f, .97f, Brim), ["sun_hat"] = (-.028f, .97f, .97f, Brim), ["cowboy_hat"] = (-.030f, .97f, 1, Brim), ["cap"] = (-.003f, .96f, 1, new[] { (.247f, .099f, .128f), (.285f, .1f, .129f), (.325f, .087f, .111f), (.350f, .05f, .066f), (.356f, 0, 0) }), ["flat_cap"] = (-.026f, .96f, 1.12f, new[] { (.262f, .098f, .126f), (.30f, .11f, .14f), (.322f, .08f, .10f), (.326f, 0, 0) }),
            };
            private void Dress(List<string> items)
            {
                string Id(Part p) => items.FirstOrDefault(i => Disguises.Item(i).Part == p) ?? ""; var (model, top, legs) = Id(Part.Clothes) switch { "grey_suit" => ("person_man3", "#4A4C52", "#4A4C52"), "tweed" => ("person_man3", "#6B5A3E", "#3A342C"), "gold_jacket" => ("person_man3", "#C9962E", "#16151A"), "raincoat" => ("person_man", "#A08C64", "#2B2B30"), "holiday_shirt" => ("person_man", "#D0702C", "#B7A98A"), "overalls" => ("person_man", "#33557A", "#33557A"), "tracksuit" => ("person_man5", "#1F7A55", "#1B5F45"), "cardigan" => ("person_man5", "#7C6A52", "#3B3934"), "waiter_jacket" => ("person_bartender", "", ""), _ => ("person_man", "#5A4A3C", "#2C3140") };
                foreach (var m in _men) { m.Value.Go.SetActive(m.Key == model); if (m.Key == model) continue; m.Value.Drive = null; m.Value.Gaze = null; m.Value.T.localPosition = _home; } _on = _men[model]; string hat = Id(Part.Hat); var h = Hats.TryGetValue(hat, out var fit) ? fit : default; _on.FaceOf("person_man", h.Shape == null ? "" : hat, h.Shape?.Select(q => ((q.y - .154f) * h.High + h.Up, q.x * h.Wide, q.z * h.Wide)).ToArray(), HeadZ - .06f * h.Wide); var skin = _on.Go.GetComponentInChildren<SkinnedMeshRenderer>(true)?.sharedMaterial; if (skin != null && skin.HasProperty("_TintTop")) { if (top != "") { skin.SetColor("_TintTop", Pal.Hex(top)); skin.SetColor("_TintLow", Pal.Hex(legs)); } _on.FaceHair(Pal.Hex(Id(Part.Hair) switch { "wig_grey" => "#B9B6AE", "wig_curls" => "#C79A4E", "wig_fringe" => "#15120F", "dye_black" => "#0E0C0B", "dye_red" => "#8A2F14", "shaved" => "#B58A6C", _ => "#4B2E1A" })); }
                var head = Kit.Find(_on.Go, "head"); var hand = Kit.Find(_on.Go, "hand_r"); string bag = Id(Part.Bag); _on.Arms = Arms.Hang; string[] want = { "hat_" + Id(Part.Hat), "glasses_" + Id(Part.Glasses), "beard_" + (Id(Part.Beard) == "beard_full" ? "beard_full" : Id(Part.Beard)), "bag_" + bag };
                foreach (var t in _pieces) { bool on = Array.IndexOf(want, t.Key) >= 0; t.Value.gameObject.SetActive(on); if (!on) continue; bool low = t.Key.StartsWith("bag_") && bag != "camera_bag"; t.Value.SetParent(low ? hand : head, false); t.Value.localPosition = low ? new Vector3(0, -.10f, 0) : (t.Key.StartsWith("hat_") ? new Vector3(0, h.Up - .154f * h.High, HeadZ) : new Vector3(0, -.154f, HeadZ)) * _on.Grow; /* the joint lies in the middle of the head, the pieces are made from the neck */ t.Value.localRotation = Quaternion.identity; t.Value.localScale = (t.Key.StartsWith("hat_") ? new Vector3(h.Wide, h.High, h.Wide) : Vector3.one) * (low ? 1 : _on.Grow); } Layer();
            }
        }
    }
}
