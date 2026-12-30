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
    /// <summary>Pai Gow Poker against the house: seven cards become a hand of five and a hand of two. The rules are in Casino.Extra.</summary>
    [Game("paigow", "Pai Gow Poker")]
    public sealed class PaiGow : Station, IWatched
    {
        private const float DealerZ = .235f, HandZ = -.075f, BetZ = -.285f, Gap = .1f, HighX = -.14f, LowX = .295f;
        private PaiGowGame _game = new PaiGowGame(); private PaiResult _result; private Felt _felt; private Bets _bets; private Spot _bet; private readonly List<CardObj> _mine = new List<CardObj>(), _dealer = new List<CardObj>(); private readonly List<Card> _low = new List<Card>();
        private bool _open, _over, _hurry; private int _gen; private IRng _rig; private float _turn;

        public override string Info => "Seven cards, two hands. Both must beat the dealer";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { From((new Vector3(0, 1.5f, -.9f), new Vector3(0, .8f, -.07f)), .5f), (new Vector3(0, 1.95f, -.46f), new Vector3(0, .8f, -.05f)) };
        public override bool CanLeave => !_open && !Busy;
        protected override decimal AtRisk => _game.TotalWagered; protected override decimal Laid => _bets.Total;

        public override void Build()
        {
            var table = Kit.Model("table_blackjack", Root); HalfMoon.Chairs(Seats(table, "stool", Pal.Hex("#16302A"))); PlayerSeat = 2; SeatHeight = .62f;
            _felt = new Felt(this, 2.1f, 1.2f, HalfMoon.Y, 0, 0, 1000); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); _bets = new Bets(this, _felt); _bet = _bets.Add("bet", HalfMoon.Px(0) - 56, HalfMoon.Py(BetZ) - 56, 112, 112, "Your bet. A win pays 1 to 1 less 5%", true); Paint();
            AddDealer(Marker(table, "dealer", new Vector3(0, 0, .9f)));
        }
        private Vector3 Mine(float x, float z) => HalfMoon.Mine(new Vector3(x, HalfMoon.Y + .0015f, z), _turn);
        /// <summary>Place in the finished layout: five cards of the high hand, then two of the low hand.</summary>
        private static float X(int i) => i < 5 ? HighX + (i - 2) * Gap : LowX + (i - 5.5f) * Gap;

        private void Paint() => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#0F4037")), g =>
        {
            Color gold = Pal.Gold, cream = Pal.A(Pal.Cream, .92f); g.Sprite(Shapes.Soft, -100, -150, g.W + 200, g.H + 250, new Color(.9f, 1, .92f, .08f)); g.Center("LUCKY BREAK  ·  PAI GOW POKER", 1050, 205, 38, gold, Face.Serif); g.Center("Equal hands go to the house     A win pays 1 to 1 less 5%", 1050, 487, 28, cream, Face.Bold);
            void Box(Vector3 at, float turn, float w, string name, float down) { var p = HalfMoon.Px(at); g.Outline(p.x - w / 2, p.y - 78, w, 156, 14, Pal.A(gold, .75f), turn); var q = HalfMoon.Px(at + Quaternion.Euler(0, -turn, 0) * new Vector3(0, 0, down)); g.Center(name, q.x, q.y, 24, gold, Face.Serif, 0, turn); }
            Box(new Vector3(HighX, 0, DealerZ), 0, 5 * Gap * 1000 + 16, "HIGH HAND", .096f); Box(new Vector3(LowX, 0, DealerZ), 0, 2 * Gap * 1000 + 16, "LOW HAND", .096f); Box(Mine(HighX, HandZ), -_turn, 5 * Gap * 1000 + 16, "HIGH HAND: FIVE CARDS", -.098f); Box(Mine(LowX, HandZ), -_turn, 2 * Gap * 1000 + 16, "LOW HAND: TWO", -.098f);
            var b = HalfMoon.Px(Mine(0, BetZ)); g.Circle(b.x, b.y, 54, new Color(0, 0, 0, .18f)); g.Ring(b.x, b.y, 57, gold); g.Center("BET", b.x, b.y, 28, Pal.A(gold, .8f), Face.Serif);
        });

        private void Tidy(bool slide = false)
        {
            _gen++; foreach (var c in _mine.Concat(_dealer)) { if (slide && !Fast) { Move(c.T, HalfMoon.Discard, CardObj.Rot(0, false), .35f, .08f); Side(Gone(c.Go, .36f)); } else Object.Destroy(c.Go); } _mine.Clear(); _dealer.Clear(); _low.Clear(); _result = null; _over = false; Hud.Quiet();
        }
        private static IEnumerator Gone(GameObject go, float after) { yield return after; if (go != null) Object.Destroy(go); }
        private void Abandon() { Tidy(); _open = false; _game = new PaiGowGame(); _bets.Sweep(); Home_(); }
        /// <summary>The chips back to their circle: when a friend was quicker than this screen they were still on their way to the dealer.</summary>
        private void Home_() { if (_bet.Chips == null) return; var home = _felt.At(_bet.Px.center.x, _bet.Px.center.y); if (_bet.Chips.Tr.localPosition != home) Move(_bet.Chips.Tr, home, null, .01f, 0); }
        protected override void OnSit() { _turn = HalfMoon.Angle(this); var was = _bet.Chips?.Tr.localPosition; _bets.Shift(_bet, HalfMoon.Px(Mine(0, BetZ))); if (was.HasValue) { _bet.Chips.Tr.localPosition = was.Value; Home_(); } Paint(); }
        protected override void OnLeave() => Abandon();

        // ---- the hand
        private float Wait(float seconds) => _hurry ? seconds * .35f : seconds;
        private void Deal()
        {
            if (_open || _bet.Amount <= 0 || _bet.Amount > Session.ToBet) return; decimal bet = _bet.Amount; _bets.Remember(); Tidy(); _open = true; _hurry = false; _game = new PaiGowGame(); Watched.New(this); _game.Deal(bet, _rig ?? Watched.Rng(this)); _rig = null; Watched.Did(this, "b;" + PlayerSeat + ";" + bet.ToString(Inv)); Run(Opening(_gen));
        }
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public IEnumerator Again(string step)
        {
            var p = step.Split(';'); if (p[0] == "s") { _low.Clear(); _low.Add(_game.Player[int.Parse(p[1])]); _low.Add(_game.Player[int.Parse(p[2])]); return Setting(_gen); }
            Abandon(); int mine = PlayerSeat; PlayerSeat = int.Parse(p[1]); OnSit(); PlayerSeat = mine; decimal bet = decimal.Parse(p[2], Inv); _bets.Put(_bet, bet); _open = true; _game.Deal(bet, Watched.Rng(this)); return Opening(_gen);
        }
        public void AgainEnd() => Abandon();

        private void Throw(List<CardObj> to, Card card, Vector3 at, float yaw, bool up) { var c = new CardObj(Root, card, HalfMoon.CardScale); to.Add(c); c.T.localPosition = HalfMoon.Shoe; c.T.localRotation = CardObj.Rot(-20, false); Move(c.T, at, CardObj.Rot(yaw, up), _hurry ? .2f : .34f, .05f); }
        private IEnumerator Opening(int gen)
        {
            Say("card_shuffle"); yield return Wait(.25f); if (gen != _gen) yield break;
            for (int i = 0; i < 7; i++) // two cards at a time, else seven of them are too slow
            {
                Dealer?.Gesture(); Say("card_deal"); Throw(_mine, _game.Player[i], Mine((i - 3) * Gap, HandZ), -_turn, true); yield return Wait(.12f); if (gen != _gen) yield break;
                Throw(_dealer, _game.Dealer[i], new Vector3((i - 3) * Gap * .55f, HalfMoon.Y + .0015f + i * .0009f, DealerZ), 0, false); yield return Wait(.12f); if (gen != _gen) yield break;
            }
            yield return Wait(.3f);
        }
        private void Pick(int i) { var c = _game.Player[i]; if (!_low.Remove(c)) { if (_low.Count == 2) _low.RemoveAt(0); _low.Add(c); } Say("card_flip", .5f); Raise(); }
        private void Raise() { for (int i = 0; i < _mine.Count; i++) { var to = Mine((i - 3) * Gap, HandZ + (_low.Contains(_game.Player[i]) ? .055f : 0)); if (_mine[i].T.localPosition != to) Move(_mine[i].T, to, CardObj.Rot(-_turn, true), .16f, .01f); } }
        private PaiHands Now => _low.Count == 2 ? PaiGowGame.Split(_game.Player, _low) : null;
        private void HouseWay() { _low.Clear(); _low.AddRange(PaiGowGame.HouseWay(_game.Player).Low); Say("card_flip", .5f); Raise(); }
        private void Set() { if (!(Now is PaiHands h) || !h.Allowed) return; _hurry = false; var at = Enumerable.Range(0, 7).Where(i => _low.Contains(_game.Player[i])).ToArray(); Watched.Did(this, "s;" + at[0] + ";" + at[1]); Run(Setting(_gen)); }
        /// <summary>Lays the seven cards of one side into their boxes.</summary>
        private void Lay(List<CardObj> cards, PaiHands h, bool mine) { var order = PaiGowGame.Sort(h.High).Concat(PaiGowGame.Sort(h.Low)).ToList(); foreach (var c in cards) { float x = X(order.IndexOf(c.Card.Value)); Move(c.T, mine ? Mine(x, HandZ) : new Vector3(x, HalfMoon.Y + .0015f, DealerZ), CardObj.Rot(mine ? -_turn : 0, true), _hurry ? .2f : .36f, .03f); } Say("card_flip"); }
        private IEnumerator Setting(int gen)
        {
            _result = _game.Set(_low.ToArray()); var r = _result; Lay(_mine, r.Player, true); yield return Wait(.55f); if (gen != _gen) yield break;
            Dealer?.Gesture(1); for (int i = 0; i < 7; i++) { Move(_dealer[i].T, new Vector3((i - 3) * Gap, HalfMoon.Y + .0015f, DealerZ), CardObj.Rot(0, true), _hurry ? .2f : .32f, .05f); if (i % 2 == 0) Say("card_flip", .7f); yield return Wait(.07f); if (gen != _gen) yield break; } yield return Wait(.75f); if (gen != _gen) yield break;
            Dealer?.Gesture(1); Lay(_dealer, r.Dealer, false); yield return Wait(.9f); if (gen != _gen) yield break;
            if (r.End == PaiEnd.Lost) { var chips = _bets.ChipsOf(_bet); var home = chips.Tr.localPosition; Move(chips.Tr, HalfMoon.Tray, null, .4f, .08f); Say("chip_slide", .7f); yield return Wait(.45f); if (gen != _gen) yield break; _bet.Amount = 0; chips.Set(0); chips.Tr.localPosition = home; /* not Put: it waits for the hand of the dealer, and the lost chips would jump back for a moment */ } else if (r.End == PaiEnd.Won) { Dealer?.Gesture(); _bets.Put(_bet, r.Returned); Say("chip_place"); }
            _open = false; _over = true; Finish(r.Staked, r.Returned, r.End == PaiEnd.Won && r.Player.HighValue.Rank >= PaiRank.StraightFlush); yield return Wait(.4f);
        }

        // ---- the player
        private void NextRound() { Tidy(true); _bets.Sweep(); }
        private void SameBet() { NextRound(); _bets.Repeat(); Deal(); }
        public override void Play(Ui ui, float dt)
        {
            if (Busy) { if (ui.Key(Act.Deal)) _hurry = true; return; }
            if (_over) { Results(ui); int k = ui.Actions(("New round", true, Act.Deal), ("Same bet", _bets.CanRepeat, Act.Repeat)); if (k == 0) NextRound(); else if (k == 1) SameBet(); }
            else if (!_open) { Chips.Draw(ui); _bets.Update(ui); _bets.Bar(ui); if (HalfMoon.MainButton(ui, "Deal", _bet.Amount > 0)) Deal(); else if (_bet.Amount == 0) HalfMoon.Hint(ui, "Click the circle to bet", true); }
            else
            {
                var h = Now; HalfMoon.Hint(ui, h == null ? _low.Count == 1 ? "One more card for the low hand" : "Click two cards for the low hand" : !h.Allowed ? "The five cards must beat the two. Pick others" : "High: " + Name(h.HighValue) + "     Low: " + Name(h.LowValue)); Pointing(ui);
                int k = ui.Actions(("Set hands", h != null && h.Allowed, Act.Deal), ("House way", true, Act.Repeat)); if (k == 0) Set(); else if (k == 1) HouseWay();
            }
        }
        private void Pointing(Ui ui)
        {
            if (Ui.Robot) for (int i = 0; i < _mine.Count; i++) { var p = _mine[i].T.localPosition; ui.Seen.Add(("card " + i, HalfMoon.OnScreen(ui, Root, p.x, p.z))); } if (ui.Over || !ui.Clicked) return; var m = _felt.Mouse(ui); var at = new Vector3((m.x - 1050) / 1000, 0, (600 - m.y) / 1000);
            for (int i = 0; i < _mine.Count; i++) { var d = at - _mine[i].T.localPosition; d.y = 0; d = Quaternion.Euler(0, _turn, 0) * d; if (Mathf.Abs(d.x) < Gap / 2 && Mathf.Abs(d.z) < HalfMoon.CardD / 2) { Pick(i); return; } }
        }

        private static readonly string[] One = { "", "", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "jack", "queen", "king", "ace" }; private static string Many(int r) => One[r] + (r == 6 ? "es" : "s");
        internal static string Name(PaiValue v) => v.Rank switch { PaiRank.FiveAces => "five aces", PaiRank.StraightFlush => v.StraightTop == 14 ? "a royal flush" : "a straight flush", PaiRank.FourOfAKind => "four " + Many(v.High), PaiRank.FullHouse => "a full house", PaiRank.Flush => "a flush", PaiRank.Straight => "a straight", PaiRank.ThreeOfAKind => "three " + Many(v.High), PaiRank.TwoPair => Many(v.High) + " and " + Many(v.Second), PaiRank.Pair => "a pair of " + Many(v.High), _ => One[v.High] + ", " + One[v.Second] };
        private void Results(Ui ui)
        {
            var r = _result; float w = 430, x = _turn < -5 ? ui.W - w - 64 : 26, y = 170; /* not over the cards of the outer chairs */ ui.Panel(x, y, w, 300); ui.Text(r.End == PaiEnd.Won ? "You win" : r.End == PaiEnd.Lost ? "Dealer wins" : "Push", x + 20, y + 14, 32, Pal.Gold, 0, Face.Serif); float yy = y + 62;
            foreach (var (name, you, d, won) in new[] { ("High hand", r.Player.HighValue, r.Dealer.HighValue, r.HighWon), ("Low hand", r.Player.LowValue, r.Dealer.LowValue, r.LowWon) }) { ui.Text(name, x + 20, yy, 24, Pal.Gold, 0, Face.Bold); ui.Text(won ? "yours" : you.CompareTo(d) == 0 ? "equal: dealer's" : "dealer's", x + w - 20, yy, 24, won ? Pal.Win : Pal.Lose, 1, Face.Bold); ui.Text("You: " + Name(you), x + 20, yy + 27, 21, Pal.Cream); ui.Text("Dealer: " + Name(d), x + 20, yy + 51, 21, Pal.Dim); yy += 86; }
            ui.Text(r.Commission > 0 ? "Total, less " + Session.Money(r.Commission) : "Total", x + 20, yy + 10, 26, Pal.Gold, 0, Face.Bold); ui.Text((r.NetProfit > 0 ? "+" : "") + Session.Money(r.NetProfit), x + w - 20, yy + 8, 30, r.NetProfit > 0 ? Pal.Win : r.NetProfit < 0 ? Pal.Lose : Pal.Cream, 1, Face.Digits);
        }

        // ---- pictures and tests
        public override void Demo(int step)
        {
            Abandon(); _bets.Put(_bet, 50); if (step == 0) return; for (int seed = 1; seed < 60000; seed++) { var g = new PaiGowGame(); g.Deal(50, new SeededRng(seed)); var h = PaiGowGame.HouseWay(g.Player); if (g.Player.Any(PaiGowGame.IsJoker) && h.HighValue.Rank == PaiRank.Straight && PaiGowGame.Settle(h, PaiGowGame.HouseWay(g.Dealer), 50).End == PaiEnd.Won) { _rig = new SeededRng(seed); break; } } Deal(); if (step >= 2) Run(Later(_gen, step == 2));
        }
        private IEnumerator Later(int gen, bool set) { yield return 2.6f; if (gen != _gen) yield break; HouseWay(); if (!set) yield break; yield return .6f; if (gen == _gen) yield return Setting(gen); }
        public override void AutoPlay()
        {
            if (_over) { NextRound(); return; } if (!_open) { decimal a = Math.Min(Rng.Next(1, 41), Math.Floor(Session.ToBet / 3)); if (a < 1) return; _bets.Put(_bet, a); Deal(); return; }
            if (Rng.Next(0, 6) == 0) { _low.Clear(); Pick(Rng.Next(0, 7)); int o = Rng.Next(0, 7); if (!_low.Contains(_game.Player[o])) Pick(o); if (Now is PaiHands h && h.Allowed) { Set(); return; } } HouseWay(); Set();
        }
    }
}
