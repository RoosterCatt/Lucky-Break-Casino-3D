using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Rules = Casino.Core.Bingo.Bingo;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lbc.Games
{
    /// <summary>75-ball speed bingo: one card on the desk, a blower full of balls beside it, the call board on the wall.
    /// As in the 2D game the card daubs itself.</summary>
    [Game("bingo", "Bingo")]
    public sealed partial class Bingo : Station
    {
        private const float BowlRadius = .32f, BallRadius = .03f, Interval = .12f; // the 2D game calls a ball every 120 ms
        private static readonly string[] Letters = { "B", "I", "N", "G", "O" };
        private static readonly Color[] Column = { Pal.Hex("#2563C4"), Pal.Hex("#C42B33"), Pal.Hex("#E9E4D6"), Pal.Hex("#1F9A55"), Pal.Hex("#E0A92E") };
        private static readonly Color Night = Pal.Hex("#14102A"), Dab = new Color(.55f, .01f, .04f, .95f), Gold = Pal.Hex("#F2C85A");

        private Felt _card; private Pad _screen; private Transform _chair;
        private int[] _numbers; private int[] _line = new int[0]; private readonly List<int> _called = new List<int>();
        private bool _resolved, _hurry; private int _balls; private decimal _won, _paid;
        // the blower
        private readonly Transform[] _ball = new Transform[Rules.BallCount]; private readonly Vector3[] _rest = new Vector3[Rules.BallCount]; private readonly Vector4[] _spin = new Vector4[Rules.BallCount];
        private Vector3 _bowl, _outlet, _cradle; private float _stir, _time;
        private Transform _calledBall; private Renderer _calledSkin; private TextMeshPro _calledText; private Material[] _paints; private static Mesh _sphere;
        // life while nobody plays
        private IRng _house; private int[] _houseOrder; private float _idle; private bool _mine, _over;

        public override decimal MaxBet => LoungeRail.Most;
        public override string Info => "75 balls, one card: the faster the bingo, the more it pays";
        public override float Fov => 68;
        public override (Vector3 eye, Vector3 look)[] Views => new[] { (new Vector3(0, 1.68f, -1.35f), new Vector3(0, 1.365f, -.35f)), (new Vector3(0, 1.45f, -.62f), new Vector3(0, .75f, -.02f)) };

        private decimal Stake => Math.Min(Chips.Selected, LoungeRail.Most);

        public override void Build()
        {
            var desk = Kit.Model("bingo_console", Root); var seats = Seats(desk, "armchair", Pal.Hex("#5A1522")); SeatHeight = .48f; PlayerSeat = 0; if (seats.Count > 0 && seats[0].childCount > 0) _chair = seats[0].GetChild(0);
            _card = new Felt(this, .45f, .54f, .7475f, 0, -.075f, 1100); Kit.Canvas(desk, "canvas_card", _card.Pad.Texture, .12f);
            _screen = new Pad(1600, 900); LoungeRail.Screen(Root, _screen.Texture);
            var blower = Kit.Model("bingo_blower", Root, new Vector3(-1.32f, 0, .85f)); World.AddSolid(Plot, blower.transform.position, .95f, .95f);
            _bowl = Marker(blower, "balls", new Vector3(-1.32f, 1.36f, .85f)); _outlet = Marker(blower, "outlet", _bowl + new Vector3(.35f, .02f, -.27f)); _cradle = _outlet + new Vector3(.07f, .1f, -.09f);
            MakeBalls();
            _numbers = Rules.DealCard(Rng);
            _house = new SeededRng(75 + Plot.variant); _houseOrder = Rules.DrawOrder(_house); _called.AddRange(_houseOrder.Take(23));
            Paint();
        }

        protected override void OnSit() { if (_chair != null) _chair.gameObject.SetActive(false); _mine = true; Wipe(); Paint(); }
        // the call board keeps the last game until the next house game; the card on the desk is wiped
        protected override decimal AtRisk => _stakeNow; private decimal _stakeNow;
        protected override void OnLeave() { if (_chair != null) _chair.gameObject.SetActive(true); _mine = false; _over = true; _idle = 0; _line = new int[0]; _calledBall.gameObject.SetActive(false); PaintCard(); }
        private void Wipe() { _called.Clear(); _line = new int[0]; _resolved = false; _balls = 0; if (_calledBall != null) _calledBall.gameObject.SetActive(false); }

        // ---- the blower

        private static int ColumnOf(int ball) => (ball - 1) / Rules.PerColumn;

        private void MakeBalls()
        {
            if (_sphere == null) { var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); _sphere = s.GetComponent<MeshFilter>().sharedMesh; UnityEngine.Object.Destroy(s); }
            _paints = Column.Select(c => { var m = new Material(Kit.Shader) { enableInstancing = true }; m.SetColor("_BaseColor", c); m.SetFloat("_Roughness", .3f); m.SetColor("_Emission", c.linear * .22f); return m; }).ToArray();
            var box = new GameObject("balls").transform; box.SetParent(Root, false);
            var r = new System.Random(75); float Next(float a, float b) => a + (float)r.NextDouble() * (b - a);
            // at rest the balls lie in layers in the bottom of the bowl
            var pile = new List<Vector3>(); float room = BowlRadius - BallRadius - .004f;
            for (float y = -room; pile.Count < Rules.BallCount; y += BallRadius * 1.65f)
            {
                float disc = Mathf.Sqrt(Mathf.Max(0, room * room - y * y)); var layer = new List<Vector3>(); float d = BallRadius * 2.02f; int n = Mathf.CeilToInt(disc / d) + 1; float shift = pile.Count % 2 * BallRadius * .7f;
                for (int i = -n; i <= n; i++) for (int j = -n; j <= n; j++) { float x = i * d + shift, z = j * d * .9f + shift; if (x * x + z * z <= disc * disc) layer.Add(new Vector3(x, y, z)); }
                if (layer.Count == 0) layer.Add(new Vector3(0, y, 0));
                pile.AddRange(layer.OrderBy(p => p.x * p.x + p.z * p.z));
            }
            var order = Enumerable.Range(0, Rules.BallCount).OrderBy(_ => r.Next()).ToArray();
            for (int i = 0; i < Rules.BallCount; i++)
            {
                _rest[i] = _bowl + pile[order[i]]; _spin[i] = new Vector4(Next(4, 9) * (r.Next(2) == 0 ? -1 : 1), Next(0, 6.28f), Next(4, 10), Next(0, 6.28f));
                _ball[i] = Ball(box, "ball " + (i + 1), BallRadius, _paints[i / Rules.PerColumn]).transform; _ball[i].localPosition = _rest[i];
            }
            // the ball that was called waits above the outlet with its number
            _calledBall = new GameObject("called").transform; _calledBall.SetParent(Root, false); _calledSkin = Ball(_calledBall, "skin", .075f, _paints[0]).GetComponent<Renderer>();
            var toEye = (Views[0].eye - _cradle).normalized; _calledText = Kit.Sign(_calledBall, "B 7", toEye * .08f, .058f, Color.white, Face.Bold, 1.1f); _calledText.transform.localRotation = Quaternion.LookRotation(-toEye); _calledBall.localPosition = _cradle; _calledBall.gameObject.SetActive(false);
        }
        private static GameObject Ball(Transform parent, string name, float radius, Material paint)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localScale = Vector3.one * radius * 2; go.AddComponent<MeshFilter>().sharedMesh = _sphere;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; return go;
        }
        private void Whirl(float dt, float want)
        {
            float before = _stir; _stir = Mathf.MoveTowards(_stir, want, dt * 2.2f); if (_stir <= 0 && before <= 0) return; _time += dt * Mathf.Lerp(.35f, 1, _stir);
            float room = BowlRadius - BallRadius - .004f;
            for (int i = 0; i < _ball.Length; i++)
            {
                var s = _spin[i]; float y = Mathf.Sin(_time * s.z + s.w) * room * .96f, disc = Mathf.Sqrt(Mathf.Max(0, room * room - y * y)) * (.3f + .7f * Mathf.Abs(Mathf.Sin(_time * s.z * .37f + s.y))), a = _time * s.x + s.y;
                _ball[i].localPosition = Vector3.Lerp(_rest[i], _bowl + new Vector3(Mathf.Cos(a) * disc, y, Mathf.Sin(a) * disc), _stir);
            }
        }
        private void Call(int number)
        {
            _calledSkin.sharedMaterial = _paints[ColumnOf(number)]; _calledText.text = Letters[ColumnOf(number)] + " " + number; _calledText.color = ColumnOf(number) == 2 ? Pal.Ink : Color.white; _calledText.fontMaterial.SetColor("_FaceColor", _calledText.color * 1.1f);
            _calledBall.gameObject.SetActive(true); _calledBall.localPosition = _outlet; Move(_calledBall, _cradle, null, .1f, .03f);
        }

        public override void Tick(float dt, bool active)
        {
            if (!active) return;
            if (Busy) { Whirl(dt, 1); return; }
            if (Seated) { Whirl(dt, 0); return; }
            // a house game calls a ball now and then, with a gentle stir before it
            _idle += dt; bool more = !_over && _called.Count < Rules.LastPayingBall; Whirl(dt, more && _idle > 1.4f ? .45f : 0);
            if (more && _idle >= 3.2f) { _idle = 0; _called.Add(_houseOrder[_called.Count]); PaintScreen(); }
            else if (!more && _idle >= 15) { _idle = 0; _houseOrder = Rules.DrawOrder(_house); Wipe(); _over = false; PaintScreen(); }
        }

        // ---- pictures

        private void Paint() { PaintCard(); PaintScreen(); }

        private void PaintCard() => _card.Pad.Draw(Pal.Hex("#F6F0DF"), g =>
        {
            float cw = (g.W - 24) / 5f, ch = (g.H - 118) / 5f;
            g.Rect(0, 0, g.W, 100, Pal.Hex("#6B1326")); g.Rect(0, 100, g.W, 5, Gold);
            for (int c = 0; c < 5; c++) g.Center(Letters[c], 12 + cw * (c + .5f), 52, 72, Gold, Face.Serif);
            for (int i = 0; i < Rules.CardCells; i++)
            {
                float x = 12 + i % 5 * cw, y = 108 + i / 5 * ch, cx = x + cw / 2, cy = y + ch / 2; int n = _numbers[i]; bool free = i == Rules.FreeIndex, marked = free || _mine && _called.Contains(n), win = _line.Contains(i);
                g.Round(x + 3, y + 3, cw - 6, ch - 6, 10, win ? Gold : Color.white); g.Outline(x + 3, y + 3, cw - 6, ch - 6, 10, Pal.Hex("#B9A988"));
                if (marked) g.Circle(cx, cy, Mathf.Min(cw, ch) * .41f, Dab);
                g.Center(free ? "FREE" : n.ToString(), cx, cy, free ? 30 : 48, marked ? Color.white : Pal.Ink, Face.Bold);
            }
        });

        private void BigBall(Ui g, float x, float y, float r, int number)
        {
            int c = ColumnOf(number); g.Circle(x, y, r, Column[c]); g.Circle(x, y, r * .68f, Color.white);
            if (r > 60) { g.Center(Letters[c], x, y - r * .34f, r * .34f, Pal.Ink, Face.Serif); g.Center(number.ToString(), x, y + r * .16f, r * .7f, Pal.Ink, Face.Bold); }
            else g.Center(number.ToString(), x, y, r * .82f, Pal.Ink, Face.Bold);
        }

        private void PaintScreen() => _screen.Draw(Night, g =>
        {
            g.Outline(6, 6, g.W - 12, g.H - 12, 26, Pal.Gold);
            g.Text("LUCKY BREAK BINGO", 40, 26, 62, Pal.Gold, 0, Face.Serif);
            bool won = _resolved && _won > 0;
            string head = !_resolved ? _called.Count > 0 ? "Ball " + _called.Count + " of " + Rules.LastPayingBall : "Eyes down"
                : won ? "BINGO in " + _balls + ": wins " + Session.Money(_won) : "No bingo in " + Rules.LastPayingBall + " balls";
            g.Text(head, g.W - 44, 36, 50, won ? Pal.Win : Pal.Cream, 1, Face.Bold);

            // the last call, big
            if (_called.Count > 0) { int n = _called[_called.Count - 1]; g.Sprite(Shapes.Soft, -20, 100, 500, 500, new Color(1, .85f, .5f, .3f)); BigBall(g, 230, 330, 182, n); g.Center(Letters[ColumnOf(n)] + " " + n, 230, 556, 72, Pal.Cream, Face.Bold); }
            else { g.Circle(230, 330, 182, new Color(1, 1, 1, .07f)); g.Center("Next game", 230, 330, 44, Pal.Dim, Face.Bold); }

            // the flashboard: every number, the called ones lit
            for (int c = 0; c < 5; c++)
            {
                float y = 122 + c * 82; g.Round(462, y + 4, 66, 74, 14, Column[c]); g.Center(Letters[c], 495, y + 41, 48, c == 2 ? Pal.Ink : Color.white, Face.Serif);
                for (int k = 0; k < Rules.PerColumn; k++)
                {
                    int n = c * Rules.PerColumn + k + 1; float x = 538 + k * 68.4f; bool on = _called.Contains(n), last = on && _called[_called.Count - 1] == n;
                    g.Round(x + 2, y + 4, 64, 74, 12, last ? Color.white : on ? Gold : new Color(1, 1, 1, .07f));
                    g.Center(n.ToString(), x + 34, y + 41, 36, on ? Pal.Ink : new Color(.62f, .58f, .72f), Face.Bold);
                }
            }
            // the calls before the last one
            if (_called.Count > 1) g.Text("Before:", 470, 556, 30, Pal.Dim, 0, Face.Bold);
            for (int i = 1; i <= 10 && i < _called.Count; i++) BigBall(g, 556 + i * 92, 576, 34, _called[_called.Count - 1 - i]);

            // the pay table
            int prev = 0; float px = 34;
            foreach (var row in Rules.PaySchedule)
            {
                string range = prev == 0 ? "In " + row.MaxBall + " or fewer" : "Balls " + (prev + 1) + " to " + row.MaxBall;
                bool hit = won && _balls > prev && _balls <= row.MaxBall, now = !_resolved && _called.Count > prev && _called.Count <= row.MaxBall, gone = !hit && (_resolved || _called.Count > row.MaxBall);
                g.Round(px, 660, 300, 196, 20, hit ? Gold : new Color(0, 0, 0, .4f)); g.Outline(px, 660, 300, 196, 20, now || hit ? Gold : new Color(1, 1, 1, .16f));
                g.Center(range, px + 150, 702, 34, hit ? Pal.Ink : gone ? Pal.A(Pal.Dim, .5f) : Pal.Cream, Face.Bold, 280);
                g.Center(row.PayForOne + "x", px + 150, 790, 96, hit ? Pal.Ink : gone ? Pal.A(Pal.Gold, .3f) : Pal.Gold, Face.Digits);
                prev = row.MaxBall; px += 308;
            }
        });

        // ---- playing

        public override void Play(Ui ui, float dt)
        {
            LoungeRail.Draw(ui); if (NetPlay(ui)) return;
            if (Busy) { if (LoungeRail.Actions(ui, ("Hurry", !_hurry, Lbc.Act.Deal)) == 0) _hurry = true; return; }
            string hint = Stake > Session.ToBet ? "Not enough money: pick a smaller chip" : "Card " + Session.Money(Stake) + ": bingo in " + Rules.PaySchedule[0].MaxBall + " balls wins " + Session.Money(Stake * Rules.PaySchedule[0].PayForOne);
            LoungeRail.Hint(ui, hint, 2);
            int a = LoungeRail.Actions(ui, ("Play", CanBet(0) >= Stake, Lbc.Act.Deal), ("New card", true, Lbc.Act.NewCard));
            if (a == 0) StartGame(); else if (a == 1) NewCard();
        }

        private void NewCard() { _numbers = Rules.DealCard(Rng); Wipe(); Say("card_deal"); Paint(); }
        private void StartGame() { if (Busy || CanBet(0) < Stake) return; _hurry = false; _stakeNow = Stake; Run(Game(Stake)); }

        private IEnumerator Game(decimal stake)
        {
            var order = Net != null ? NetOrder(Net.Round).ToArray() : Rules.DrawOrder(Rng); var result = Rules.Play(_numbers, order); int reveal = Math.Min(result.BallsToFirstBingo, Rules.LastPayingBall);
            Wipe(); Paint(); Say("dice_shake", .7f); yield return .6f;
            for (int i = 0; i < reveal; i++)
            {
                int n = order[i]; _called.Add(n);
                if (!Fast) { Say("ball_draw", .8f); Call(n); PaintScreen(); if (_numbers.Contains(n)) { PaintCard(); Say("chip_place", .7f); } }
                yield return _hurry ? .02f : Interval;
            }
            bool win = result.BallsToFirstBingo <= Rules.LastPayingBall; if (win) _line = result.WinningLine.ToArray();
            if (stake == 0) { _paid = _won = 0; _resolved = true; Paint(); yield return .4f; yield break; }
            _paid = stake; _won = Rules.Returned(result.BallsToFirstBingo, stake); _balls = result.BallsToFirstBingo; _resolved = true; Paint(); Finish(stake, _won);
            yield return .4f;
        }

        public override void Demo(int step)
        {
            if (Busy) { _hurry = true; return; }
            Chips.Selected = 5; Wipe(); Paint(); if (step == 0) return; StartGame(); if (step == 2) _hurry = true;
        }

        public override void AutoPlay()
        {
            var all = CasinoRules.ChipDenominations; int i = Rng.Next(0, all.Length); while (i > 0 && Math.Min(all[i], LoungeRail.Most) > Session.ToBet) i--; Chips.Selected = all[i];
            if (Rng.Next(0, 3) == 0) NewCard(); StartGame();
        }
    }
}
