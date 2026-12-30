using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Poker;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>Ultimate Texas Hold'em against the dealer: ante and blind, the trips side bet, one raise at most (4x, 3x, 2x or 1x).</summary>
    [Game("ultimate", "Ultimate Texas Hold'em")]
    public sealed class Ultimate : Station, IWatched
    {
        private const float DealerZ = .30f, BoardZ = .105f, HandZ = -.095f, BetZ = -.265f, PlayZ = -.385f, AnteX = -.065f, BlindX = .065f, TripsX = -.21f, Gap = .103f; private int MaxAnte => Floors.HighestBet(Plot);

        private UltimateHoldem _game = new UltimateHoldem(); private UltimateResult _result; private Felt _felt; private Bets _bets; private Spot _ante, _blind, _trips, _play;
        private readonly List<CardObj> _mine = new List<CardObj>(), _dealer = new List<CardObj>(), _board = new List<CardObj>();
        private bool _open, _over, _hurry, _pays; private int _gen; private IRng _rig;
        private static readonly int[] _raises = new int[5]; private static int _folds, _sides, _noQualify;

        public override string Info => "Raise early to win more: 4x before the flop, 2x on the flop, 1x at the end";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { From((new Vector3(0, 1.5f, -.9f), new Vector3(0, .8f, -.07f)), .5f), (new Vector3(0, 2f, -.48f), new Vector3(0, .8f, -.09f)) };
        public override bool CanLeave => !_open && !Busy;

        public override void Build()
        {
            var table = Kit.Model("table_blackjack", Root); HalfMoon.Chairs(Seats(table, "stool", Pal.Hex("#1F2A44"))); PlayerSeat = 2; SeatHeight = .62f;
            _felt = new Felt(this, 2.1f, 1.2f, HalfMoon.Y, 0, 0, 1000); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); Paint();
            _bets = new Bets(this, _felt);
            Spot Add(string id, float x, float z, string tip) { var s = _bets.Add(id, HalfMoon.Px(x) - 56, HalfMoon.Py(z) - 56, 112, 112, tip, true); s.Max = (decimal)MaxAnte; return s; }
            _ante = Add("ante", AnteX, BetZ, "Ante ($1 to " + Session.Money(MaxAnte) + "), the blind matches it"); _blind = Add("blind", BlindX, BetZ, "Blind, always the same as the ante"); _trips = Add("trips", TripsX, BetZ, "Trips side bet, same as the ante"); _play = Add("play", 0, PlayZ, "Your raise"); _play.Hidden = true; _play.Max = 0;
            AddDealer(Marker(table, "dealer", new Vector3(0, 0, .9f)));
        }

        // ---- the pay tables, asked from the rules so that print and payment can never differ

        private static readonly (string name, HandValue value)[] Hands =
        {
            ("Royal flush", new HandValue(HandCategory.StraightFlush, new[] { 14 })), ("Straight flush", new HandValue(HandCategory.StraightFlush, new[] { 9 })), ("Four of a kind", new HandValue(HandCategory.FourOfAKind, new[] { 9 })),
            ("Full house", new HandValue(HandCategory.FullHouse, new[] { 9 })), ("Flush", new HandValue(HandCategory.Flush, new[] { 9 })), ("Straight", new HandValue(HandCategory.Straight, new[] { 9 })), ("Three of a kind", new HandValue(HandCategory.ThreeOfAKind, new[] { 9 }))
        };
        private static IEnumerable<(string name, string pays)> Table(Func<HandValue, decimal> multiple) => Hands.Where(h => multiple(h.value) > 0).Select(h => { decimal m = multiple(h.value); return (h.name, m == 1.5m ? "3 to 2" : m.ToString("0.#") + " to 1"); });

        private void Paint() => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#123F63")), g =>
        {
            Color gold = Pal.Gold, cream = Pal.A(Pal.Cream, .92f);
            g.Sprite(Shapes.Soft, -100, -150, g.W + 200, g.H + 250, new Color(.8f, .9f, 1, .09f));
            g.Center("LUCKY BREAK  ·  ULTIMATE HOLD'EM", 1050, 197, 36, gold, Face.Serif);
            g.Center("Dealer needs a pair to qualify", 1050, 398, 30, cream, Face.Bold);
            g.Center("Raise once:  4x or 3x, then 2x, then 1x", 1050, 594, 30, cream, Face.Bold);
            void Box(float x, string title, string note, IEnumerable<(string name, string pays)> rows)
            {
                var l = rows.ToList(); g.Center(title, x + 205, 415, 36, gold, Face.Serif); float y = 455;
                foreach (var (name, pays) in l) { g.Text(name, x, y, 29, cream, 0, Face.Bold); g.Text(pays, x + 410, y, 29, gold, 1, Face.Bold); y += 37; }
                if (note != null) g.Center(note, x + 205, y + 20, 25, cream, Face.Text);
            }
            if (_turn > -5) /* the own place lies there otherwise; the button Pays shows it too */ Box(330, "TRIPS PAYS", "Paid even if you lose or fold", Table(UltimateHoldem.TripsPayoutMultiple));
            if (_turn < 5) Box(1360, "BLIND PAYS", "Other winning hands push", Table(UltimateHoldem.BlindPayoutMultiple));
            foreach (var (x, z, name) in new[] { (TripsX, BetZ, "TRIPS"), (AnteX, BetZ, "ANTE"), (BlindX, BetZ, "BLIND"), (0f, PlayZ, "PLAY") })
            { var at = HalfMoon.Px(Mine(x, z)); float px = at.x, py = at.y; g.Circle(px, py, 54, new Color(0, 0, 0, .18f)); g.Ring(px, py, 57, gold); g.Center(name, z == PlayZ ? px + 112 : px, z == PlayZ ? py : py - 76, 28, gold, Face.Serif, 120); }
            g.Center("=", HalfMoon.Px(Mine(0, BetZ)).x, HalfMoon.Px(Mine(0, BetZ)).y, 30, gold, Face.Bold);
        });

        // ---- the table is cleared

        private void Tidy(bool slide = false)
        {
            _gen++;
            foreach (var c in _mine.Concat(_dealer).Concat(_board))
            {
                if (slide && !Fast) { Move(c.T, HalfMoon.Discard, CardObj.Rot(0, false), .35f, .08f); Side(Gone(c.Go, .36f)); }
                else Object.Destroy(c.Go);
            }
            _mine.Clear(); _dealer.Clear(); _board.Clear(); _result = null; _over = false; Hud.Quiet();
        }
        private static IEnumerator Gone(GameObject go, float after) { yield return after; if (go != null) Object.Destroy(go); }
        private void Abandon() { Tidy(); _open = false; _game = new UltimateHoldem(); _bets.Sweep(); }
        protected override decimal AtRisk => _game.TotalWagered; protected override decimal Laid => _bets.Total;
        private float _turn; private Vector3 Mine(float x, float z) => HalfMoon.Mine(new Vector3(x, HalfMoon.Y + .0015f, z), _turn);
        protected override void OnSit() { _turn = HalfMoon.Angle(this); foreach (var (s, x, z) in new[] { (_trips, TripsX, BetZ), (_ante, AnteX, BetZ), (_blind, BlindX, BetZ), (_play, 0f, PlayZ) }) _bets.Shift(s, HalfMoon.Px(Mine(x, z))); Paint(); }
        protected override void OnLeave() => Abandon();   // no undo step: after a hand the spots hold winnings and the raise

        // ---- the hand

        private float Wait(float seconds) => _hurry ? seconds * .35f : seconds;

        private void Throw(List<CardObj> to, Card card, float x, float z, bool up)
        {
            var c = new CardObj(Root, card, HalfMoon.CardScale); to.Add(c); c.T.localPosition = HalfMoon.Shoe; c.T.localRotation = CardObj.Rot(-20, false); Dealer?.Gesture(); Say("card_deal");
            Move(c.T, to == _mine ? Mine(x, z) : new Vector3(x, HalfMoon.Y + .0015f, z), CardObj.Rot(to == _mine ? -_turn : 0, up), _hurry ? .2f : .34f, .05f);
        }
        private void Flip(CardObj c) { Say("card_flip", .8f); Move(c.T, c.T.localPosition, CardObj.Rot(0, true), .3f, .07f); }

        private void Deal()
        {
            decimal ante = _ante.Amount, trips = _trips.Amount; if (_open || ante <= 0 || ante * 6 + trips > Session.ToBet) return;
            _bets.Remember(); Tidy(); _open = true; _hurry = false; _game = new UltimateHoldem(); Watched.New(this); _game.PlaceBets(ante, trips, _rig ?? Watched.Rng(this)); _rig = null; Watched.Did(this, "b;" + PlayerSeat + ";" + ante.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";" + trips.ToString(System.Globalization.CultureInfo.InvariantCulture)); if (trips > 0) _sides++; Run(Opening(_gen));
        }

        // ---- a friend plays, see Net\Watched.cs
        public IEnumerator Again(string step)
        {
            var p = step.Split(';'); if (p[0] == "c") return Choosing(int.Parse(p[1]), _gen); decimal M(string t) => decimal.Parse(t, System.Globalization.CultureInfo.InvariantCulture);
            Abandon(); int mine = PlayerSeat; PlayerSeat = int.Parse(p[1]); OnSit(); PlayerSeat = mine; _bets.Put(_ante, M(p[2])); _bets.Put(_blind, M(p[2])); _bets.Put(_trips, M(p[3])); _open = true; _game.PlaceBets(M(p[2]), M(p[3]), Watched.Rng(this)); return Opening(_gen);
        }
        public void AgainEnd() => Abandon();

        private IEnumerator Opening(int gen)
        {
            // the board is fixed at the deal; its cards lie face down until the rules show them
            Say("card_shuffle"); yield return Wait(.25f); if (gen != _gen) yield break;
            for (int i = 0; i < 2; i++)
            {
                Throw(_mine, _game.PlayerHole[i], (i - .5f) * Gap, HandZ, true); yield return Wait(.22f); if (gen != _gen) yield break;
                Throw(_dealer, _game.DealerHole[i], (i - .5f) * Gap, DealerZ, false); yield return Wait(.22f); if (gen != _gen) yield break;
            }
            for (int i = 0; i < 5; i++)
            {
                var c = new CardObj(Root, null, HalfMoon.CardScale); _board.Add(c); c.T.localPosition = HalfMoon.Shoe; c.T.localRotation = CardObj.Rot(-20, false); Say("card_deal", .7f);
                Move(c.T, new Vector3((i - 2) * Gap, HalfMoon.Y + .0015f, BoardZ), CardObj.Rot(0, false), _hurry ? .2f : .3f, .05f); yield return Wait(.09f); if (gen != _gen) yield break;
            }
            yield return Wait(.2f);
        }

        /// <summary>Turns up the board cards the rules show by now.</summary>
        private IEnumerator Reveal(IReadOnlyList<Card> cards, int gen)
        {
            for (int i = 0; i < cards.Count && i < _board.Count; i++)
            {
                if (_board[i].Card.HasValue) continue; _board[i].Show(cards[i]); Dealer?.Gesture(); Flip(_board[i]); yield return Wait(.2f); if (gen != _gen) yield break;
            }
            yield return Wait(.2f);
        }

        /// <summary>Check (multiple 0), raise by that multiple, or fold (-1).</summary>
        private void Choose(int multiple) { _hurry = false; Watched.Did(this, "c;" + multiple); Run(Choosing(multiple, _gen)); }
        private IEnumerator Choosing(int multiple, int gen)
        {
            if (multiple == 0)
            {
                if (_game.State == UltimateState.PreFlop) _game.CheckPreFlop(); else _game.CheckFlop();
                Say("chip_place", .4f, .7f); yield return Reveal(_game.VisibleBoard, gen); yield break;
            }
            var state = _game.State;
            _result = multiple < 0 ? _game.Fold() : state == UltimateState.PreFlop ? _game.BetPreFlop(multiple) : state == UltimateState.Flop ? _game.BetFlop() : _game.BetRiver();
            if (multiple < 0) _folds++; else { _raises[multiple]++; _bets.Put(_play, _game.Play); Say("chip_place"); yield return Wait(.3f); if (gen != _gen) yield break; }
            yield return Showdown(gen);
        }

        private IEnumerator Showdown(int gen)
        {
            var r = _result; yield return Reveal(_game.VisibleBoard, gen); if (gen != _gen) yield break;
            foreach (var c in _dealer) { Dealer?.Gesture(); Flip(c); yield return Wait(.18f); if (gen != _gen) yield break; }
            yield return Wait(.45f); if (gen != _gen) yield break;
            if (!r.DealerQualified) _noQualify++;
            var bets = new[] { (spot: _ante, o: r.Ante), (spot: _blind, o: r.Blind), (spot: _play, o: r.Play), (spot: _trips, o: r.Trips) };
            var lost = bets.Where(b => b.spot.Amount > 0 && b.o.Returned == 0).Select(b => (b.spot, chips: _bets.ChipsOf(b.spot))).Select(b => (b.spot, b.chips, home: b.chips.Tr.localPosition)).ToList();
            foreach (var l in lost) Move(l.chips.Tr, HalfMoon.Tray, null, .4f, .08f);
            if (lost.Count > 0) { Say("chip_slide", .7f); yield return Wait(.45f); if (gen != _gen) yield break; }
            foreach (var l in lost) { l.spot.Amount = 0; l.chips.Set(0); /* not Put: it waits for the hand of the dealer, and the lost chips would jump back for a moment */ l.chips.Tr.localPosition = l.home; }
            foreach (var (spot, o) in bets) if (o.Returned > o.Staked) _bets.Put(spot, Math.Floor(o.Returned));
            Dealer?.Gesture(1); _open = false; _over = true;
            Finish(r.TotalStaked, r.TotalReturned, r.Blind.Staked > 0 && r.Blind.Profit >= r.Blind.Staked * 500);
            if (Fast && Rounds % 100 == 0) Debug.Log($"SOAK note ultimate after {Rounds} hands: raises 4x {_raises[4]}, 3x {_raises[3]}, 2x {_raises[2]}, 1x {_raises[1]}, folds {_folds}, trips bets {_sides}, dealer did not qualify {_noQualify}");
            yield return Wait(.5f);
        }

        // ---- the player

        /// <summary>The blind always equals the ante, trips is the ante or nothing, and a hand needs six antes (plus trips) of your money.</summary>
        private void Match(decimal ante0, decimal blind0, decimal trips0)
        {
            decimal a = _ante.Amount, t = _trips.Amount; bool fromBlind = _blind.Amount != blind0 && a == ante0, takenOff = t < trips0 && a == ante0 && _blind.Amount == blind0;
            if (a == ante0 && _blind.Amount == blind0 && t == trips0) return;
            if (fromBlind) a = _blind.Amount;
            bool side = t > 0 && !takenOff; a = Math.Min(a, (decimal)MaxAnte);
            decimal most = Math.Floor(Session.ToBet / (side ? 7 : 6));
            if (a > most) { a = most; Hud.Toast(most < 1 ? "You need at least $6 to play a hand" : "Ante is " + Session.Money(most) + " at most: you may need 4 times it later"); }
            if (t > trips0 && a == 0 && most >= 1) Hud.Toast("Put the ante down first");
            _bets.Put(_ante, a); _bets.Put(_blind, a); _bets.Put(_trips, side ? a : 0);
        }

        private void NextRound() { Tidy(true); _bets.Sweep(); }
        private void SameBet() { NextRound(); _bets.Repeat(); Match(0, 0, 0); Deal(); }
        private string Raise(int m) => "Raise " + m + "x " + Session.Money(_game.Ante * m);
        private bool MayRaise(int m) => CanBet(_game.TotalWagered) >= _game.Ante * m;

        public override void Play(Ui ui, float dt)
        {
            Plates(ui); PayPanel(ui);
            if (Busy) { if (ui.Key(Lbc.Act.Deal)) _hurry = true; return; }
            if (_over)
            {
                Results(ui);
                int k = ui.Actions(("New round", true, Lbc.Act.Deal), ("Same bet", _bets.CanRepeat, Lbc.Act.Repeat)); if (k == 0) NextRound(); else if (k == 1) SameBet();
            }
            else if (!_open)
            {
                decimal a = _ante.Amount, b = _blind.Amount, t = _trips.Amount;
                Chips.Draw(ui); _bets.Update(ui); _bets.Bar(ui); Match(a, b, t);
                if (HalfMoon.MainButton(ui, "Deal", _ante.Amount > 0 && _ante.Amount * 6 + _trips.Amount <= Session.ToBet)) Deal();
                else if (_ante.Amount == 0) HalfMoon.Hint(ui, "Click Ante to bet. Trips is a side bet.", true);
            }
            else if (_game.State == UltimateState.PreFlop)
            {
                HalfMoon.Hint(ui, "Check to see the flop, or raise now");
                int k = ui.Actions(("Check", true, Lbc.Act.Deal), (Raise(4), MayRaise(4), Lbc.Act.Raise4), (Raise(3), MayRaise(3), Lbc.Act.Raise3)); if (k >= 0) Choose(k == 0 ? 0 : k == 1 ? 4 : 3);
            }
            else if (_game.State == UltimateState.Flop)
            {
                HalfMoon.Hint(ui, "Check again, or raise 2x");
                int k = ui.Actions(("Check", true, Lbc.Act.Deal), (Raise(2), MayRaise(2), Lbc.Act.Raise2)); if (k >= 0) Choose(k == 0 ? 0 : 2);
            }
            else if (_game.State == UltimateState.River)
            {
                HalfMoon.Hint(ui, "Last choice: raise 1x or fold");
                int k = ui.Actions((Raise(1), MayRaise(1), Lbc.Act.Raise1), ("Fold", true, Lbc.Act.Fold)); if (k >= 0) Choose(k == 0 ? 1 : -1);
            }
        }

        private static readonly string[] Plural = { "", "", "Twos", "Threes", "Fours", "Fives", "Sixes", "Sevens", "Eights", "Nines", "Tens", "Jacks", "Queens", "Kings", "Aces" };
        private static string HandName(HandValue v)
        {
            var t = v.Tiebreak;
            return v.Category switch
            {
                HandCategory.StraightFlush => t.Count > 0 && t[0] == 14 ? "Royal Flush" : "Straight Flush", HandCategory.FourOfAKind => "Four " + Plural[t[0]], HandCategory.FullHouse => "Full House, " + Plural[t[0]] + " full of " + Plural[t[1]],
                HandCategory.Flush => "Flush", HandCategory.Straight => "Straight", HandCategory.ThreeOfAKind => "Three " + Plural[t[0]], HandCategory.TwoPair => "Two Pair, " + Plural[t[0]] + " & " + Plural[t[1]], HandCategory.OnePair => "Pair of " + Plural[t[0]], _ => "High Card"
            };
        }

        private void Plates(Ui ui)
        {
            if (_result == null || !_over) return;
            string you = "You: " + HandName(_result.PlayerHand); var spot = Mine(Gap + .02f, HandZ); var mine = HalfMoon.OnScreen(ui, Root, spot.x, spot.z); mine.x += Ui.Width(you, 26, Face.Bold) / 2 + 14; HalfMoon.Pill(ui, mine, you, Pal.Glass, _result.NetProfit > 0 ? Pal.Win : Pal.Cream, 26);
            string d = "Dealer: " + HandName(_result.DealerHand); var at = HalfMoon.OnScreen(ui, Root, -Gap - .02f, DealerZ); at.x -= Ui.Width(d, 24, Face.Bold) / 2 + 14; HalfMoon.Pill(ui, at, d, Pal.Glass, Pal.Cream);
        }

        private void Results(Ui ui)
        {
            var r = _result; float x = 26, y = 170, w = 400; ui.Panel(x, y, w, 286);
            ui.Text(r.Folded ? "You folded" : r.NetProfit > 0 ? "You win" : r.NetProfit < 0 ? "Dealer wins" : "Push", x + 20, y + 14, 32, Pal.Gold, 0, Face.Serif);
            ui.Text(r.DealerQualified ? "Dealer qualifies" : "Dealer does not qualify", x + 20, y + 56, 22, Pal.Dim);
            float yy = y + 96;
            foreach (var (name, o) in new[] { ("Ante", r.Ante), ("Blind", r.Blind), ("Play", r.Play), ("Trips", r.Trips) })
            {
                ui.Text(name, x + 20, yy, 26, Pal.Cream, 0, Face.Bold); string s = o.Staked == 0 ? "no bet" : o.Profit > 0 ? "wins " + Session.Money(o.Profit) : o.Profit < 0 ? "loses " + Session.Money(-o.Profit) : "push";
                ui.Text(s, x + w - 20, yy, 26, o.Staked == 0 ? Pal.Dim : o.Profit > 0 ? Pal.Win : o.Profit < 0 ? Pal.Lose : Pal.Cream, 1, Face.Digits); yy += 36;
            }
            ui.Text("Total", x + 20, yy + 6, 28, Pal.Gold, 0, Face.Bold); ui.Text((r.NetProfit > 0 ? "+" : "") + Session.Money(r.NetProfit), x + w - 20, yy + 6, 30, r.NetProfit > 0 ? Pal.Win : r.NetProfit < 0 ? Pal.Lose : Pal.Cream, 1, Face.Digits);
        }

        private void PayPanel(Ui ui)
        {
            if (ui.Button(ui.W - 206, 92, 180, 48, _pays ? "Hide pays" : "Pays", true, Lbc.Act.UltimatePays)) _pays = !_pays;
            if (!_pays) return;
            float x = ui.W - 386, y = 156, w = 360; ui.Panel(x, y, w, 520); float yy = y + 14;
            void Part(string title, IEnumerable<(string name, string pays)> rows)
            {
                ui.Text(title, x + 20, yy, 26, Pal.Gold, 0, Face.Serif); yy += 40;
                foreach (var (name, pays) in rows.ToList()) { ui.Text(name, x + 20, yy, 22, Pal.Cream); ui.Text(pays, x + w - 20, yy, 24, Pal.Gold, 1, Face.Digits); yy += 30; }
                yy += 14;
            }
            Part("Blind (when you win)", Table(UltimateHoldem.BlindPayoutMultiple)); Part("Trips (your own hand)", Table(UltimateHoldem.TripsPayoutMultiple));
        }

        // ---- pictures and tests

        /// <summary>Finds a shuffle that gives the wanted hand, for pictures only.</summary>
        private void Rig(Func<UltimateResult, bool> wanted)
        {
            for (int seed = 1; seed < 40000; seed++)
            {
                var g = new UltimateHoldem(); g.PlaceBets(10, 10, new SeededRng(seed)); g.CheckPreFlop(); g.CheckFlop(); if (!wanted(g.BetRiver())) continue; _rig = new SeededRng(seed); return;
            }
        }

        public override void Demo(int step)
        {
            Abandon(); _pays = step == 5;
            _bets.Put(_ante, 10); _bets.Put(_blind, 10); _bets.Put(_trips, 10); if (step == 0 || step == 5) return;
            if (step == 2) Rig(r => r.PlayerHand.Category == HandCategory.Flush && r.NetProfit > 0 && r.DealerQualified);
            if (step == 6) Rig(r => r.PlayerHand.Category == HandCategory.OnePair && r.NetProfit < 0);
            Deal(); if (step == 4) return;
            Run(Script(step, _gen));
        }
        private IEnumerator Script(int step, int gen)
        {
            yield return 2f; if (gen != _gen) yield break;
            yield return Choosing(0, gen); if (gen != _gen || step == 1) yield break;
            yield return Choosing(0, gen); if (gen != _gen || step == 3) yield break;
            yield return Choosing(step == 6 ? -1 : 1, gen);
        }

        public override void AutoPlay()
        {
            if (_over) { NextRound(); return; }
            if (!_open)
            {
                decimal a = Math.Min(Rng.Next(1, 11), Math.Floor(Session.ToBet / 7)); _bets.Put(_ante, a); _bets.Put(_blind, a); _bets.Put(_trips, Rng.Next(0, 2) == 0 ? a : 0); Deal(); return;
            }
            if (_game.State == UltimateState.PreFlop) { int k = Rng.Next(0, 4); Choose(k == 0 && MayRaise(4) ? 4 : k == 1 && MayRaise(3) ? 3 : 0); }
            else if (_game.State == UltimateState.Flop) Choose(Rng.Next(0, 3) == 0 && MayRaise(2) ? 2 : 0);
            else if (_game.State == UltimateState.River) Choose(Rng.Next(0, 3) == 0 || !MayRaise(1) ? -1 : 1);
        }
    }
}
