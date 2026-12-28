using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Rules = Casino.Core.Keno.Keno;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>Keno: numbers are marked on the tilted board of the desk, the draw shows on the board and on the big wall screen.</summary>
    [Game("keno", "Keno")]
    public sealed partial class Keno : Station
    {
        // board picture (1200 x 900) and screen picture (1600 x 900)
        private const float GX = 30, GY = 100, CW = 114, CH = 80;
        private static readonly Color Night = Pal.Hex("#0B1230"), Cell = Pal.Hex("#18214A"), Drawn = Pal.Hex("#B3202A"), Marked = Pal.Hex("#7A5A1E"), Hit = Pal.Hex("#F2C85A");
        private Pad _board, _screen; private Vector3 _corner, _right, _down; private Transform _chair;
        private readonly bool[] _pick = new bool[Rules.BoardSize + 1]; private readonly List<int> _out = new List<int>();
        private bool _resolved, _hurry; private int _catches, _hover; private decimal _won, _paid;
        private IRng _house; private IReadOnlyList<int> _houseDraw; private int _houseShown; private float _idle;

        public override decimal MaxBet => LoungeRail.Most;
        public override string Info => "Mark 1 to 10, the house draws 20 of 80";
        public override float Fov => 63;
        public override (Vector3 eye, Vector3 look)[] Views => new[] { (new Vector3(0, 1.55f, -1.02f), new Vector3(0, 1.333f, 0)), (new Vector3(0, 1.5f, -.62f), new Vector3(0, 1.02f, .13f)) };

        private int Count => _pick.Count(p => p);
        private int[] Picks => Enumerable.Range(1, Rules.BoardSize).Where(n => _pick[n]).ToArray();
        private decimal Stake => Math.Min(Chips.Selected, LoungeRail.Most);

        public override void Build()
        {
            var desk = Kit.Model("keno_console", Root); var seats = Seats(desk, "armchair", Pal.Hex("#5A1522")); SeatHeight = .48f; PlayerSeat = 0; if (seats.Count > 0 && seats[0].childCount > 0) _chair = seats[0].GetChild(0);
            _board = new Pad(1200, 900); Kit.Canvas(desk, "canvas_board", _board.Texture); Corners(desk);
            _screen = new Pad(1600, 900); LoungeRail.Screen(Root, _screen.Texture);
            _house = new SeededRng(80 + Plot.variant); _houseDraw = Rules.Draw(_house).Numbers; _out.AddRange(_houseDraw); _houseShown = Rules.DrawCount;
            Paint();
        }

        protected override void OnSit() { if (_chair != null) _chair.gameObject.SetActive(false); Wipe(); Paint(); }
        protected override decimal AtRisk => _stakeNow; private decimal _stakeNow;
        protected override void OnLeave() { if (_chair != null) _chair.gameObject.SetActive(true); Array.Clear(_pick, 0, _pick.Length); _resolved = false; _hover = 0; _idle = 0; _houseShown = Rules.DrawCount; Paint(); }
        private void Wipe() { _out.Clear(); _resolved = false; _catches = 0; }

        /// <summary>A house draw now and then keeps the screen alive while nobody sits here.</summary>
        public override void Tick(float dt, bool active)
        {
            if (!active || Seated || Busy) return; _idle += dt;
            if (_houseShown < Rules.DrawCount) { if (_idle >= .6f) { _idle = 0; _out.Add(_houseDraw[_houseShown++]); Paint(); } }
            else if (_idle >= 18) { _idle = 0; _houseDraw = Rules.Draw(_house).Numbers; _houseShown = 0; Wipe(); Paint(); }
        }

        // ---- the tilted board

        /// <summary>Takes the corners of the board from the model, so that a click in the room finds the number.</summary>
        private void Corners(GameObject desk)
        {
            foreach (var f in desk.GetComponentsInChildren<MeshFilter>())
            {
                var ms = f.GetComponent<MeshRenderer>().sharedMaterials; for (int s = 0; s < ms.Length; s++)
                {
                    if (ms[s] == null || ms[s].name != "canvas_board") continue; var v = f.sharedMesh.vertices; var uv = f.sharedMesh.uv; var tri = f.sharedMesh.GetTriangles(s);
                    Vector3 At(float x, float y) => Root.InverseTransformPoint(f.transform.TransformPoint(v[tri.OrderBy(i => (uv[i] - new Vector2(x, y)).sqrMagnitude).First()]));
                    _corner = At(0, 1); _right = At(1, 1) - _corner; _down = At(0, 0) - _corner; return;
                }
            }
        }
        /// <summary>The number under the mouse, 0 = none.</summary>
        private int Pointed(Ui ui)
        {
            if (ui.Over || _right == Vector3.zero) return 0; return Number(GameRoot.MouseRay(ui));
        }
        private int Number(Ray ray)
        {
            var o = Root.InverseTransformPoint(ray.origin); var d = Root.InverseTransformDirection(ray.direction); var n = Vector3.Cross(_right, _down); float den = Vector3.Dot(d, n); if (Mathf.Abs(den) < 1e-6f) return 0;
            float t = Vector3.Dot(_corner - o, n) / den; if (t < 0) return 0; var p = o + d * t - _corner; float x = Vector3.Dot(p, _right) / _right.sqrMagnitude * _board.W - GX, y = Vector3.Dot(p, _down) / _down.sqrMagnitude * _board.H - GY;
            if (x < 0 || y < 0 || x >= CW * 10 || y >= CH * 8) return 0; return (int)(y / CH) * 10 + (int)(x / CW) + 1;
        }

        // ---- pictures

        private void Paint() { PaintBoard(); PaintScreen(); }

        private void Grid(Ui g, float x0, float y0, float cw, float ch, int hover)
        {
            for (int n = 1; n <= Rules.BoardSize; n++)
            {
                float x = x0 + (n - 1) % 10 * cw, y = y0 + (n - 1) / 10 * ch; bool mark = _pick[n], drawn = _out.Contains(n), hit = mark && drawn;
                if (hit) g.Sprite(Shapes.Soft, x - cw * .35f, y - ch * .45f, cw * 1.7f, ch * 1.9f, new Color(1, .8f, .25f, .85f));
                g.Round(x + 4, y + 4, cw - 8, ch - 8, 14, hit ? Hit : drawn ? Drawn : mark ? Marked : Cell);
                if (mark || n == hover) g.Outline(x + 4, y + 4, cw - 8, ch - 8, 14, n == hover ? Color.white : Hit);
                if (mark && !hit) g.Outline(x + 9, y + 9, cw - 18, ch - 18, 11, Hit);
                g.Center(n.ToString(), x + cw / 2, y + ch / 2, ch * .52f, hit ? Pal.Ink : drawn || mark ? Color.white : Pal.Cream, Face.Bold);
            }
            g.Rect(x0 + 8, y0 + ch * 4 - 2, cw * 10 - 16, 4, Pal.GoldDark);
        }

        private void PaintBoard() => _board.Draw(Night, g =>
        {
            int count = Count;
            g.Outline(8, 8, g.W - 16, g.H - 16, 28, Pal.Gold);
            g.Text("KENO", 34, 22, 58, Pal.Gold, 0, Face.Serif);
            g.Text(count == 0 ? "Mark 1 to 10 numbers" : count + " of 10 marked", g.W - 34, 34, 36, Pal.Cream, 1, Face.Bold);
            Grid(g, GX, GY, CW, CH, _hover);
            var rows = Rules.PayRows(count);
            if (rows.Count == 0) { g.Center("The more you catch, the more it pays", g.W / 2, 816, 40, Pal.Dim, Face.Bold); return; }
            float w = Mathf.Min(184, 1140f / rows.Count), x = (g.W - w * rows.Count) / 2;
            foreach (var r in rows)
            {
                bool lit = _resolved && r.Catches == _catches;
                g.Round(x + 5, 756, w - 10, 122, 16, lit ? Hit : Cell);
                g.Center("Catch " + r.Catches, x + w / 2, 786, 32, lit ? Pal.Ink : Pal.Dim, Face.Bold, w - 18);
                g.Center(r.PayForOne.ToString("#,0") + "x", x + w / 2, 838, 54, lit ? Pal.Ink : Pal.Gold, Face.Digits, w - 18);
                x += w;
            }
        });

        private void PaintScreen() => _screen.Draw(Night, g =>
        {
            int count = Count;
            g.Outline(6, 6, g.W - 12, g.H - 12, 26, Pal.Gold);
            g.Text("LUCKY BREAK KENO", 40, 28, 62, Pal.Gold, 0, Face.Serif);
            string head = !_resolved ? _out.Count == Rules.DrawCount && !Busy ? "Last draw" : _out.Count > 0 ? "Ball " + _out.Count + " of " + Rules.DrawCount : "Place your ticket" : _won > 0 ? "Caught " + _catches + ": wins " + Session.Money(_won) : "Caught " + _catches + ": no win";
            g.Text(head, g.W - 44, 38, 50, _resolved && _won > _paid ? Pal.Win : Pal.Cream, 1, Face.Bold);
            Grid(g, 36, 124, 112, 75, 0);
            const float px = 1184, pw = 380;
            g.Round(px, 128, pw, 592, 22, new Color(0, 0, 0, .35f)); g.Outline(px, 128, pw, 592, 22, Pal.GoldDark);
            var rows = Rules.PayRows(count);
            if (rows.Count == 0)
            {
                g.Center("HOW IT PAYS", px + pw / 2, 172, 40, Pal.Gold, Face.Serif);
                g.Center("Mark 1 to 10 numbers", px + pw / 2, 238, 30, Pal.Cream, Face.Bold, pw - 30);
                g.Center("20 of 80 are drawn", px + pw / 2, 282, 30, Pal.Cream, Face.Bold, pw - 30);
                g.Center("Catch all 10", px + pw / 2, 390, 40, Pal.Dim, Face.Bold);
                g.Center("100,000x", px + pw / 2, 466, 92, Pal.Gold, Face.Digits);
                g.Center("your ticket", px + pw / 2, 540, 30, Pal.Dim, Face.Bold);
            }
            else
            {
                g.Center(count == 1 ? "1 SPOT PAYS" : count + " SPOTS PAY", px + pw / 2, 172, 40, Pal.Gold, Face.Serif);
                float y = 214;
                foreach (var r in rows)
                {
                    bool lit = _resolved && r.Catches == _catches;
                    if (lit) g.Round(px + 14, y + 2, pw - 28, 68, 14, Hit);
                    g.Text("Catch " + r.Catches, px + 34, y + 16, 34, lit ? Pal.Ink : Pal.Cream, 0, Face.Bold);
                    g.Text(r.PayForOne.ToString("#,0") + "x", px + pw - 32, y + 12, 42, lit ? Pal.Ink : Pal.Gold, 1, Face.Digits);
                    y += 76;
                }
            }
            for (int i = 0; i < Rules.DrawCount; i++)
            {
                float x = 74 + i * 76.4f; const float y = 806;
                if (i >= _out.Count) { g.Circle(x, y, 33, new Color(1, 1, 1, .07f)); continue; }
                int n = _out[i]; bool hit = _pick[n];
                if (hit) g.Sprite(Shapes.Soft, x - 62, y - 62, 124, 124, new Color(1, .8f, .25f, .9f));
                g.Circle(x, y, 34, hit ? Hit : Drawn); g.Circle(x, y, 24, Color.white); g.Center(n.ToString(), x, y, 32, Pal.Ink, Face.Bold);
            }
        });

        // ---- playing

        public override void Play(Ui ui, float dt)
        {
            int hover = Busy || _in ? 0 : Pointed(ui); if (hover != _hover) { _hover = hover; PaintBoard(); }
            if (hover > 0 && ui.Clicked) Toggle(hover);
            LoungeRail.Draw(ui); if (NetPlay(ui)) return;
            int count = Count;
            if (Busy) { if (LoungeRail.Actions(ui, ("Hurry", !_hurry, Lbc.Act.Deal)) == 0) _hurry = true; return; }
            string hint = count == 0 ? "Click 1 to 10 numbers on the board" : Stake > Session.ToBet ? "Not enough money: pick a smaller chip" : "Ticket " + Session.Money(Stake) + ", top win " + Session.Money(Stake * Rules.PayRows(count).Max(r => r.PayForOne));
            LoungeRail.Hint(ui, hint, 3);
            int a = LoungeRail.Actions(ui, ("Draw", count > 0 && CanBet(0) >= Stake, Lbc.Act.Deal), ("Quick pick", true, Lbc.Act.QuickPick), ("Clear", count > 0, Lbc.Act.Clear));
            if (a == 0) StartDraw(); else if (a == 1) QuickPick(count > 0 ? count : 8); else if (a == 2) Clear();
        }

        private void Toggle(int n)
        {
            if (!_pick[n] && Count >= Rules.MaxSpots) { Say("button_back"); Hud.Toast("10 numbers at most"); return; }
            if (_resolved) Wipe(); _pick[n] = !_pick[n]; Say("chip_place"); Paint();
        }
        private void Clear() { Wipe(); Array.Clear(_pick, 0, _pick.Length); Say("chip_slide"); Paint(); }
        private void QuickPick(int spots)
        {
            Wipe(); Array.Clear(_pick, 0, _pick.Length);
            var pool = Enumerable.Range(1, Rules.BoardSize).ToList(); for (int i = 0; i < spots; i++) { int k = Rng.Next(0, pool.Count); _pick[pool[k]] = true; pool.RemoveAt(k); }
            Say("chip_stack"); Paint();
        }
        private void StartDraw() { if (Busy || Count == 0 || CanBet(0) < Stake) return; _hurry = false; _stakeNow = Stake; Run(Round(Picks, Stake)); }

        private IEnumerator Round(int[] picks, decimal stake)
        {
            var draw = Net != null ? Net.Round.Numbers : Rules.Draw(Rng).Numbers; Wipe(); _hover = 0; Paint(); yield return .25f;
            foreach (int n in draw)
            {
                _out.Add(n); if (!Fast) { Say("ball_draw", .8f, _pick[n] ? 1.25f : 1); Paint(); }
                yield return _hurry ? .02f : .18f;
            }
            if (stake == 0) { _paid = _won = 0; _resolved = true; Paint(); yield return .3f; yield break; }
            _paid = stake; _won = Rules.Returned(picks, draw, stake); _catches = Rules.Catches(picks, draw); _resolved = true; Paint(); Finish(stake, _won);
            yield return .3f;
        }

        public override void Demo(int step)
        {
            if (Busy) { _hurry = true; return; }
            Chips.Selected = 5; Wipe(); Array.Clear(_pick, 0, _pick.Length); foreach (int n in new[] { 4, 17, 23, 38, 41, 52, 66, 79 }) _pick[n] = true; Paint();
            if (step == 0) return; StartDraw(); if (step == 2) _hurry = true;
        }

        public override void AutoPlay()
        {
            Chips.Selected = CasinoRules.ChipDenominations[Rng.Next(0, 8)]; while (Stake > Session.ToBet && Chips.Selected > 1) Chips.Selected = CasinoRules.ChipDenominations[Array.IndexOf(CasinoRules.ChipDenominations, Chips.Selected) - 1];
            int what = Rng.Next(0, 5);
            if (what == 0 || Count == 0) QuickPick(Rng.Next(1, 11));
            else if (what == 1) Toggle(Rng.Next(1, 81));
            else if (what == 2) { Clear(); for (int i = Rng.Next(1, 14); i > 0; i--) Toggle(Rng.Next(1, 81)); }
            StartDraw();
        }
    }

    /// <summary>What keno and bingo share: the stakes of the 2D lounge (from $1), up to $500 and the big screen on the east wall.</summary>
    internal static class LoungeRail
    {
        public const decimal Most = 500;
        private static readonly decimal[] Values = { 1, 5, 10, 25, 50, 100, 500 };

        /// <summary>The chip rail like at the tables, without the chips these games do not take.</summary>
        public static void Draw(Ui ui)
        {
            float r = 38, x = 40 + r, y = ui.H - 82; decimal chosen = Math.Min(Chips.Selected, Most); ui.Panel(26, ui.H - 138, Values.Length * 82 + 24, 112);
            for (int i = 0; i < Values.Length; i++, x += 82)
            {
                decimal v = Values[i]; bool can = v <= Session.ToBet, over = ui.Hover(x - r, y - r, r * 2, r * 2);
                if ((over && ui.Clicked || ui.Key(Lbc.Act.Chip1 + i)) && can) { Chips.Selected = chosen = v; Sound.Play("chip_place", null, .7f); }
                float yy = y - (v == chosen ? 12 : over && can ? 5 : 0); if (v == chosen) ui.Sprite(Shapes.Soft, x - 62, yy - 62, 124, 124, new Color(1, .8f, .35f, .55f));
                ui.Texture(Art.Chip(v), x - r, yy - r, r * 2, r * 2, can ? Color.white : new Color(.35f, .35f, .35f, .6f));
            }
        }

        /// <summary>The middle of the button row: the middle of the screen, moved right on a narrow one so that the row
        /// does not lie on the chips.</summary>
        public static float Middle(Ui ui, int buttons) => Mathf.Max(ui.W / 2, 26 + Values.Length * 82 + 24 + 20 + (buttons * 214 - 14) / 2f);
        /// <summary>A hint above the buttons.</summary>
        public static void Hint(Ui ui, string text, int buttons) { float x = Mathf.Max(Middle(ui, buttons), 26 + Values.Length * 82 + 24 + 20 + Ui.Width(text, 28, Face.Bold) / 2); ui.Center(text, x + 2, ui.H - 128, 28, new Color(0, 0, 0, .8f)); ui.Center(text, x, ui.H - 130, 28, Pal.Cream); }
        /// <summary>Like Ui.Actions, placed beside the chips.</summary>
        public static int Actions(Ui ui, params (string label, bool enabled, Act key)[] items)
        {
            float x = Middle(ui, items.Length) - (items.Length * 214 - 14) / 2f; int hit = -1;
            for (int i = 0; i < items.Length; i++, x += 214) if (ui.Button(x, ui.H - 96, 200, 66, items[i].label, items[i].enabled, items[i].key, i == 0)) hit = i; return hit;
        }

        /// <summary>Hangs a wall screen on the east wall, straight ahead of the player of this station. It stands a
        /// little off the wall so that the wall lamps stay behind it.</summary>
        public static void Screen(Transform station, Texture picture)
        {
            float wall = World.Solids.First(s => s.id == "wall_east").Area.xMin;
            var screen = Kit.Model("wall_screen", station); screen.transform.SetPositionAndRotation(new Vector3(wall - .28f, 1.12f, station.position.z), Quaternion.Euler(0, 90, 0));
            Kit.Canvas(screen, "canvas_screen", picture, .05f);
        }
    }
}
