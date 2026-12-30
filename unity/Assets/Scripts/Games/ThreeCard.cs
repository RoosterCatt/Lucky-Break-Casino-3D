using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Poker;
using Casino.Extra;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>Three Card Poker with Pair Plus against the dealer. The rules are in Casino.Extra.</summary>
    [Game("threecard", "Three Card Poker")]
    public sealed class ThreeCard : Station, IWatched
    {
        private const float DealerZ = .24f, HandZ = -.06f, BetZ = -.245f, PlayZ = -.375f, Gap = .103f; private float PairX => _turn > 5 ? .17f : -.17f; /* away from the glass of the neighbour */ private int MaxAnte => Floors.HighestBet(Plot);
        private ThreeCardGame _game = new ThreeCardGame(); private ThreeResult _result; private Felt _felt; private Bets _bets; private Spot _ante, _pair, _play;
        private readonly List<CardObj> _mine = new List<CardObj>(), _dealer = new List<CardObj>(); private bool _open, _over, _hurry, _pays; private int _gen; private IRng _rig; private float _turn;

        public override string Info => "You against the dealer, three cards each. Pair Plus pays for your hand alone";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { From((new Vector3(0, 1.5f, -.9f), new Vector3(0, .8f, -.09f)), .5f), (new Vector3(0, 1.95f, -.48f), new Vector3(0, .8f, -.09f)) };
        public override bool CanLeave => !_open && !Busy;
        protected override decimal AtRisk => _game.TotalWagered; protected override decimal Laid => _bets.Total;

        public override void Build()
        {
            var table = Kit.Model("table_blackjack", Root); HalfMoon.Chairs(Seats(table, "stool", Pal.Hex("#3A1530"))); PlayerSeat = 2; SeatHeight = .62f;
            _felt = new Felt(this, 2.1f, 1.2f, HalfMoon.Y, 0, 0, 1000); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); Paint(); _bets = new Bets(this, _felt);
            Spot Add(string id, float x, float z, string tip) { var s = _bets.Add(id, HalfMoon.Px(x) - 56, HalfMoon.Py(z) - 56, 112, 112, tip, true); s.Max = MaxAnte; return s; }
            _ante = Add("ante", 0, BetZ, "Ante. To play on you need the same again"); _pair = Add("pair", PairX, BetZ, "Pair Plus: pays when you hold a pair or better"); _play = Add("play", 0, PlayZ, "Your play bet"); _play.Hidden = true; _play.Max = 0;
            AddDealer(Marker(table, "dealer", new Vector3(0, 0, .9f)));
        }

        // ---- the pay tables, asked from the rules so that print and payment can never differ
        private static readonly (string name, ThreeRank rank)[] Ranks = { ("Straight flush", ThreeRank.StraightFlush), ("Three of a kind", ThreeRank.ThreeOfAKind), ("Straight", ThreeRank.Straight), ("Flush", ThreeRank.Flush), ("Pair", ThreeRank.Pair) };
        private static IEnumerable<(string name, string pays)> Table(Func<ThreeRank, int> pays) => Ranks.Where(r => pays(r.rank) > 0).Select(r => (r.name, pays(r.rank) + " to 1"));
        private Vector3 Mine(float x, float z) => HalfMoon.Mine(new Vector3(x, HalfMoon.Y + .0015f, z), _turn);

        private void Paint() => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#4A1640")), g =>
        {
            Color gold = Pal.Gold, cream = Pal.A(Pal.Cream, .92f); g.Sprite(Shapes.Soft, -100, -150, g.W + 200, g.H + 250, new Color(1, .85f, 1, .08f));
            g.Center("LUCKY BREAK  ·  THREE CARD POKER", 1050, 215, 38, gold, Face.Serif); g.Center("Dealer needs a queen or better", 1050, 478, 30, cream, Face.Bold); g.Center("A straight beats a flush", 1050, 518, 25, Pal.A(cream, .75f), Face.Bold);
            void Box(float x, string title, string note, IEnumerable<(string name, string pays)> rows) { g.Center(title, x + 205, 400, 36, gold, Face.Serif); float y = 440; foreach (var (name, pays) in rows.ToList()) { g.Text(name, x, y, 29, cream, 0, Face.Bold); g.Text(pays, x + 410, y, 29, gold, 1, Face.Bold); y += 37; } g.Center(note, x + 205, y + 20, 25, cream, Face.Text); }
            if (_turn > -5) Box(330, "PAIR PLUS PAYS", "For your own hand, whatever the dealer has", Table(ThreeCardGame.PairPlusPays)); if (_turn < 5) Box(1360, "ANTE BONUS PAYS", "Even when the dealer wins", Table(ThreeCardGame.BonusPays));
            foreach (var (x, z, name) in new[] { (PairX, BetZ, "PAIR PLUS"), (0f, BetZ, "ANTE"), (0f, PlayZ, "PLAY") })
            { var at = HalfMoon.Px(Mine(x, z)); g.Circle(at.x, at.y, 54, new Color(0, 0, 0, .18f)); g.Ring(at.x, at.y, 57, gold); bool play = z == PlayZ; /* beside the circle, on the side of the middle of the table */ g.Center(name, play ? at.x + (_turn > 5 ? -112 : 112) : at.x, play ? at.y : at.y - 76, 28, gold, Face.Serif, 160); }
        });

        private void Tidy(bool slide = false)
        {
            _gen++; foreach (var c in _mine.Concat(_dealer)) { if (slide && !Fast) { Move(c.T, HalfMoon.Discard, CardObj.Rot(0, false), .35f, .08f); Side(Gone(c.Go, .36f)); } else Object.Destroy(c.Go); }
            _mine.Clear(); _dealer.Clear(); _result = null; _over = false; Hud.Quiet();
        }
        private static IEnumerator Gone(GameObject go, float after) { yield return after; if (go != null) Object.Destroy(go); }
        private void Abandon() { Tidy(); _open = false; _game = new ThreeCardGame(); _bets.Sweep(); }
        protected override void OnSit() { _turn = HalfMoon.Angle(this); foreach (var (s, x, z) in new[] { (_pair, PairX, BetZ), (_ante, 0f, BetZ), (_play, 0f, PlayZ) }) _bets.Shift(s, HalfMoon.Px(Mine(x, z))); Paint(); }
        protected override void OnLeave() => Abandon();

        // ---- the hand
        private float Wait(float seconds) => _hurry ? seconds * .35f : seconds;
        private void Throw(List<CardObj> to, Card card, float x, float z, bool up)
        {
            var c = new CardObj(Root, card, HalfMoon.CardScale); to.Add(c); c.T.localPosition = HalfMoon.Shoe; c.T.localRotation = CardObj.Rot(-20, false); Dealer?.Gesture(); Say("card_deal");
            Move(c.T, to == _mine ? Mine(x, z) : new Vector3(x, HalfMoon.Y + .0015f, z), CardObj.Rot(to == _mine ? -_turn : 0, up), _hurry ? .2f : .34f, .05f);
        }
        private void Flip(CardObj c) { Say("card_flip", .8f); Move(c.T, c.T.localPosition, CardObj.Rot(0, true), .3f, .07f); }
        private bool Enough => _ante.Amount > 0 && _ante.Amount * 2 + _pair.Amount <= Session.ToBet;

        private void Deal()
        {
            if (_open || !Enough) return; decimal ante = _ante.Amount, pair = _pair.Amount; _bets.Remember(); Tidy(); _open = true; _hurry = false; _game = new ThreeCardGame(); Watched.New(this); _game.Deal(ante, pair, _rig ?? Watched.Rng(this)); _rig = null;
            Watched.Did(this, "b;" + PlayerSeat + ";" + ante.ToString(Inv) + ";" + pair.ToString(Inv)); Run(Opening(_gen));
        }
        // ---- a friend plays, see Net\Watched.cs
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        public IEnumerator Again(string step)
        {
            var p = step.Split(';'); if (p[0] == "c") return Choosing(p[1] == "1", _gen); decimal ante = decimal.Parse(p[2], Inv), pair = decimal.Parse(p[3], Inv);
            Abandon(); int mine = PlayerSeat; PlayerSeat = int.Parse(p[1]); OnSit(); PlayerSeat = mine; _bets.Put(_ante, ante); _bets.Put(_pair, pair); _open = true; _game.Deal(ante, pair, Watched.Rng(this)); return Opening(_gen);
        }
        public void AgainEnd() => Abandon();

        private IEnumerator Opening(int gen)
        {
            Say("card_shuffle"); yield return Wait(.25f); if (gen != _gen) yield break;
            for (int i = 0; i < 3; i++)
            {
                Throw(_mine, _game.Player[i], (i - 1) * Gap, HandZ, true); yield return Wait(.2f); if (gen != _gen) yield break;
                Throw(_dealer, _game.Dealer[i], (i - 1) * Gap, DealerZ, false); yield return Wait(.2f); if (gen != _gen) yield break;
            }
            yield return Wait(.2f);
        }
        private void Choose(bool play) { _hurry = false; Watched.Did(this, play ? "c;1" : "c;0"); Run(Choosing(play, _gen)); }
        private IEnumerator Choosing(bool play, int gen)
        {
            _result = _game.Decide(play); var r = _result; if (play) { _bets.Put(_play, _game.Play); Say("chip_place"); yield return Wait(.35f); if (gen != _gen) yield break; }
            foreach (var c in _dealer) { Dealer?.Gesture(); Flip(c); yield return Wait(.2f); if (gen != _gen) yield break; }
            yield return Wait(.5f); if (gen != _gen) yield break;
            var bets = new[] { (spot: _ante, o: new ThreeBet(r.Ante.Staked, r.Ante.Returned + r.Bonus.Returned)), (spot: _play, o: r.Play), (spot: _pair, o: r.PairPlus) };
            var lost = bets.Where(b => b.spot.Amount > 0 && b.o.Returned == 0).Select(b => (b.spot, chips: _bets.ChipsOf(b.spot))).Select(b => (b.spot, b.chips, home: b.chips.Tr.localPosition)).ToList();
            foreach (var l in lost) Move(l.chips.Tr, HalfMoon.Tray, null, .4f, .08f); if (lost.Count > 0) { Say("chip_slide", .7f); yield return Wait(.45f); if (gen != _gen) yield break; }
            foreach (var l in lost) { l.spot.Amount = 0; l.chips.Set(0); /* not Put: it waits for the hand of the dealer, and the lost chips would jump back for a moment */ l.chips.Tr.localPosition = l.home; } foreach (var (spot, o) in bets) if (o.Returned > o.Staked) _bets.Put(spot, o.Returned);
            Dealer?.Gesture(1); _open = false; _over = true; Finish(r.TotalStaked, r.TotalReturned, r.Player.Rank == ThreeRank.StraightFlush && !r.Folded); yield return Wait(.5f);
        }

        // ---- the player
        private void NextRound() { Tidy(true); _bets.Sweep(); }
        private void SameBet() { NextRound(); _bets.Repeat(); Deal(); }
        public override void Play(Ui ui, float dt)
        {
            Plates(ui); PayPanel(ui); if (Busy) { if (ui.Key(Lbc.Act.Deal)) _hurry = true; return; }
            if (_over) { Results(ui); int k = ui.Actions(("New round", true, Lbc.Act.Deal), ("Same bet", _bets.CanRepeat, Lbc.Act.Repeat)); if (k == 0) NextRound(); else if (k == 1) SameBet(); }
            else if (!_open)
            {
                Chips.Draw(ui); _bets.Update(ui); _bets.Bar(ui); if (HalfMoon.MainButton(ui, "Deal", Enough)) Deal();
                else if (_ante.Amount == 0) HalfMoon.Hint(ui, _pair.Amount > 0 ? "Pair Plus needs an ante too" : "Click Ante to bet. Pair Plus is a side bet.", true); else if (!Enough) HalfMoon.Hint(ui, "Keep one more ante in your pocket: you need it to play on", true);
            }
            else { HalfMoon.Hint(ui, "You have " + Name(ThreeValue.Of(_game.Player)) + ". Play or fold?"); int k = ui.Actions(("Play " + Session.Money(_game.Ante), true, Lbc.Act.Deal), ("Fold", true, Lbc.Act.Fold)); if (k >= 0) Choose(k == 0); }
        }

        private static readonly string[] One = { "", "", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "jack", "queen", "king", "ace" };
        private static string Name(ThreeValue v) => v.Rank switch { ThreeRank.StraightFlush => "a straight flush", ThreeRank.ThreeOfAKind => "three " + One[v.High] + (v.High == 6 ? "es" : "s"), ThreeRank.Straight => "a straight", ThreeRank.Flush => "a flush", ThreeRank.Pair => "a pair of " + One[v.High] + (v.High == 6 ? "es" : "s"), _ => One[v.High] + " high" };
        private void Plates(Ui ui)
        {
            if (_result == null || !_over) return; string you = "You: " + Name(_result.Player), d = "Dealer: " + Name(_result.Dealer); var a = Edge(ui, _mine, 1); a.x += Ui.Width(you, 26, Face.Bold) / 2 + 14; HalfMoon.Pill(ui, a, you, Pal.Glass, _result.NetProfit > 0 ? Pal.Win : Pal.Cream, 26);
            var b = Edge(ui, _dealer, -1); b.x -= Ui.Width(d, 24, Face.Bold) / 2 + 14; HalfMoon.Pill(ui, b, d, Pal.Glass, Pal.Cream);
        }
        /// <summary>Beside a hand on the screen: the outermost corner on one side, at the height of the middle.</summary>
        private Vector2 Edge(Ui ui, List<CardObj> hand, int side)
        {
            float x = side > 0 ? 0 : ui.W, y = 0; foreach (var c in hand) { var m = c.T.localPosition; y += HalfMoon.OnScreen(ui, Root, m.x, m.z).y / hand.Count; for (int i = 0; i < 4; i++) { var k = HalfMoon.OnScreen(ui, Root, m.x + (i % 2 - .5f) * HalfMoon.CardW, m.z + (i / 2 - .5f) * HalfMoon.CardD).x; x = side > 0 ? Mathf.Max(x, k) : Mathf.Min(x, k); } }
            return new Vector2(x, y);
        }
        private void Results(Ui ui)
        {
            var r = _result; float x = 26, y = 170, w = 400; ui.Panel(x, y, w, 286); ui.Text(r.Folded ? "You folded" : r.NetProfit > 0 ? "You win" : r.NetProfit < 0 ? "Dealer wins" : "Push", x + 20, y + 14, 32, Pal.Gold, 0, Face.Serif); ui.Text(r.DealerQualified ? "Dealer qualifies" : "Dealer does not qualify", x + 20, y + 56, 22, Pal.Dim); float yy = y + 96;
            foreach (var (name, o) in new[] { ("Ante", r.Ante), ("Play", r.Play), ("Bonus", r.Bonus), ("Pair Plus", r.PairPlus) }) { ui.Text(name, x + 20, yy, 26, Pal.Cream, 0, Face.Bold); bool none = o.Staked == 0 && o.Returned == 0; ui.Text(none ? name == "Bonus" ? "none" : "no bet" : o.Profit > 0 ? "wins " + Session.Money(o.Profit) : o.Profit < 0 ? "loses " + Session.Money(-o.Profit) : "push", x + w - 20, yy, 26, none ? Pal.Dim : o.Profit > 0 ? Pal.Win : o.Profit < 0 ? Pal.Lose : Pal.Cream, 1, Face.Digits); yy += 36; }
            ui.Text("Total", x + 20, yy + 6, 28, Pal.Gold, 0, Face.Bold); ui.Text((r.NetProfit > 0 ? "+" : "") + Session.Money(r.NetProfit), x + w - 20, yy + 6, 30, r.NetProfit > 0 ? Pal.Win : r.NetProfit < 0 ? Pal.Lose : Pal.Cream, 1, Face.Digits);
        }
        private void PayPanel(Ui ui)
        {
            if (ui.Button(ui.W - 206, 92, 180, 48, _pays ? "Hide pays" : "Pays", true, Lbc.Act.UltimatePays)) _pays = !_pays; if (!_pays) return; float x = ui.W - 386, y = 156, w = 360, yy = y + 14; ui.Panel(x, y, w, 380);
            void Part(string title, IEnumerable<(string name, string pays)> rows) { ui.Text(title, x + 20, yy, 26, Pal.Gold, 0, Face.Serif); yy += 40; foreach (var (name, pays) in rows.ToList()) { ui.Text(name, x + 20, yy, 22, Pal.Cream); ui.Text(pays, x + w - 20, yy, 24, Pal.Gold, 1, Face.Digits); yy += 30; } yy += 14; }
            Part("Pair Plus", Table(ThreeCardGame.PairPlusPays)); Part("Ante bonus", Table(ThreeCardGame.BonusPays));
        }

        // ---- pictures and tests
        public override void Demo(int step)
        {
            Abandon(); _pays = step == 3; _bets.Put(_ante, 25); _bets.Put(_pair, 10); if (step == 0 || step == 3) return;
            for (int seed = 1; seed < 40000; seed++) { var g = new ThreeCardGame(); g.Deal(25, 10, new SeededRng(seed)); var r = g.Decide(true); if (r.Player.Rank == ThreeRank.Straight && r.DealerQualified && r.NetProfit > 0) { _rig = new SeededRng(seed); break; } }
            Deal(); if (step == 2) Run(Later(_gen));
        }
        private IEnumerator Later(int gen) { yield return 2f; if (gen == _gen) yield return Choosing(true, gen); }
        public override void AutoPlay()
        {
            if (_over) { NextRound(); return; } if (!_open) { decimal a = Math.Min(Rng.Next(1, 26), Math.Floor(Session.ToBet / 3)); if (a < 1) return; _bets.Put(_ante, a); _bets.Put(_pair, Rng.Next(0, 2) == 0 ? a : 0); Deal(); return; }
            Choose(Rng.Next(0, 12) != 0 && ThreeCardGame.ShouldPlay(ThreeValue.Of(_game.Player)));
        }
    }
}
