using System.Collections;
using System.Collections.Generic;
using Casino.Core.Baccarat;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>Punto Banco. Also the pattern for the other tables: felt, bets, a routine for the round, Finish once.</summary>
    [Game("baccarat", "Baccarat")]
    public sealed partial class Baccarat : Station
    {
        private Felt _felt; private Bets _bets; private BaccaratGame _game; private readonly List<CardObj> _cards = new List<CardObj>(); private BaccaratCoup _coup; private int _shownP = -1, _shownB = -1; private bool _result; private readonly List<BaccaratOutcome> _road = new List<BaccaratOutcome>(); private Vector3 _shoe; private const float CardScale = 1.5f;

        public override string Info => "Banker 0.95 to 1, Player 1 to 1, Tie 8 to 1";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { From((new Vector3(0, 1.5f, -1.3f), new Vector3(0, .8f, .06f)), .8f), (new Vector3(0, 1.95f, -.5f), new Vector3(0, .8f, .08f)) };

        public override float Fov => PlayerSeat == Home || Home < 0 ? 52 : 44; // the cards lie further away from the ends
        public override void Build()
        {
            var table = Kit.Model("table_baccarat", Root); Seats(table, "armchair", Pal.Hex("#5A1522")); SeatHeight = .48f; PlayerSeat = 3; _game = new BaccaratGame(Rng);
            _felt = new Felt(this, 2.8f, 1.4f, .8f, 0, 0, 800); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); _bets = new Bets(this, _felt);
            _bets.Add("player", 610, 700, 1020, 120, "Player pays 1 to 1", false, BaccaratBet.Player); _bets.Add("banker", 610, 570, 1020, 120, "Banker pays 0.95 to 1", false, BaccaratBet.Banker); _bets.Add("tie", 610, 460, 1020, 100, "Tie pays 8 to 1", false, BaccaratBet.Tie); foreach (var s in _bets.Spots) s.ChipsAt = new Vector2(1500, s.Px.center.y);
            AddDealer(Marker(table, "dealer", new Vector3(0, 0, 1))); _shoe = _felt.At(1880, 210, .05f); Paint();
        }

        private void Paint() => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#0D5638")), g =>
        {
            g.Sprite(Shapes.Soft, 120, -100, g.W - 240, g.H + 200, Floors.Cloth(Plot, new Color(.1f, .5f, .33f, .55f))); g.Arc("LUCKY BREAK BACCARAT", g.W / 2, 2480, 2110, 0, 46, Pal.Gold, Face.Serif);
            void Line(float y, float h, string name, string pays, Color c, bool won) { if (won) g.Round(610, y, 1020, h, 26, new Color(1, .82f, .35f, .4f)); g.Outline(610, y, 1020, h, 26, Pal.Gold); g.Text(name, 660, y + h / 2 - 33, 62, c, 0, Face.Serif); g.Text(pays, 1190, y + h / 2 - 18, 30, Pal.A(Pal.Cream, .8f), .5f, Face.Bold); }
            Line(460, 100, "TIE", "8 TO 1", Pal.Hex("#8BE0A8"), _result && _coup.Outcome == BaccaratOutcome.Tie); Line(570, 120, "BANKER", "0.95 TO 1", Pal.Hex("#F07A6E"), _result && _coup.Outcome == BaccaratOutcome.BankerWin); Line(700, 120, "PLAYER", "1 TO 1", Pal.Hex("#7FB4F5"), _result && _coup.Outcome == BaccaratOutcome.PlayerWin);
            foreach (float x in new[] { 640f, 1180f }) { bool p = x < 900; g.Outline(x, 170, 420, 175, 20, Pal.A(Pal.Gold, .6f)); g.Center(p ? "PLAYER" : "BANKER", x + 210, 150, 34, p ? Pal.Hex("#7FB4F5") : Pal.Hex("#F07A6E"), Face.Serif); }
        });

        protected override decimal AtRisk => _bets.Total; protected override decimal Laid => _bets.Total;
        /// <summary>The own chips lie on the side of the own chair.</summary>
        protected override void OnSit() { if (PlayerSeat >= Chairs.Count) return; float x = Mathf.Clamp((Chairs[PlayerSeat].localPosition.x / 2.8f + .5f) * _felt.W, 1000, 1580); if (PlayerSeat == Home) x = 1500; else if (Chairs[PlayerSeat].localPosition.x < -.2f) x = 1000; foreach (var s in _bets.Spots) s.ChipsAt = new Vector2(x, s.Px.center.y); }
        protected override void OnLeave() { _bets.Clear(); Tidy(); }
        private void Tidy() { foreach (var c in _cards) Object.Destroy(c.Go); _cards.Clear(); _coup = null; _shownP = _shownB = -1; if (_result) { _result = false; Paint(); } }

        public override void Play(Ui ui, float dt)
        {
            Chips.Draw(ui); if (!Busy) { if (_result) { if (Net == null && ui.Actions(("New round", true, Lbc.Act.Deal)) == 0) NewRound(); } else { _bets.Update(ui); _bets.Bar(ui); if (Net != null) Net.Bar(ui, _bets.Total > 0); else if (ui.Actions(("Deal", _bets.Total > 0, Lbc.Act.Deal)) == 0) Deal(); } }
            if (_shownP >= 0) Total(ui, "Player", _shownP, ui.W / 2 - 330, Pal.Hex("#7FB4F5")); if (_shownB >= 0) Total(ui, "Banker", _shownB, ui.W / 2 + 130, Pal.Hex("#F07A6E"));
            if (_road.Count > 0) { float x = ui.W - 230, y = 100; ui.Panel(x, y, 204, 178); ui.Text("Last hands", x + 18, y + 10, 21, Pal.Dim); for (int i = 0; i < _road.Count; i++) { var o = _road[i]; ui.Circle(x + 30 + i % 6 * 29, y + 58 + i / 6 * 29, 12, o == BaccaratOutcome.PlayerWin ? Pal.Blue : o == BaccaratOutcome.BankerWin ? Pal.Red : Pal.Green); } }
            if (!Busy && !_result && _bets.Total == 0) ui.Center("Pick a chip and click Player, Banker or Tie", ui.W / 2, ui.H - 130, 26, Pal.Cream, Face.Bold);
        }
        private static void Total(Ui ui, string who, int v, float x, Color c) { ui.Panel(x, 96, 200, 62); ui.Text(who, x + 20, 110, 28, c, 0, Face.Bold); ui.Text(v.ToString(), x + 180, 104, 42, Pal.Cream, 1, Face.Digits); }

        private void NewRound() { Tidy(); _bets.Sweep(); }
        private void Deal() { _bets.Remember(); Run(Round()); }

        private IEnumerator Round()
        {
            decimal staked = _bets.Total, returned = 0; _coup = Net != null ? NetCoup(Net.Round) : _game.PlayCoup(); foreach (var s in _bets.Spots) returned += BaccaratMath.Returned((BaccaratBet)s.Tag, _coup.Outcome, s.Amount); if (Net == null && _game.JustReshuffled) { Say("card_shuffle"); yield return .9f; }
            int np = 0, nb = 0; yield return Throw(true, np++); yield return Throw(false, nb++); yield return Throw(true, np++); yield return Throw(false, nb++); yield return .3f; _shownP = Points(true, 2); _shownB = Points(false, 2); yield return .5f;
            if (_coup.PlayerCards.Count > 2) { yield return Throw(true, np); _shownP = _coup.PlayerTotal; yield return .5f; } if (_coup.BankerCards.Count > 2) { yield return Throw(false, nb); _shownB = _coup.BankerTotal; yield return .5f; }
            _result = true; Paint(); _road.Add(_coup.Outcome); if (_road.Count > 24) _road.RemoveAt(0); Dealer?.Gesture(1); foreach (var s in _bets.Spots) { decimal r = BaccaratMath.Returned((BaccaratBet)s.Tag, _coup.Outcome, s.Amount); if (r != s.Amount) _bets.Put(s, System.Math.Floor(r)); } Finish(staked, returned); yield return .6f;
        }
        private int Points(bool player, int n) { var l = new List<Casino.Core.Poker.Card>(player ? _coup.PlayerCards : _coup.BankerCards); return BaccaratMath.HandTotal(l.GetRange(0, n)); }
        private IEnumerator Throw(bool player, int i)
        {
            var card = (player ? _coup.PlayerCards : _coup.BankerCards)[i]; var c = new CardObj(Root, card, CardScale); _cards.Add(c); c.T.localPosition = _shoe; c.T.localRotation = CardObj.Rot(20, false); float x = (player ? 705 : 1245) + i * 105, turn = i == 2 ? 90 : 0; if (i == 2) x += 22; Dealer?.Gesture(); Say("card_deal"); Move(c.T, _felt.At(x, 258, .002f), CardObj.Rot(turn, true), .42f, .09f); yield return .48f;
        }

        public override void Demo(int step)
        {
            Tidy(); _bets.Sweep(); _bets.Put("banker", 25); _bets.Put("player", 10); _bets.Put("tie", 5); if (step == 0) return; Deal();
        }
        public override void AutoPlay() { if (_result) { NewRound(); return; } _bets.Put(_bets.Spots[Rng.Next(0, 3)], Rng.Next(1, 20)); Deal(); }
    }
}
