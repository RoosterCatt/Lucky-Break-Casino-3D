using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Slots;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>The slot machines. Which one stands here comes from the plot's variant. Flow and money as in the 2D game's SlotMachineViewModel.</summary>
    [Game("slot", "Slot machine")]
    public sealed class Slot : Station, IWatched
    {
        // places on the cabinet model (see slot_cabinet in tools/blender/machines.py)
        public const float Tilt = 8; public static readonly Vector3 ScreenAt = new Vector3(0, 1.25f + .006f * .139f, -.13f - .006f * .99f); private static readonly Vector3 DeckAt = new Vector3(0, .9447f, -.2537f); private static readonly Quaternion DeckTurn = Quaternion.Euler(90 - 29.93f, 0, 0);
        private enum Force { None, Win, Wheel, Coins, Free, Jackpot }

        private SlotMachine _m; private SlotSkin _k; private Transform _lever, _wheel, _flap; private bool _tall, _ready; private float _lastTick; private Material _strip; private int _denom, _level = 1, _hot = -1; private string _deckShown; private readonly List<SlotReel> _reels = new List<SlotReel>(); private SlotReel[] _reelArray;
        private float _dt, _clock, _leverT = 9, _lift, _flash, _wheelAngle, _overNext, _screenNext; private bool _wheelView, _hurry, _tense, _dirty, _showPays; private int _tenseReel = -1, _show; private Force _force;
        // what the screen shows
        private string _message = "", _caption; private decimal _win, _credit; private bool _spinning; private SpinResult _result; private CashCoin[][] _coins; private int _line = -1; private bool _linesOn; private Action<Ui> _panel; private HashSet<(int row, int reel)> _lit = new HashSet<(int, int)>();
        // free games
        private FreeGamesResult _free; private int _picked = -1; private bool _picking; private decimal[] _cards;

        private decimal Denom => _m.Denominations[_denom]; private decimal Bet => _m.TotalBet(Denom, _level); private bool Mine => SlotScreen.One.Owner == this;
        public override decimal MaxBet => _m.TotalBet(_m.Denominations[_m.Denominations.Count - 1], _m.MaxBetLevel);
        public override string Info => (_m.LineCount == 1 ? "1 line" : _m.LineCount + " lines") + ", from " + SlotSkin.Cash(_m.MinBet) + " a spin, jackpot " + Session.Money(Math.Floor(Jackpots.Amount(_k.Bank)));
        public override string LeaveReason => "Wait for the reels"; public override float Fov => 48; public override float LampHeight => _tall ? 3.5f : 2.9f; public override float LampPower => 5;
        public override (Vector3 eye, Vector3 look)[] Views
        {
            get
            {
                bool tall = _tall; var v = new[] { (eye: new Vector3(0, 1.36f, -.79f), look: new Vector3(0, 1.307f, -.13f)), (eye: new Vector3(0, 1.275f, -.565f), look: new Vector3(0, 1.238f, -.13f)), tall ? (eye: new Vector3(0, 1.62f, -2.35f), look: new Vector3(0, 1.66f, -.15f)) : (eye: new Vector3(0, 1.5f, -1.56f), look: new Vector3(0, 1.325f, -.15f)) };
                if (_lift > 0) { float s = _lift * _lift * (3 - 2 * _lift); for (int i = 0; i < v.Length; i++) v[i] = (Vector3.Lerp(v[i].eye, new Vector3(0, 2.14f, -1.62f), s), Vector3.Lerp(v[i].look, new Vector3(0, 2.3f, -.12f), s)); } return v;
            }
        }

        public override void Build()
        {
            _m = SlotCatalog.All[Plot.variant % SlotCatalog.All.Count]; _tall = _m.Id == FortuneRules.BankId; if (_tall) _m = FortuneRules.Machine; _k = SlotSkin.Of(_m); Title = _m.Name; var cab = Kit.Model(_tall ? "slot_cabinet_wheel" : "slot_cabinet", Root); Kit.Tint(cab, "tint_primary", _k.Body); Kit.Tint(cab, "tint_accent", _k.Glow); _strip = Kit.Own(cab, "tint_accent");
            Kit.Canvas(cab, "canvas_main", _k.Idle.Texture); Kit.Canvas(cab, "canvas_top", _k.Top.Texture); Kit.Canvas(cab, "canvas_deck", _k.Deck.Texture); if (_k.Wheel != null) Kit.Canvas(cab, "canvas_wheel", _k.Wheel.Texture, .45f); _lever = Kit.Find(cab, "lever"); _wheel = Kit.Find(cab, "bonus_wheel"); _flap = Kit.Find(cab, "flapper"); if (_wheel != null && GameRoot.Testing) CheckWheel(); Seats(cab, "stool", Color.Lerp(_k.Body, Color.black, .25f));
            _reelArray = new SlotReel[_m.ReelCount]; for (int r = 0; r < _reelArray.Length; r++) { _reelArray[r] = new SlotReel(); _reelArray[r].Show(_k, _m.Reels[r], UnityEngine.Random.Range(0, _m.Reels[r].Length), _m.RowCount); } _clock = Plot.id.Length * 3 + Plot.variant * 1.7f;
        }

        protected override void OnSit()
        {
            GuestGone(); _guestSpin = null; Clear(); _win = 0; _message = "Good luck!"; _showPays = false; Afford(); _deckShown = null; _k.PaintWheel(Bet); SlotScreen.One.Take(this, _k); SlotScreen.One.Reels(_reelArray, Size); _dirty = true;
        }
        protected override decimal AtRisk => Bet;
        protected override void OnLeave() { Clear(); _k.PaintDeck(Denom, _level, true, -1); _k.PaintWheel(_m.MinBet); SlotScreen.One.Free(this); }
        private void Clear() { _show++; _result = null; _coins = null; _linesOn = false; _line = -1; _panel = null; _lit.Clear(); _caption = null; _wheelView = _ready = false; _wheelCash = 0; _guestTurn = null; _tenseReel = -1; _picking = false; _flash = 0; _dirty = true; }

        // ---- bet

        /// <summary>Lowers the bet until the player can pay it, as the 2D game does after every change.</summary>
        private void Afford() { while (Bet > Session.ToBet) { if (_level > 1) _level--; else if (_denom > 0) { _denom--; _level = _m.MaxBetLevel; } else break; } }
        private void SetBet(int denom, int level, string sound = "button")
        {
            if (Busy) return; if (_m.TotalBet(_m.Denominations[denom], level) > Session.ToBet) { Hud.Toast("Not enough money for that bet"); Say("button_back"); return; }
            _denom = denom; _level = level; _k.PaintWheel(Bet); Say(sound, .6f); if (_showPays) Pays(true);
        }
        private void BetMost() { for (int d = _m.Denominations.Count - 1; d >= 0; d--) for (int l = _m.MaxBetLevel; l > 0; l--) if (_m.TotalBet(_m.Denominations[d], l) <= Session.ToBet) { SetBet(d, l); return; } Hud.Toast("Not enough money for this machine"); }
        private void NextCoin() { int d = (_denom + 1) % _m.Denominations.Count; if (_m.TotalBet(_m.Denominations[d], 1) > Session.ToBet) d = 0; int l = _level; while (l > 1 && _m.TotalBet(_m.Denominations[d], l) > Session.ToBet) l--; SetBet(d, l); }
        private void Pays(bool on) { _showPays = on; if (!Busy) { if (on) { _show++; _panel = g => _k.Pays(g, Denom, _level); } else _panel = null; _dirty = true; } }

        private void Press(int key)
        {
            if (key == 5) { if (Busy) _hurry = true; else Spin(); return; } if (Busy) return;
            switch (key) { case 0: Pays(!_showPays); Say("button", .6f); break; case 1: NextCoin(); break; case 2: if (_level > 1) SetBet(_denom, _level - 1); break; case 3: BetMost(); break; case 4: if (_level < _m.MaxBetLevel) SetBet(_denom, _level + 1); break; }
        }
        private void Spin()
        {
            Afford(); if (Bet > Session.ToBet) { Hud.Toast("You need " + SlotSkin.Cash(_m.MinBet) + " for a spin here"); Say("button_back"); return; } Run(Round());
        }

        // ---- the player's hands

        private int DeckKey(Ui ui)
        {
            var r = GameRoot.MouseRay(ui); var at = Root.TransformPoint(DeckAt); var turn = Quaternion.Inverse(Root.rotation * DeckTurn); var o = turn * (r.origin - at); var d = turn * r.direction; if (d.z <= .001f) return -1; var p = o + d * (-o.z / d.z); var q = new Vector2((p.x / .444f + .5f) * 900, (.5f - p.y / .148f) * 300); return Array.FindIndex(SlotSkin.KeyAt, k => k.Contains(q));
        }
        private bool OnLever(Ui ui) { if (_lever == null) return false; var r = GameRoot.MouseRay(ui); for (int i = 4; i <= 10; i++) { var p = _lever.TransformPoint(new Vector3(0, .038f * i, -.028f)); if (Vector3.Cross(r.direction, p - r.origin).magnitude < .035f) return true; } return false; }

        public override void Play(Ui ui, float dt)
        {
            if (_picking) { Pick(ui); return; }
            float w = 962, x = ui.W / 2 - w / 2, y = ui.H - 88; bool free = !Busy; ui.Panel(x - 16, y - 14, w + 32, 90);
            if (ui.Button(x, y, 120, 62, "Pays", free, Lbc.Act.SlotPays)) Press(0); if (ui.Button(x + 130, y, 150, 62, "Coin " + SlotSkin.Coin(Denom), free && _m.Denominations.Count > 1, Lbc.Act.SlotCoin)) Press(1); if (ui.Button(x + 290, y, 62, 62, "–", free && _level > 1, Lbc.Act.SlotLess)) Press(2);
            ui.Center(SlotSkin.Cash(Bet), x + 441, y + 22, 36, Pal.Cream, Face.Digits, 170); ui.Center("bet × " + _level, x + 441, y + 50, 21, Pal.Dim, Face.Text); if (ui.Button(x + 530, y, 62, 62, "+", free && _level < _m.MaxBetLevel, Lbc.Act.SlotMore)) Press(4); if (ui.Button(x + 602, y, 130, 62, "Max bet", free, Lbc.Act.SlotMax)) Press(3);
            if (ui.Button(x + 742, y, 220, 62, free ? "Spin" : _ready ? "Spin the wheel" : "Hurry", free ? Bet <= Session.ToBet : !_hurry, Lbc.Act.Deal, true)) Press(5);
            if (_caption != null) { float cw = Ui.Width(_caption, 40, Face.Bold) + 80; ui.Panel(ui.W / 2 - cw / 2, ui.H - 210, cw, 78); ui.Center(_caption, ui.W / 2, ui.H - 172, 40, _k.Title); }
            int hot = ui.Over ? -1 : DeckKey(ui); if (ui.Clicked && !ui.Over) { if (_ready && OnWheel(ui)) Press(5); else if (hot >= 0) Press(hot); else if (OnLever(ui)) Press(5); } _hot = hot;
        }
        private bool OnWheel(Ui ui) { if (_wheel == null) return false; var r = GameRoot.MouseRay(ui); return Vector3.Cross(r.direction, _wheel.position - r.origin).magnitude < .42f; }
        private void Pick(Ui ui) { var m = SlotScreen.One.Mouse(ui); for (int i = 0; i < 3; i++) { bool over = Card(i).Contains(m) && !ui.Over; if (over && ui.Clicked || ui.Key(Lbc.Act.Card1 + i)) { _picked = i; _picking = false; } } }

        // ---- one spin

        private IEnumerator Round()
        {
            Clear(); _showPays = false; _win = 0; _hurry = false; _spinning = true; _leverT = 0; decimal denom = Denom, bet = Bet; int level = _level; _k.PaintWheel(bet); var force = _force; _force = Force.None; _credit = Session.ToBet - bet; _message = Cheer(); Say("slot_start");
            // everything is decided here, in the order of the 2D game
            Watched.New(this); var result = SlotEngine.Spin(_m, Watched.Rng(this), denom, level); if (force == Force.Win) for (int i = 0; i < 20000 && (result.LineWins.Count < Math.Min(2, _m.LineCount) || result.TotalWin < bet * 2); i++) result = SlotEngine.Spin(_m, Rng, denom, level); if (_tall && (force == Force.Wheel || force == Force.Jackpot)) while (!FortuneRules.Starts(result)) result = SlotEngine.Spin(_m, Rng, denom, level);
            var pots = Session.Player.CashLinkPots; decimal pot = PotCredits; CashLinkResult link = null; if (_m.CashLink != null) { link = CashLinkFeature.Roll(_m, Rng, pot); if (force == Force.Coins) for (int i = 0; i < 20000 && (link.TotalAward == 0 || link.CoinCount < 4); i++) link = CashLinkFeature.Roll(_m, Rng, pot); pot = link.BigMoneyPotAfter; }
            JackpotWin jackpot = _tall ? null : force == Force.Jackpot ? Jackpots.Award(_m, JackpotBank.HeadlineTier(_m).Name) : Jackpots.TryWin(_m, result.TotalBet, denom); FortuneRules.Turn wheel = null; decimal wheelCash = 0;
            if (_tall && FortuneRules.Starts(result)) { wheel = force == Force.Jackpot ? new FortuneRules.Turn { Jackpot = true } : FortuneRules.Spin(Watched.Rng(this), bet); wheelCash = wheel.Times * bet; if (wheel.Jackpot) jackpot = Jackpots.Award(_k.Bank, FortuneRules.TopTier); }
            var freeGames = _m.FreeGames != null && (FreeGamesFeature.Triggers(_m, Rng) || force == Force.Free) ? FreeGamesFeature.Play(_m, Rng) : null;
            decimal feature = ((link?.TotalAward ?? 0) + (freeGames?.TotalAward ?? 0)) * denom + wheelCash, total = result.TotalReturned + feature + (jackpot?.Amount ?? 0);

            Watched.Did(this, string.Join(";", new[] { _denom, level, _credit, total, wheel != null && !wheel.Jackpot ? 1 : 0 }.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture))));
            yield return Turn(result); _result = result; _coins = link != null && link.CoinCount > 0 ? link.Grid : null; _lit = Winning(result); if (wheel != null) _lit.Add((0, 2)); _linesOn = _lit.Count > 0; _dirty = true; if (_coins != null) Say("chip_stack", .7f);
            if (wheel != null) { _message = "The big wheel is yours!"; _flash = 9; Say("slot_win_big"); yield return 1.2f; yield return BigWheel(wheel, bet); _wheelCash = wheelCash; }
            if (freeGames != null) yield return FreeGames(freeGames, denom);
            if (jackpot != null) yield return JackpotShow(jackpot);

            _panel = null; _caption = null; _dirty = true; _spinning = false; _flash = total > bet ? 2.5f : 0; if (_m.CashLink != null) pots[_m.Id] = pot;
            // small results are told by the machine itself, big ones by the whole house
            bool loud = jackpot != null || total - bet >= bet * 8; Finish(result.TotalBet, total, jackpot != null, !loud); if (loud) Crowd.Cheer(this); Afford(); if (Seated && !Fast) Side(Celebrate(result, link, feature, total, bet, loud));
        }
        private decimal PotCredits => _m.CashLink == null ? 0 : Session.Player.CashLinkPots.TryGetValue(_m.Id, out var v) ? v : _m.CashLink.BigMoneySeedCredits;
        private string Cheer() { string[] s = { "Good luck!", "Here we go!", "Round they go!", "Come on, lucky one!" }; return s[UnityEngine.Random.Range(0, s.Length)]; }

        /// <summary>Lets the reels run and stops them one after the other, slower when something big can still come.</summary>
        private IEnumerator Turn(SpinResult res)
        {
            if (Fast) { for (int r = 0; r < _reelArray.Length; r++) _reelArray[r].Show(_k, _m.Reels[r], res.Stops[r], _m.RowCount); yield break; }
            float stop = .62f, speed = _m.RowCount == 1 ? 15 : 25; var hot = new bool[_reelArray.Length]; for (int r = 0; r < _reelArray.Length; r++) { hot[r] = Tension(res, r); stop += r == 0 ? 0 : hot[r] ? 1.15f : .27f; _reelArray[r].Start(_k, _m.Reels[r], res.Stops[r], stop, speed); }
            bool hurried = false; int landed = 0; float tick = 0; while (_reelArray.Any(q => !q.Resting))
            {
                if (_hurry && !hurried) { hurried = true; _tenseReel = -1; _dirty = true; float d = 2; foreach (var q in _reelArray) if (q.Moving) { q.Hurry(d); d += 2.2f; } }
                for (int r = 0; r < _reelArray.Length; r++) if (_reelArray[r].Step(_dt)) { landed++; Say("slot_stop", .8f, 1 + r * .03f); if (_m.Scatter != null && Enumerable.Range(0, _m.RowCount).Any(i => res.Grid[i][r].IsScatter)) Say("blip", .5f, 1.1f + r * .08f); if (_tenseReel == r) { _tenseReel = -1; _dirty = true; } }
                if (!hurried && landed < _reelArray.Length && hot[landed]) { if (_tenseReel != landed) { _tenseReel = landed; _dirty = true; _message = "Watch reel " + (landed + 1) + "!"; } if ((tick -= _dt) < 0) { tick = .09f; Say("wheel_tick", .5f, 1.3f); } } yield return null;
            }
            _tenseReel = -1;
        }
        /// <summary>Before this reel stops: two scatters already there, or two equal top symbols on a line of a three-reel machine.</summary>
        private bool Tension(SpinResult res, int reel)
        {
            if (reel < 2) return false; if (_m.Scatter != null) { int n = 0; for (int r = 0; r < reel; r++) for (int i = 0; i < _m.RowCount; i++) if (res.Grid[i][r].IsScatter) n++; return n >= 2; }
            var top = _m.Symbols.OrderByDescending(s => _m.Multiplier(s.Id, 3)).Take(2).Select(s => s.Id).ToList(); return _m.ReelCount == 3 && _m.Paylines.Any(l => top.Contains(res.Grid[l[0]][0].Id) && res.Grid[l[1]][1].Id == res.Grid[l[0]][0].Id);
        }
        private HashSet<(int, int)> Winning(SpinResult res)
        {
            var s = new HashSet<(int, int)>(); foreach (var w in res.LineWins) for (int r = 0; r < w.Count; r++) s.Add((_m.Paylines[w.LineIndex][r], r)); if (res.Scatter != null) foreach (var c in Scatters(res)) s.Add(c); return s;
        }
        private IEnumerable<(int, int)> Scatters(SpinResult res) { for (int i = 0; i < _m.RowCount; i++) for (int r = 0; r < _m.ReelCount; r++) if (res.Grid[i][r].Id == res.Scatter?.Symbol.Id) yield return (i, r); }

        /// <summary>After the money is booked: the win counts up, then the lines light up one by one until the next spin.</summary>
        private IEnumerator Celebrate(SpinResult res, CashLinkResult link, decimal feature, decimal total, decimal bet, bool loud)
        {
            int me = _show; if (total <= 0) { _message = "No win this time"; yield break; } _credit = Session.ToBet - total; _message = "You win " + SlotSkin.Cash(total) + (total < bet ? ", less than the bet" : "!"); if (!loud) Say(total >= bet * 3 ? "slot_win_big" : "slot_win_small", total < bet ? .5f : .9f);
            float len = Mathf.Clamp((float)(total / bet) * .22f, .35f, 2.6f), t = 0, beep = 0; decimal from = _credit; while (t < len && me == _show) { t += _dt; if ((beep -= _dt) < 0) { beep = .08f; Say("blip", .18f, 1.2f + t / len * .5f); } _win = Math.Round(total * (decimal)Mathf.Clamp01(t / len), 2); _credit = from + _win; yield return null; }
            if (me != _show) yield break; _win = total; _credit = from + total; yield return .7f; var steps = new List<(int line, string text)>(); for (int i = 0; i < res.LineWins.Count; i++) { var w = res.LineWins[i]; steps.Add((i, "Line " + (w.LineIndex + 1) + ": " + w.Count + " × " + w.Symbol.Name + " pays " + SlotSkin.Cash(w.Amount))); }
            if (res.Scatter != null) steps.Add((-2, res.Scatter.Count + " × " + res.Scatter.Symbol.Name + " anywhere pays " + SlotSkin.Cash(res.Scatter.Amount))); if (link != null && link.TotalAward > 0) steps.Add((-3, link.Collected ? "The chest collects all coins and the Big Money: " + SlotSkin.Cash(link.TotalAward * Denom) : "Coins side by side pay " + SlotSkin.Cash(link.TotalAward * Denom))); if (_wheelCash > 0) steps.Insert(0, (-3, "The big wheel pays " + SlotSkin.Cash(_wheelCash))); if (steps.Count == 0) yield break;
            for (int i = 0; me == _show && i < 400; i++) { var s = steps[i % steps.Count]; if (_showPays) yield break; _message = s.text; _line = s.line; _lit = s.line >= 0 ? new HashSet<(int, int)>(Enumerable.Range(0, res.LineWins[s.line].Count).Select(r => (_m.Paylines[res.LineWins[s.line].LineIndex][r], r))) : s.line == -2 ? new HashSet<(int, int)>(Scatters(res)) : new HashSet<(int, int)>(); _dirty = true; yield return 1.15f; }
        }

        // ---- features

        private IEnumerator Patience(float seconds) { if (Fast) yield break; _hurry = false; while (seconds > 0 && !_hurry) { seconds -= _dt; yield return null; } _hurry = false; }
        private void Show(string head, decimal amount, string sub) { _panel = g => Panel(g, head, amount, sub); _dirty = true; Say("slot_win_big"); }
        private void Panel(Ui g, string head, decimal amount, string sub)
        {
            g.Rect(0, 0, SlotSkin.W, SlotSkin.H, new Color(0, 0, 0, .66f)); g.Sprite(Shapes.Soft, 60, 60, 1160, 640, Pal.A(_k.Glow, .45f)); g.Round(180, 180, 920, 400, 50, new Color(.06f, .01f, .04f, .95f)); g.Outline(180, 180, 920, 400, 50, _k.Glow2); g.Outline(194, 194, 892, 372, 40, _k.Glow); SlotSkin.Logo(g, head, 640, 270, 96, _k.Title, 840); g.Center(SlotSkin.Cash(amount), 640, 400, 130, Color.white, Face.Digits, 840); g.Center(sub, 640, 510, 38, Pal.Cream, Face.Bold, 840);
        }
        private IEnumerator JackpotShow(JackpotWin j)
        {
            if (Fast) yield break; string head = j.TierName == "Progressive" ? "JACKPOT" : j.TierName.ToUpperInvariant() + " JACKPOT"; _hurry = false; _flash = 9; _message = "Jackpot!"; Say("jackpot"); float t = 0; while (t < 2.4f && !_hurry) { t += _dt; float k = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / 2.4f), 3); decimal now = Math.Round(j.Amount * (decimal)k, 2); _panel = g => Panel(g, head, now, _m.Name); _dirty = true; yield return null; }
            _panel = g => Panel(g, head, j.Amount, _m.Name); _dirty = true; yield return 1f; _panel = null; _dirty = true;
        }

        /// <summary>The big wheel: the player starts it with the button (or it starts by itself), it turns long and slows down, and stands on the piece the rules chose.</summary>
        private IEnumerator BigWheel(FortuneRules.Turn w, decimal bet)
        {
            if (Fast) yield break; _wheelView = true; _caption = "The big wheel!"; yield return 1.1f; yield return Ready("Spin the wheel!"); yield return WheelTo(w.First, 6, 10.5f);
            if (w.Second >= 0) { _caption = "Spin again for double!"; _flash = 2; Say("slot_win_small"); yield return 1.2f; yield return Ready("Double! Spin the wheel again"); yield return WheelTo(w.Second, 5, 9f); }
            _flash = 3; if (w.Jackpot) { _caption = "THE JACKPOT!"; Say("jackpot"); } else { _caption = w.Second >= 0 ? FortuneRules.AgainFactor + " × " + Session.Money(FortuneRules.Wheel[w.Second].Times * bet) + " = " + Session.Money(w.Times * bet) : "The wheel pays " + Session.Money(w.Times * bet); Say("slot_win_big"); }
            yield return Patience(2.4f); _caption = null; _wheelView = false; yield return .7f;
        }
        private IEnumerator Ready(string text) { _caption = text; _hurry = false; _ready = true; float t = 0; while (!_hurry && t < 20) { t += _dt; yield return null; } _ready = false; _hurry = false; _caption = null; Say("button"); }

        private const float PieceSize = 360f / 24;
        /// <summary>Where the wheel must stand so that a piece is under the pointer, some full turns further on.</summary>
        private static float AngleFor(int piece, float from, int turns) => (Mathf.Ceil(from / 360) + turns) * 360 - (piece + .5f + UnityEngine.Random.Range(-.36f, .36f)) * PieceSize;
        /// <summary>The way of a heavy wheel: a push of half a second, then friction takes the speed away more and more slowly. 0..1 of the time to 0..1 of the way.</summary>
        private static float Roll(float k) { const float a = .05f, p = 2.4f; float v = 1 / (a / 2 + (1 - a) / p); return k < a ? v * k * k / (2 * a) : v * a / 2 + v * (1 - a) / p * (1 - Mathf.Pow((1 - k) / (1 - a), p)); }
        private void SetWheel(float angle, float volume)
        {
            if (Mathf.Floor(angle / PieceSize) != Mathf.Floor(_wheelAngle / PieceSize) && volume > 0 && _clock - _lastTick > .045f) { _lastTick = _clock; Say("wheel_tick", volume); } _wheelAngle = angle; if (_wheel != null) _wheel.localRotation = Quaternion.Euler(0, 0, -angle);
            if (_flap != null) _flap.localRotation = Quaternion.Euler(0, 0, 24 * Mathf.Clamp01((Mathf.Repeat(angle, PieceSize) / PieceSize - .72f) / .28f)); // each peg bends the pointer and lets it go
        }
        /// <summary>The piece under the pointer, read back from how the wheel really stands.</summary>
        private int PieceAtTop() { var p = _wheel.InverseTransformDirection(Root.up); return Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg, 360) / PieceSize) % 24; }
        private IEnumerator WheelTo(int piece, int turns, float seconds)
        {
            float from = _wheelAngle, to = AngleFor(piece, from, turns), t = 0; _hurry = false; while (t < seconds) { t += _dt * (_hurry ? 4 : 1); SetWheel(Mathf.Lerp(from, to, Roll(Mathf.Clamp01(t / seconds))), .85f); yield return null; }
            SetWheel(to % 360, 0); _hurry = false; if (_wheel != null && PieceAtTop() != piece) GameRoot.Failed(this, new Exception("the wheel stands on piece " + PieceAtTop() + " but the rules chose " + piece)); yield return .5f;
        }
        private void CheckWheel() { int good = 0; for (int i = 0; i < 24; i++) { SetWheel(AngleFor(i, i * 77, 3) % 360, 0); if (PieceAtTop() == i) good++; } SetWheel(0, 0); if (good == 24) Debug.Log("SOAK " + Plot.id + " wheel check: 24 of 24 pieces stop under the pointer"); else GameRoot.Failed(this, new Exception("wheel check: only " + good + " of 24 pieces right")); }

        private static Rect Card(int i) => new Rect(150 + i * 340, 250, 300, 330);
        private IEnumerator FreeGames(FreeGamesResult f, decimal denom)
        {
            if (Fast) yield break; _free = f; _flash = 9; _linesOn = false; _lit.Clear(); _coins = null; _picked = -1; _picking = true; _cards = null; Say("slot_win_big"); _message = "Free games! Pick a card"; _panel = g => Cards(g, denom); _dirty = true; float t = 0; while (_picking && t < 8) { t += _dt; yield return null; }
            // every start value is equally likely, so the picked card may show the drawn one and the others the rest
            if (_picked < 0) _picked = f.StartingValueIndex % 3; _picking = false; var rest = _m.FreeGames.StartingValueOptions.Where((v, i) => i != f.StartingValueIndex).ToList(); _cards = new decimal[3]; for (int i = 0, k = 0; i < 3; i++) _cards[i] = i == _picked ? f.StartingValue : rest[k++]; Say("card_flip"); _message = "Big Money starts at " + SlotSkin.Cash(f.StartingValue * denom); _dirty = true; yield return Patience(1.6f);
            for (int i = 0; i < f.Spins.Count; i++) { int n = i; _panel = g => FreeSpin(g, n, denom); _dirty = true; _message = f.Spins[i].Added > 0 ? "Coins add " + SlotSkin.Cash(f.Spins[i].Added * denom) : "No coins this time"; Say(f.Spins[i].Added > 0 ? "chip_stack" : "slot_stop", .8f); if (!_hurry) yield return .62f; }
            _hurry = false; Show("FREE GAMES", f.TotalAward * denom, "Big Money after " + f.SpinCount + " games"); yield return Patience(1.8f); _panel = null; _dirty = true;
        }
        private void Cards(Ui g, decimal denom)
        {
            g.Rect(0, 0, SlotSkin.W, SlotSkin.H, new Color(.02f, 0, .05f, .82f)); g.Rect(0, 0, SlotSkin.W, 236, new Color(.06f, .01f, .1f, 1)); SlotSkin.Logo(g, "FREE GAMES", 640, 120, 110, _k.Title); g.Center(_cards == null ? "Pick a card for the Big Money" : "Big Money", 640, 205, 40, Pal.Cream); for (int i = 0; i < 3; i++) { var r = Card(i); bool mine = _cards != null && i == _picked; g.Round(r.x, r.y, r.width, r.height, 30, _cards == null || mine ? _k.Body : new Color(.15f, .1f, .17f)); g.Outline(r.x, r.y, r.width, r.height, 30, mine ? Color.white : _k.Glow); if (_cards == null) { _k.Symbol(g, 1, r.center.x, r.center.y, 240); g.Center((i + 1).ToString(), r.x + 34, r.y + 36, 36, _k.Glow2); } else g.Center(SlotSkin.Cash(_cards[i] * denom), r.center.x, r.center.y, 70, mine ? Color.white : Pal.Dim, Face.Digits, 260); }
        }
        private void FreeSpin(Ui g, int n, decimal denom)
        {
            var s = _free.Spins[n]; g.Rect(0, 0, SlotSkin.W, SlotSkin.H, new Color(.02f, 0, .05f, .7f)); g.Rect(0, 0, SlotSkin.W, 104, new Color(.06f, .01f, .1f, 1)); SlotSkin.Logo(g, "GAME " + (n + 1) + " OF " + _free.SpinCount, 330, 52, 60, _k.Title, 560); g.Round(640, 8, 610, 90, 20, Pal.Hex("#0C5A2C")); g.Outline(640, 8, 610, 90, 20, Pal.Hex("#9CFFB0")); g.Center("BIG MONEY", 760, 53, 36, Pal.Hex("#C8FFD0")); g.Center(SlotSkin.Cash(s.PotAfter * denom), 1050, 53, 66, Color.white, Face.Digits, 370);
            for (int i = 0; i < _m.RowCount; i++) for (int r = 0; r < _m.ReelCount; r++) { var c = _k.CellAt(i, r); if (s.Coins[i][r] is decimal v) CoinArt(g, c.center, CoinKind.BigMoney, v * denom); }
        }

        // ---- the sheet above the reels

        private void CoinArt(Ui g, Vector2 c, CoinKind kind, decimal cash)
        {
            if (kind == CoinKind.Collect) { g.Sprite(Shapes.Soft, c.x - 120, c.y - 120, 240, 240, new Color(1, .85f, .2f, .8f)); g.Round(c.x - 72, c.y - 52, 144, 110, 16, Pal.Hex("#3E1E08")); g.Round(c.x - 66, c.y - 46, 132, 44, 14, Pal.Hex("#A8581C")); g.Rect(c.x - 66, c.y + 2, 132, 48, Pal.Hex("#8A4414")); g.Rect(c.x - 66, c.y - 6, 132, 10, Pal.Gold); g.Round(c.x - 16, c.y - 14, 32, 34, 6, Pal.Hex("#FFD24A")); foreach (float x in new[] { -58f, 46f }) g.Rect(c.x + x, c.y - 46, 12, 96, Pal.Gold); g.Center("COLLECT", c.x, c.y + 66, 32, Color.white, Face.Bold, 190); return; }
            bool big = kind == CoinKind.BigMoney; g.Circle(c.x + 4, c.y + 7, 80, new Color(0, 0, 0, .5f)); g.Circle(c.x, c.y, 80, big ? Pal.Hex("#0E7A34") : Pal.Hex("#A86A10")); g.Circle(c.x, c.y, 74, big ? Pal.Hex("#5AF07A") : Pal.Hex("#FFE27A")); g.Circle(c.x, c.y, 62, big ? Pal.Hex("#128A3E") : Pal.Hex("#E8A81E")); g.Sprite(Shapes.Soft, c.x - 60, c.y - 66, 100, 76, new Color(1, 1, 1, .5f)); if (big) g.Center("BIG", c.x, c.y - 32, 26, Pal.Hex("#D8FFE0")); g.Center(SlotSkin.Cash(cash), c.x, c.y + (big ? 6 : 2), 44, big ? Color.white : Pal.Hex("#4A2404"), Face.Digits, 116);
        }
        private void Overlay(Ui g)
        {
            if (_panel != null) { _panel(g); return; } var w = _k.Window;
            if (_tenseReel >= 0) { var c = _k.CellAt(0, _tenseReel); for (int i = 3; i > 0; i--) g.Outline(c.x - i * 7, w.y - i * 7, c.width + i * 14, w.height + i * 14, 16, Pal.A(_k.Glow2, 1.1f - i * .28f)); g.Rect(c.x, w.y, c.width, w.height, Pal.A(_k.Glow2, .13f)); return; }
            bool cells = _linesOn && _result != null; if (cells) for (int i = 0; i < _m.RowCount; i++) for (int r = 0; r < _m.ReelCount; r++) if (!_lit.Contains((i, r)) && _line != -3) { var c = _k.CellAt(i, r); g.Rect(c.x, c.y, c.width, c.height, new Color(.02f, 0, .03f, .46f)); }
            if (cells && _line >= -1) for (int n = 0; n < _result.LineWins.Count; n++) { if (_line >= 0 && n != _line) continue; var win = _result.LineWins[n]; var l = _m.Paylines[win.LineIndex]; var col = SlotSkin.LineColor(win.LineIndex); void Pass(float thick, Color k) { var a = new Vector2(w.x - 8, _k.CellAt(l[0], 0).center.y); for (int r = 0; r <= l.Length; r++) { var b = r < l.Length ? _k.CellAt(l[r], r).center : new Vector2(w.xMax + 8, a.y); g.Line(a.x, a.y, b.x, b.y, thick, k); if (r < l.Length) g.Circle(b.x, b.y, thick / 2, k); a = b; } } Pass(18, Pal.A(col, .28f)); Pass(8, col); Pass(3, Color.white); }
            if (cells) foreach (var (i, r) in _lit) { var c = _k.CellAt(i, r); var col = _line >= 0 ? SlotSkin.LineColor(_result.LineWins[_line].LineIndex) : _k.Glow2; g.Outline(c.x - 3, c.y - 1, c.width + 6, c.height + 2, 18, Pal.A(col, .5f)); g.Outline(c.x + 3, c.y + 4, c.width - 6, c.height - 8, 14, col); }
            if (_line >= 0 && cells) { var win = _result.LineWins[_line]; var c = _k.CellAt(_m.Paylines[win.LineIndex][win.Count - 1], win.Count - 1); string s = SlotSkin.Cash(win.Amount); float tw = Ui.Width(s, 40, Face.Digits) + 36; g.Round(c.center.x - tw / 2, c.yMax - 56, tw, 50, 14, new Color(0, 0, 0, .88f)); g.Center(s, c.center.x, c.yMax - 31, 40, Color.white, Face.Digits); }
            if (_coins != null) for (int i = 0; i < _m.RowCount; i++) for (int r = 0; r < _m.ReelCount; r++) if (_coins[i][r] != null) CoinArt(g, _k.CellAt(i, r).center, _coins[i][r].Kind, _coins[i][r].Credits * Denom);
        }
        private float Size(int row, int reel) => _linesOn && _panel == null && _lit.Contains((row, reel)) ? 1.04f + .07f * Mathf.Sin(_clock * 7) : 1;

        // ---- every frame

        // a guest plays here: real spins of the machine for the eye, no money of the player is touched. The reels are only shown on the few machines nearest to the eye.
        private static readonly Casino.Core.IRng GuestRng = new Casino.Core.SeededRng(11); private SlotScreen _guestScreen; private float _guestNext = 1, _guestCredit; private SpinResult _guestSpin; private float _guestWin, _guestFrom, _guestTo, _guestAt, _guestTime, _wheelRest; private FortuneRules.Turn _guestTurn; private bool _guestAgain; private decimal _wheelCash;
        // ---- a friend plays, see Net\Watched.cs: the machine shows the spin of the friend the way it shows those of guests
        private SpinResult _farSpin; private FortuneRules.Turn _farTurn; private decimal _farNet, _farBet; private float _farWin, _farCredit; private int _farDenom, _farLevel;
        public System.Collections.IEnumerator Again(string step)
        {
            var p = step.Split(';').Select(x => decimal.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); for (int n = 0; n < 900 && (_guestSpin != null || _guestTurn != null); n++) yield return null; _guestSpin = null; _guestTurn = null;
            _farDenom = Mathf.Clamp((int)p[0], 0, _m.Denominations.Count - 1); _farLevel = (int)p[1]; _farCredit = (float)p[2]; decimal denom = _m.Denominations[_farDenom]; var spin = SlotEngine.Spin(_m, Watched.Rng(this), denom, _farLevel); _farBet = spin.TotalBet; _farNet = p[3] - _farBet;
            _farTurn = p[4] == 1 ? FortuneRules.Spin(Watched.Rng(this), _farBet) : null; _farWin = (float)(p[3] - (_farTurn == null ? 0 : _farTurn.Times * _farBet)); _farSpin = spin;
        }
        public void AgainEnd() { _farSpin = _guestSpin = null; _farTurn = _guestTurn = null; _guestCredit = _guestWin = 0; GuestGone(); }
        /// <summary>Called by the crowd every frame while a guest sits here.</summary>
        public void GuestTick(Person guest, float dt)
        {
            if (Seated || Fast) { GuestGone(); return; } var to = Root.position - Stage.Cam.transform.position; to.y = 0; float d = to.magnitude; bool seen = Vector3.Dot(to, Stage.Cam.transform.forward) > d * .4f, faces = Vector3.Dot(Root.forward, to) > 0; if (d > (_guestScreen != null ? 7.5f : 6.5f) || !seen || !faces) GuestGone(); else if (_guestScreen == null && _guestSpin == null) { _guestScreen = SlotScreen.Lend(this, _k); if (_guestScreen != null) { _guestScreen.Reels(_reelArray, (a, b) => 1); GuestPaint(); } }
            if (_guestCredit <= 0 && !Far) _guestCredit = GuestRng.Next(20, 400) * (float)_m.TotalBet(_m.Denominations[0], 1);
            if (_guestTurn != null) { GuestWheel(guest, dt, d); return; }
            if (_guestSpin != null)
            {
                bool run = false; if (_guestScreen != null) { foreach (var r in _reelArray) { if (r.Step(dt) && d < 5) Say("slot_stop", .25f); run |= !r.Resting; } _guestScreen.Reels(_reelArray, (a, b) => 1); } if (run) return; float back = Far ? _farWin : (float)_guestSpin.TotalReturned, bet = (float)_guestSpin.TotalBet; bool turn = Far ? _farTurn != null : _tall && FortuneRules.Starts(_guestSpin); if (Far && !turn) Watched.Result(this, _farNet); _guestSpin = null; _guestWin = back; _guestCredit += back; _guestNext = UnityEngine.Random.Range(1.2f, 4.5f); if (turn) { GuestTurn(guest, bet); GuestPaint(); return; } if (back > bet * 5) { _flash = 2; guest.Feel(UnityEngine.Random.value < .5f ? Mood.Cheer : Mood.Clap, 1.6f); if (d < 12) Say("slot_win_small", .4f); } else if (back <= 0 && UnityEngine.Random.value < .06f) guest.Feel(Mood.Slump, 2.5f); GuestPaint(); return;
            }
            if (Far) { if (_farSpin == null) return; _guestSpin = _farSpin; _farSpin = null; _guestCredit = _farCredit; } else { if ((_guestNext -= dt) > 0) return; _guestSpin = SlotEngine.Spin(_m, GuestRng, _m.Denominations[0], 1); _guestCredit = Mathf.Max(0, _guestCredit - (float)_guestSpin.TotalBet); } _guestWin = 0; if (_lever != null && UnityEngine.Random.value < .15f) { guest.Gesture(4); _leverT = -.25f; } else guest.Gesture(2); if (_guestScreen == null) return;
            GuestPaint(); float stop = .55f, speed = _m.RowCount == 1 ? 15 : 25; for (int r = 0; r < _reelArray.Length; r++) { _reelArray[r].Start(_k, _m.Reels[r], _guestSpin.Stops[r], stop, speed); stop += .27f; }
        }
        /// <summary>A guest won a turn of the big wheel: the whole hall can see it.</summary>
        private void GuestTurn(Person guest, float bet) { if (Far) { _guestTurn = _farTurn; _farTurn = null; } else do _guestTurn = FortuneRules.Spin(GuestRng, (decimal)bet); while (_guestTurn.Jackpot); _guestAgain = false; guest.Gesture(2); guest.Feel(Mood.Cheer, 1.6f); GuestPush(_guestTurn.First, 9.5f); }
        private void GuestPush(int piece, float seconds) { _guestFrom = _wheelAngle; _guestTo = AngleFor(piece, _wheelAngle, 5); _guestAt = -1; _guestTime = seconds; _flash = seconds + 2; }
        private void GuestWheel(Person guest, float dt, float d)
        {
            _guestAt += dt; if (_guestAt < 0) return; SetWheel(Mathf.Lerp(_guestFrom, _guestTo, Roll(Mathf.Clamp01(_guestAt / _guestTime))), d < 12 ? .35f : 0); if (_guestAt < _guestTime + .6f) return; _wheelAngle %= 360;
            if (_guestTurn.Second >= 0 && !_guestAgain) { _guestAgain = true; GuestPush(_guestTurn.Second, 8); return; } if (GameRoot.Testing && _wheel != null) { if (PieceAtTop() != _guestTurn.Last) GameRoot.Failed(this, new Exception("guest wheel stands on the wrong piece")); else Debug.Log("SOAK guest wheel at " + Plot.id + " stopped right"); } float won = _guestTurn.Times * (Far ? (float)_farBet : (float)_m.TotalBet(_m.Denominations[0], 1)); _guestTurn = null; if (Far) Watched.Result(this, _farNet); _guestWin += won; _guestCredit += won; _guestNext = 4; _wheelRest = 5; guest.Feel(UnityEngine.Random.value < .5f ? Mood.Cheer : Mood.Clap, 2.4f); if (d < 14) Say("slot_win_big", .4f); GuestPaint();
        }
        /// <summary>Draws everything once that a machine otherwise draws when somebody first comes near: that took up to a quarter of a second in the middle of a walk.</summary>
        public static void Warm(IEnumerable<Station> all)
        {
            var seen = new HashSet<SlotSkin>(); var rng = new Casino.Core.SeededRng(5); var busy = new List<Slot>();
            foreach (var s in all.OfType<Slot>())
            {
                if (seen.Add(s._k)) for (int i = 0; i < 3; i++) s._k.Rest(true); if (busy.Count >= 4) continue; s._guestScreen = SlotScreen.Lend(s, s._k); if (s._guestScreen == null) continue; busy.Add(s);
                var spin = SlotEngine.Spin(s._m, rng, s._m.Denominations[0], 1); for (int r = 0; r < s._reelArray.Length; r++) { s._reelArray[r].Start(s._k, s._m.Reels[r], spin.Stops[r], .3f, 20); s._reelArray[r].Step(.02f); } s._guestScreen.Reels(s._reelArray, (a, b) => 1);
                s._guestCredit = 12.34f; s._guestWin = 567.89f; s.GuestPaint(); s._guestWin = 0; s.GuestPaint(); s._guestCredit = 0;
            }
            foreach (var s in busy) s.GuestGone(); Pad.Keep(900, 300); Pad.Keep(SlotSkin.W, SlotSkin.H);
        }
        public void GuestGone() { if (_guestScreen == null) return; _guestScreen.Free(this); _guestScreen = null; foreach (var r in _reelArray) if (!r.Resting) { for (int i = 0; i < _reelArray.Length; i++) _reelArray[i].Show(_k, _m.Reels[i], 0, _m.RowCount); break; } }
        private void GuestPaint() { if (_guestScreen == null) return; string credit = SlotSkin.Cash((decimal)Math.Round(_guestCredit, 2)), win = _guestWin > 0 ? SlotSkin.Cash((decimal)Math.Round(_guestWin, 2)) : ""; string text = _guestWin > 0 ? "You win " + win + "!" : "Good luck!"; _guestScreen.Back(credit + win + text, g => _k.Screen(g, _m.Denominations[Far ? _farDenom : 0], Far ? Math.Max(1, _farLevel) : 1, credit, win, text, _m.CashLink?.BigMoneySeedCredits ?? 0, false)); }

        /// <summary>Nothing is drawn for machines behind the player; the sign changes less often far away.</summary>
        private bool InView() { var to = Root.position - Stage.Cam.transform.position; return to.sqrMagnitude < 4 || Vector3.Dot(to, Stage.Cam.transform.forward) > 0; }

        public override void Tick(float dt, bool active)
        {
            _dt = dt; _clock += dt; _leverT += dt; if (_flash > 0) _flash -= dt; _lift = Mathf.MoveTowards(_lift, _wheelView ? 1 : 0, dt * 1.2f); if (Fast || !active || !Seated && !InView()) return;
            if (_lever != null && _leverT < 1.2f) { float k = _leverT < .22f ? _leverT / .22f : Mathf.Max(0, 1 - (_leverT - .22f) / .5f); _lever.localRotation = Quaternion.Euler(-62 * k * k * (3 - 2 * k), 0, 0); }
            if (_wheel != null && !Seated && _guestTurn == null && (_wheelRest -= dt) <= 0) SetWheel(_wheelAngle + dt * 6, 0); // nobody plays: it drifts, to be noticed
            float beat = _flash > 0 ? Mathf.Repeat(_clock * 7, 1) < .5f ? 1 : 0 : 0, light = _flash > 0 ? 2.6f : _spinning ? 2.1f : 1.25f + .45f * Mathf.Sin(_clock * 1.6f); _strip.SetColor("_Emission", Color.Lerp(_k.Glow, _k.Glow2, beat).linear * light);
            float d = (Stage.Cam.transform.position - Root.position).magnitude; _k.TickTop(Seated || d < 5.5f); if (!Seated) { if (!Mine) _k.Rest(); return; } if (!Mine) return;

            string deck = Denom + "|" + _level + "|" + (_ready ? "turn" : Busy.ToString()) + "|" + _hot; if (deck != _deckShown) { _deckShown = deck; _k.PaintDeck(Denom, _level, !Busy || _ready, _hot, _ready ? "TURN" : null); }
            var screen = SlotScreen.One; if (_reelArray.Any(r => !r.Resting) || _linesOn) screen.Reels(_reelArray, Size); else if (_dirty) screen.Reels(_reelArray, Size);
            if (!_spinning && _win == 0) _credit = Session.ToBet; if ((_screenNext -= dt) <= 0) { string credit = SlotSkin.Cash(_credit), win = _win > 0 ? SlotSkin.Cash(_win) : ""; decimal pot = PotCredits; bool lit = _flash > 0 && beat > .5f; screen.Back(credit + win + _message + pot + deck.Substring(0, deck.LastIndexOf('|')) + lit, g => _k.Screen(g, Denom, _level, credit, win, _message, pot, lit)); _screenNext = .09f; }
            if ((_overNext -= dt) <= 0 && _dirty) { _dirty = false; _overNext = .07f; screen.Over(_panel != null || _tenseReel >= 0 || _linesOn || _coins != null ? Overlay : (Action<Ui>)null); }
            screen.OverLight(_panel != null || _coins != null ? 1 : .87f + .13f * Mathf.Sin(_clock * 9));
        }

        // ---- tests

        /// <summary>0 waiting, 1 reels run, 2 a win, 3 bonus wheel, 4 coins, 5 free games, 6 jackpot, 7 pay table.</summary>
        public override void Demo(int step)
        {
            if (Busy) return; if (step == 0) return; if (step == 7) { Pays(true); return; } _level = Math.Min(3, _m.MaxBetLevel); Afford(); _force = step == 2 ? Force.Win : step == 3 && _tall ? Force.Wheel : step == 4 && _m.CashLink != null ? Force.Coins : step == 5 && _m.FreeGames != null ? Force.Free : step == 6 ? Force.Jackpot : Force.None; Spin();
        }
        public override void AutoPlay() { _denom = Rng.Next(0, _m.Denominations.Count); _level = Rng.Next(1, _m.MaxBetLevel + 1); Spin(); }
    }
}
