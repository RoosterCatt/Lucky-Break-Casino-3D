using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Roulette;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>American double-zero roulette. The layout is printed on the left-to-right felt, the wheel stands at the left end.</summary>
    [Game("roulette", "Roulette")]
    public sealed partial class Roulette : Station
    {
        // ---- the layout, in metres of the table (x to the right, z towards the dealer)
        private const float FeltX0 = -.65f, FeltX1 = 1.5f, FeltZ = .7f, PerMetre = 1000;
        private const float Left = -.45f, ZeroW = .11f, CellW = .112f, CellH = .135f, Near = -.12f, OutH = .105f;
        private static float ColX(int c) => Left + ZeroW + c * CellW;

        // ---- the wheel: angles in degrees clockwise (seen from above) from the player's side; see the wheel model
        private const float TrackR = .3562f, TrackY = .1308f, PocketR = .1975f, PocketY = .0904f, BallSize = .0206f, Idle = 14, Fling = 58, SpinSeconds = 3.9f;
        private const int Pockets = RouletteWheel.PocketCount;
        private static float PocketAngle(int pocket) => (RouletteWheel.IndexOnWheel(pocket) + .5f) * 360f / Pockets;

        private Felt _felt; private Bets _bets; private Transform _rotor, _ball, _dolly; private Vector3 _wheelAt; private Pad _board;
        private float _phi, _speed = Idle, _t = -1, _beta, _target, _travel, _glide, _glideTo; private bool _hurry, _instant, _dropped, _result;
        private int _pocket, _round; private readonly List<int> _history = new List<int>();
        private readonly Dictionary<int, Rect> _cells = new Dictionary<int, Rect>(); private readonly List<ChipStack> _payStacks = new List<ChipStack>();
        private readonly List<(Spot spot, GameObject go)> _guestChips = new List<(Spot, GameObject)>(); private System.Random _guests; private Texture[] _guestFaces;
        private static readonly Color[] GuestColors = { Pal.Hex("#7A3FC0"), Pal.Hex("#1E9FB4"), Pal.Hex("#D9701F") };
        private static readonly Color Red = Pal.Hex("#B1202B"), Black = Pal.Hex("#141418"), Green = Pal.Hex("#12804A");
        private static Color ColorOf(int p) => RouletteWheel.IsRed(p) ? Red : RouletteWheel.IsBlack(p) ? Black : Green;

        public override string Info => "American wheel with 0 and 00. A single number pays 35 to 1";

        // ---- places the player looks from
        private static readonly (Vector3 eye, Vector3 look) TableView = (new Vector3(.1f, 1.86f, -.98f), new Vector3(.1f, .8f, .02f));
        private static readonly (Vector3 eye, Vector3 look) WheelView = (new Vector3(-.98f, 1.56f, -.55f), new Vector3(-1.0f, .82f, .01f));
        /// <summary>On a narrower screen the eyes move back, so that the whole table stays in the picture.</summary>
        private static (Vector3 eye, Vector3 look) Fit((Vector3 eye, Vector3 look) v, float wide) => (v.look + (v.eye - v.look) * Mathf.Max(1, wide / Stage.Cam.aspect), v.look);
        public override (Vector3 eye, Vector3 look)[] Views
        {
            get
            {
                float k = _glide * _glide * (3 - 2 * _glide);
                var table = From(Fit(TableView, 2), .8f);
                return new[] { (Vector3.Lerp(table.eye, WheelView.eye, k), Vector3.Lerp(table.look, WheelView.look, k)), WheelView, Fit((new Vector3(.33f, 1.98f, -.48f), new Vector3(.33f, .8f, -.03f)), 2) };
            }
        }

        // ---- building

        public override void Build()
        {
            var table = Kit.Model("table_roulette", Root); Seats(table, "stool", Pal.Hex("#5A1522")); SeatHeight = .62f; PlayerSeat = 1;
            _felt = new Felt(this, FeltX1 - FeltX0, FeltZ * 2, .8f, (FeltX0 + FeltX1) / 2, 0, (int)PerMetre); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture);
            _bets = new Bets(this, _felt) { ChipScale = .85f /* small, so that the numbers beside a stack can be read */ }; BuildSpots(); Second(() =>
            {

            _wheelAt = Marker(table, "wheel", new Vector3(-1.02f, .74f, 0));
            var wheel = Kit.Model("roulette_wheel", Root, _wheelAt); Kit.Canvas(wheel, "canvas_numbers", NumberRing());
            _rotor = Kit.Find(wheel, "rotor"); if (_rotor == null) { _rotor = new GameObject("rotor").transform; _rotor.SetParent(wheel.transform, false); }

            _ball = Primitive(PrimitiveType.Sphere, Root, "ball", new Color(.97f, .95f, .88f), 0, .12f, .12f); _ball.localScale = Vector3.one * BallSize;
            _beta = PocketAngle(0); PlaceBall();

            _dolly = new GameObject("dolly").transform; _dolly.SetParent(Root, false);
            var foot = Primitive(PrimitiveType.Cylinder, _dolly, "foot", Pal.Hex("#E3B85A"), 1, .22f, 0); foot.localScale = new Vector3(.034f, .004f, .034f); foot.localPosition = new Vector3(0, .004f, 0);
            var body = Primitive(PrimitiveType.Cylinder, _dolly, "body", Pal.Hex("#EDF6FF"), .1f, .06f, .35f); body.localScale = new Vector3(.022f, .018f, .022f); body.localPosition = new Vector3(0, .026f, 0);
            var knob = Primitive(PrimitiveType.Sphere, _dolly, "knob", Pal.Hex("#E3B85A"), 1, .2f, .15f); knob.localScale = Vector3.one * .026f; knob.localPosition = new Vector3(0, .052f, 0);
            _dolly.gameObject.SetActive(false);

            BuildBoard();
            AddDealer(Marker(table, "dealer", new Vector3(-.4f, 0, 1)));
            _guests = new System.Random(Plot.id.GetHashCode()); _guestFaces = GuestColors.Select(GuestFace).ToArray(); GuestsBet();
            Paint();
            if (GameRoot.Testing) CheckBall();
            });
        }

        private static Transform Primitive(PrimitiveType type, Transform parent, string name, Color color, float metal, float rough, float glow)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; var c = go.GetComponent<Collider>(); if (c != null) Object.Destroy(c); go.transform.SetParent(parent, false);
            var m = new Material(Kit.Shader) { name = name }; m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metal); m.SetFloat("_Roughness", rough); m.SetColor("_Emission", color.linear * glow);
            go.GetComponent<MeshRenderer>().sharedMaterial = m; return go.transform;
        }

        /// <summary>The printed ring of the rotor: pocket i of the wheel order covers i/38 .. (i+1)/38 of the picture.</summary>
        private static Texture NumberRing()
        {
            const int cell = 80, h = 96; var pad = new Pad(cell * Pockets, h);
            pad.Draw(Black, g =>
            {
                for (int i = 0; i < Pockets; i++)
                {
                    int p = RouletteWheel.WheelOrder[i]; g.Rect(i * cell, 0, cell, h, ColorOf(p));
                    g.Rect(i * cell - 2, 0, 4, h, Pal.Gold);
                    g.Center(RouletteWheel.Display(p), i * cell + cell / 2f, h / 2f + 2, 56, Pal.Cream, Face.Bold, cell - 12);
                }
                g.Rect(0, 0, cell * Pockets, 5, Pal.Gold); g.Rect(0, h - 5, cell * Pockets, 5, Pal.Gold);
            });
            return pad.Texture;
        }

        private void BuildBoard()
        {
            const float w = .19f, h = .31f;
            var post = new GameObject("board").transform; post.SetParent(Root, false); post.localPosition = new Vector3(-.87f, .8f, .58f); post.localRotation = Quaternion.Euler(0, -24, 0);
            var rod = Primitive(PrimitiveType.Cylinder, post, "rod", Pal.Hex("#C99A3C"), 1, .25f, 0); rod.localScale = new Vector3(.018f, .09f, .018f); rod.localPosition = new Vector3(0, .09f, .012f);
            var frame = Primitive(PrimitiveType.Cube, post, "frame", Pal.Hex("#C99A3C"), 1, .3f, 0); frame.localScale = new Vector3(w + .02f, h + .02f, .018f); frame.localPosition = new Vector3(0, .115f + h / 2, .012f);
            _board = new Pad(304, 496); var screen = new Material(Kit.Shader) { name = "board screen" }; screen.SetTexture("_BaseMap", _board.Texture); screen.SetColor("_BaseColor", Color.white); screen.SetFloat("_Unlit", 1);
            var q = Kit.Flat(post, screen, "screen"); q.transform.localPosition = new Vector3(0, .115f + h / 2, .001f); q.transform.localRotation = Quaternion.Euler(-90, 0, 0); q.transform.localScale = new Vector3(w, 1, h);
            PaintBoard();
        }

        private void PaintBoard() => _board.Draw(Pal.Hex("#0A0807"), g =>
        {
            g.Center("LAST NUMBERS", 152, 30, 30, Pal.Gold, Face.Serif);
            if (_history.Count == 0) { g.Center("Place your", 152, 220, 38, Pal.Cream); g.Center("bets", 152, 268, 38, Pal.Cream); return; }
            int n = _history[0]; g.Round(72, 58, 160, 136, 18, ColorOf(n)); g.Center(RouletteWheel.Display(n), 152, 128, 100, Color.white, Face.Digits);
            for (int i = 1; i < _history.Count && i < 8; i++)
            {
                int p = _history[i]; float x = RouletteWheel.IsRed(p) ? 62 : RouletteWheel.IsBlack(p) ? 242 : 152, y = 228 + (i - 1) * 38;
                g.Round(x - 40, y - 17, 80, 34, 8, ColorOf(p)); g.Center(RouletteWheel.Display(p), x, y, 32, Color.white, Face.Digits);
            }
        });

        // ---- the betting places

        private static Rect Px(Rect m) => new Rect((m.x - FeltX0) * PerMetre, (FeltZ - m.yMax) * PerMetre, m.width * PerMetre, m.height * PerMetre);
        private static Rect Mid(float x, float z, float w, float h) => new Rect(x - w / 2, z - h / 2, w, h);
        private static Rect Cell(int n) => new Rect(ColX((n - 1) / 3), Near + (n - 1) % 3 * CellH, CellW, CellH);

        private void BuildSpots()
        {
            _cells[0] = new Rect(Left, Near, ZeroW, CellH * 1.5f); _cells[RouletteWheel.DoubleZero] = new Rect(Left, Near + CellH * 1.5f, ZeroW, CellH * 1.5f);
            for (int n = 1; n <= 36; n++) _cells[n] = Cell(n);

            Add("n0", _cells[0], s => RouletteBet.StraightUp(0, s), 0); Add("n37", _cells[RouletteWheel.DoubleZero], s => RouletteBet.StraightUp(RouletteWheel.DoubleZero, s), 0);
            for (int i = 1; i <= 36; i++) { int n = i; Add("n" + n, _cells[n], s => RouletteBet.StraightUp(n, s), 0); }
            for (int i = 0; i < 12; i++)
            {
                int c = i, first = 3 * c + 1;
                for (int j = 0; j < 2; j++) { int n = first + j; Add("v" + n, Mid(ColX(c) + CellW / 2, Near + (j + 1) * CellH, CellW * .6f, .044f), s => RouletteBet.Split(n, n + 1, s), 2); }
                Add("t" + first, Mid(ColX(c) + CellW / 2, Near, CellW * .6f, .044f), s => RouletteBet.Street(first, s), 2);
                if (c == 11) continue;
                for (int j = 0; j < 3; j++) { int n = first + j; Add("h" + n, Mid(ColX(c + 1), Near + (j + .5f) * CellH, .038f, CellH * .62f), s => RouletteBet.Split(n, n + 3, s), 2); }
                for (int j = 0; j < 2; j++) { int n = first + j; Add("k" + n, Mid(ColX(c + 1), Near + (j + 1) * CellH, .046f, .046f), s => RouletteBet.Corner(n, s), 3, true); }
                Add("l" + first, Mid(ColX(c + 1), Near, .046f, .046f), s => RouletteBet.SixLine(first, s), 3, true);
            }
            Add("five", Mid(ColX(0), Near, .085f, .085f), s => RouletteBet.FiveNumber(s), 4, true); const int OO = RouletteWheel.DoubleZero;
            // the lines round the two zeros, 17 to 1 like every split: the line between 0 and 00, and those to 1, 2 and 3
            Add("z", Mid(Left + ZeroW / 2, Near + CellH * 1.5f, ZeroW * .7f, .05f), s => RouletteBet.Split(0, OO, s), 2);
            Add("z1", Mid(ColX(0), Near + CellH * .6f, .038f, CellH * .5f), s => RouletteBet.Split(0, 1, s), 2); Add("z2", Mid(ColX(0), Near + CellH * 1.24f, .038f, CellH * .4f), s => RouletteBet.Split(0, 2, s), 2);
            Add("zz2", Mid(ColX(0), Near + CellH * 1.76f, .038f, CellH * .4f), s => RouletteBet.Split(2, OO, s), 2); Add("zz3", Mid(ColX(0), Near + CellH * 2.5f, .038f, CellH * .62f), s => RouletteBet.Split(3, OO, s), 2);

            for (int i = 1; i <= 3; i++)
            {
                int d = i;
                Add("d" + d, new Rect(ColX((d - 1) * 4), Near - OutH, CellW * 4, OutH), s => RouletteBet.Dozen(d, s), 0, false, true);
                Add("c" + d, new Rect(ColX(12), Near + (d - 1) * CellH, ZeroW, CellH), s => RouletteBet.Column(d, s), 0, false, true);
            }
            var even = new (string id, Func<decimal, RouletteBet> bet)[] { ("low", RouletteBet.Low), ("even", RouletteBet.Even), ("red", RouletteBet.Red), ("black", RouletteBet.Black), ("odd", RouletteBet.Odd), ("high", RouletteBet.High) };
            for (int i = 0; i < 6; i++) Add(even[i].id, Outer(i), even[i].bet, 0, false, true);
        }
        private static Rect Outer(int i) => new Rect(ColX(i * 2), Near - OutH * 2, CellW * 2, OutH);

        private void Add(string id, Rect m, Func<decimal, RouletteBet> make, int priority, bool round = false, bool outside = false)
        {
            var bet = make(1); var r = Px(m); var spot = _bets.Add(id, r.x, r.y, r.width, r.height, bet.Description.Replace("/" + RouletteWheel.DoubleZero, "/00") + "  pays " + bet.PayoutToOne + " to 1", round, make, priority);
            if (priority == 0 && !outside) return;
            var light = bet.CoveredNumbers.Select(n => Px(_cells[n])).ToList(); if (outside) light.Add(r); spot.Also = light.ToArray();
        }

        private static RouletteBet BetOf(Spot s, decimal stake) => ((Func<decimal, RouletteBet>)s.Tag)(stake);

        // ---- the printed cloth

        private void Paint() => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#0B5636")), g =>
        {
            const float k = PerMetre; var line = Pal.Hex("#E9D9A8"); var lit = new Color(1, .84f, .36f, .62f);
            g.Sprite(Shapes.Soft, -200, -250, g.W + 400, g.H + 500, Floors.Cloth(Plot, new Color(.13f, .55f, .36f, .45f)));
            void Box(Rect m, Color? fill, bool won)
            {
                var r = Px(m); if (fill.HasValue) g.Rect(r.x, r.y, r.width, r.height, fill.Value);
                if (won) g.Rect(r.x, r.y, r.width, r.height, lit);
                g.Frame(r.x - 2.5f, r.y - 2.5f, r.width + 5, r.height + 5, 5, line);
            }
            bool Won(string id) => _result && BetOf(_bets[id], 1).Covers(_pocket);

            foreach (var pair in _cells)
            {
                int n = pair.Key; var r = Px(pair.Value); bool won = _result && n == _pocket, zero = n == 0 || n == RouletteWheel.DoubleZero;
                Box(pair.Value, zero ? Green : (Color?)null, won && zero);
                if (!zero) { if (won) g.Rect(r.x, r.y, r.width, r.height, lit); g.Round(r.x + 13, r.y + 14, r.width - 26, r.height - 28, 40, ColorOf(n)); if (won) g.Outline(r.x + 6, r.y + 7, r.width - 12, r.height - 14, 46, Pal.Gold); }
                g.Center(RouletteWheel.Display(n), r.center.x, r.center.y, 58, Color.white, Face.Serif);
            }
            { var five = Px(Mid(ColX(0), Near, .085f, .085f)); g.Circle(five.center.x, five.center.y, five.width * .36f, line); g.Circle(five.center.x, five.center.y, five.width * .36f - 4, Won("five") ? Pal.Gold : Green); g.Center("6:1", five.center.x, five.center.y, 21, Pal.Cream, Face.Bold); }
            for (int d = 1; d <= 3; d++)
            {
                var m = new Rect(ColX((d - 1) * 4), Near - OutH, CellW * 4, OutH); Box(m, null, Won("d" + d));
                g.Center(d == 1 ? "1st 12" : d == 2 ? "2nd 12" : "3rd 12", Px(m).center.x, Px(m).center.y, 52, Color.white, Face.Serif);
                var col = new Rect(ColX(12), Near + (d - 1) * CellH, ZeroW, CellH); Box(col, null, Won("c" + d));
                g.Center("2 to 1", Px(col).center.x, Px(col).center.y, 34, Color.white, Face.Serif);
            }
            string[] ids = { "low", "even", "red", "black", "odd", "high" }; string[] words = { "1 to 18", "EVEN", null, null, "ODD", "19 to 36" };
            for (int i = 0; i < 6; i++)
            {
                var m = Outer(i); Box(m, null, Won(ids[i])); var c = Px(m).center;
                if (words[i] != null) g.Center(words[i], c.x, c.y, 44, Color.white, Face.Serif);
                else
                {
                    g.Rect(c.x - 36, c.y - 36, 72, 72, line, 45); g.Rect(c.x - 32, c.y - 32, 64, 64, i == 2 ? Red : Black, 45);
                    g.Center(i == 2 ? "RED" : "BLACK", c.x + 74, c.y, 25, Color.white, Face.Bold);
                }
            }
            // the name of the house between the numbers and the dealer's chips
            float mid = (ColX(6) - FeltX0) * k, top = (FeltZ - .41f) * k;
            g.Center("LUCKY BREAK", mid, top - 36, 82, Pal.Gold, Face.Serif); g.Center("ROULETTE", mid, top + 36, 40, Pal.A(Pal.Gold, .9f), Face.Serif);
            g.Center("Five numbers 0-00-1-2-3 pay 6 to 1", mid, top + 94, 27, Pal.A(Pal.Cream, .75f), Face.Bold);
            foreach (float s in new[] { -1f, 1f }) { g.Rect(mid + s * 420 - 130, top - 2, 260, 4, Pal.A(Pal.Gold, .5f)); g.Rect(mid + s * 280 - 9, top - 9, 18, 18, Pal.Gold, 45); }
        });

        // ---- the other guests' chips (decoration only, no money of the player)

        private Texture GuestFace(Color c)
        {
            var pad = new Pad(128, 128);
            pad.Draw(c, g =>
            {
                for (int i = 0; i < 6; i++) { float a = i * 60 * Mathf.Deg2Rad; g.Rect(64 + Mathf.Sin(a) * 54 - 9, 64 - Mathf.Cos(a) * 54 - 8, 18, 16, Pal.Cream, i * 60); }
                g.Ring(64, 64, 36, Pal.Cream); g.Circle(64, 64, 14, Pal.Cream);
            });
            return pad.Texture;
        }

        private void GuestsBet()
        {
            ClearGuests();
            for (int g = 0; g < GuestColors.Length; g++)
            {
                int bets = _guests.Next(1, 4);
                for (int b = 0; b < bets; b++)
                {
                    var spot = _bets.Spots[_guests.Next(_bets.Spots.Count)]; var c = spot.Px.center;
                    var at = _felt.At(c.x + (g - 1) * 30, c.y - 26, 0); int high = _guests.Next(1, 4);
                    for (int i = 0; i < high; i++)
                    {
                        var chip = Kit.Model("chip", Root, at + Vector3.up * (i * .0043f), _guests.Next(360), 1.15f);
                        Kit.Tint(chip, "tint_primary", GuestColors[g]); Kit.Tint(chip, "tint_secondary", Pal.Cream); Kit.Canvas(chip, "canvas_face", _guestFaces[g]);
                        _guestChips.Add((spot, chip));
                    }
                }
            }
        }
        private void ClearGuests() { foreach (var (_, go) in _guestChips) Object.Destroy(go); _guestChips.Clear(); }

        // ---- wheel and ball

        public override void Tick(float dt, bool active)
        {
            _glide = Mathf.MoveTowards(_glide, _glideTo, dt * 1.6f);
            if (!active && _t < 0) return;
            float fast = _hurry ? 3.5f : 1;
            _speed = Mathf.MoveTowards(_speed, _t >= 0 && _t < SpinSeconds * .6f ? Fling : Idle, dt * (_t >= 0 ? 60 : 7));
            _phi = (_phi + _speed * dt) % 360; _rotor.localRotation = Quaternion.Euler(0, _phi, 0);
            if (_t >= 0)
            {
                _t += dt * fast;
                if (!_dropped && _t > SpinSeconds * .6f) { _dropped = true; Say("roulette_drop"); }
                if (_t >= SpinSeconds) Rest();
            }
            PlaceBall();
        }

        private void StartSpin(int pocket)
        {
            _target = PocketAngle(pocket); _travel = Mathf.Repeat(_beta - _target, 360) + 360 * 5; _t = 0; _dropped = false;
        }
        private void Rest() { _t = -1; _beta = _target; }

        /// <summary>Where the ball is at k (0..1) of a spin. beta = angle against the rotor; it ends on the pocket's middle.</summary>
        private void Path(float k, out float beta, out float r, out float y)
        {
            beta = _target + _travel * Mathf.Pow(1 - k, 2.2f);
            if (k < .05f) { float s = k / .05f; r = Mathf.Lerp(PocketR, TrackR, s); y = Mathf.Lerp(PocketY, TrackY, s) + Mathf.Sin(s * Mathf.PI) * .06f; }
            else if (k < .58f) { r = TrackR; y = TrackY; }
            else if (k < .70f) { float s = (k - .58f) / .12f; r = Mathf.Lerp(TrackR, .272f, s); y = Mathf.Lerp(TrackY, .1095f, s) + .022f * Mathf.Sin(Mathf.Clamp01((s - .5f) * 2) * Mathf.PI); }
            else if (k < .78f) { float s = (k - .70f) / .08f; r = Mathf.Lerp(.272f, .232f, s); y = .1095f + .018f * Mathf.Sin(s * Mathf.PI); }
            else
            {
                float s = (k - .78f) / .22f, into = Mathf.SmoothStep(0, 1, s / .3f);
                r = Mathf.Lerp(.232f, PocketR, into);
                // over every fret between two pockets the ball has to hop
                float u = Mathf.Repeat(beta, 360) / 360 * Pockets, gap = Mathf.Abs(u - Mathf.Round(u)), lift = .019f * (1 - Mathf.SmoothStep(0, 1, gap * 2.4f));
                y = Mathf.Lerp(.1095f, PocketY, into) + lift * into + .022f * Mathf.Abs(Mathf.Sin(s * Mathf.PI * 3)) * (1 - s) * (1 - s);
            }
        }

        private void PlaceBall()
        {
            float beta = _beta, r = PocketR, y = PocketY;
            if (_t >= 0) Path(Mathf.Clamp01(_t / SpinSeconds), out beta, out r, out y);
            float a = (_phi + beta) * Mathf.Deg2Rad;
            _ball.localPosition = _wheelAt + new Vector3(-Mathf.Sin(a) * r, y, -Mathf.Cos(a) * r);
        }

        /// <summary>The pocket the ball lies in, read back from where the two things really are.</summary>
        private int PocketUnderBall()
        {
            var p = _rotor.InverseTransformPoint(_ball.position);
            float u = Mathf.Repeat(Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg, 360) / 360 * Pockets;
            return RouletteWheel.WheelOrder[Mathf.Min(Pockets - 1, (int)u)];
        }

        /// <summary>Test runs only: every result, from different starts and rotor turns, must rest in its own pocket.</summary>
        private void CheckBall()
        {
            int good = 0; float phi = _phi, beta = _beta;
            for (int p = 0; p < Pockets; p++)
            {
                bool ok = true;
                for (int i = 0; i < 4; i++)
                {
                    _phi = i * 97.3f + p * 11; _rotor.localRotation = Quaternion.Euler(0, _phi, 0); _beta = i * 123.7f;
                    StartSpin(p); _t = SpinSeconds; PlaceBall(); ok &= PocketUnderBall() == p;
                    Rest(); PlaceBall(); ok &= PocketUnderBall() == p;
                }
                if (ok) good++;
            }
            _phi = phi; _rotor.localRotation = Quaternion.Euler(0, _phi, 0); _beta = beta; _t = -1; PlaceBall();
            if (good == Pockets) Debug.Log("SOAK " + Plot.id + " ball check: " + good + " of " + Pockets + " results rest in their own pocket");
            else GameRoot.Failed(this, new Exception("ball check: only " + good + " of " + Pockets + " pockets right"));
        }

        // ---- the player

        protected override decimal AtRisk => _bets.Total; protected override decimal Laid => _bets.Total; public override float TalkTop => _result ? 170 : 22;
        protected override void OnLeave() { Tidy(); _bets.Clear(); }

        /// <summary>Takes away everything of the last round. Also stops a round a test picture left running.</summary>
        private void Tidy()
        {
            _round++; if (_t >= 0) Rest(); _hurry = _instant = false; _glide = _glideTo = 0;
            foreach (var p in _payStacks) p.Destroy(); _payStacks.Clear(); _dolly.gameObject.SetActive(false);
            if (_result) { _result = false; Paint(); }
        }

        private void NewRound() { Tidy(); _bets.Sweep(); GuestsBet(); }

        public override void Play(Ui ui, float dt)
        {
            Chips.Draw(ui);
            if (!Busy)
            {
                if (_result) { if (Net == null && ui.Actions(("New round", true, Lbc.Act.Deal)) == 0) NewRound(); }
                else
                {
                    _bets.Update(ui); _bets.Bar(ui);
                    if (Net != null) Net.Bar(ui, _bets.Total > 0); else if (ui.Actions(("Spin", _bets.Total > 0, Lbc.Act.Deal)) == 0) Spin();
                    if (_bets.Total == 0) ui.Center("Click the felt to bet", ui.W / 2, ui.H - 130, 26, Pal.Cream, Face.Bold);
                }
            }
            else if (_t >= 0 && !_hurry && Net == null) { if (ui.Actions(("Faster", true, Lbc.Act.Deal)) == 0) _hurry = true; }
            if (Busy && _t >= 0) ui.Center("No more bets", ui.W / 2, ui.H - 130, 30, Pal.Gold, Face.Serif);

            if (_result)
            {
                ui.Panel(ui.W / 2 - 150, 84, 300, 78); ui.Circle(ui.W / 2 - 100, 123, 32, ColorOf(_pocket)); ui.Ring(ui.W / 2 - 100, 123, 32, Pal.Gold);
                ui.Center(RouletteWheel.Display(_pocket), ui.W / 2 - 100, 123, 36, Color.white, Face.Digits);
                ui.Center(RouletteWheel.ColorOf(_pocket) + (_pocket >= 1 && _pocket <= 36 ? (_pocket % 2 == 0 ? ", even" : ", odd") : ""), ui.W / 2 + 36, 123, 32, Pal.Cream, Face.Serif, 190);
            }
            if (_history.Count > 0)
            {
                float x = ui.W - 266, y = 96; ui.Panel(x, y, 240, 118); ui.Text("Last numbers", x + 16, y + 8, 20, Pal.Dim);
                for (int i = 0; i < _history.Count && i < 12; i++) { float cx = x + 30 + i % 6 * 36, cy = y + 52 + i / 6 * 36; ui.Circle(cx, cy, 16, ColorOf(_history[i])); if (i == 0) ui.Ring(cx, cy, 18, Pal.Gold); ui.Center(RouletteWheel.Display(_history[i]), cx, cy, 19, Color.white, Face.Bold); }
            }
        }

        // ---- the round

        private void Spin() { if (_bets.Total > Session.ToBet) return; _bets.Remember(); Run(Round(++_round)); }
        private float Wait(float s) => _instant ? .02f : _hurry ? s * .35f : s;

        private IEnumerator Round(int id)
        {
            var placed = _bets.Spots.Where(s => s.Amount > 0).ToList();
            var settled = RouletteTable.Settle(GuestMob.Wheel(placed.Select(s => BetOf(s, s.Amount)).ToList()), Net != null ? Net.Round.Numbers[0] : RouletteWheel.Spin(Rng));
            _pocket = settled.Pocket;
            Dealer?.Gesture(); Say("roulette_spin", 1, 1.15f); StartSpin(_pocket);
            if (Fast || _instant) Rest(); else _glideTo = 1;
            while (_t >= 0) { yield return null; if (id != _round) yield break; }
            PlaceBall();
            if (PocketUnderBall() != _pocket) GameRoot.Failed(this, new Exception("ball rests in " + PocketUnderBall() + " but the result is " + _pocket));

            yield return Wait(.8f); if (id != _round) yield break;
            _glideTo = 0; _result = true; Paint(); _history.Insert(0, _pocket); if (_history.Count > 12) _history.RemoveAt(12); PaintBoard();

            // the marker on the winning number
            var c = Px(_cells[_pocket]).center; var straight = _bets["n" + _pocket]; float up = _bets.ChipsOf(straight)?.Height ?? 0;
            _dolly.gameObject.SetActive(true); _dolly.localPosition = new Vector3(-.1f, .83f, .52f); Move(_dolly, _felt.At(c.x, c.y, up), null, .4f, .12f); Dealer?.Gesture(); Say("chip_place");
            yield return Wait(.55f); if (id != _round) yield break;

            // losing chips go to the house
            var gone = new List<(Transform t, Vector3 home, Spot spot)>();
            for (int i = 0; i < placed.Count; i++)
            {
                if (settled.Results[i].Won) continue; var t = _bets.ChipsOf(placed[i]).Tr; gone.Add((t, t.localPosition, placed[i]));
                Move(t, new Vector3(.12f, .81f, .55f), null, .45f, .05f);
            }
            foreach (var (spot, go) in _guestChips) if (!BetOf(spot, 1).Covers(_pocket)) Move(go.transform, new Vector3(.12f, .81f, .55f), null, .45f, .05f);
            if (gone.Count > 0 || _guestChips.Count > 0) { Dealer?.Gesture(1); Say("chip_slide"); }
            yield return Wait(.5f); if (id != _round) yield break;
            foreach (var (t, home, spot) in gone) { _bets.Put(spot, 0); Move(t, home, null, .001f, 0); } // a new move ends the flight to the house
            for (int i = _guestChips.Count - 1; i >= 0; i--) if (!BetOf(_guestChips[i].spot, 1).Covers(_pocket)) { Object.Destroy(_guestChips[i].go); _guestChips.RemoveAt(i); }

            // winners are paid beside their bet
            int paid = 0;
            for (int i = 0; i < placed.Count; i++)
            {
                if (!settled.Results[i].Won) continue; var home = _bets.ChipsOf(placed[i]).Tr.localPosition;
                var stack = new ChipStack(Root, new Vector3(.12f, .8f, .55f), 1.25f); stack.Set(settled.Results[i].Returned - settled.Results[i].Bet.Stake); _payStacks.Add(stack);
                Move(stack.Tr, home + new Vector3(.046f, 0, -.012f), null, .4f, .09f, paid * .12f); paid++;
            }
            if (paid > 0) { Dealer?.Gesture(); Say("chip_stack"); }
            Finish(settled.TotalStaked, settled.TotalReturned);
            yield return Wait(paid > 0 ? .4f + paid * .12f : .2f);
        }

        public override void Demo(int step)
        {
            Tidy(); _bets.Sweep(); GuestsBet();
            _bets.Put("n17", 5); _bets.Put("v26", 5); _bets.Put("k8", 5); _bets.Put("t31", 1); _bets.Put("five", 1); _bets.Put("red", 10); _bets.Put("d2", 5); _bets.Put("c1", 5); _bets.Put("odd", 1); _bets.Put("l19", 1);
            if (step == 0) return;
            _instant = step == 2; Spin();
        }

        public override void AutoPlay()
        {
            if (_result) { NewRound(); return; }
            int n = Rng.Next(1, 8);
            for (int i = 0; i < n; i++)
            {
                var spot = _bets.Spots[Rng.Next(0, _bets.Spots.Count)]; decimal chip = Math.Min(Rng.Next(1, 26), Math.Floor(CanBet(_bets.Total)));
                if (chip >= 1) _bets.Put(spot, spot.Amount + chip);
            }
            if (_bets.Total > 0) Spin();
        }
    }
}
