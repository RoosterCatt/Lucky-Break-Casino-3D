using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Extra;
using Casino.Net;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>The horse race machine "The Lucky Furlong": six mechanical horses under glass, two times round. Everybody who sits there bets on the same race. Rules and the run of the horses are in Casino.Extra.</summary>
    [Game("race", "The Lucky Furlong")]
    public sealed class RaceMachine : Station, ISharedGame
    {
        // the track, the same numbers as in blender\race.py: middle, half straight, inner lane, lane width, height, finishing line, the nose before the middle of a horse
        private const float CZ = .17f, L = .70f, R0 = .265f, Lane = .044f, Deck = .80f, LineX = .42f, Nose = .087f; private const int Laps = 2;
        private const float Mean = R0 + 2.5f * Lane; private static readonly float Round_ = 4 * L + 2 * Mathf.PI * Mean, Begin = LineX - Nose + L;
        private static readonly Color[] Silk = { Pal.Hex("#C81E2C"), Pal.Hex("#E9E4D8"), Pal.Hex("#1F57C4"), Pal.Hex("#E8B51F"), Pal.Hex("#188A4A"), Pal.Hex("#17171B") }, Coat = { Pal.Hex("#4A2412"), Pal.Hex("#7A4524"), Pal.Hex("#8C8780"), Pal.Hex("#2C1A12"), Pal.Hex("#5E3218"), Pal.Hex("#A9835A") };
        private static Color Ink(int h) => h == 1 || h == 3 ? Pal.Hex("#17171B") : Color.white;

        private sealed class Horse { public Transform T, Body, F0, F1, B0, B1; public double At; public float Stride; }
        private readonly Horse[] _h = new Horse[Race.Horses]; private Felt _felt; private Bets _bets; private Pad _board;
        private RaceRun _run; private RaceResult _race; private double _t; private float _speed = 1, _home = -1, _repaint; private bool _result, _fake; private int _gen; private readonly List<int> _over = new List<int>(); private readonly double[] _from = new double[Race.Horses];
        private readonly List<int> _history = new List<int>(); private readonly List<ChipStack> _pays = new List<ChipStack>();

        public override string Info => "Six horses, two times round. Bet on the winner or on the first two";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { Mid(From((new Vector3(0, 2.1f, -1.45f), Vector3.Lerp(new Vector3(0, .8f, -.45f), new Vector3(0, 1.1f, .1f), Mathf.SmoothStep(0, 1, _up))), .85f)), (new Vector3(.95f, 1.32f, -.72f), new Vector3(.25f, .80f, .12f)), (new Vector3(0, 1.75f, -.95f), new Vector3(0, .8f, -.35f)) };
        /// <summary>From the chairs at the ends the eyes lean to the middle, or the board would stand askew and half outside the picture.</summary>
        private static (Vector3, Vector3) Mid((Vector3 eye, Vector3 look) v) { v.eye.x *= .85f; return v; }
        private float _up; // the eyes: 0 on the bets, 1 on the race and the board
        public override float LampHeight => 2.6f;
        protected override decimal AtRisk => _bets.Total; protected override decimal Laid => _bets.Total; public override float TalkTop => _result ? 170 : 22;

        // ---- building
        public override void Build()
        {
            var m = Kit.Model("race_case", Root); Seats(m, "stool", Pal.Hex("#4A1018")); PlayerSeat = 2; SeatHeight = .62f;
            _felt = new Felt(this, 2.4f, .38f, .80f, 0, -.71f, 1000); Kit.Canvas(m, "canvas_bets", _felt.Pad.Texture); _bets = new Bets(this, _felt) { ChipScale = .9f };
            for (int h = 0; h < Race.Horses; h++) { var r = WinCell(h); Add("win" + h, r, new RaceBet(h), (0, h), Race.Names[h] + " wins"); }
            for (int p = 0; p < Race.Pairs; p++) { var b = Race.PairOf(p); Add("pair" + p, PairCell(p), b, (1, p), $"{b.First + 1} and {b.Second + 1} come in first and second, in any order"); }
            Paint(); Second(() =>
            {
                for (int h = 0; h < Race.Horses; h++)
                {
                    var root = new GameObject("horse " + h).transform; root.SetParent(Root, false); var g = Kit.Model("race_horse", root); Kit.Tint(g, "tint_primary", Silk[h]); Kit.Tint(g, "tint_secondary", h == 1 ? Silk[0] : h == 5 ? Pal.Gold : Pal.Cream); Kit.Tint(g, "tint_accent", Coat[h]);
                    var x = new Horse { T = root, Body = Kit.Find(g, "body"), F0 = Kit.Find(g, "leg_f0"), F1 = Kit.Find(g, "leg_f1"), B0 = Kit.Find(g, "leg_b0"), B1 = Kit.Find(g, "leg_b1"), Stride = h * .37f }; _h[h] = x;
                }
                Place(0); _board = new Pad(1440, 336); Kit.Canvas(m, "canvas_board", _board.Texture, .8f); PaintBoard();
                var back = new Pad(1440, 336); back.Draw(Pal.Hex("#1A0508"), g => { g.Outline(14, 14, 1412, 308, 20, Pal.Gold); g.Center("THE LUCKY FURLONG", 720, 140, 118, Pal.Gold, Face.Serif); g.Center("SIX HORSES  ·  TWO TIMES ROUND  ·  SIT DOWN AND BET", 720, 250, 38, Pal.Cream, Face.Bold); }); Kit.Canvas(m, "canvas_back", back.Texture, .8f);
            });
        }
        private void Add(string id, Rect r, RaceBet b, (int, int) code, string tip) { var s = _bets.Add(id, r.x, r.y, r.width, r.height, $"{tip}, {Race.Pays(b)} to 1", false, (b, code)); s.ChipsAt = new Vector2(r.xMax - 36, r.center.y); }
        private static Rect WinCell(int h) => new Rect(24 + h % 3 * 300, 46 + h / 3 * 162, 292, 154); private static Rect PairCell(int p) => new Rect(944 + p % 5 * 288, 46 + p / 5 * 108, 280, 100);
        private static RaceBet BetOf(Spot s) => ((RaceBet, (int, int)))s.Tag is var t ? t.Item1 : default; private static (int, int) Code(Spot s) => (((RaceBet, (int, int)))s.Tag).Item2;

        private void Paint() => _felt.Pad.Draw(Pal.Hex("#0E3A22"), g =>
        {
            var line = Pal.Hex("#E9D9A8"); g.Sprite(Shapes.Soft, -200, -200, g.W + 400, g.H + 400, new Color(.2f, .6f, .35f, .25f)); g.Center("WINNER", 474, 24, 34, Pal.Gold, Face.Serif); g.Center("FIRST TWO, IN ANY ORDER", 1660, 24, 34, Pal.Gold, Face.Serif);
            void Cell(Rect r, bool won) { if (won) g.Rect(r.x, r.y, r.width, r.height, new Color(1, .84f, .36f, .5f)); g.Frame(r.x, r.y, r.width, r.height, 4, line); }
            for (int h = 0; h < Race.Horses; h++) { var r = WinCell(h); Cell(r, _result && Race.Wins(new RaceBet(h), _race)); Disc(g, h, r.x + 40, r.y + 44, 28); g.Text(Race.Pays(new RaceBet(h)) + " to 1", r.x + 82, r.y + 18, 44, Color.white, 0, Face.Bold); g.Text(Race.Names[h], r.x + 14, r.y + 98, 29, Pal.Cream, 0, Face.Bold); }
            for (int p = 0; p < Race.Pairs; p++) { var b = Race.PairOf(p); var r = PairCell(p); Cell(r, _result && Race.Wins(b, _race)); Disc(g, b.First, r.x + 34, r.center.y, 25); Disc(g, b.Second, r.x + 88, r.center.y, 25); g.Center(Race.Pays(b) + " to 1", r.x + 170, r.center.y, 34, Color.white, Face.Bold, 104); }
        });
        private static void Disc(Ui g, int h, float x, float y, float r) { g.Circle(x, y, r, Silk[h]); g.Ring(x, y, r, Pal.Gold); g.Center((h + 1).ToString(), x, y, r * 1.45f, Ink(h), Face.Bold); }

        private void PaintBoard() => _board.Draw(Pal.Hex("#0A0807"), g =>
        {
            bool running = _run != null && _race != null; g.Center(running ? "THEY ARE OFF" : _result ? "RESULT" : "THE LUCKY FURLONG", 720, 40, 52, Pal.Gold, Face.Serif);
            if (running || _result)
            {
                var order = _result ? _race.Order.ToList() : Enumerable.Range(0, Race.Horses).OrderByDescending(h => _h[h].At).ToList(); int lap = _result ? 0 : Mathf.Clamp((int)(_h[order[0]].At * Laps) + 1, 1, Laps); if (running && !_result) g.Text($"Round {lap} of {Laps}", 1410, 16, 34, Pal.Cream, 1, Face.Bold);
                for (int k = 0; k < order.Count; k++) { float x = 40 + k % 2 * 700, y = 88 + k / 2 * 80; g.Text((k + 1) + ".", x, y + 6, 44, k < 2 ? Pal.Gold : Pal.Dim, 0, Face.Digits); Disc(g, order[k], x + 96, y + 32, 30); g.Text(Race.Names[order[k]], x + 146, y + 8, 44, k < 2 ? Color.white : Pal.Cream, 0, Face.Bold); }
                return;
            }
            for (int h = 0; h < Race.Horses; h++) { float x = 40 + h / 3 * 520, y = 88 + h % 3 * 80; Disc(g, h, x + 30, y + 32, 30); g.Text(Race.Names[h], x + 76, y + 10, 40, Color.white, 0, Face.Bold); g.Text(Race.Pays(new RaceBet(h)) + " to 1", x + 490, y + 10, 40, Pal.Gold, 1, Face.Digits); }
            g.Text("Last races", 1110, 84, 34, Pal.Gold, 0, Face.Serif); for (int i = 0; i < _history.Count && i < 5; i++) { float y = 146 + i * 40; Disc(g, _history[i] / 6, 1150, y, 17); Disc(g, _history[i] % 6, 1200, y, 17); g.Text(Race.Pays(new RaceBet(_history[i] / 6, _history[i] % 6)) + " to 1", 1236, y - 17, 30, Pal.Cream); } if (_history.Count == 0) g.Text("The first one is yours", 1110, 140, 30, Pal.Cream);
        });

        // ---- the horses
        /// <summary>A place on the track: rounds since the start and the lane. All lanes turn at the same angle, so horses side by side are equally far.</summary>
        private static (Vector3 at, float turn) Point(double laps, int lane)
        {
            float r = R0 + (lane + .5f) * Lane, bend = Mathf.PI * Mean, d = Mathf.Repeat(Begin + (float)(laps - Math.Floor(laps)) * Round_, Round_); if (d < 2 * L) return (new Vector3(d - L, Deck, CZ - r), 0); d -= 2 * L;
            if (d < bend) { float a = d / Mean; return (new Vector3(L + Mathf.Sin(a) * r, Deck, CZ - Mathf.Cos(a) * r), a * Mathf.Rad2Deg); } d -= bend; if (d < 2 * L) return (new Vector3(L - d, Deck, CZ + r), 180); d -= 2 * L;
            { float a = d / Mean; return (new Vector3(-L - Mathf.Sin(a) * r, Deck, CZ + Mathf.Cos(a) * r), 180 + a * Mathf.Rad2Deg); }
        }
        private void Put(int h, double at)
        {
            var x = _h[h]; float moved = (float)(at - x.At) * Laps * Round_; x.At = at; if (moved > 0 && moved < .3f) x.Stride += moved / .20f; var (p, turn) = Point(at * Laps, h); float a = x.Stride * 2 * Mathf.PI, go = moved > 1e-5f ? 1 : 0, s = Mathf.Sin(a);
            x.T.localPosition = p + Vector3.up * (.004f * go * (1 + Mathf.Sin(a * 1 + .8f))); x.T.localRotation = Quaternion.Euler(0, -turn, 0); if (x.Body == null) return; x.Body.localRotation = Quaternion.Euler(0, 0, 5 * go * Mathf.Sin(a + .5f));
            void Leg(Transform t, float by) { if (t != null) t.localRotation = Quaternion.Euler(0, 0, go * 34 * Mathf.Sin(a + by)); } Leg(x.F0, 0); Leg(x.F1, .7f); Leg(x.B0, Mathf.PI); Leg(x.B1, Mathf.PI + .7f); 
        }
        private void Place(double all) { for (int h = 0; h < Race.Horses; h++) Put(h, all); }
        private void Off(RaceResult r) { Ready(); _race = r; _run = new RaceRun(r); _t = 0; _speed = 1; _over.Clear(); _repaint = 0; }
        /// <summary>Every horse stands at the line again.</summary>
        private void Ready() { _home = -1; for (int h = 0; h < Race.Horses; h++) { _h[h].At = 0; Put(h, 0); } }

        public override void Tick(float dt, bool active)
        {
            _up = Mathf.MoveTowards(_up, _run != null || _result ? 1 : 0, dt * .9f); if (_run != null)
            {
                double end = RaceRun.End; double step = Fast ? end : dt * _speed; bool line = _t < RaceRun.Seconds; for (double left = step; left > 0; left -= .05) // small steps, so that a slow picture still sees who is first at the line
                { _t += Math.Min(.05, left); for (int h = 0; h < Race.Horses; h++) Put(h, _run.At(h, _t)); var now = Enumerable.Range(0, Race.Horses).Where(h => _h[h].At >= 1 && !_over.Contains(h)).OrderByDescending(h => _h[h].At); _over.AddRange(now.ToList()); }
                if (line && _t >= RaceRun.Seconds) Say("jackpot", .35f); if (!Fast && active && (_repaint -= dt) < 0) { _repaint = .25f; PaintBoard(); if (_t < RaceRun.Seconds) Say("footstep_carpet_" + (1 + (int)(_t * 4) % 3), .5f, 1.7f); } if (_t >= end) _run = null;
            }
            else if (_home >= 0) { _home += dt / 2.2f; float k = Mathf.Clamp01(_home); k = k * k * (3 - 2 * k); for (int h = 0; h < Race.Horses; h++) Put(h, _from[h] + (1 + 1.0 / Laps - _from[h]) * k); if (_home >= 1) Ready(); }
            Guests_(active);
        }
        private void GoHome() { if (_home >= 0 || _h[0].At == 0) return; if (Fast) { Ready(); return; } for (int h = 0; h < Race.Horses; h++) _from[h] = _h[h].At; _home = 0; }

        // ---- the round
        private void Tidy() { _gen++; _run = null; foreach (var p in _pays) p.Destroy(); _pays.Clear(); if (_result) { _result = false; Paint(); } _race = null; GoHome(); PaintBoard(); }
        protected override void OnSit() { EndGuests(); if (Net == null || !Busy) { if (_run != null) { Tidy(); Ready(); } } }
        protected override void OnLeave() { Tidy(); _bets.Clear(); }
        private void Start_() { if (_bets.Total <= 0 || _bets.Total > Session.ToBet) return; _bets.Remember(); Run(Running(++_gen, Race.Draw(Rng))); }
        private float Wait(float s) => _speed > 1 ? s * .4f : s;

        private IEnumerator Running(int id, RaceResult r)
        {
            var placed = _bets.Spots.Where(s => s.Amount > 0).ToList(); Say("alarm", .25f, 1.6f); if (_home >= 0) Ready(); Off(r); while (_run != null) { yield return null; if (id != _gen) yield break; }
            if (!_over.SequenceEqual(r.Order)) GameRoot.Failed(this, new Exception("the horses came in as " + string.Join(" ", _over) + " but the result is " + string.Join(" ", r.Order))); if (GameRoot.Testing) Debug.Log($"RACE {Plot.id} {(Net?.Round != null ? Net.Round.Round : Rounds)}: {string.Join(" ", _over)} / {r.Seed}");
            _result = true; Note(r); Paint(); PaintBoard(); yield return Wait(.6f); if (id != _gen) yield break; decimal back = 0, stake = 0; int paid = 0;
            foreach (var s in placed)
            {
                stake += s.Amount; decimal got = Race.Returned(BetOf(s), r, s.Amount); back += got; if (got == 0) { _bets.Put(s, 0); continue; }
                var c = s.ChipsAt.Value; var p = new ChipStack(Root, new Vector3(0, .82f, -.47f), .9f); p.Set(got - s.Amount); _pays.Add(p); Move(p.Tr, _felt.At(c.x - 48, c.y), null, .5f, .08f, paid++ * .12f);
            }
            if (placed.Count > 0) Say(paid > 0 ? "chip_stack" : "chip_slide"); Finish(stake, back, placed.Any(s => Race.Wins(BetOf(s), r) && Race.Pays(BetOf(s)) >= 45)); yield return Wait(.8f);
        }
        private void Note(RaceResult r) { _history.Insert(0, r.Winner * 6 + r.RunnerUp); if (_history.Count > 10) _history.RemoveAt(10); }
        private void NewRound() { Tidy(); _bets.Sweep(); }

        public override void Play(Ui ui, float dt)
        {
            Chips.Draw(ui); if (!Busy)
            {
                if (_result) { if (Net == null) { int k = ui.Actions(("New race", true, Lbc.Act.Deal), ("Same bets", _bets.CanRepeat, Lbc.Act.Repeat)); if (k >= 0) NewRound(); if (k == 1) { _bets.Repeat(); } } }
                else { _bets.Update(ui); _bets.Bar(ui); if (Net != null) Net.Bar(ui, _bets.Total > 0); else if (ui.Actions(("Start the race", _bets.Total > 0, Lbc.Act.Deal)) == 0) Start_(); if (_bets.Total == 0) HalfMoon.Hint(ui, "Click a horse to win, or a pair for the first two", true); }
            }
            else if (_run != null) { if (Net == null && _speed == 1 && ui.Actions(("Faster", true, Lbc.Act.Deal)) == 0) _speed = 3; }
            if (_run != null || _result)
            {
                var o = _result ? _race.Order.ToList() : Enumerable.Range(0, Race.Horses).OrderByDescending(h => _h[h].At).ToList(); float w = 500, x = ui.W / 2 - w / 2, y = ui.H - 226; /* the board of the machine stays free */ ui.Panel(x, y, w, 64); ui.Text(_result ? "Result" : "Leading", x + 20, y + 16, 28, Pal.Gold, 0, Face.Serif);
                for (int k = 0; k < Race.Horses; k++) { float cx = x + 188 + k * 54, cy = y + 32; ui.Circle(cx, cy, 20, Silk[o[k]]); ui.Ring(cx, cy, 21, k < 2 ? Pal.Gold : Pal.Dim); ui.Center((o[k] + 1).ToString(), cx, cy, 26, Ink(o[k]), Face.Bold); }
            }
        }

        // ---- friends: the host's race
        public SharedTable NetMake(string id) => new SharedRace(id, Chairs.Count) { RunTime = RaceRun.End + 1.5 };
        private Func<Spot, (int, int)> _code; public void NetMine(Dictionary<(int a, int b), decimal> into) => NetBets.Mine(_bets, _code ??= Code, into); public void NetFix(SeatState mine, TableState s) => NetBets.Fix(_bets, Code, mine);
        public void NetStart(TableState s) { EndGuests(); if (_run != null) { _run = null; Ready(); } if (_history.Count == 0) foreach (int h in s.History) _history.Insert(0, h); _bets.Remember(); Run(Running(++_gen, SharedRace.ResultOf(s))); }
        public void NetClean() { Tidy(); _bets.Sweep(); } public (Vector3 at, float room)? NetSpot(int a, int b) => NetBets.Find(_bets, _felt, Code, a, b, .03f);

        // ---- guests play while nobody of us does: their own chips, nothing is booked
        private readonly List<(Person who, RaceBet bet, ChipStack chips)> _theirs = new List<(Person, RaceBet, ChipStack)>(); private float _wait = 3; private static readonly IRng _luck = new SeededRng(77);
        private void EndGuests() { foreach (var t in _theirs) t.chips.Destroy(); _theirs.Clear(); if (_fake) { _fake = false; _run = null; _race = null; _result = false; Ready(); Paint(); PaintBoard(); } _wait = 3; }
        private void Guests_(bool active)
        {
            if (Seated || Busy || Fast || Friends.InUse(this) || !active) { if ((_fake || _theirs.Count > 0) && _run == null) EndGuests(); return; } if (_run != null || (_wait -= Time.deltaTime) > 0) return;
            if (_fake && !_result) { _result = true; Note(_race); Paint(); PaintBoard(); foreach (var t in _theirs) { bool won = Race.Wins(t.bet, _race); if (won) { t.chips.Set(t.chips.Amount * Race.Pays(t.bet)); t.who.Feel(Mood.Cheer, 2.4f); } else { t.chips.Set(0); if (_luck.Next(0, 3) == 0) t.who.Feel(Mood.Slump, 2); } } _wait = 5; return; }
            if (_fake) { EndGuests(); return; } var here = Crowd.Sitting(this).ToList(); if (here.Count == 0) { _wait = 2; return; }
            if (_theirs.Count == 0) { foreach (var p in here) for (int i = _luck.Next(1, 3); i > 0; i--) { var s = _bets.Spots[_luck.Next(0, 3) > 0 ? _luck.Next(0, 6) : _luck.Next(6, 21)]; var c = s.ChipsAt.Value; var k = new ChipStack(Root, _felt.At(c.x - 14 * _theirs.Count(t => t.bet.Equals(BetOf(s))) * 3, c.y), .9f); k.Set(new[] { 5m, 10, 15, 25 }[_luck.Next(0, 4)]); _theirs.Add((p, BetOf(s), k)); p.Gesture(); } Say("chip_place", .3f); _wait = 3; return; }
            _fake = true; Off(Race.Draw(_luck)); foreach (var p in here) p.LookAt(Root.TransformPoint(new Vector3(0, .85f, .2f)), 18); _wait = 1;
        }

        // ---- pictures and tests
        public override void Demo(int step)
        {
            EndGuests(); Tidy(); Ready(); _bets.Sweep(); _bets.Put("win0", 25); _bets.Put("win3", 10); _bets.Put("pair1", 10); _bets.Put("pair7", 5); if (step == 0) return; _bets.Remember(); RaceResult r; int n = 1; do r = Race.Draw(new SeededRng(n++)); while (r.Winner != 3 || r.RunnerUp != 1); Run(Running(++_gen, r)); if (step == 2) _speed = 12;
        }
        public override void AutoPlay()
        {
            if (_result) { NewRound(); return; } int n = Rng.Next(1, 6); for (int i = 0; i < n; i++) { var s = _bets.Spots[Rng.Next(0, _bets.Spots.Count)]; decimal chip = Math.Min(Rng.Next(1, 26), Math.Floor(CanBet(_bets.Total))); if (s.Max > 0) chip = Math.Min(chip, s.Max - s.Amount); if (chip >= 1) _bets.Put(s, s.Amount + chip); } if (Net == null) Start_();
        }
    }
}
