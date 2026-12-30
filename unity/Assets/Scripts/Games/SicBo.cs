using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Casino.Core;
using Casino.Extra;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>Sic Bo: three dice under a glass dome, the fields lit from below. The rules are in Casino.Extra.</summary>
    [Game("sicbo", "Sic Bo")]
    public sealed class SicBo : Station, IWatched
    {
        private const float Y = .8f, FeltZ = -.09f, DomeZ = .40f, Plate = .820f, DieScale = 2.4f, Half = .019f * DieScale / 2, Ring = .050f, Long = 2.3f; /* the numbers of blender\sicbo.py */
        private Felt _felt; private Bets _bets; private readonly Transform[] _die = new Transform[3]; private readonly System.Random _show = new System.Random(3);
        private bool _open, _over, _hurry; private int _gen; private SicThrow? _game; /* the throw on the table; the tests with friends compare it by this name */ private bool _lit; private IRng _rig; private decimal _staked, _back; private readonly List<SicThrow> _last = new List<SicThrow>();

        public override string Info => "Three dice under the glass. Bet on what they show";
        private static readonly (Vector3 eye, Vector3 look) Middle = (new Vector3(0, 1.86f, -1.12f), new Vector3(0, .8f, -.09f)); /* from the outer chairs one leans to the middle, or half of the wide table can not be read */
        public override (Vector3 eye, Vector3 look)[] Views => new[] { (Vector3.Lerp(From(Middle, .8f).eye, Middle.eye, .75f), From(Middle, .8f).look), (new Vector3(0, 1.98f, -.46f), new Vector3(0, .8f, -.04f)) }; public override float Fov => 58;
        public override bool CanLeave => !_open && !Busy; public override string LeaveReason => "The dice are rolling";
        protected override decimal AtRisk => _open ? _staked : 0; protected override decimal Laid => _bets.Total;

        public override void Build()
        {
            var table = Kit.Model("table_sicbo", Root); Seats(table, "stool", Pal.Hex("#2A0E1C")); PlayerSeat = 2; SeatHeight = .62f;
            _felt = new Felt(this, 2.1f, .8f, Y, 0, FeltZ, 1000); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); _bets = new Bets(this, _felt);
            foreach (var (bet, r) in Fields) { var s = _bets.Add(Id(bet), r.x, r.y, r.width, r.height, Tip(bet), false, bet); s.ChipsAt = bet.Kind == SicKind.AnyTriple ? new Vector2(r.xMax - 38, r.center.y) : bet.Kind == SicKind.Small || bet.Kind == SicKind.Big ? new Vector2(r.xMax - 40, r.y + 98) : new Vector2(r.center.x, r.yMax - 27); /* beside or below the print */ }
            for (int i = 0; i < 3; i++) { var p = new GameObject("die " + i).transform; p.SetParent(Root, false); _die[i] = p; Kit.Canvas(Kit.Model("die", p, new Vector3(0, -Half, 0), 0, DieScale), "canvas_die", Art.Die); }
            Pose(new SicThrow(2, 5, 6), 1); Paint(); AddDealer(Marker(table, "dealer", new Vector3(0, 0, .92f)));
        }

        // ---- the fields of the table in points of the picture (1000 to a metre, far left = 0, 0)
        private static List<(SicBet bet, Rect r)> _fields;
        internal static List<(SicBet bet, Rect r)> Fields
        {
            get
            {
                if (_fields != null) return _fields; var l = _fields = new List<(SicBet, Rect)>(); void Add(SicBet b, float x, float y, float w, float h) => l.Add((b, new Rect(x + 3, y + 3, w - 6, h - 6)));
                Add(new SicBet(SicKind.Small), 0, 0, 320, 210); Add(new SicBet(SicKind.Big), 1780, 0, 320, 210); Add(new SicBet(SicKind.AnyTriple), 851, 112, 398, 98);
                for (int i = 0; i < 3; i++) { Add(new SicBet(SicKind.Double, i + 1), 320 + i * 105, 0, 105, 210); Add(new SicBet(SicKind.Triple, i + 1), 635 + i * 72, 0, 72, 210); Add(new SicBet(SicKind.Triple, i + 4), 1249 + i * 72, 0, 72, 210); Add(new SicBet(SicKind.Double, i + 4), 1465 + i * 105, 0, 105, 210); }
                for (int t = 4; t <= 17; t++) Add(new SicBet(SicKind.Total, t), (t - 4) * 150, 210, 150, 190); int n = 0; for (int a = 1; a <= 6; a++) for (int b = a + 1; b <= 6; b++) Add(new SicBet(SicKind.Pair, a, b), n++ * 140, 400, 140, 190); for (int a = 1; a <= 6; a++) Add(new SicBet(SicKind.Single, a), (a - 1) * 350, 590, 350, 210); return l;
            }
        }
        /// <summary>The middle of a field in the space of the table.</summary>
        internal static Vector3 At(Rect r) => new Vector3(r.center.x / 1000 - 1.05f, Y, FeltZ + .4f - r.center.y / 1000);
        private static string Id(SicBet b) => b.Kind + " " + b.A + " " + b.B;
        private static readonly string[] Faces = { "", "ones", "twos", "threes", "fours", "fives", "sixes" };
        private static string Tip(SicBet b) => b.Kind switch { SicKind.Small => "Small: 4 to 10, not three alike. 1 to 1", SicKind.Big => "Big: 11 to 17, not three alike. 1 to 1", SicKind.Total => "Total " + b.A + ". " + SicBet.TotalPays(b.A) + " to 1", SicKind.AnyTriple => "Any three alike. 30 to 1", SicKind.Triple => "Three " + Faces[b.A] + ". 180 to 1", SicKind.Double => "At least two " + Faces[b.A] + ". 10 to 1", SicKind.Pair => "A " + b.A + " and a " + b.B + ". 5 to 1", _ => "Number " + b.A + ": one, two or three to 1" };
        /// <summary>What a field pays, asked from the rules, so that print and payment can never differ.</summary>
        private static string PaysText(SicBet b) { var t = b.Kind switch { SicKind.Small => new SicThrow(1, 2, 3), SicKind.Big => new SicThrow(4, 5, 6), SicKind.Pair => new SicThrow(b.A, b.B, b.B), SicKind.AnyTriple => new SicThrow(1, 1, 1), _ => new SicThrow(b.A, b.A, b.A) }; return (b.Kind == SicKind.Total ? SicBet.TotalPays(b.A) : b.Pays(t)) + " to 1"; }

        private static void Face(Ui g, float cx, float cy, float s, int v, Color body, Color pip)
        {
            g.Round(cx - s / 2, cy - s / 2, s, s, s * .2f, body); void D(float dx, float dy) => g.Circle(cx + dx * s * .27f, cy + dy * s * .27f, s * .1f, pip); if (v % 2 == 1) D(0, 0); if (v > 1) { D(-1, -1); D(1, 1); } if (v > 3) { D(1, -1); D(-1, 1); } if (v == 6) { D(-1, 0); D(1, 0); }
        }
        private void Paint() => _felt.Pad.Draw(Pal.Hex("#12060F"), g =>
        {
            Color gold = Pal.Gold, cream = Pal.Cream, red = Pal.Hex("#A81826"), dark = Pal.Hex("#2B0F22"), warm = Pal.Hex("#4A1A2E"), body = Pal.Hex("#E9DDC4"), pip = Pal.Hex("#7A0F1A");
            foreach (var (b, r) in Fields)
            {
                bool won = _lit && _game.HasValue && b.Pays(_game.Value) > 0, dim = _lit && !won; Color back = won ? Pal.Hex("#F0B93A") : b.Kind == SicKind.Small || b.Kind == SicKind.Big ? red : b.Kind == SicKind.Total || b.Kind == SicKind.Single ? warm : dark, ink = won ? Pal.Hex("#2A0A10") : dim ? Pal.A(cream, .45f) : cream, pay = won ? Pal.Hex("#5A1010") : dim ? Pal.A(gold, .45f) : gold;
                if (dim) back = Color.Lerp(back, Color.black, .55f); var die = dim ? Pal.A(body, .4f) : body; g.Round(r.x, r.y, r.width, r.height, 12, back); g.Sprite(Shapes.Soft, r.x + r.width * .05f, r.y + r.height * .05f, r.width * .9f, r.height * .9f, new Color(1, .75f, .45f, won ? .35f : dim ? .03f : .13f)); g.Outline(r.x, r.y, r.width, r.height, 12, Pal.A(gold, won ? 1 : dim ? .3f : .7f)); float x = r.center.x, y = r.y; string p = PaysText(b);
                switch (b.Kind)
                {
                    case SicKind.Small: case SicKind.Big: g.Center(b.Kind == SicKind.Small ? "SMALL" : "BIG", x, y + 50, 72, ink, Lbc.Face.Serif); g.Center(b.Kind == SicKind.Small ? "4 to 10" : "11 to 17", x, y + 101, 36, ink); g.Center(p + ", not three alike", x, y + 137, 25, pay); break;
                    case SicKind.Total: g.Center(b.A.ToString(), x, y + 48, 82, ink, Lbc.Face.Serif); g.Center(p, x, y + 101, 31, pay); break;
                    case SicKind.AnyTriple: g.Center("ANY THREE ALIKE", x, y + 28, 32, ink, Lbc.Face.Serif); g.Center(p, x, y + 64, 28, pay); break;
                    case SicKind.Triple: for (int i = 0; i < 3; i++) Face(g, x, y + 23 + i * 36, 33, b.A, die, pip); g.Center("180", x, y + 128, 29, pay); break;
                    case SicKind.Double: for (int i = 0; i < 2; i++) Face(g, x, y + 30 + i * 50, 44, b.A, die, pip); g.Center(p, x, y + 124, 27, pay); break;
                    case SicKind.Pair: Face(g, x - 31, y + 44, 54, b.A, die, pip); Face(g, x + 31, y + 44, 54, b.B, die, pip); g.Center(p, x, y + 100, 30, pay); break;
                    default: Face(g, x - 95, y + 100, 104, b.A, die, pip); g.Center("ONE  1 to 1", x + 65, y + 40, 28, pay); g.Center("TWO  2 to 1", x + 65, y + 78, 28, pay); g.Center("THREE  3 to 1", x + 65, y + 116, 28, pay); break;
                }
            }
        });
        private void Light(bool on) { if (_lit == on) return; _lit = on; Paint(); }

        // ---- the dice: thrown up three times by the plate, each in its own third of the dome, so they never touch
        private float _t = -1; private SicThrow _goal; private readonly float[] _yaw = new float[3], _a0 = new float[3]; private readonly Vector3[] _axis = new Vector3[3];
        private static readonly float[] Hops = { 0, .62f, 1.20f, 1.72f, 2.06f, 2.3f }, Highs = { .066f, .060f, .050f, .022f, .008f };
        private void Pose(SicThrow t, float k)
        {
            _goal = t; float s = k * Long; int h = 0; while (h < 4 && s >= Hops[h + 1]) h++; float q = Mathf.Clamp01((s - Hops[h]) / (Hops[h + 1] - Hops[h])), left = Mathf.Clamp01(1 - s / 2.06f); left *= left;
            for (int i = 0; i < 3; i++) { float a = (90 + i * 120 + 34 * Mathf.Sin(s * 3 + 1) * left) * Mathf.Deg2Rad; _die[i].localPosition = new Vector3(Mathf.Cos(a) * Ring, Plate + Half + Highs[h] * 4 * q * (1 - q) * (1 - .12f * i) * (k >= 1 ? 0 : 1) + .012f * left * (k > 0 ? 1 : 0), DomeZ + Mathf.Sin(a) * Ring); _die[i].localRotation = Quaternion.AngleAxis(_a0[i] * left, _axis[i]) * Quaternion.Euler(0, _yaw[i], 0) * Craps.FaceUp(i == 0 ? t.A : i == 1 ? t.B : t.C); }
        }
        private void Shake(SicThrow t) { for (int i = 0; i < 3; i++) { _yaw[i] = (float)_show.NextDouble() * 360; _a0[i] = 700 + (float)_show.NextDouble() * 500; _axis[i] = new Vector3((float)_show.NextDouble() - .5f, .3f, (float)_show.NextDouble() - .5f).normalized; } Dealer?.Gesture(); Say("dice_shake"); _t = 0; Pose(t, 0); }
        public override void Tick(float dt, bool active) { if (_t < 0) return; float was = _t; _t += dt * (_hurry ? 2.5f : 1); if (was < 1.72f && _t >= 1.72f) Say("dice_roll", .8f); if (Fast || _t >= Long) { _t = -1; Pose(_goal, 1); } else Pose(_goal, _t / Long); }
        /// <summary>A throw for the guests of the house while nobody of us plays here (Guest\Tables.cs).</summary>
        internal void GuestThrow(SicThrow t) { Light(false); _game = t; Shake(t); }
        internal bool GuestDone() { if (_t >= 0) return false; Light(true); return true; }
        internal void GuestEnd() { Light(false); }
        /// <summary>What lies on top, read from where the dice really are: for the tests.</summary>
        private string Seen() => string.Join(" ", _die.Select(d => { for (int v = 1; v <= 6; v++) if (Vector3.Dot(d.localRotation * (Quaternion.Inverse(Craps.FaceUp(v)) * Vector3.up), Vector3.up) > .99f) return v.ToString(); return "?"; }));

        // ---- the round
        private void Tidy() { _gen++; _over = false; _t = -1; Pose(_goal, 1); Light(false); Hud.Quiet(); }
        private void Abandon() { Tidy(); _open = false; _bets.Sweep(); foreach (var s in _bets.Spots) if (s.Chips != null) { var p = s.ChipsAt ?? s.Px.center; var home = _felt.At(p.x, p.y); if (s.Chips.Tr.localPosition != home) Move(s.Chips.Tr, home, null, .01f, 0); } /* a friend was quicker than this screen: chips were still on their way to the dealer */ }
        protected override void OnSit() { Light(false); _hurry = false; } protected override void OnLeave() => Abandon();
        private float Wait(float s) => _hurry ? s * .35f : s; private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private void Throw()
        {
            if (_open || _bets.Total <= 0 || _bets.Total > Session.ToBet) return; _bets.Remember(); Tidy(); _open = true; _hurry = false; _staked = _bets.Total; Watched.New(this); var t = SicThrow.Roll(_rig ?? Watched.Rng(this)); _rig = null;
            Watched.Did(this, "t;" + PlayerSeat + ";" + string.Join(";", _bets.Spots.Select((s, i) => (s, i)).Where(x => x.s.Amount > 0).Select(x => x.i + "=" + x.s.Amount.ToString(Inv)))); Run(Rolling(t, _gen));
        }
        public IEnumerator Again(string step) { var p = step.Split(';'); Abandon(); foreach (var b in p.Skip(2)) { var q = b.Split('='); _bets.Put(_bets.Spots[int.Parse(q[0])], decimal.Parse(q[1], Inv)); } _open = true; _hurry = false; _staked = _bets.Total; return Rolling(SicThrow.Roll(Watched.Rng(this)), _gen); }
        public void AgainEnd() => Abandon();

        private IEnumerator Rolling(SicThrow t, int gen)
        {
            _game = t; yield return Wait(.25f); if (gen != _gen) yield break; Shake(t); if (Fast) { _t = -1; Pose(t, 1); } while (_t >= 0) { yield return null; if (gen != _gen) yield break; } if (GameRoot.Testing && Seen() != t.A + " " + t.B + " " + t.C) Debug.LogError("FAILED sic bo dice show " + Seen() + ", thrown " + t);
            _last.Insert(0, t); if (_last.Count > 8) _last.RemoveAt(8); yield return Wait(.25f); if (gen != _gen) yield break; Light(true); Say("chip_stack", .5f); yield return Wait(.7f); if (gen != _gen) yield break;
            var on = _bets.Spots.Where(s => s.Amount > 0).Select(s => (s, stake: s.Amount, back: ((SicBet)s.Tag).Returned(s.Amount, t))).ToList(); _back = on.Sum(o => o.back); var lost = on.Where(o => o.back == 0).Select(o => (o.s, tr: _bets.ChipsOf(o.s).Tr)).Select(o => (o.s, o.tr, home: o.tr.localPosition)).ToList();
            foreach (var l in lost) Move(l.tr, new Vector3(l.home.x < 0 ? -.72f : .72f, .812f, .44f), null, .45f, .06f); if (lost.Count > 0) { Dealer?.Gesture(1); Say("chip_slide", .7f); yield return Wait(.5f); if (gen != _gen) yield break; }
            foreach (var l in lost) { l.s.Amount = 0; _bets.ChipsOf(l.s).Set(0); l.tr.localPosition = l.home; } /* not Put: it waits for the hand of the dealer, and the lost chips would jump back for a moment */ foreach (var o in on) if (o.back > 0) _bets.Put(o.s, o.back); if (_back > 0) { Dealer?.Gesture(); Say("chip_place"); }
            _open = false; _over = true; Finish(_staked, _back, on.Any(o => o.back > o.stake * 20)); yield return Wait(.4f);
        }

        // ---- the player
        private void NextRound() { Tidy(); _bets.Sweep(); }
        private void SameBet() { NextRound(); _bets.Repeat(); Throw(); }
        public override void Play(Ui ui, float dt)
        {
            if (Busy) { if (ui.Key(Act.Deal)) _hurry = true; Score(ui); return; } Score(ui);
            if (_over) { int k = ui.Actions(("New bets", true, Act.Deal), ("Same bets", _bets.CanRepeat, Act.Repeat)); if (k == 0) NextRound(); else if (k == 1) SameBet(); return; }
            Chips.Draw(ui); _bets.Update(ui); _bets.Bar(ui); if (HalfMoon.MainButton(ui, "Shake", _bets.Total > 0)) Throw(); else if (_bets.Total == 0) HalfMoon.Hint(ui, "Click a field to bet. Small and big are the best bets.", true);
        }
        /// <summary>The last throws, left of the table; with the result of this one.</summary>
        private void Score(Ui ui)
        {
            if (_last.Count == 0) return; float x = 26, y = 170, w = 260; ui.Panel(x, y, w, 56 + _last.Count * 40 + (_over ? 44 : 0)); ui.Text("Last throws", x + 18, y + 12, 26, Pal.Gold, 0, Lbc.Face.Serif); float yy = y + 70;
            foreach (var t in _last) { int[] d = { t.A, t.B, t.C }; for (int i = 0; i < 3; i++) Face(ui, x + 36 + i * 36, yy, 30, d[i], Pal.Hex("#E9DDC4"), Pal.Hex("#7A0F1A")); ui.Text(t.Total + (t.IsTriple ? "  triple" : t.Total <= 10 ? "  small" : "  big"), x + 142, yy - 14, 23, t.IsTriple ? Pal.Gold : Pal.Cream, 0, Lbc.Face.Bold); yy += 40; }
            if (_over) { decimal net = _back - _staked; ui.Text("Total", x + 18, yy - 12, 26, Pal.Gold, 0, Lbc.Face.Bold); ui.Text((net > 0 ? "+" : "") + Session.Money(net), x + w - 18, yy - 12, 28, net > 0 ? Pal.Win : net < 0 ? Pal.Lose : Pal.Cream, 1, Lbc.Face.Digits); }
        }

        // ---- pictures and tests
        public override void Demo(int step)
        {
            Abandon(); _last.Clear(); _bets.Put("Small 0 0", 50); _bets.Put("Single 3 0", 25); _bets.Put("Total 9 0", 10); _bets.Put("Pair 2 4", 10); _bets.Put("Double 6 0", 5); if (step == 0) return;
            for (int seed = 1; ; seed++) { var t = SicThrow.Roll(new SeededRng(seed)); if (t.Total == 9 && t.Count(3) == 1 && t.Count(2) == 1) { _rig = new SeededRng(seed); break; } } Throw();
        }
        public override void AutoPlay()
        {
            if (_over) { NextRound(); return; } decimal have = Math.Min(Session.ToBet, 400); int n = Rng.Next(1, 7); for (int i = 0; i < n; i++) { decimal a = Math.Min(Rng.Next(1, 41), Math.Floor(have / 8)); if (a < 1) return; _bets.Put(_bets.Spots[Rng.Next(0, _bets.Spots.Count)], a); have -= a; } Throw();
        }
    }
}
