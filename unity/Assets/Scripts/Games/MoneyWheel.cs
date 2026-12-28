using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.MoneyWheel;
using UnityEngine;
using Object = UnityEngine.Object;
using Big6 = Casino.Core.MoneyWheel.MoneyWheel;

namespace Lbc.Games
{
    /// <summary>The Big Six wheel: 54 segments, one flapper, seven things to bet on. The player stands at the counter.</summary>
    [Game("moneywheel", "Money Wheel")]
    public sealed partial class MoneyWheelGame : Station
    {
        private const int Count = Big6.SegmentCount, FaceSize = 1536;
        private const float Seg = 360f / Count, SpinSeconds = 5.4f, PegRadius = .675f, FlapperLength = .074f;

        private Felt _felt; private Bets _bets; private Pad _face; private Transform _wheel, _flapper, _pivotMark; private Material _bulbs; private Color _bulbGlow;
        private float _angle, _from, _travel, _t = -1, _bend, _glide, _glideTo, _clock, _lastTick; private int _peg; private bool _hurry, _instant, _result;
        private int _slot, _round; private readonly List<MoneyWheelSymbol> _history = new List<MoneyWheelSymbol>(); private readonly List<ChipStack> _payStacks = new List<ChipStack>();

        public override string Info => "54 segments. $1 to $20 pay their number, Joker and Logo pay 40 to 1";

        // ---- what each symbol looks like
        private static Color Paint(MoneyWheelSymbol s) => s == MoneyWheelSymbol.One ? Pal.Hex("#14874A") : s == MoneyWheelSymbol.Two ? Pal.Hex("#1F62D0") : s == MoneyWheelSymbol.Five ? Pal.Hex("#D62F38")
            : s == MoneyWheelSymbol.Ten ? Pal.Hex("#8E3CC9") : s == MoneyWheelSymbol.Twenty ? Pal.Hex("#EC7E12") : s == MoneyWheelSymbol.Joker ? Pal.Hex("#F4C63A") : Pal.Hex("#0FB0BE");
        private static Color Ink(MoneyWheelSymbol s) => s == MoneyWheelSymbol.Joker || s == MoneyWheelSymbol.Logo ? Pal.Ink : Color.white;
        private static string Name(MoneyWheelSymbol s) => s == MoneyWheelSymbol.Joker ? "JOKER" : s == MoneyWheelSymbol.Logo ? "LOGO" : "$" + Big6.CashValue(s);

        // ---- places the player looks from: the whole wheel with the counter; closer to the wheel while it spins
        private static readonly (Vector3 eye, Vector3 look) BetView = (new Vector3(0, 1.95f, -1.62f), new Vector3(0, 1.255f, .3f));
        private static readonly (Vector3 eye, Vector3 look) SpinView = (new Vector3(0, 1.72f, -1.45f), new Vector3(0, 1.5f, .3f));
        /// <summary>On a narrower screen the eyes move back, so that the whole table stays in the picture.</summary>
        private static (Vector3 eye, Vector3 look) Fit((Vector3 eye, Vector3 look) v, float wide) => (v.look + (v.eye - v.look) * Mathf.Max(1, wide / Stage.Cam.aspect), v.look);
        public override (Vector3 eye, Vector3 look)[] Views
        {
            get
            {
                float k = _glide * _glide * (3 - 2 * _glide);
                var bet = Fit(BetView, 1.5f);
                return new[] { (Vector3.Lerp(bet.eye, SpinView.eye, k), Vector3.Lerp(bet.look, SpinView.look, k)), Fit((new Vector3(0, 1.86f, -1.12f), new Vector3(0, .93f, -.12f)), 2), (new Vector3(0, 1.86f, -.92f), new Vector3(0, 1.82f, .3f)) };
            }
        }
        public override float Fov => 62;
        public override float LampHeight => 3.1f;

        // ---- building

        public override void Build()
        {
            var model = Kit.Model("money_wheel", Root); SeatHeight = 0;
            _felt = new Felt(this, 2.4f, .5f, .95f, 0, -.19f, 900); Kit.Canvas(model, "canvas_felt", _felt.Pad.Texture);
            _bets = new Bets(this, _felt); int i = 0;
            foreach (var s in Big6.Symbols)
            {
                var spot = _bets.Add(s.ToString(), 18 + i++ * 304.5f, 22, 296, 406, Name(s) + " pays " + Big6.PayoutToOne(s) + " to 1  (" + Big6.SegmentsFor(s) + " of 54)", false, s);
                spot.ChipsAt = new Vector2(spot.Px.center.x, 318);
            }
            _face = new Pad(FaceSize, FaceSize); Kit.Canvas(model, "canvas_face", _face.Texture);
            _wheel = Kit.Find(model, "wheel"); if (_wheel == null) { _wheel = new GameObject("wheel").transform; _wheel.SetParent(model.transform, false); _wheel.localPosition = new Vector3(0, 1.55f, .3f); }
            _flapper = Kit.Find(model, "flapper"); if (_flapper == null) { _flapper = new GameObject("flapper").transform; _flapper.SetParent(model.transform, false); _flapper.localPosition = new Vector3(0, 2.288f, .254f); }
            // a fixed point where the flapper hangs: what is straight under it is the result
            _pivotMark = new GameObject("pointer").transform; _pivotMark.SetParent(Root, false); _pivotMark.position = _flapper.position;
            _bulbs = Kit.Own(model, "bulb"); if (_bulbs != null) _bulbGlow = _bulbs.GetColor("_Emission");
            AddDealer(new Vector3(1.3f, 0, .42f), 200);
            _peg = PegNumber();
            PaintFelt(); PaintFace();
            if (GameRoot.Testing) CheckWheel();
        }

        private void PaintFelt() => _felt.Pad.Draw(Pal.Hex("#0B5636"), g =>
        {
            g.Sprite(Shapes.Soft, -100, -260, g.W + 200, g.H + 520, new Color(.13f, .55f, .36f, .45f));
            foreach (var spot in _bets.Spots)
            {
                var s = (MoneyWheelSymbol)spot.Tag; var r = spot.Px; float x = r.center.x; bool won = _result && Big6.Layout[_slot] == s;
                if (won) g.Round(r.x - 10, r.y - 10, r.width + 20, r.height + 20, 46, Pal.Gold);
                g.Round(r.x, r.y, r.width, r.height, 38, Pal.Gold); g.Round(r.x + 7, r.y + 7, r.width - 14, r.height - 14, 32, won ? Color.Lerp(Paint(s), Color.white, .25f) : Paint(s));
                bool special = s == MoneyWheelSymbol.Joker || s == MoneyWheelSymbol.Logo;
                if (special) { g.Center("★", x, r.y + 68, 86, Ink(s), Face.Bold); g.Center(Name(s), x, r.y + 160, 76, Ink(s), Face.Serif, r.width - 36); }
                else { g.Center(Name(s), x + 3, r.y + 113, 152, new Color(0, 0, 0, .4f), Face.Serif, r.width - 36); g.Center(Name(s), x, r.y + 110, 152, Ink(s), Face.Serif, r.width - 36); }
                g.Center("pays " + Big6.PayoutToOne(s) + " to 1", x, r.y + 370, 40, Ink(s), Face.Bold, r.width - 24);
            }
        });

        /// <summary>The disc: segment 0 is centred at the top, the others follow clockwise, as the pegs do.</summary>
        private void PaintFace() => _face.Draw(Pal.Hex("#2A120B"), g =>
        {
            float c = FaceSize / 2f, R = FaceSize / 2f;
            Vector2 At(float deg, float r) => new Vector2(c + Mathf.Sin(deg * Mathf.Deg2Rad) * r * R, c - Mathf.Cos(deg * Mathf.Deg2Rad) * r * R);
            g.Circle(c, c, R, Pal.Gold);
            for (int i = 0; i < Count; i++)
            {
                var col = Paint(Big6.Layout[i]); if (_result && i != _slot) col = Color.Lerp(col, Color.black, .45f);
                g.Wedge(c, c, R * .985f, i * Seg - Seg / 2, Seg, col);
            }
            for (int i = 0; i < Count; i++) { var a = At((i + .5f) * Seg, .34f); var b = At((i + .5f) * Seg, .985f); g.Line(a.x, a.y, b.x, b.y, 6, Pal.Hex("#FFE7A6")); }
            for (int i = 0; i < Count; i++)
            {
                var s = Big6.Layout[i]; float a = i * Seg; var ink = Ink(s); var shade = new Color(0, 0, 0, s == MoneyWheelSymbol.Joker || s == MoneyWheelSymbol.Logo ? 0 : .45f);
                void Letter(string text, float r, float size) { var p = At(a, r); g.Center(text, p.x + 2, p.y + 3, size, shade, Face.Bold, 0, a); g.Center(text, p.x, p.y, size, ink, Face.Bold, 0, a); }
                if (s == MoneyWheelSymbol.Joker || s == MoneyWheelSymbol.Logo) { Letter("★", .868f, 70); var p = At(a, .60f); g.Center(Name(s), p.x, p.y, 64, ink, Face.Serif, R * .36f, a + 90); }
                else
                {
                    var t = Name(s); float r = .86f;
                    for (int k = 0; k < t.Length; k++, r -= .12f) Letter(t.Substring(k, 1), r, k == 0 ? 62 : 90);
                }
            }
            // the middle: a ring with the name of the house and a gold star under the brass cap
            g.Circle(c, c, R * .355f, Pal.Gold); g.Circle(c, c, R * .342f, Pal.Hex("#7A1420"));
            g.Arc("LUCKY BREAK", c, c, R * .255f, 0, 78, Pal.Hex("#FFE7A6"), Face.Serif); g.Arc("MONEY WHEEL", c, c, R * .255f, 180, 66, Pal.Hex("#FFE7A6"), Face.Serif, true);
            for (int i = 0; i < 16; i++) g.Rect(c - 7, c - R * .19f, 14, R * .38f, Pal.A(Pal.Gold, .9f), i * 22.5f);
            g.Circle(c, c, R * .15f, Pal.Hex("#7A1420"));
            if (_result)
            {
                var a0 = At((_slot - .5f) * Seg, .355f); var a1 = At((_slot - .5f) * Seg, .98f); var b0 = At((_slot + .5f) * Seg, .355f); var b1 = At((_slot + .5f) * Seg, .98f);
                g.Line(a0.x, a0.y, a1.x, a1.y, 16, Color.white); g.Line(b0.x, b0.y, b1.x, b1.y, 16, Color.white); g.Line(a1.x, a1.y, b1.x, b1.y, 16, Color.white);
            }
        });

        // ---- the wheel

        /// <summary>Counts the pegs that have passed the flapper (pegs sit between the segments).</summary>
        private int PegNumber() => Mathf.FloorToInt((_angle - Seg / 2) / Seg);

        private void SetAngle(float a) { _angle = a; _wheel.localRotation = Quaternion.Euler(0, 0, a); }

        public override void Tick(float dt, bool active)
        {
            _glide = Mathf.MoveTowards(_glide, _glideTo, dt * 1.4f);
            if (!active && _t < 0) return;
            _clock += dt; float speed = 0;
            if (_t >= 0)
            {
                _t += dt * (_hurry ? 3 : 1); float k = Mathf.Clamp01(_t / SpinSeconds);
                float before = _angle; SetAngle(_from - _travel * (1 - Mathf.Pow(1 - k, 2.6f))); speed = (before - _angle) / Mathf.Max(dt, .001f);
                if (k >= 1) { _t = -1; SetAngle(_from - _travel); }
            }
            else if (!Seated && !Busy) { SetAngle(_angle - 4 * dt); speed = 4; }

            int peg = PegNumber();
            if (peg != _peg)
            {
                _peg = peg; _bend = Mathf.Max(_bend, Mathf.Lerp(12, 30, speed / 500));
                if (Seated && _clock - _lastTick > .05f) { _lastTick = _clock; Say("wheel_tick", speed > 300 ? .5f : .9f); }
            }
            // a peg under the tip pushes the flapper along; afterwards it springs back
            float near = (Mathf.Repeat(Seg / 2 - _angle + Seg / 2, Seg) - Seg / 2) * Mathf.Deg2Rad * PegRadius;
            float push = speed > .5f && near > -.008f && near < .031f ? Mathf.Asin(Mathf.Clamp01((near + .008f) / FlapperLength)) * Mathf.Rad2Deg : 0;
            _bend = Mathf.Max(push, Mathf.MoveTowards(_bend, 0, dt * 260));
            _flapper.localRotation = Quaternion.Euler(0, 0, _bend);

            if (_bulbs != null)
            {
                float beat = _result ? (Mathf.Repeat(_clock * 3, 1) < .5f ? 1.7f : .35f) : _t >= 0 ? 1 + .5f * Mathf.Sin(_clock * 18) : 1;
                _bulbs.SetColor("_Emission", _bulbGlow * beat);
            }
        }

        private void StartSpin(int slot)
        {
            // stops somewhere inside the segment, clear of both pegs
            float rest = slot * Seg + UnityEngine.Random.Range(-.28f, .28f) * Seg;
            _from = _angle; _travel = Mathf.Repeat(_from - rest, 360) + 360 * 3; _t = 0;
        }

        /// <summary>The segment under the flapper, read back from how the wheel really stands.</summary>
        private int SlotAtTop()
        {
            var p = _wheel.InverseTransformPoint(_pivotMark.position);
            return (int)Mathf.Repeat(Mathf.Round(Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg / Seg), Count);
        }

        private void CheckWheel()
        {
            float angle = _angle; int good = 0;
            for (int i = 0; i < Count; i++)
            {
                bool ok = true;
                for (int k = 0; k < 4; k++) { SetAngle(k * 91.7f - i); StartSpin(i); SetAngle(_from - _travel); ok &= SlotAtTop() == i; }
                if (ok) good++;
            }
            _t = -1; SetAngle(angle);
            if (good == Count) Debug.Log("SOAK " + Plot.id + " wheel check: " + good + " of " + Count + " results stop under the flapper");
            else GameRoot.Failed(this, new Exception("wheel check: only " + good + " of " + Count + " segments right"));
        }

        // ---- the player

        protected override decimal AtRisk => _bets.Total; protected override decimal Laid => _bets.Total;
        protected override void OnLeave() { Tidy(); _bets.Clear(); }

        private void Tidy()
        {
            _round++; if (_t >= 0) { _t = -1; SetAngle(_from - _travel); }
            _hurry = _instant = false; _glide = _glideTo = 0;
            foreach (var p in _payStacks) p.Destroy(); _payStacks.Clear();
            if (_result) { _result = false; PaintFelt(); PaintFace(); }
        }
        private void NewRound() { Tidy(); _bets.Sweep(); }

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
                    if (_bets.Total == 0) ui.Center("Click a box to bet", ui.W / 2, ui.H - 120, 26, Pal.Cream, Face.Bold);
                }
            }
            else if (_t >= 0 && !_hurry && Net == null) { if (ui.Actions(("Faster", true, Lbc.Act.Deal)) == 0) _hurry = true; }

            float x = ui.W - 266;
            if (_result)
            {
                var s = Big6.Layout[_slot]; ui.Panel(x, _history.Count > 0 ? 226 : 96, 240, 108); float y = _history.Count > 0 ? 226 : 96;
                ui.Text("Stopped on", x + 16, y + 8, 20, Pal.Dim); ui.Round(x + 16, y + 40, 208, 54, 14, Paint(s)); ui.Center(Name(s), x + 120, y + 67, 38, Ink(s), Face.Serif);
            }
            if (_history.Count > 0)
            {
                float y = 96; ui.Panel(x, y, 240, 118); ui.Text("Last spins", x + 16, y + 8, 20, Pal.Dim);
                for (int i = 0; i < _history.Count && i < 12; i++)
                {
                    float cx = x + 30 + i % 6 * 36, cy = y + 52 + i / 6 * 36; var s = _history[i]; ui.Circle(cx, cy, 16, Paint(s)); if (i == 0) ui.Ring(cx, cy, 18, Pal.Gold);
                    ui.Center(s == MoneyWheelSymbol.Joker ? "J★" : s == MoneyWheelSymbol.Logo ? "★" : Name(s), cx, cy, 17, Ink(s), Face.Bold, 28);
                }
            }
        }

        // ---- the round

        private void Spin() { if (_bets.Total > Session.ToBet) return; _bets.Remember(); Run(Round(++_round)); }
        private float Wait(float s) => _instant ? .02f : _hurry ? s * .35f : s;

        private IEnumerator Round(int id)
        {
            var placed = _bets.Spots.Where(s => s.Amount > 0).ToList(); decimal staked = _bets.Total;
            _slot = Net != null ? Net.Round.Numbers[0] : Big6.Spin(Rng).SlotIndex; var landed = Big6.Layout[_slot];
            var returned = placed.Select(s => Big6.Returned((MoneyWheelSymbol)s.Tag, landed, s.Amount)).ToList();
            Dealer?.Gesture(1); StartSpin(_slot);
            if (Fast || _instant) { _t = -1; SetAngle(_from - _travel); } else _glideTo = 1;
            while (_t >= 0) { yield return null; if (id != _round) yield break; }
            if (SlotAtTop() != _slot) GameRoot.Failed(this, new Exception("wheel stands on " + SlotAtTop() + " but the result is " + _slot));

            yield return Wait(.6f); if (id != _round) yield break;
            _result = true; PaintFace(); PaintFelt(); _history.Insert(0, landed); if (_history.Count > 12) _history.RemoveAt(12);
            yield return Wait(.5f); if (id != _round) yield break;
            _glideTo = 0;

            // losing chips go to the house, winners are paid beside their bet
            var tray = new Vector3(1.05f, .96f, 0);
            var gone = new List<(Transform t, Vector3 home, Spot spot)>();
            for (int i = 0; i < placed.Count; i++)
            {
                if (returned[i] > 0) continue; var t = _bets.ChipsOf(placed[i]).Tr; gone.Add((t, t.localPosition, placed[i])); Move(t, tray, null, .45f, .06f);
            }
            if (gone.Count > 0) { Dealer?.Gesture(1); Say("chip_slide"); yield return Wait(.5f); if (id != _round) yield break; }
            foreach (var (t, home, spot) in gone) { _bets.Put(spot, 0); Move(t, home, null, .001f, 0); } // a new move ends the flight to the house
            bool paid = false;
            for (int i = 0; i < placed.Count; i++)
            {
                if (returned[i] <= 0) continue; var home = _bets.ChipsOf(placed[i]).Tr.localPosition;
                var stack = new ChipStack(Root, tray, 1.25f); stack.Set(returned[i] - placed[i].Amount); _payStacks.Add(stack); Move(stack.Tr, home + new Vector3(.07f, 0, 0), null, .45f, .12f); paid = true;
            }
            if (paid) { Dealer?.Gesture(); Say("chip_stack"); }
            Finish(staked, returned.Sum());
            yield return Wait(paid ? .5f : .2f);
        }

        public override void Demo(int step)
        {
            Tidy(); _bets.Sweep();
            _bets.Put("One", 10); _bets.Put("Two", 5); _bets.Put("Five", 5); _bets.Put("Ten", 1); _bets.Put("Joker", 1);
            if (step == 0) return;
            _instant = step == 2; Spin();
        }

        public override void AutoPlay()
        {
            if (_result) { NewRound(); return; }
            int n = Rng.Next(1, 5);
            for (int i = 0; i < n; i++)
            {
                var spot = _bets.Spots[Rng.Next(0, _bets.Spots.Count)]; decimal chip = Math.Min(Rng.Next(1, 26), Math.Floor(CanBet(_bets.Total)));
                if (chip >= 1) _bets.Put(spot, spot.Amount + chip);
            }
            if (_bets.Total > 0) Spin();
        }
    }
}
