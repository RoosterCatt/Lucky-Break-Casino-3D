using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Casino.Core;
using Casino.Core.Poker;
using Casino.Extra;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>One card each, the higher one wins. On a tie: war, or half the bet back. The rules are in Casino.Extra.</summary>
    [Game("war", "War")]
    public sealed class War : Station, IWatched
    {
        private const float DealerZ = .24f, HandZ = -.06f, BetZ = -.25f, Second = .15f, TieX = -.16f, TieZ = -.09f /* beside the card: nearer to the rail stands the glass of a neighbour */, BurnX = -.2f; private float Side_ => _turn > 5 ? -1 : 1; /* the war lies on the side away from the glass of the neighbour */
        private WarGame _game = new WarGame(); private Felt _felt; private Bets _bets; private Spot _bet, _tie, _raise; private readonly List<CardObj> _mine = new List<CardObj>(), _dealer = new List<CardObj>(), _burned = new List<CardObj>();
        private bool _open, _over, _hurry; private int _gen; private IRng _rig; private float _turn, _wordT; private string _word;

        /// <summary>For the test with a friend: every round is a tie.</summary>
        internal static bool TestTie;

        public override string Info => "One card each, the higher one wins. On a tie you may go to war";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { From((new Vector3(0, 1.5f, -.9f), new Vector3(0, .8f, -.05f)), .5f), (new Vector3(0, 1.95f, -.46f), new Vector3(0, .8f, -.05f)) };
        public override bool CanLeave => !_open && !Busy;
        protected override decimal AtRisk => _game.TotalWagered; protected override decimal Laid => _bets.Total;

        public override void Build()
        {
            var table = Kit.Model("table_blackjack", Root); HalfMoon.Chairs(Seats(table, "stool", Pal.Hex("#2A2D33"))); PlayerSeat = 2; SeatHeight = .62f;
            _felt = new Felt(this, 2.1f, 1.2f, HalfMoon.Y, 0, 0, 1000); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); Paint(); _bets = new Bets(this, _felt);
            Spot Add(string id, float x, float z, string tip) => _bets.Add(id, HalfMoon.Px(x) - 56, HalfMoon.Py(z) - 56, 112, 112, tip, true);
            _bet = Add("bet", 0, BetZ, "Your bet. The higher card wins 1 to 1"); _tie = Add("tie", TieX, TieZ, "Pays " + WarGame.TiePays + " to 1 when the first two cards are equal"); _raise = Add("raise", Second, BetZ, null); _raise.Hidden = true; _raise.Max = 0;
            AddDealer(Marker(table, "dealer", new Vector3(0, 0, .9f)));
        }
        private Vector3 Mine(float x, float z) => HalfMoon.Mine(new Vector3(x, HalfMoon.Y + .0015f, z), _turn); private static Vector3 House(float x) => new Vector3(x, HalfMoon.Y + .0015f, DealerZ);
        private (Spot spot, float x, float z)[] Circles => new[] { (_bet, 0f, BetZ), (_tie, TieX * Side_, TieZ), (_raise, Second * Side_, BetZ) };

        private void Paint() => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#1C2B45")), g =>
        {
            Color gold = Pal.Gold, cream = Pal.A(Pal.Cream, .92f); g.Sprite(Shapes.Soft, -100, -150, g.W + 200, g.H + 250, new Color(.9f, .95f, 1, .08f)); g.Center("LUCKY BREAK  ·  WAR", 1050, 205, 38, gold, Face.Serif); g.Center("The higher card wins 1 to 1", 1050, 487, 30, cream, Face.Bold);
            void Box(float x, string title, params string[] lines) { g.Center(title, x, 400, 36, gold, Face.Serif); float y = 448; foreach (string l in lines) { g.Center(l, x, y, 28, cream, Face.Bold); y += 38; } }
            if (_turn > -5) Box(535, "ON A TIE", "Go to war with the same bet again,", "or take half your bet back.", "An equal card wins the war."); if (_turn < 5) Box(1565, "TIE BET PAYS " + WarGame.TiePays + " TO 1", "When the first two cards are equal.", "Ace is high. Suits do not count.");
            void Card(Vector3 at, float turn, string name, float down) { var p = HalfMoon.Px(at); g.Outline(p.x - 57, p.y - 76, 114, 152, 12, Pal.A(gold, name == null ? .8f : .45f), turn); if (name == null) return; g.Center(name, p.x, p.y, 28, Pal.A(gold, .55f), Face.Serif, 0, turn); }
            float w = Second * Side_; Card(House(0), 0, null, 0); Card(House(w), 0, "WAR", 0); Card(Mine(0, HandZ), -_turn, null, 0); Card(Mine(w, HandZ), -_turn, "WAR", 0);
            foreach (var (x, z, name) in new[] { (0f, BetZ, "BET"), (TieX * Side_, TieZ, "TIE"), (w, BetZ, "WAR BET") }) { var at = HalfMoon.Px(Mine(x, z)); g.Circle(at.x, at.y, 54, new Color(0, 0, 0, .18f)); g.Ring(at.x, at.y, 57, gold); var n = HalfMoon.Px(Mine(x, z - .076f)); g.Center(name, n.x, n.y, 25, gold, Face.Serif, 0, -_turn); }
        });

        private void Tidy(bool slide = false)
        {
            _gen++; foreach (var c in _mine.Concat(_dealer).Concat(_burned)) { if (slide && !Fast) { Move(c.T, HalfMoon.Discard, CardObj.Rot(0, false), .35f, .08f); Side(Gone(c.Go, .36f)); } else Object.Destroy(c.Go); } _mine.Clear(); _dealer.Clear(); _burned.Clear(); _over = false; _word = null; Hud.Quiet();
        }
        private static IEnumerator Gone(GameObject go, float after) { yield return after; if (go != null) Object.Destroy(go); }
        private void Abandon() { Tidy(); _open = false; _game = new WarGame(); _bets.Sweep(); Home_(); }
        /// <summary>The chips back to their circles: when a friend was quicker than this screen they were still on their way to the dealer.</summary>
        private void Home_() { foreach (var (s, _, _) in Circles) if (s.Chips != null) Move(s.Chips.Tr, _felt.At(s.Px.center.x, s.Px.center.y), null, .01f, 0); }
        protected override void OnSit() { Turn(HalfMoon.Angle(this)); Paint(); }
        private void Turn(float to) { _turn = to; foreach (var (s, x, z) in Circles) _bets.Shift(s, HalfMoon.Px(Mine(x, z))); Home_(); }
        /// <summary>The print goes back to the middle chair: guests of the house lay their cards to it, see Tables.cs.</summary>
        protected override void OnLeave() { Abandon(); if (_turn != 0) { Turn(0); PaintDue = true; } }
        protected override void Repaint() => Paint();

        // ---- the round
        private float Wait(float seconds) => _hurry ? seconds * .35f : seconds;
        private void Deal()
        {
            if (_open || _bet.Amount <= 0 || _bet.Amount + _tie.Amount > Session.ToBet) return; decimal bet = _bet.Amount, tie = _tie.Amount; _bets.Remember(); Tidy(); _open = true; _hurry = false; do { _game = new WarGame(); Watched.New(this); _game.Deal(bet, tie, _rig ?? Watched.Rng(this)); } while (TestTie && _game.State != WarState.Tie); _rig = null;
            Watched.Did(this, "b;" + PlayerSeat + ";" + bet.ToString(Inv) + ";" + tie.ToString(Inv)); Run(Opening(_gen));
        }
        // a friend plays, see Net\Watched.cs
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public IEnumerator Again(string step)
        {
            var p = step.Split(';'); if (p[0] == "w") return Choosing(p[1] == "1", _gen); decimal bet = decimal.Parse(p[2], Inv), tie = decimal.Parse(p[3], Inv);
            Abandon(); int mine = PlayerSeat; PlayerSeat = int.Parse(p[1]); OnSit(); PlayerSeat = mine; _bets.Put(_bet, bet); _bets.Put(_tie, tie); _open = true; _game.Deal(bet, tie, Watched.Rng(this)); return Opening(_gen);
        }
        public void AgainEnd() => OnLeave();

        private void Throw(List<CardObj> to, Card card, Vector3 at, float yaw, bool up) { var c = new CardObj(Root, card, HalfMoon.CardScale); to.Add(c); c.T.localPosition = HalfMoon.Shoe; c.T.localRotation = CardObj.Rot(-20, false); Dealer?.Gesture(); Say("card_deal"); Move(c.T, at, CardObj.Rot(yaw, up), _hurry ? .2f : .34f, .05f); }
        private void Tell(string words, float seconds = 2.6f) { _word = "\"" + words + "\""; _wordT = seconds; }
        /// <summary>A card for the player, open; one for the dealer, closed; a breath, and the dealer turns it.</summary>
        private IEnumerator Pair(Card you, Card house, float x, float breath, int gen)
        {
            Throw(_mine, you, Mine(x, HandZ), -_turn, true); yield return Wait(.45f); if (gen != _gen) yield break; Throw(_dealer, house, House(x), 0, false); yield return Wait(.4f + breath); if (gen != _gen) yield break;
            var c = _dealer[_dealer.Count - 1]; Dealer?.Gesture(); Say("card_flip"); Move(c.T, House(x), CardObj.Rot(0, true), .3f, .07f); yield return Wait(.45f);
        }
        private IEnumerator Opening(int gen)
        {
            Say("card_shuffle"); yield return Wait(.25f); if (gen != _gen) yield break; yield return Pair(_game.Player.Value, _game.Dealer.Value, 0, .1f, gen); if (gen != _gen) yield break;
            if (_game.State == WarState.Tie) { Say("blip", .6f); Tell("A tie. War, or half your bet?", 60); yield return Wait(.4f); } else yield return Settle(gen);
        }
        private bool CanWar => _game.Bet * 2 + _game.TieBet <= Session.ToBet;
        private void Choose(bool war) { _hurry = false; Watched.Did(this, war ? "w;1" : "w;0"); Run(Choosing(war, _gen)); }
        private IEnumerator Choosing(bool war, int gen)
        {
            var r = _game.Decide(war); if (!war) { Tell("Half your bet back."); yield return Wait(.3f); if (gen != _gen) yield break; yield return Settle(gen); yield break; }
            _bets.Put(_raise, _game.Raise); Say("chip_place"); Tell("Then it is war."); yield return Wait(.8f); if (gen != _gen) yield break;
            for (int i = 0; i < _game.Burned.Count; i++) { if (i == 0) Tell("Three cards away."); Throw(_burned, _game.Burned[i], House(BurnX * Side_ + i * .012f) + Vector3.up * (i * .0012f), i * 7 - 7, false); yield return Wait(.32f); if (gen != _gen) yield break; }
            yield return Wait(.35f); if (gen != _gen) yield break; yield return Pair(_game.WarPlayer.Value, _game.WarDealer.Value, Second * Side_, 1.1f, gen); if (gen != _gen) yield break;
            Tell(r.End == WarEnd.WarWon ? "You win the war." : "The house wins the war."); yield return Settle(gen);
        }
        private IEnumerator Settle(int gen)
        {
            var r = _game.Result; yield return Wait(.25f); if (gen != _gen) yield break; var bets = new[] { (spot: _bet, o: r.Main), (spot: _raise, o: r.Raise), (spot: _tie, o: r.Tie) };
            var lost = bets.Where(b => b.spot.Amount > 0 && b.o.Returned == 0).Select(b => (b.spot, chips: _bets.ChipsOf(b.spot), home: _felt.At(b.spot.Px.center.x, b.spot.Px.center.y))).Where(b => b.chips != null).ToList();
            foreach (var l in lost) Move(l.chips.Tr, HalfMoon.Tray, null, .4f, .08f); if (lost.Count > 0) { Say("chip_slide", .7f); yield return Wait(.45f); if (gen != _gen) yield break; }
            foreach (var l in lost) { l.spot.Amount = 0; l.chips.Set(0); /* not Put: it waits for the hand of the dealer, and the lost chips would jump back for a moment */ Move(l.chips.Tr, l.home, null, .01f, 0); } foreach (var (spot, o) in bets) if (o.Returned > 0 && o.Returned != o.Staked) _bets.Put(spot, o.Returned);
            Dealer?.Gesture(1); _open = false; _over = true; Finish(r.TotalStaked, r.TotalReturned); yield return Wait(.4f);
        }

        // ---- the player
        private void NextRound() { Tidy(true); _bets.Sweep(); }
        private void SameBet() { NextRound(); _bets.Repeat(); Deal(); }
        public override void Play(Ui ui, float dt)
        {
            Words(ui, dt); if (Busy) { if (ui.Key(Act.Deal)) _hurry = true; return; }
            if (_over) { Results(ui); int k = ui.Actions(("New round", true, Act.Deal), ("Same bet", _bets.CanRepeat, Act.Repeat)); if (k == 0) NextRound(); else if (k == 1) SameBet(); }
            else if (!_open)
            {
                Chips.Draw(ui); _bets.Update(ui); _bets.Bar(ui); if (HalfMoon.MainButton(ui, "Deal", _bet.Amount > 0)) Deal();
                else if (_bet.Amount == 0) HalfMoon.Hint(ui, _tie.Amount > 0 ? "The tie bet needs a bet too" : "Click Bet to play. Tie is a side bet.", true); else if (_bet.Amount * 2 + _tie.Amount > Session.ToBet) HalfMoon.Hint(ui, "You have no money left for a war", true);
            }
            else
            {
                string half = Session.Money(_game.Bet / 2); HalfMoon.Hint(ui, CanWar ? "A tie. Go to war, or take " + half + " back?" : "A tie, and not enough money for a war");
                if (CanWar) { int k = ui.Actions(("War " + Session.Money(_game.Bet), true, Act.Deal), ("Take half", true, Act.Fold)); if (k >= 0) Choose(k == 0); } else if (ui.Actions(("Take half", true, Act.Fold)) == 0) Choose(false);
            }
        }
        /// <summary>What the dealer says, above the table and below other talk.</summary>
        private void Words(Ui ui, float dt) { if (_word == null || (_wordT -= dt) < 0) return; HalfMoon.Pill(ui, new Vector2(ui.W / 2, Mathf.Max(48, Encounters.Low + 34)), _word, Pal.A(Pal.Glass, Mathf.Clamp01(_wordT * 3)), Pal.A(Pal.Cream, Mathf.Clamp01(_wordT * 3)), 28); }
        private void Results(Ui ui)
        {
            var r = _game.Result; float w = 390, x = _turn < -5 ? ui.W - w - 64 : 26, y = 170; /* not over the cards of the outer chairs */ ui.Panel(x, y, w, 216); Color Tone(decimal v) => v > 0 ? Pal.Win : v < 0 ? Pal.Lose : Pal.Cream;
            ui.Text(r.End switch { WarEnd.Won => "You win", WarEnd.Lost => "Dealer wins", WarEnd.GaveUp => "Half your bet back", WarEnd.WarWon => "You win the war", _ => "Dealer wins the war" }, x + 20, y + 14, 32, Pal.Gold, 0, Face.Serif); float yy = y + 62;
            foreach (var (name, o) in new[] { ("Bet", r.Main), ("War bet", r.Raise), ("Tie bet", r.Tie) }) { ui.Text(name, x + 20, yy, 26, Pal.Cream, 0, Face.Bold); ui.Text(o.Staked == 0 ? "no bet" : o.Profit > 0 ? "wins " + Session.Money(o.Profit) : o.Profit < 0 ? "loses " + Session.Money(-o.Profit) : "comes back", x + w - 20, yy, 26, o.Staked == 0 ? Pal.Dim : Tone(o.Profit), 1, Face.Digits); yy += 34; }
            ui.Text("Total", x + 20, yy + 6, 28, Pal.Gold, 0, Face.Bold); ui.Text((r.NetProfit > 0 ? "+" : "") + Session.Money(r.NetProfit), x + w - 20, yy + 6, 30, Tone(r.NetProfit), 1, Face.Digits);
        }

        // ---- pictures and tests
        /// <summary>0 bets, 1 a tie and the choice, 2 a war that is won, 3 a win without a war, 4 a war that is lost.</summary>
        public override void Demo(int step)
        {
            Abandon(); _bets.Put(_bet, 25); _bets.Put(_tie, 5); if (step == 0) return; var want = step == 3 ? WarEnd.Won : step == 4 ? WarEnd.WarLost : WarEnd.WarWon;
            for (int seed = 1; seed < 40000; seed++) { var g = new WarGame(); g.Deal(25, 5, new SeededRng(seed)); if ((g.State == WarState.Tie ? g.Decide(true) : g.Result).End == want) { _rig = new SeededRng(seed); break; } } Deal(); if (step == 2 || step == 4) Run(Later(_gen));
        }
        private IEnumerator Later(int gen) { yield return 2.4f; if (gen == _gen) yield return Choosing(true, gen); }
        public override void AutoPlay()
        {
            if (_over) { NextRound(); return; } if (_open) { Choose(CanWar && Rng.Next(0, 6) != 0); return; }
            decimal a = Math.Min(Rng.Next(1, 41), Math.Floor(Session.ToBet / 3)); if (a < 1) return; _bets.Put(_bet, a); _bets.Put(_tie, Rng.Next(0, 3) == 0 ? Math.Ceiling(a / 4) : 0); Deal();
        }
    }
}
