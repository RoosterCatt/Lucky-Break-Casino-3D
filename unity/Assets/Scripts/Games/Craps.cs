using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Craps;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>
    /// Bank craps. The rules and the money are Casino.Core's CrapsTable, booked roll by roll as in the 2D game:
    /// chips on the felt are only reserved, and each roll books what was resolved. Two real dice are thrown.
    /// </summary>
    [Game("craps", "Craps")]
    public sealed partial class Craps : Station
    {
        private sealed class Area
        {
            public CrapsBetType Type; public int Number; public bool Travelled; public string Name, Pays; public Rect Px; public Vector2 ChipsAt, OddsAt; public ChipStack Flat, Odds; public int Priority;
        }
        private sealed class Flight
        {
            public Vector3 Start, Wall, F1, F2, F3, Rest, Axis1, Axis2; public float A0, B0, Delay; public Quaternion Final;
        }

        // the felt is 3.3 x 1.3 m at y = 0.90, drawn with 800 pixels per metre
        private const float FeltY = .9f, ChipScale = 1.55f, DieScale = 2.8f, Half = .019f * DieScale / 2;
        private const float D1 = .48f, D2 = .26f, D3 = .2f, D4 = .12f, D5 = .24f, Air = D1 + D2 + D3 + D4 + D5;
        private static readonly int[] Box = { 4, 5, 6, 8, 9, 10 };

        private CrapsTable _table = new CrapsTable();
        private Felt _felt;
        private readonly List<Area> _areas = new List<Area>();
        private readonly HashSet<Area> _won = new HashSet<Area>(), _lost = new HashSet<Area>();
        private readonly List<ChipStack> _flying = new List<ChipStack>();
        private readonly Transform[] _die = new Transform[2];
        private readonly Flight[] _flight = new Flight[2];
        private readonly System.Random _show = new System.Random(11); // only for looks, never for outcomes
        private GameObject _puckOn, _puckOff; private Person _stickman; private Area _hover; private GameObject _glow; private Material _glowMat;
        private float _time = -1, _speed = 1; private int _gen; private bool _hitWall, _rolled, _sevenOut; private DiceRoll _last; private string _banner = "", _sub = "";
        private readonly List<(int total, bool sevenOut)> _history = new List<(int, bool)>();
        private readonly Dictionary<string, int> _cover = new Dictionary<string, int>(); private int _odds, _removed, _cleared;

        public override decimal MaxBet => Floors.BetLimit(this);
        public override string Info => "Pass, come, odds 3-4-5x, place, field, hardways";
        public override (Vector3 eye, Vector3 look)[] Views => new[]
        {
            From((new Vector3(0, 2.36f, -1.02f), new Vector3(0, .9f, .06f)), .85f),
            (new Vector3(0, 2.75f, -.4f), new Vector3(0, .9f, .03f)),
        };
        // wide enough for the whole layout on any screen shape
        public override float Fov => 2 * Mathf.Rad2Deg * Mathf.Atan(Mathf.Max(.4877f, 1.14f / Mathf.Max(1, Stage.Cam.aspect)));
        public override bool CanLeave => !Busy && !_table.Wagers.Any(w => !_table.CanRemove(w));
        public override string LeaveReason => Busy ? "The dice are out" : "Your pass line or come bet is still working. Roll it out";

        private decimal Room => CanBet(_table.TotalOnFelt);

        // ---------------------------------------------------------------- build

        public override void Build()
        {
            var table = Kit.Model("table_craps", Root); SeatHeight = 0;
            _felt = new Felt(this, 3.3f, 1.3f, FeltY, 0, 0, 800); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture);
            MakeAreas(); Second(Paint);

            // near enough to reach over the high wall
            var back = new Vector3(0, 0, .06f);
            AddDealer(Marker(table, "dealer", new Vector3(.95f, 0, 1.1f)) + back);
            _stickman = Person.Make("person_dealer", Root, Marker(table, "stickman", new Vector3(0, 0, 1.1f)) + back, 180, 41); _stickman.Pose = Pose.Deal; Crowd.Hands(_stickman, _stickman.T.position, Root.TransformDirection(Vector3.back), this, .05f, true);

            // places where other guests stand; the player takes any free one
            var spots = new List<Transform>(); PlayerSeat = 0;
            void Stand(Vector3 at, float yaw) { var t = new GameObject("place " + spots.Count).transform; t.SetParent(Root, false); t.localPosition = at; t.localRotation = Quaternion.Euler(0, yaw, 0); spots.Add(t); }
            Stand(new Vector3(0, 0, -1.1f), 0); Stand(new Vector3(-2.2f, 0, -.1f), 90); Stand(new Vector3(-1.98f, 0, -.98f), 45); Stand(new Vector3(1.98f, 0, -.98f), -45); Stand(new Vector3(2.2f, 0, -.1f), -90); Chairs = spots;

            for (int i = 0; i < 2; i++)
            {
                var pivot = new GameObject("die " + i).transform; pivot.SetParent(Root, false); _die[i] = pivot;
                var model = Kit.Model("die", pivot, new Vector3(0, -Half, 0), 0, DieScale); Kit.Canvas(model, "canvas_die", Art.Die);
                pivot.localPosition = new Vector3(-.62f + i * .11f, FeltY + Half, .02f + i * .04f); pivot.localRotation = Quaternion.Euler(0, 24 - i * 57, 0) * FaceUp(i == 0 ? 3 : 4);
            }
            _puckOff = Puck(false); _puckOn = Puck(true); PlacePuck(true);
            if (GameRoot.Testing) ProveDice();
        }

        private GameObject Puck(bool on)
        {
            var go = Kit.Model("dealer_button", Root, default, 0, 2.2f);
            var pad = new Pad(192, 192);
            pad.Draw(on ? Pal.Hex("#F4F1E6") : Pal.Hex("#121214"), g =>
            {
                g.Ring(96, 96, 90, on ? Pal.Ink : Pal.Cream); g.Center(on ? "ON" : "OFF", 96, 98, on ? 86 : 70, on ? Pal.Ink : Pal.Cream, Face.Bold);
            });
            Kit.Tint(go, "button_body", on ? Pal.Hex("#EDEADF") : Pal.Hex("#151517")); Kit.Canvas(go, "canvas_face", pad.Texture);
            return go;
        }

        private void PlacePuck(bool snap)
        {
            var p = _table.Point;
            _puckOn.SetActive(p.HasValue); _puckOff.SetActive(!p.HasValue);
            var t = (p.HasValue ? _puckOn : _puckOff).transform;
            var to = p.HasValue ? _felt.At(BoxX(p.Value) + 122, 72, .002f) : _felt.At(170, 292, .002f);
            if (snap) t.localPosition = to; else { t.localPosition = p.HasValue ? _felt.At(170, 292, .002f) : t.localPosition; Move(t, to, null, .4f, .12f); }
        }

        private static float BoxX(int n) => 304 + Array.IndexOf(Box, n) * 252;

        private void MakeAreas()
        {
            Area Add(CrapsBetType type, string name, string pays, float x, float y, float w, float h, float cx, float cy, int number = 0, bool travelled = false)
            {
                var a = new Area { Type = type, Name = name, Pays = pays, Px = new Rect(x, y, w, h), ChipsAt = new Vector2(cx, cy), OddsAt = new Vector2(cx + 66, cy), Number = number, Travelled = travelled, Priority = travelled ? 1 : 0 };
                _areas.Add(a); return a;
            }
            Add(CrapsBetType.PassLine, "Pass Line", "1 to 1", 50, 800, 1762, 128, 1450, 864);
            Add(CrapsBetType.DontPass, "Don't Pass", "1 to 1, 12 is a push", 50, 684, 1762, 106, 1450, 737);
            Add(CrapsBetType.Come, "Come", "1 to 1", 50, 366, 1762, 134, 1450, 434);
            Add(CrapsBetType.DontCome, "Don't Come", "1 to 1, 12 is a push", 50, 50, 242, 304, 120, 208);
            Add(CrapsBetType.Field, "Field", "2 pays double, 12 pays triple", 50, 512, 1762, 162, 1600, 592);
            foreach (int n in Box)
            {
                var pay = CrapsMath.PlacePayout(n); float x = BoxX(n);
                Add(CrapsMath.PlaceFor(n), "Place " + n, pay.Num + " to " + pay.Den, x, 50, 244, 304, x + 212, 312, n);
                Add(CrapsBetType.DontCome, "Don't come " + n, "odds", x, 176, 122, 92, x + 40, 224, n, true).OddsAt = new Vector2(x + 90, 224);
                Add(CrapsBetType.Come, "Come " + n, "odds", x + 122, 176, 122, 92, x + 162, 224, n, true).OddsAt = new Vector2(x + 212, 224);
            }
            Add(CrapsBetType.Any7, "Any seven", "4 to 1", 1840, 50, 750, 94, 2490, 97);
            void Hard(CrapsBetType t, int n, float x, float y) => Add(t, "Hard " + n, CrapsMath.HardwayPayout(n).Num + " to 1", x, y, 370, 160, x + 316, y + 80, n);
            Hard(CrapsBetType.Hard4, 4, 1840, 152); Hard(CrapsBetType.Hard10, 10, 2220, 152); Hard(CrapsBetType.Hard6, 6, 1840, 320); Hard(CrapsBetType.Hard8, 8, 2220, 320);
            Add(CrapsBetType.Two, "Two", "30 to 1", 1840, 492, 370, 148, 2150, 566);
            Add(CrapsBetType.Twelve, "Twelve", "30 to 1", 2220, 492, 370, 148, 2530, 566);
            Add(CrapsBetType.Three, "Three", "15 to 1", 1840, 648, 370, 148, 2150, 722);
            Add(CrapsBetType.Eleven, "Yo eleven", "15 to 1", 2220, 648, 370, 148, 2530, 722);
            Add(CrapsBetType.AnyCraps, "Any craps", "7 to 1", 1840, 806, 750, 120, 2490, 866);
        }

        private Area Find(CrapsBetType type, int number) =>
            _areas.FirstOrDefault(a => a.Type == type && (type == CrapsBetType.Come || type == CrapsBetType.DontCome ? a.Travelled == (number > 0) && a.Number == number : true));

        private IEnumerable<CrapsWager> On(Area a) =>
            _table.Wagers.Where(w => w.Type == a.Type && (a.Type == CrapsBetType.Come || a.Type == CrapsBetType.DontCome ? a.Travelled ? w.Number == a.Number : w.Number == null : true));

        // ---------------------------------------------------------------- the printed layout

        private static void DieFace(Ui g, float x, float y, float s, int v, Color body, Color pip)
        {
            g.Round(x, y, s, s, s * .18f, body);
            void D(float dx, float dy) => g.Circle(x + s * (.5f + dx * .27f), y + s * (.5f + dy * .27f), s * .095f, pip);
            if (v % 2 == 1) D(0, 0); if (v > 1) { D(-1, -1); D(1, 1); } if (v > 3) { D(1, -1); D(-1, 1); } if (v == 6) { D(-1, 0); D(1, 0); }
        }

        private void Paint() => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#0D5A39")), g =>
        {
            var line = Pal.Hex("#EFE6CC"); var gold = Pal.Gold; var red = Pal.Hex("#FF8A75");
            g.Sprite(Shapes.Soft, -150, -250, g.W + 300, g.H + 500, Floors.Cloth(Plot, new Color(.12f, .55f, .36f, .45f)));
            foreach (var a in _areas)
            {
                if (a.Travelled) continue;
                var r = a.Px; bool won = _won.Contains(a), lost = _lost.Contains(a);
                bool prop = a.Px.x >= 1840;
                g.Round(r.x, r.y, r.width, r.height, 18, won ? new Color(1, .8f, .25f, .4f) : lost ? new Color(.75f, .1f, .08f, .34f) : prop ? Floors.Cloth(Plot, new Color(.02f, .12f, .08f, .5f)) : new Color(0, 0, 0, .12f));
                g.Outline(r.x, r.y, r.width, r.height, 18, won ? gold : Pal.A(line, .92f));
            }
            // number boxes
            foreach (int n in Box)
            {
                float x = BoxX(n); string label = n == 6 ? "SIX" : n == 9 ? "NINE" : n.ToString(); var pay = CrapsMath.PlacePayout(n);
                g.Center(label, x + 122, 134, label.Length > 2 ? 76 : 100, gold, Face.Serif);
                g.Rect(x + 10, 182, 224, 2, Pal.A(line, .35f)); g.Rect(x + 121, 186, 2, 80, Pal.A(line, .35f));
                g.Center("DON'T", x + 61, 224, 24, Pal.A(line, .4f)); g.Center("COME", x + 183, 224, 24, Pal.A(line, .4f));
                g.Rect(x + 10, 270, 224, 2, Pal.A(line, .35f));
                g.Center("PLACE " + pay.Num + ":" + pay.Den, x + 100, 312, 29, line);
            }
            g.Center("DON'T", 171, 92, 46, line, Face.Serif); g.Center("COME", 171, 142, 46, line, Face.Serif); g.Center("BAR", 171, 188, 24, Pal.A(line, .8f)); DieFace(g, 190, 174, 30, 6, Pal.Cream, Pal.Ink); DieFace(g, 226, 174, 30, 6, Pal.Cream, Pal.Ink);

            g.Center("COME", 931, 434, 100, red, Face.Serif);
            // field
            g.Center("FIELD", 250, 592, 74, gold, Face.Serif);
            int[] nums = { 2, 3, 4, 9, 10, 11, 12 };
            for (int i = 0; i < nums.Length; i++)
            {
                float x = 520 + i * 148; bool special = nums[i] == 2 || nums[i] == 12;
                if (special) g.Ring(x, 578, 50, gold);
                g.Center(nums[i].ToString(), x, 578, 58, special ? gold : line, Face.Serif);
            }
            g.Center("2 PAYS DOUBLE", 570, 648, 26, Pal.A(line, .85f)); g.Center("12 PAYS TRIPLE", 1370, 648, 26, Pal.A(line, .85f));

            g.Center("DON'T PASS BAR", 760, 737, 62, line, Face.Serif); DieFace(g, 1100, 710, 54, 6, Pal.Cream, Pal.Ink); DieFace(g, 1166, 710, 54, 6, Pal.Cream, Pal.Ink);
            g.Center("PASS LINE", 931, 866, 92, line, Face.Serif);
            g.Center("click again with a point on for odds", 320, 892, 24, Pal.A(line, .65f), Face.Text);

            // centre propositions
            g.Center("ANY SEVEN", 2110, 97, 46, red, Face.Serif); g.Center("4 TO 1", 2380, 97, 32, gold);
            foreach (var a in _areas)
            {
                if (a.Type < CrapsBetType.Hard4) continue;
                var r = a.Px; int half = a.Number / 2;
                DieFace(g, r.x + 26, r.y + 18, 76, half, Pal.Cream, Pal.Hex("#B01420")); DieFace(g, r.x + 112, r.y + 18, 76, half, Pal.Cream, Pal.Hex("#B01420"));
                g.Center("HARD " + a.Number, r.x + 107, r.y + 125, 34, line); g.Center(CrapsMath.HardwayPayout(a.Number).Num + " TO 1", r.x + 232, r.y + 56, 26, gold);
            }
            void Prop(CrapsBetType t, int d1, int d2, string name, string pays)
            {
                var r = Find(t, 0).Px;
                DieFace(g, r.x + 30, r.y + 18, 66, d1, Pal.Cream, Pal.Hex("#B01420")); DieFace(g, r.x + 106, r.y + 18, 66, d2, Pal.Cream, Pal.Hex("#B01420"));
                g.Center(name, r.x + 101, r.y + 115, 34, line); g.Center(pays, r.x + 232, r.y + 50, 26, gold);
            }
            Prop(CrapsBetType.Two, 1, 1, "TWO", "30 TO 1"); Prop(CrapsBetType.Twelve, 6, 6, "TWELVE", "30 TO 1");
            Prop(CrapsBetType.Three, 1, 2, "THREE", "15 TO 1"); Prop(CrapsBetType.Eleven, 5, 6, "YO 11", "15 TO 1");
            g.Center("ANY CRAPS", 2110, 866, 46, red, Face.Serif); g.Center("7 TO 1", 2380, 866, 32, gold);
        });

        // ---------------------------------------------------------------- chips and bets

        private void ShowChips(Area a)
        {
            decimal flat = 0, odds = 0; foreach (var w in On(a)) { flat += w.Amount; odds += w.Odds; }
            if (a.Flat == null && flat > 0) a.Flat = new ChipStack(Root, _felt.At(a.ChipsAt.x, a.ChipsAt.y), ChipScale);
            if (a.Odds == null && odds > 0) a.Odds = new ChipStack(Root, _felt.At(a.OddsAt.x, a.OddsAt.y), ChipScale);
            a.Flat?.Set(flat); a.Odds?.Set(odds);
        }
        private void SyncChips() { foreach (var a in _areas) ShowChips(a); }

        private bool Takes(Area a) => !a.Travelled || On(a).Any();

        /// <summary>One chip on a place of the felt, or odds behind a line or come bet. Returns false with a reason.</summary>
        /// <summary>For the test: the field, twice with $500 more than fits.</summary>
        internal (decimal lies, string why) TestLimit() { var a = _areas.First(x => x.Type == CrapsBetType.Field); string why = null; for (int i = 0; i < 101 && Bet(a, 500, out why); i++) { } decimal lies = On(a).Sum(w => w.Amount); TakeDown(a); return (lies, why); }
        private bool Bet(Area a, decimal chip, out string why)
        {
            why = null; decimal put = Math.Floor(Math.Min(chip, Room));
            if (put <= 0) { why = "No more money to bet"; return false; }
            bool line = a.Type == CrapsBetType.PassLine || a.Type == CrapsBetType.DontPass;
            if (a.Travelled || line && !_table.IsComeOut)
            {
                var w = On(a).FirstOrDefault();
                if (w == null) { why = line ? "Line bets go down on the come-out, when the puck is OFF" : "No bet there"; return false; }
                int number = a.Travelled ? a.Number : _table.Point.Value;
                decimal to = Math.Min(w.Odds + put, w.Amount * CrapsTable.MaxOddsMultiple(number));
                if (to <= w.Odds) { why = "Odds are at the limit: " + CrapsTable.MaxOddsMultiple(number) + " times your bet"; return false; }
                if (a.Type == CrapsBetType.PassLine) _table.SetPassOdds(to);
                else if (a.Type == CrapsBetType.DontPass) _table.SetDontPassOdds(to);
                else if (a.Type == CrapsBetType.Come) _table.SetComeOdds(number, to);
                else _table.SetDontComeOdds(number, to);
                _odds++;
            }
            else
            {
                if (!_table.CanPlace(a.Type)) { why = "Come bets need a point. The puck is OFF"; return false; }
                decimal most = Floors.BetLimit(this); put = Math.Min(put, most - On(a).Sum(w => w.Amount)); if (put <= 0) { why = "Limit of this bet: " + Session.Money(most); return false; }
                _table.PlaceBet(a.Type, put);
            }
            ShowChips(a); return true;
        }

        private bool TakeDown(Area a)
        {
            var w = On(a).FirstOrDefault(x => _table.CanRemove(x));
            if (w == null) return false;
            _table.RemoveBet(w); _removed++; ShowChips(a); return true;
        }

        private void ClearAll() { _table.ClearBets(); _cleared++; SyncChips(); Say("chip_slide"); if (_table.TotalOnFelt > 0) Hud.Toast("Contract bets stay until they win or lose"); }

        private string Tip(Area a)
        {
            var list = On(a).ToList(); decimal flat = list.Sum(w => w.Amount), odds = list.Sum(w => w.Odds);
            string t = a.Name + "  " + (a.Travelled ? "" : a.Pays);
            if (flat > 0) t += "   " + Session.Money(flat) + (odds > 0 ? " + " + Session.Money(odds) + " odds" : "");
            bool line = a.Type == CrapsBetType.PassLine || a.Type == CrapsBetType.DontPass;
            if (a.Travelled) t += "   click for odds";
            else if (line && !_table.IsComeOut && flat > 0) t += "   click for odds";
            else if ((a.Type >= CrapsBetType.Place4 && a.Type <= CrapsBetType.Place10 || a.Type >= CrapsBetType.Hard4) && _table.IsComeOut) t += "   off on the come-out";
            return t;
        }

        private void Hover(Ui ui)
        {
            var m = ui.Over ? new Vector2(-9999, -9999) : _felt.Mouse(ui);
            _hover = _areas.Where(a => a.Px.Contains(m) && Takes(a)).OrderByDescending(a => a.Priority).FirstOrDefault();
            Glow(_hover);
            if (_hover == null) return;
            if (ui.Clicked) { if (Bet(_hover, Chips.Selected, out var why)) Sound.Play("chip_place"); else { Sound.Play("button_back"); Hud.Toast(why); } }
            else if (Ui.RightClick && On(_hover).Any()) { if (TakeDown(_hover)) Sound.Play("chip_slide"); else Hud.Toast("This bet stays until it wins or loses"); }
            string tip = Tip(_hover); float w = Ui.Width(tip, 24, Face.Bold) + 28, x = Mathf.Clamp(ui.Mouse.x - w / 2, 8, ui.W - w - 8), y = ui.Mouse.y - 62;
            ui.Round(x, y, w, 40, 12, Pal.Glass); ui.Center(tip, x + w / 2, y + 20, 24, Pal.Gold);
        }

        private void Glow(Area a)
        {
            if (_glow == null) { _glowMat = Kit.Clear(new Color(1, .86f, .45f, .22f)); _glow = Kit.Flat(Root, _glowMat, "glow"); }
            _glow.SetActive(a != null);
            if (a == null) return;
            _glow.transform.localPosition = _felt.At(a.Px.center.x, a.Px.center.y, .0014f);
            _glow.transform.localScale = new Vector3(a.Px.width / _felt.PerMetre, 1, a.Px.height / _felt.PerMetre);
        }

        // ---------------------------------------------------------------- the dice

        /// <summary>The turn that brings a face of the die model to the top (+Y = 1, +X = 2, far side of the player = 4).</summary>
        internal static Quaternion FaceUp(int v)
        {
            var n = v == 1 ? Vector3.up : v == 6 ? Vector3.down : v == 2 ? Vector3.right : v == 5 ? Vector3.left : v == 3 ? Vector3.back : Vector3.forward;
            return Quaternion.FromToRotation(n, Vector3.up);
        }

        private float R(float a, float b) => a + (float)_show.NextDouble() * (b - a);

        private Flight[] Plan(DiceRoll roll)
        {
            var list = new Flight[2]; float cx = R(-.55f, .05f), cz = R(-.07f, .14f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                var rest = new Vector3(cx + side * .075f + R(-.02f, .02f), FeltY + Half, cz + R(-.045f, .045f));
                var wall = new Vector3(rest.x * .8f + side * .05f + R(-.08f, .08f), R(.98f, 1.07f), .65f - Half * 1.6f);
                float floor = FeltY + Half;
                Vector3 Back(float k, float z) => new Vector3(Mathf.Lerp(wall.x, rest.x, k), floor, z);
                list[i] = new Flight
                {
                    Start = new Vector3(side * .05f, 1.34f + side * .02f, -.6f), Wall = wall,
                    F1 = Back(.45f, Mathf.Min(rest.z + R(.22f, .28f), .52f)), F2 = Back(.74f, rest.z + R(.09f, .12f)), F3 = Back(.9f, rest.z + .035f), Rest = rest,
                    Axis1 = new Vector3(1, R(-.6f, .6f), R(-.6f, .6f)).normalized, Axis2 = new Vector3(1, R(-.7f, .7f), R(-.5f, .5f)).normalized,
                    A0 = R(400, 560), B0 = R(460, 640), Delay = i * .05f,
                    Final = Quaternion.Euler(0, R(0, 360), 0) * FaceUp(i == 0 ? roll.Die1 : roll.Die2),
                };
            }
            return list;
        }

        // ballistic piece from a to b lasting d seconds
        private static Vector3 Arc(Vector3 a, Vector3 b, float d, float k) => Vector3.Lerp(a, b, k) + Vector3.up * (.5f * 9.81f * d * d * k * (1 - k));

        private static (Vector3 pos, Quaternion rot) PoseAt(Flight f, float t)
        {
            t = Mathf.Clamp(t - f.Delay, 0, Air);
            Vector3 p; float a = 0, b = f.B0;
            if (t < D1) { p = Arc(f.Start, f.Wall, D1, t / D1); a = -f.A0 * (1 - t / D1); }
            else
            {
                float u = (t - D1) / (Air - D1); b = f.B0 * (1 - u) * (1 - u);
                float s = t - D1;
                if (s < D2) p = Arc(f.Wall, f.F1, D2, s / D2);
                else if ((s -= D2) < D3) p = Arc(f.F1, f.F2, D3, s / D3);
                else if ((s -= D3) < D4) p = Arc(f.F2, f.F3, D4, s / D4);
                else { float k = Mathf.Clamp01((s - D4) / D5); p = Vector3.Lerp(f.F3, f.Rest, 1 - (1 - k) * (1 - k)); }
            }
            var q = Quaternion.AngleAxis(a, f.Axis1) * Quaternion.AngleAxis(b, f.Axis2) * f.Final;
            // never through the felt: a tilted cube rests on an edge or a corner
            float reach = Half * (Mathf.Abs((q * Vector3.right).y) + Mathf.Abs((q * Vector3.up).y) + Mathf.Abs((q * Vector3.forward).y));
            p.y = Mathf.Max(p.y, FeltY + reach);
            return (p, q);
        }

        private void PoseDice(float t) { for (int i = 0; i < 2; i++) if (_flight[i] != null) { var (p, q) = PoseAt(_flight[i], t); _die[i].localPosition = p; _die[i].localRotation = q; } }

        public override void Tick(float dt, bool active)
        {
            _stickman?.Tick(dt);
            if (_time < 0) return;
            _time += dt * _speed;
            if (!_hitWall && _time >= D1) { _hitWall = true; Say("dice_roll"); }
            PoseDice(_time);
            if (_time >= Air + .1f) _time = -1;
        }

        /// <summary>Reads the number on top of a die from the model's own picture coordinates, not from FaceUp.</summary>
        private int ReadTop(int i)
        {
            var mf = _die[i].GetComponentInChildren<MeshFilter>(); var mesh = mf.sharedMesh; var normals = mesh.normals; var uvs = mesh.uv;
            var toDie = _die[i].worldToLocalMatrix * mf.transform.localToWorldMatrix; var sum = Vector2.zero; int n = 0;
            for (int k = 0; k < normals.Length; k++)
                if ((_die[i].localRotation * toDie.MultiplyVector(normals[k]).normalized).y > .995f) { sum += uvs[k]; n++; }
            if (n == 0) return 0;
            var uv = sum / n; // the picture: faces 1 2 3 in the top half, 4 5 6 in the bottom half
            return (uv.y > .5f ? 0 : 3) + Mathf.Clamp((int)(uv.x * 3), 0, 2) + 1;
        }

        private void ProveDice()
        {
            var keepP = new[] { _die[0].localPosition, _die[1].localPosition }; var keepQ = new[] { _die[0].localRotation, _die[1].localRotation };
            int good = 0; var bad = new List<string>();
            for (int a = 1; a <= 6; a++)
                for (int b = 1; b <= 6; b++)
                    for (int again = 0; again < 20; again++)
                    {
                        var plan = Plan(new DiceRoll(a, b)); _flight[0] = plan[0]; _flight[1] = plan[1]; PoseDice(Air + 1);
                        int top1 = ReadTop(0), top2 = ReadTop(1);
                        bool flat = _die.All(d => Mathf.Abs(d.localPosition.y - FeltY - Half) < .0005f && Mathf.Abs(d.localPosition.x) < 1.6f && Mathf.Abs(d.localPosition.z) < .6f);
                        var gap = _die[0].localPosition - _die[1].localPosition;
                        if (top1 == a && top2 == b && flat && gap.magnitude > Half * 2) good++; else bad.Add($"{a}-{b} read {top1}-{top2} flat {flat} gap {gap.magnitude:0.000}");
                    }
            Debug.Log($"SOAK dice proof: {good} of 720 throws (all 36 results, 20 each) come to rest flat showing the rolled numbers");
            if (bad.Count > 0) Debug.Log("FAILED dice proof: " + string.Join("; ", bad.Take(5)));
            _flight[0] = _flight[1] = null; for (int i = 0; i < 2; i++) { _die[i].localPosition = keepP[i]; _die[i].localRotation = keepQ[i]; }
        }

        // ---------------------------------------------------------------- a roll

        private void StartRoll(DiceRoll roll)
        {
            if (_table.TotalOnFelt <= 0) return;
            _speed = 1; _rolled = false; if (_won.Count + _lost.Count > 0) { _won.Clear(); _lost.Clear(); Paint(); }
            _hover = null; Glow(null); _banner = "Dice are out"; _sub = "";
            Run(Rolling(roll, _gen));
        }

        private IEnumerator Rolling(DiceRoll roll, int gen)
        {
            DropFlying(); _stickman.Gesture(1); Say("dice_shake");
            var plan = Plan(roll); _flight[0] = plan[0]; _flight[1] = plan[1];
            if (Fast) PoseDice(Air + 1);
            else { _time = 0; _hitWall = false; PoseDice(0); while (_time >= 0) { yield return null; if (gen != _gen) yield break; } }
            yield return .25f; if (gen != _gen) yield break;
            Settle(roll);
            yield return .7f;
        }

        private void Settle(DiceRoll roll)
        {
            var res = _table.Roll(roll);
            _last = roll; _rolled = true; _sevenOut = res.SevenOut;
            _banner = res.SevenOut ? "SEVEN OUT" : res.PointMade ? "POINT " + res.PointBefore + " MADE" : res.PointEstablished ? "THE POINT IS " + res.PointAfter
                : res.PointBefore == null ? (roll.Total == 7 || roll.Total == 11 ? "NATURAL" : roll.Total == 2 || roll.Total == 3 || roll.Total == 12 ? "CRAPS" : "ROLLED " + roll.Total) : "ROLLED " + roll.Total;
            _sub = res.PointEstablished ? "Roll it again before a 7" : res.SevenOut ? "Line bets are down. New come-out" : res.PointAfter != null ? "Point is " + res.PointAfter : "Come-out roll";
            _history.Insert(0, (roll.Total, res.SevenOut)); if (_history.Count > 14) _history.RemoveAt(_history.Count - 1);

            decimal back = 0;
            foreach (var w in res.Results)
            {
                var area = Find(w.Type, w.Number ?? 0);
                if (w.Type != CrapsBetType.Come && w.Type != CrapsBetType.DontCome) area = Find(w.Type, 0) ?? _areas.First(a => a.Type == w.Type);
                if (GameRoot.Testing) { string key = w.Type + " " + w.Fate; _cover[key] = (_cover.TryGetValue(key, out var c) ? c : 0) + 1; }
                if (w.Fate == WagerFate.Won) { _won.Add(area.Travelled ? Find(CrapsMath.PlaceFor(area.Number), 0) ?? area : area); back += w.Returned; Pay(area, w); }
                else if (w.Fate == WagerFate.Lost) { _lost.Add(area.Travelled ? Find(CrapsMath.PlaceFor(area.Number), 0) ?? area : area); Fly(area, w.Flat + w.Odds, false); if (w.Returned > 0) Fly(area, Math.Floor(w.Returned), true); }
                else if (w.Fate == WagerFate.Push) Fly(area, w.Flat + w.Odds, true);
                else if (w.Fate == WagerFate.Established)
                {
                    // the bet travels from the come box to its number
                    int number = roll.Total; var to = Find(w.Type, number); var temp = new ChipStack(Root, _felt.At(area.ChipsAt.x, area.ChipsAt.y), ChipScale); temp.Set(w.Flat); _flying.Add(temp);
                    Move(temp.Tr, _felt.At(to.ChipsAt.x, to.ChipsAt.y), null, .45f, .09f);
                }
            }
            _won.RemoveWhere(a => a == null); Paint();
            foreach (var a in _areas) { ShowChips(a); }
            // chips that are still travelling are shown by the flying copy first
            if (!Fast) { var moved = res.Results.Where(w => w.Fate == WagerFate.Established).Select(w => Find(w.Type, roll.Total)).ToList(); foreach (var a in moved) a.Flat?.Set(0); Side(Land(_gen, moved)); }
            else DropFlying();
            PlacePuck(Fast || res.PointBefore == res.PointAfter);
            Dealer?.Gesture(1); _stickman.Gesture();
            if (res.PointMade || back > res.TotalStaked && res.TotalStaked > 0) Crowd.Cheer(this);
            if (res.TotalStaked > 0)
            {
                Finish(res.TotalStaked, res.TotalReturned);
                if (GameRoot.Testing && Rounds % 100 == 0) Debug.Log("SOAK craps cover after " + Rounds + " booked rolls: " + string.Join(", ", _cover.OrderBy(p => p.Key).Select(p => p.Key + " " + p.Value)) + "; odds bets " + _odds + ", taken down " + _removed + ", cleared " + _cleared);
            }
            else Say("chip_place", .6f);
        }

        private IEnumerator Land(int gen, List<Area> moved)
        {
            yield return .5f; if (gen != _gen) yield break;
            foreach (var a in moved) ShowChips(a);
            yield return .7f; if (gen != _gen) yield break;
            DropFlying();
        }

        /// <summary>Chips of a bet slide to the player (won, push) or to the dealer (lost).</summary>
        private void Fly(Area a, decimal amount, bool toPlayer, float offset = 0)
        {
            if (Fast || amount <= 0) return;
            var from = _felt.At(a.ChipsAt.x + offset, a.ChipsAt.y);
            var s = new ChipStack(Root, from, ChipScale); s.Set(Math.Floor(amount)); _flying.Add(s);
            var to = toPlayer ? new Vector3(from.x * .5f, FeltY, -.58f) : new Vector3(from.x * .2f, FeltY, .6f);
            Move(s.Tr, to, null, .55f, .06f, toPlayer ? .55f : .2f);
        }

        private void Pay(Area a, WagerResult w)
        {
            bool stays = a.Type >= CrapsBetType.Place4 && a.Type <= CrapsBetType.Place10 || a.Type >= CrapsBetType.Hard4;
            Fly(a, Math.Floor(w.Returned - w.Flat - w.Odds), true, -70);
            if (!stays) Fly(a, w.Flat + w.Odds, true);
        }

        private void DropFlying() { foreach (var s in _flying) s.Destroy(); _flying.Clear(); }

        // ---------------------------------------------------------------- the player

        protected override decimal AtRisk => _table.TotalOnFelt; protected override decimal Laid => _table.TotalOnFelt; public override float TalkTop => _banner.Length > 0 ? 138 : 22; protected override bool BetsStay => true;
        protected override void OnLeave()
        {
            _gen++; _table = new CrapsTable(); _won.Clear(); _lost.Clear(); _rolled = false; _banner = _sub = ""; _time = -1;
            DropFlying(); SyncChips(); PlacePuck(true); Glow(null); Paint();
        }

        public override void Play(Ui ui, float dt)
        {
            Chips.Draw(ui);
            if (!Busy)
            {
                Hover(ui);
                if (ui.Button(40, ui.H - 196, 150, 46, "Clear", _table.Wagers.Any(_table.CanRemove), Lbc.Act.Clear)) ClearAll();
                if (Net != null) { NetPlay(); Net.Bar(ui, _table.TotalOnFelt > 0); } else if (ui.Actions(("Roll dice", _table.TotalOnFelt > 0, Lbc.Act.Deal)) == 0) StartRoll(DiceRoll.Roll(Rng));
                if (_table.TotalOnFelt == 0) ui.Center("Pick a chip and click the felt. Pass Line is the classic start.", ui.W / 2, ui.H - 172, 26, Pal.Cream, Face.Bold);
            }
            else if (Net == null && Keys.Down(Lbc.Act.Deal)) _speed = 3;

            // the dice, large and clear
            if (_banner.Length > 0)
            {
                float w = 560, x = ui.W / 2 - w / 2, y = 22; ui.Panel(x, y, w, 108);
                if (_rolled)
                {
                    DieFace(ui, x + 20, y + 22, 64, _last.Die1, Pal.Hex("#B01420"), Color.white); DieFace(ui, x + 94, y + 22, 64, _last.Die2, Pal.Hex("#B01420"), Color.white);
                    ui.Center(_last.Total.ToString(), x + 204, y + 54, 62, Pal.Cream, Face.Digits);
                    ui.Center(_banner, x + 392, y + 40, 38, _sevenOut ? Pal.Lose : Pal.Gold, Face.Serif, 310); ui.Center(_sub, x + 392, y + 82, 22, Pal.Dim, Face.Text, 310);
                }
                else ui.Center(_banner, ui.W / 2, y + 54, 40, Pal.Gold, Face.Serif);
            }

            ui.Panel(ui.W - 290, ui.H - 138, 264, 112);
            ui.Text("On the table", ui.W - 270, ui.H - 128, 21, Pal.Dim); ui.Text(Session.Money(_table.TotalOnFelt), ui.W - 46, ui.H - 132, 30, Pal.Cream, 1, Face.Digits);
            ui.Text("Point", ui.W - 270, ui.H - 82, 21, Pal.Dim); ui.Text(_table.Point?.ToString() ?? "OFF", ui.W - 46, ui.H - 90, 40, _table.Point != null ? Pal.Gold : Pal.Dim, 1, Face.Digits);

            if (_history.Count > 0)
            {
                float x = ui.W - 116, y = 96; ui.Panel(x, y, 90, 44 + Mathf.Min(_history.Count, 8) * 34); ui.Center("Rolls", x + 45, y + 22, 21, Pal.Dim, Face.Text);
                for (int i = 0; i < _history.Count && i < 8; i++)
                {
                    var (total, seven) = _history[i]; ui.Round(x + 14, y + 40 + i * 34, 62, 30, 9, seven ? Pal.Burgundy : total == 7 || total == 11 ? Pal.Hex("#1C6B3E") : Pal.Hex("#2B231B"));
                    ui.Center(total.ToString(), x + 45, y + 55 + i * 34, 24, Pal.Cream, Face.Digits);
                }
            }
        }

        // ---------------------------------------------------------------- tests

        private void Put(CrapsBetType type, int number, decimal amount)
        {
            var a = number > 0 && (type == CrapsBetType.Come || type == CrapsBetType.DontCome) ? Find(type, number) : Find(type, 0) ?? _areas.First(q => q.Type == type);
            Bet(a, amount, out _);
        }

        /// <summary>Steps 0 to 2 as for every game; 3 = a fresh come-out, 4 = a seven out, 5 = the dice in the air.</summary>
        public override void Demo(int step)
        {
            _gen++; _table = new CrapsTable(); _won.Clear(); _lost.Clear(); _rolled = false; _banner = _sub = ""; _time = -1; _history.Clear(); DropFlying(); SyncChips();
            if (GameRoot.Testing && Session.ToBet < 200) Session.Wallet.ApplyRound(0, 500);
            if (step == 3)
            {
                Put(CrapsBetType.PassLine, 0, 10); Put(CrapsBetType.DontPass, 0, 5); Put(CrapsBetType.Field, 0, 5); Put(CrapsBetType.Hard6, 0, 5); Put(CrapsBetType.Eleven, 0, 1);
                PlacePuck(true); Paint(); return;
            }
            // a point of 6, odds, travelled come bets and a spread of other bets
            Put(CrapsBetType.PassLine, 0, 10); _table.Roll(new DiceRoll(4, 2)); Put(CrapsBetType.PassLine, 0, 25);
            Put(CrapsBetType.Come, 0, 5); _table.Roll(new DiceRoll(4, 5)); Put(CrapsBetType.Come, 9, 10);
            Put(CrapsBetType.DontCome, 0, 5); _table.Roll(new DiceRoll(1, 3)); Put(CrapsBetType.DontCome, 4, 5);
            Put(CrapsBetType.Place5, 0, 10); Put(CrapsBetType.Place8, 0, 12); Put(CrapsBetType.Hard8, 0, 5); Put(CrapsBetType.Field, 0, 5); Put(CrapsBetType.Come, 0, 5); Put(CrapsBetType.Eleven, 0, 1); Put(CrapsBetType.Any7, 0, 1); Put(CrapsBetType.AnyCraps, 0, 1); Put(CrapsBetType.Two, 0, 1); Put(CrapsBetType.Three, 0, 1); Put(CrapsBetType.Twelve, 0, 1); Put(CrapsBetType.Hard4, 0, 1); Put(CrapsBetType.Hard6, 0, 1); Put(CrapsBetType.Hard10, 0, 1);
            SyncChips(); PlacePuck(true); Paint();
            if (step == 1 || step == 5) StartRoll(new DiceRoll(5, 2));
            if (step == 2) StartRoll(new DiceRoll(3, 3));
            if (step == 4) StartRoll(new DiceRoll(3, 4));
        }

        public override void AutoPlay()
        {
            if (Rng.Next(0, 25) == 0 && _table.Wagers.Any(_table.CanRemove)) ClearAll();
            if (Rng.Next(0, 10) == 0) { var on = _areas.Where(a => On(a).Any(_table.CanRemove)).ToList(); if (on.Count > 0) TakeDown(on[Rng.Next(0, on.Count)]); }
            int n = Rng.Next(1, 5);
            for (int i = 0; i < n; i++)
            {
                var open = _areas.Where(Takes).ToList();
                var a = open[Rng.Next(0, open.Count)];
                // lean on the line so that odds and come bets happen often
                if (Rng.Next(0, 4) == 0) { var lines = open.Where(q => q.Travelled || q.Type <= CrapsBetType.DontCome).ToList(); a = lines[Rng.Next(0, lines.Count)]; }
                Bet(a, new[] { 1m, 5m, 10m, 25m }[Rng.Next(0, 4)], out _);
            }
            if (_table.TotalOnFelt == 0) Bet(Find(CrapsBetType.Field, 0), 1, out _);
            StartRoll(DiceRoll.Roll(Rng));
        }
    }
}
