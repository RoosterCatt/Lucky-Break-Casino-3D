using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Blackjack;
using Casino.Core.Poker;
using Casino.Core.Training;
using Casino.Core.Training.Live;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>What the two card games on the half-moon table (table_blackjack) share. The felt is 1000 pixels a metre.</summary>
    internal static class HalfMoon
    {
        public const float Y = .8f, CardScale = 1.5f, CardW = CardObj.W * CardScale, CardD = CardObj.D * CardScale;
        public static readonly Vector3 Shoe = new Vector3(.53f, .875f, .47f), Discard = new Vector3(-.5f, .85f, .5f), Tray = new Vector3(0, .815f, .5f);
        /// <summary>The neighbours sit a little back, so that their hands rest on the rail and not on the cards.</summary>
        public static void Chairs(List<Transform> seats) { for (int i = 0; i < seats.Count; i++) if (i != 2) seats[i].localPosition -= seats[i].localRotation * Vector3.forward * (i == 0 || i == 4 ? .1f : .24f); }
        /// <summary>The place before the chair of the player: everything of the player is turned round the middle of the printed arcs by so many degrees.</summary>
        public static float Angle(Station s) { if (s.PlayerSeat == s.Home || s.PlayerSeat >= s.Chairs.Count) return 0; var c = s.Chairs[s.PlayerSeat].localPosition; return Mathf.Clamp(Mathf.Atan2(c.x, Arc - c.z) * Mathf.Rad2Deg, -16, 16); }
        private const float Arc = 1.298f; public static Vector3 Mine(Vector3 v, float angle) { var m = new Vector3(0, 0, Arc); return m + Quaternion.Euler(0, -angle, 0) * (v - m); }
        public static Vector2 Px(Vector3 v) => new Vector2(Px(v.x), Py(v.z));
        public static float Px(float x) => 1050 + x * 1000;
        public static float Py(float z) => 600 - z * 1000;

        public static Vector2 OnScreen(Ui ui, Transform root, float x, float z, float y = Y)
        {
            var v = Stage.Cam.WorldToViewportPoint(root.TransformPoint(new Vector3(x, y, z))); return new Vector2(v.x * ui.W, (1 - v.y) * ui.H);
        }

        /// <summary>A small name plate on the screen, centred.</summary>
        public static void Pill(Ui ui, Vector2 at, string text, Color back, Color ink, float size = 24)
        {
            float w = Ui.Width(text, size, Face.Bold) + 22, h = size + 12; ui.Round(at.x - w / 2, at.y - h / 2, w, h, h / 2, back); ui.Outline(at.x - w / 2, at.y - h / 2, w, h, h / 2, Pal.A(Pal.GoldDark, .9f)); ui.Center(text, at.x, at.y, size, ink, Face.Bold);
        }

        /// <summary>A line of help above the action buttons, kept clear of the chip rail.</summary>
        public static void Hint(Ui ui, string text, bool besideChips = false)
        {
            float w = Ui.Width(text, 26, Face.Bold), cx = besideChips ? Mathf.Max(ui.W / 2, 730 + w / 2) : ui.W / 2; ui.Round(cx - w / 2 - 18, ui.H - 150, w + 36, 40, 20, new Color(0, 0, 0, .55f)); ui.Center(text, cx, ui.H - 130, 26, Pal.Cream, Face.Bold);
        }

        /// <summary>The one button under the table while betting; steps aside when the screen is narrow.</summary>
        public static bool MainButton(Ui ui, string label, bool enabled) => ui.Button(Mathf.Max(ui.W / 2 - 100, 730), ui.H - 96, 200, 66, label, enabled, Lbc.Act.Deal, true);

        /// <summary>A printed line along part of a circle; angles in degrees clockwise from the top.</summary>
        public static void ArcLine(Ui g, float cx, float cy, float r, float from, float to, float thick, Color c)
        {
            int n = Mathf.CeilToInt((to - from) / 2); float step = (to - from) / n; var p = new Vector2(cx + Mathf.Sin(from * Mathf.Deg2Rad) * r, cy - Mathf.Cos(from * Mathf.Deg2Rad) * r);
            for (int i = 1; i <= n; i++) { float a = (from + step * i) * Mathf.Deg2Rad; var q = new Vector2(cx + Mathf.Sin(a) * r, cy - Mathf.Cos(a) * r); g.Line(p.x, p.y, q.x, q.y, thick, c); p = q; }
        }
    }

    /// <summary>Blackjack on the three rule sets of the 2D game: one or two boxes, split, double, insurance, surrender, and a Hi-Lo count to learn with.</summary>
    [Game("blackjack", "Blackjack")]
    public sealed partial class Blackjack : Station
    {
        private const float BoxX = .13f, BetZ = -.305f, CardZ = -.13f, DealerZ = .30f; private int MaxBet => Floors.HighestBet(Plot);

        private sealed class Row { public int Seat; public readonly List<int> Codes = new List<int>(); public readonly List<CardObj> Cards = new List<CardObj>(); public ChipStack Chips, Extra; public float X, Width = HalfMoon.CardW; public int Circle, Place; /* the chair whose circle the hand lies in */ public bool Doubled, FromSplit, Surrendered; public string Outcome; public Color Tone; }

        /// <summary>The random numbers of the shoe; a demo swaps in a seed to get a certain deal for a picture.</summary>
        private sealed class Dice : IRng { public IRng Use; public int Next(int a, int b) => (Use ?? Session.Rng).Next(a, b); public double NextDouble() => (Use ?? Session.Rng).NextDouble(); }

        private BlackjackRules _rules; private Casino.Core.Blackjack.Shoe _shoe; private BlackjackGame _game; private readonly Dice _dice = new Dice(); private LiveCountSession _count;
        private Felt _felt; private Bets _bets; private GameObject _glow; private readonly List<Row> _rows = new List<Row>(); private readonly List<CardObj> _dealer = new List<CardObj>(); private readonly List<ChipStack> _stacks = new List<ChipStack>(); private ChipStack _insurance;
        private readonly Dictionary<CardObj, (Vector3, Quaternion)> _to = new Dictionary<CardObj, (Vector3, Quaternion)>();
        private bool _open, _over, _holeUp, _hurry, _showCount; private int _gen; private string _summary;
        private static int _doubles, _splits, _insured, _surrenders, _maxHands;

        public override string Info => _rules.Name + ": blackjack pays " + Pays;
        private string Pays => _rules.BlackjackPays3To2 ? "3 to 2" : "6 to 5";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { From((new Vector3(0, 1.5f, -.9f), new Vector3(0, .8f, -.07f)), .5f), (new Vector3(0, 2f, -.48f), new Vector3(0, .8f, -.09f)) };
        public override bool CanLeave => !_open && (!Busy || Net != null); // at a shared table the others go on without me

        public override void Build()
        {
            var presets = BlackjackRules.Presets; _rules = presets[Math.Abs(Plot.variant) % presets.Count];
            var table = Kit.Model("table_blackjack", Root); HalfMoon.Chairs(Seats(table, "stool", Pal.Hex("#5A1522"))); PlayerSeat = 2; SeatHeight = .62f;
            NewShoe(); _count = new LiveCountSession(CountSystem.HiLo, _rules.DeckCount);
            _felt = new Felt(this, 2.1f, 1.2f, HalfMoon.Y, 0, 0, 1000); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); Paint();
            _bets = new Bets(this, _felt);
            for (int i = 0; i < 2; i++) { var s = _bets.Add(i == 0 ? "left" : "right", HalfMoon.Px(i == 0 ? -BoxX : BoxX) - 66, HalfMoon.Py(BetZ) - 66, 132, 132, "Bet $1 to " + Session.Money(MaxBet), true); s.Max = (decimal)MaxBet; }
            _glow = Kit.Flat(Root, Kit.Clear(new Color(1, .8f, .3f, .75f), Shapes.Soft.texture), "turn"); _glow.SetActive(false);
            AddDealer(Marker(table, "dealer", new Vector3(0, 0, .9f)));
        }

        /// <summary>The true count of this shoe now, for the eyes of the house.</summary>
        public static double? TrueNow(Station s) => s is Blackjack b ? b.Net == null ? b._count?.TrueCount : b.Net.State != null && b.Net.State.Numbers.Count >= 4 ? True(b.Net.State, b._rules.DeckCount) : (double?)null : null;
        private void NewShoe() { _shoe = new Casino.Core.Blackjack.Shoe(_rules.DeckCount, _rules.ReshuffleThreshold); _game = new BlackjackGame(_rules, _shoe, _dice); }

        private float _turn, _painted; private Vector3 Mine(Vector3 v) => HalfMoon.Mine(v, _turn);
        protected override void OnSit() { _turn = HalfMoon.Angle(this); for (int i = 0; i < 2; i++) _bets.Shift(_bets.Spots[i], HalfMoon.Px(BetAt(i == 0 ? -BoxX : BoxX))); if (_slots) Arrange(); Circles(); if (Net == null) OwnSit(); }
        private List<(float x, float r)> _circles = new List<(float, float)> { (-BoxX, 66), (BoxX, 66) };
        /// <summary>One betting circle under every hand: after a split there are more, and they lie closer together.</summary>
        private void Circles()
        {
            if (_slots) return; var now = new List<(float x, float r)>(); for (int c = 0; c < 2; c++)
            {
                var l = _rows.Where(r => r.Circle == c).ToList(); if (l.Count == 0) { float x = c == 0 ? -BoxX : BoxX; if (!_rows.Any(r => Mathf.Abs(r.X - x) < .14f)) now.Add((x, 66)); } else if (l.Count == 1) now.Add((l[0].X, 66)); else foreach (var r in l) now.Add((r.X, Mathf.Min(66, r.Width * 500 + 4)));
            }
            if (now.Count == _circles.Count && now.Zip(_circles, (a, b) => Mathf.Abs(a.x - b.x) < .001f && Mathf.Abs(a.r - b.r) < .5f).All(q => q) && Mathf.Abs(_turn - _painted) < .01f) return; _circles = now; _painted = _turn; Paint();
        }
        private void Paint()
        {
            string cloth = new[] { "#0D5638", "#0F3F5C", "#5E1626" }[Math.Abs(Plot.variant) % 3];
            _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex(cloth)), g =>
            {
                g.Sprite(Shapes.Soft, -100, -150, g.W + 200, g.H + 250, new Color(1, 1, .9f, .10f));
                Color gold = Pal.Gold, cream = Pal.A(Pal.Cream, .92f);
                g.Center("LUCKY BREAK  ·  " + _rules.Name.ToUpperInvariant(), 1050, 197, 36, gold, Face.Serif);
                const float r = 1150;
                g.Arc("BLACKJACK PAYS " + Pays.ToUpperInvariant(), 1050, 452 - r, r, 180, 62, gold, Face.Serif, true);
                g.Arc(_rules.DealerHitsSoft17 ? "Dealer hits soft 17" : "Dealer stands on all 17s", 1050, 517 - r, r, 180, 34, cream, Face.Bold, true);
                HalfMoon.ArcLine(g, 1050, 565 - r, r, 158, 202, 4, Pal.A(gold, .8f)); HalfMoon.ArcLine(g, 1050, 633 - r, r, 158, 202, 4, Pal.A(gold, .8f));
                g.Arc("INSURANCE PAYS 2 TO 1", 1050, 598 - r, r, 180, 38, cream, Face.Serif, true);
                if (_slots) { PaintSlots(g, gold, cream); return; } foreach (var (x, r2) in _circles) { var at = HalfMoon.Px(BetAt(x)); float px = at.x, py = at.y; g.Circle(px, py, r2, new Color(0, 0, 0, .18f)); g.Ring(px, py, r2 + 2, gold); g.Center("BET", px, py, 26, Pal.A(gold, .6f), Face.Serif); }
                g.Center("Two circles, two hands", 1050, 1035, 28, Pal.A(cream, .75f), Face.Text);
                if (_turn > -5) { g.Center("BETS", 455, 470, 30, gold, Face.Serif); g.Center("$1 to " + Session.Money(MaxBet), 455, 512, 34, cream, Face.Bold); } if (_turn < 5) {
                g.Center(_rules.DeckCount == 1 ? "1 DECK" : _rules.DeckCount + " DECKS", 1645, 470, 30, gold, Face.Serif); g.Center(_rules.SurrenderAllowed ? "Surrender allowed" : "No surrender", 1645, 512, 30, cream, Face.Bold); }
            });
        }

        // ---- the table is cleared

        private void Tidy(bool slide = false)
        {
            _gen++;
            foreach (var c in _rows.SelectMany(r => r.Cards).Concat(_dealer))
            {
                if (slide && !Fast) { Move(c.T, HalfMoon.Discard, CardObj.Rot(0, false), .35f, .08f); Side(Gone(c.Go, .36f)); }
                else Object.Destroy(c.Go);
            }
            foreach (var s in _stacks) s.Destroy(); _stacks.Clear(); _rows.Clear(); Circles(); _dealer.Clear(); _to.Clear(); _insurance = null; _over = _holeUp = false; _summary = null; _glow.SetActive(false); Hud.Quiet();
        }
        private static IEnumerator Gone(GameObject go, float after) { yield return after; if (go != null) Object.Destroy(go); }
        private void Abandon() { Tidy(); _open = false; _game.Reset(); _bets.Sweep(); }
        protected override decimal AtRisk => Shared_ ? _open ? MySeat?.Stake ?? 0 : 0 : _game.CommittedStake; protected override decimal Laid => _bets.Total;
        protected override void OnLeave() { _bets.Clear(); if (Net == null) { OwnLeave(); Abandon(); } else { _open = _go = _same = false; _summary = null; } }

        // ---- dealing

        private float Wait(float seconds) => _hurry ? seconds * .35f : seconds;

        private void Slide(CardObj c, Vector3 at, Quaternion turn, float arc = .03f)
        {
            if (_to.TryGetValue(c, out var t) && t.Item1 == at && t.Item2 == turn) return; _to[c] = (at, turn); Move(c.T, at, turn, _hurry ? .2f : .34f, arc);
        }

        private Vector2 Seen(Ui ui, float x, float z) { var p = Mine(new Vector3(x, HalfMoon.Y, z)); return HalfMoon.OnScreen(ui, Root, p.x, p.z); }
        private void Layout() { Place(); Circles(); }
        private ChipStack Stack(Vector3 at, decimal amount) { var s = new ChipStack(Root, at, 1.25f); s.Set(Math.Floor(amount)); _stacks.Add(s); return s; }
        private Vector3 BetAt(float x) => Mine(new Vector3(x, HalfMoon.Y + .001f, BetZ));

        /// <summary>Puts every hand, its cards and its chips where they belong: side by side, the two boxes apart.</summary>
        private void Place()
        {
            if (_slots) { PlaceSlots(); return; }
            float dx = .031f, gap = .042f;
            float Of(Row r) => r.Doubled ? HalfMoon.CardD + .008f : HalfMoon.CardW + Math.Max(0, r.Cards.Count - 1) * dx;
            float Group(int circle) { var l = _rows.Where(r => r.Circle == circle).ToList(); return l.Count == 0 ? 0 : l.Sum(Of) + gap * (l.Count - 1); }
            if (Group(0) + Group(1) > .66f) { dx = .022f; gap = .014f; }
            float wide = Mathf.Max(Group(0), Group(1)); if (_rows.Count > 0) _turn = HalfMoon.Angle(this) * Mathf.Clamp01((.8f - wide) / .42f); /* many hands after splits need the middle of the table */
            float g0 = Group(0), g1 = Group(1); bool both = g0 > 0 && g1 > 0;
            for (int circle = 0; circle < 2; circle++)
            {
                float g = circle == 0 ? g0 : g1; if (g <= 0) continue; int side = circle == 0 ? -1 : 1;
                float centre = side * (both ? Math.Max(BoxX, g / 2 + .022f) : BoxX); if (!both) centre = Mathf.Clamp(centre, -(.74f - g / 2), .74f - g / 2);
                float left = centre - g / 2;
                foreach (var r in _rows.Where(x => x.Circle == circle))
                {
                    r.Width = Of(r); r.X = left + r.Width / 2; left += r.Width + gap;
                    int plain = r.Doubled && r.Cards.Count > 2 ? 2 : r.Cards.Count; float first = r.X - (plain - 1) * dx / 2;
                    for (int j = 0; j < r.Cards.Count; j++)
                    {
                        bool across = j >= plain; var at = new Vector3(across ? r.X : first + j * dx, HalfMoon.Y + .0015f + j * .001f, across ? CardZ - .04f : CardZ + j * .011f); Slide(r.Cards[j], Mine(at), CardObj.Rot((across ? 90 : 0) - _turn, true));
                    }
                    var chips = BetAt(r.X); if (r.Chips != null && r.Chips.Tr.localPosition != chips) Move(r.Chips.Tr, chips, null, .3f, .02f); if (r.Extra != null) Move(r.Extra.Tr, chips + Quaternion.Euler(0, -_turn, 0) * new Vector3(.047f, 0, -.012f), null, .3f, .04f);
                }
            }
        }

        private CardObj FromShoe(Card card)
        {
            var c = new CardObj(Root, card, HalfMoon.CardScale); c.T.localPosition = HalfMoon.Shoe; c.T.localRotation = CardObj.Rot(-20, false); Dealer?.Gesture(); Say("card_deal"); return c;
        }

        private IEnumerator ToRow(int i, Card card)
        {
            _rows[i].Cards.Add(FromShoe(card)); Layout(); _count.Observe(card); yield return Wait(.3f);
        }

        private void LayDealer()
        {
            for (int j = 0; j < _dealer.Count; j++) Slide(_dealer[j], new Vector3((j - (_dealer.Count - 1) / 2f) * (HalfMoon.CardW + .008f), HalfMoon.Y + .0015f, DealerZ), CardObj.Rot(0, j != 1 || _holeUp), j == 1 && _holeUp ? .09f : .03f);
        }

        private IEnumerator ToDealer(Card card)
        {
            _dealer.Add(FromShoe(card)); LayDealer(); if (_dealer.Count != 2 || _holeUp) _count.Observe(card); yield return Wait(.32f);
        }

        private void Deal()
        {
            var boxes = _bets.Spots.Select((s, i) => (circle: i, bet: s.Amount)).Where(b => b.bet > 0).ToList(); if (boxes.Count == 0 || _open) return;
            _bets.Remember(); Tidy(); _open = true; _hurry = false; Run(Opening(boxes, _gen));
        }

        private IEnumerator Opening(List<(int circle, decimal bet)> boxes, int gen)
        {
            if (_shoe.ShouldShuffleForNewRound) { _count.NewShoe(); Say("card_shuffle"); if (_rules.DeckCount > 1) Hud.Toast("The dealer shuffles a new shoe"); yield return Wait(.6f); if (gen != _gen) yield break; }
            if (GuestMob.WantsShuffle(Plot.id)) { NewShoe(); _count.NewShoe(); Say("card_shuffle"); yield return Wait(1.2f); if (gen != _gen) yield break; }
            GuestMob.Opening(boxes.Sum(b => b.bet), _count.TrueCount, _showCount);
            _game.Reset(); _game.Start(boxes.Select(b => b.bet).ToList()); _dice.Use = null;
            foreach (var (circle, bet) in boxes) _rows.Add(new Row { Circle = circle, X = circle == 0 ? -BoxX : BoxX, Chips = Stack(BetAt(circle == 0 ? -BoxX : BoxX), bet) });
            _bets.Sweep();
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < boxes.Count; i++) { yield return ToRow(i, _game.Hands[i].Cards[pass]); if (gen != _gen) yield break; }
                yield return ToDealer(_game.Dealer.Cards[pass]); if (gen != _gen) yield break;
            }
            yield return Wait(.15f); if (gen != _gen) yield break;
            if (_game.Phase == BlackjackPhase.Complete) yield return Ending(gen);
        }

        private void Insure(bool take) { _hurry = false; Run(Insuring(take, _gen)); }
        private IEnumerator Insuring(bool take, int gen)
        {
            _game.TakeInsurance(take);
            if (take) { _insured++; _insurance = Stack(Mine(new Vector3(0, HalfMoon.Y + .001f, .002f)), _game.InsuranceBet); Say("chip_place"); yield return Wait(.45f); if (gen != _gen) yield break; }
            if (_game.Phase == BlackjackPhase.Complete) { yield return Ending(gen); yield break; }
            Hud.Toast("The dealer does not have blackjack");
            if (take) { Sweep(_insurance, HalfMoon.Tray); _insurance = null; yield return Wait(.3f); }
        }

        /// <summary>Chips go to the dealer's tray and are gone.</summary>
        private void Sweep(ChipStack s, Vector3 to) { if (s == null) return; Move(s.Tr, to, null, .4f, .08f); Say("chip_slide", .6f); if (Fast) s.Set(0); else Side(Gone(s.Go, .42f)); }

        private void Act(BlackjackAction a) { _hurry = false; Run(Acting(a, _gen)); }
        private IEnumerator Acting(BlackjackAction a, int gen)
        {
            int i = _game.CurrentHandIndex; var row = _rows[i];
            if (a == BlackjackAction.Split)
            {
                var second = new Row { Circle = row.Circle, FromSplit = true, X = row.X }; row.FromSplit = true; second.Cards.Add(row.Cards[1]); row.Cards.RemoveAt(1); _rows.Insert(i + 1, second); _game.Act(a); _splits++; _maxHands = Math.Max(_maxHands, _game.Hands.Count);
                second.Chips = Stack(row.Chips.Tr.localPosition, _game.Hands[i + 1].Bet); Say("chip_place"); Layout(); yield return Wait(.4f); if (gen != _gen) yield break;
                yield return ToRow(i, _game.Hands[i].Cards[1]); if (gen != _gen) yield break; yield return ToRow(i + 1, _game.Hands[i + 1].Cards[1]);
            }
            else
            {
                decimal before = _game.Hands[i].Bet; _game.Act(a); var hand = _game.Hands[i];
                if (a == BlackjackAction.Double) { _doubles++; row.Doubled = true; row.Extra = Stack(HalfMoon.Tray, hand.Bet - before); row.Extra.Tr.localPosition = BetAt(row.X) + new Vector3(0, 0, -.14f); Say("chip_place"); Layout(); yield return Wait(.3f); if (gen != _gen) yield break; }
                if (a == BlackjackAction.Surrender) { _surrenders++; row.Surrendered = true; }
                if (a == BlackjackAction.Hit || a == BlackjackAction.Double) yield return ToRow(i, hand.Cards[hand.Cards.Count - 1]); else yield return Wait(.15f);
            }
            if (gen != _gen) yield break;
            if (_game.Phase == BlackjackPhase.Complete) yield return Ending(gen);
        }

        private IEnumerator Ending(int gen)
        {
            var result = _game.Settle(); _glow.SetActive(false); yield return Wait(.25f); if (gen != _gen) yield break;
            _holeUp = true; LayDealer(); _count.Observe(_game.Dealer.Cards[1]); Say("card_flip"); Dealer?.Gesture(); yield return Wait(.6f); if (gen != _gen) yield break;
            for (int j = 2; j < _game.Dealer.Cards.Count; j++) { yield return ToDealer(_game.Dealer.Cards[j]); if (gen != _gen) yield break; yield return Wait(.2f); if (gen != _gen) yield break; }
            Dealer?.Gesture(1);
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i]; var h = result.Hands[i]; decimal net = h.Returned - h.Bet; string money = (net > 0 ? "+" : "") + Session.Money(net);
                r.Outcome = h.Outcome == HandOutcome.Blackjack ? "BLACKJACK " + money : h.Outcome == HandOutcome.Win ? "WIN " + money : h.Outcome == HandOutcome.Push ? "PUSH" : h.Outcome == HandOutcome.Surrender ? "SURRENDER " + money : "LOSE " + money;
                r.Tone = net > 0 ? Pal.Win : net < 0 ? Pal.Lose : Pal.Cream;
                if (net > 0) { var pay = Stack(HalfMoon.Tray, net); Move(pay.Tr, BetAt(r.X) + Quaternion.Euler(0, -_turn, 0) * new Vector3(-.047f, 0, -.012f), null, .45f, .1f); }
                else if (net < 0)
                {
                    Sweep(r.Extra, HalfMoon.Tray); r.Extra = null;
                    if (h.Returned > 0) { r.Chips.Set(Math.Floor(h.Returned)); Sweep(Stack(BetAt(r.X), h.Bet - Math.Floor(h.Returned)), HalfMoon.Tray); } else { Sweep(r.Chips, HalfMoon.Tray); r.Chips = null; }
                }
            }
            if (result.InsuranceReturned > 0 && _insurance != null) { var pay = Stack(HalfMoon.Tray, result.InsuranceReturned - result.InsuranceBet); Move(pay.Tr, Mine(new Vector3(.06f, HalfMoon.Y + .001f, .002f)), null, .45f, .1f); }
            bool dealerNatural = _game.Dealer.IsBlackjack;
            _summary = dealerNatural ? "Dealer has blackjack" : _game.Dealer.IsBust ? "Dealer busts" : "Dealer has " + _game.Dealer.Total;
            if (result.InsuranceTaken) _summary += result.InsuranceReturned > 0 ? ". Insurance pays " + Session.Money(result.InsuranceReturned - result.InsuranceBet) : ". Insurance lost";
            _open = false; _over = true; Finish(result.TotalStaked, result.TotalReturned);
            if (Fast && Rounds % 100 == 0) Debug.Log($"SOAK note {Plot.id} ({_rules.Name}) after {Rounds} rounds; all blackjack tables together: doubles {_doubles}, splits {_splits}, insurance {_insured}, surrenders {_surrenders}, most hands {_maxHands}");
            yield return Wait(.5f);
        }

        // ---- the player

        private bool MayPay(decimal more) => CanBet(_game.CommittedStake) >= more;
        private List<BlackjackAction> Choices()
        {
            var l = _game.ActionOptions().ToList(); var h = _game.CurrentHand; if (h != null && !MayPay(h.Bet)) l.RemoveAll(a => a == BlackjackAction.Double || a == BlackjackAction.Split); return l;
        }
        private void NextRound() { Tidy(true); }
        private void SameBet() { NextRound(); _bets.Repeat(); Deal(); }

        public override void Play(Ui ui, float dt)
        {
            if (Shared_) { NetPlay(ui); return; } Plates(ui); CountPanel(ui);
            if (Busy) { if (ui.Key(Lbc.Act.Deal)) _hurry = true; return; }
            if (_over)
            {
                HalfMoon.Hint(ui, _summary);
                int k = ui.Actions(("New round", true, Lbc.Act.Deal), ("Same bet", _bets.CanRepeat, Lbc.Act.Repeat)); if (k == 0) NextRound(); else if (k == 1) SameBet();
            }
            else if (!_open)
            {
                Chips.Draw(ui); _bets.Update(ui); _bets.Bar(ui);
                if (HalfMoon.MainButton(ui, "Deal", _bets.Total > 0 && _bets.Total <= Session.ToBet)) Deal();
                else if (_bets.Total == 0) HalfMoon.Hint(ui, "Pick a chip and click a betting circle", true);
            }
            else if (_game.Phase == BlackjackPhase.InsuranceDecision)
            {
                HalfMoon.Hint(ui, "The dealer shows an ace. Insurance pays 2 to 1.");
                int k = ui.Actions(("No insurance", true, Lbc.Act.Deal), ("Insure " + Session.Money(_game.InsuranceBet), MayPay(_game.InsuranceBet), Lbc.Act.BjInsurance)); if (k >= 0) Insure(k == 1);
            }
            else if (_game.Phase == BlackjackPhase.PlayerActions)
            {
                if (_rows.Count > 1) HalfMoon.Hint(ui, "Your turn: hand " + (_game.CurrentHandIndex + 1) + " of " + _rows.Count);
                var can = Choices(); var list = new List<(string, bool, Act)> { ("Hit", can.Contains(BlackjackAction.Hit), Lbc.Act.Deal), ("Stand", can.Contains(BlackjackAction.Stand), Lbc.Act.BjStand), ("Double", can.Contains(BlackjackAction.Double), Lbc.Act.BjDouble), ("Split", can.Contains(BlackjackAction.Split), Lbc.Act.BjSplit) };
                if (_rules.SurrenderAllowed) list.Add(("Surrender", can.Contains(BlackjackAction.Surrender), Lbc.Act.BjSurrender));
                int k = ui.Actions(list.ToArray()); if (k >= 0) Act(new[] { BlackjackAction.Hit, BlackjackAction.Stand, BlackjackAction.Double, BlackjackAction.Split, BlackjackAction.Surrender }[k]);
            }
        }

        /// <summary>Total of the cards that can be seen.</summary>
        private static (int total, bool soft) CardTotal(IEnumerable<CardObj> cards)
        {
            int total = 0, aces = 0; foreach (var c in cards) { int v = BlackjackHand.BlackjackValue(c.Card.Value); total += v; if (v == 11) aces++; }
            while (total > 21 && aces > 0) { total -= 10; aces--; }
            return (total, aces > 0);
        }
        private static string TotalText(int n, int total, bool soft, bool split) => n == 2 && total == 21 && !split ? "BLACKJACK" : total > 21 ? "Bust " + total : soft && total < 21 ? "Soft " + total : total.ToString();

        /// <summary>The totals beside the hands, the turn marker and the results.</summary>
        private void Plates(Ui ui)
        {
            if (_slots) { SlotPlates(ui); DealerPlate(ui); return; }
            bool turn = Shared_ ? !Busy && State != null && Turning(State) != null : _open && !Busy && _game.Phase == BlackjackPhase.PlayerActions; int hand = Shared_ ? State?.TurnHand ?? -1 : _game.CurrentHandIndex;
            if (_glow.activeSelf != turn) _glow.SetActive(turn);
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i]; if (r.Cards.Count == 0) continue; var (total, soft) = CardTotal(r.Cards); bool now = turn && i == hand;
                var at = Seen(ui, r.X, -.232f); string text = r.Surrendered ? "Surrender" : TotalText(r.Cards.Count, total, soft, r.FromSplit);
                HalfMoon.Pill(ui, at, text, now ? Pal.Gold : Pal.Glass, now ? Pal.Ink : total > 21 ? Pal.Lose : Pal.Cream, now ? 28 : 23);
                if (now) { _glow.transform.localPosition = Mine(new Vector3(r.X, HalfMoon.Y + .0012f, CardZ + .01f)); _glow.transform.localRotation = Quaternion.Euler(0, -_turn, 0); _glow.transform.localScale = new Vector3(r.Width + .12f, 1, HalfMoon.CardD + .11f); }
                if (r.Outcome != null) { var o = Seen(ui, r.X, BetZ - .068f); o.y += _rows.Count > 3 && i % 2 == 1 ? 34 : 0; HalfMoon.Pill(ui, o, r.Outcome, Pal.Glass, r.Tone, _rows.Count > 4 ? 19 : 23); }
            }
            DealerPlate(ui);
        }
        private void DealerPlate(Ui ui)
        {
            if (_dealer.Count > 0)
            {
                var shown = _dealer.Where((c, j) => j != 1 || _holeUp).ToList(); var (total, soft) = CardTotal(shown); var at = HalfMoon.OnScreen(ui, Root, -(_dealer.Count * (HalfMoon.CardW + .008f)) / 2 - .02f, DealerZ);
                string text = "Dealer " + (!_holeUp ? "shows " + (soft && total == 11 ? "an ace" : total.ToString()) : total > 21 ? "bust " + total : shown.Count == 2 && total == 21 ? "blackjack" : TotalText(shown.Count, total, soft, false).ToLowerInvariant()); at.x -= Ui.Width(text, 24, Face.Bold) / 2 + 14; HalfMoon.Pill(ui, at, text, Pal.Glass, Pal.Cream);
            }
        }

        private void CountPanel(Ui ui)
        {
            if (ui.Button(ui.W - 206, 92, 180, 48, _showCount ? "Hide count" : "Count", true, Lbc.Act.BjCount)) _showCount = !_showCount;
            if (!_showCount) return;
            float x = ui.W - 306, y = 156; ui.Panel(x, y, 280, 196); ui.Text("Hi-Lo count", x + 20, y + 12, 26, Pal.Gold, 0, Face.Serif);
            void Line(int row, string name, string value) { ui.Text(name, x + 20, y + 58 + row * 34, 22, Pal.Dim); ui.Text(value, x + 260, y + 56 + row * 34, 26, Pal.Cream, 1, Face.Digits); }
            Line(0, "Running count", _count.RunningCount.ToString("+0;-0;0")); Line(1, "True count", _count.TrueCount.ToString("+0.0;-0.0;0.0")); Line(2, "Decks left", _count.DecksRemaining.ToString("0.0"));
            ui.Text(_rules.DeckCount == 1 ? "Shuffled every round" : _missed > 0 ? _missed + " cards you did not see" : "2 to 6 is +1, 10 to ace is -1", x + 20, y + 164, 18, Pal.Dim);
        }

        // ---- pictures and tests

        /// <summary>Finds a shuffle that gives the wanted situation and uses it for the next deal. For pictures only.</summary>
        private void Rig(Func<BlackjackGame, bool> wanted, params decimal[] bets)
        {
            for (int seed = 1; seed < 40000; seed++)
            {
                var g = new BlackjackGame(_rules, new Casino.Core.Blackjack.Shoe(_rules.DeckCount, _rules.ReshuffleThreshold), new SeededRng(seed)); g.Start(bets);
                if (!wanted(g)) continue; NewShoe(); _dice.Use = new SeededRng(seed); return;
            }
        }

        public override void Demo(int step)
        {
            if (Net == null) _demo = true; _own = null; if (_slots) { _slots = false; Arrange(); } Abandon(); _showCount = step == 5;
            void Put(decimal a, decimal b) { _bets.Put("left", a); _bets.Put("right", b); }
            if (step == 0) { Put(25, 10); return; }
            bool Turn(BlackjackGame g) => g.Phase == BlackjackPhase.PlayerActions && g.Hands.All(h => !h.IsBlackjack) && g.Dealer.Cards[0].Rank != Rank.Ace;
            if (step == 4) { Put(25, 10); Rig(g => g.Phase == BlackjackPhase.InsuranceDecision && g.Hands.All(h => !h.IsBlackjack), 25, 10); Deal(); return; }
            bool splits = step == 3 || step == 6 || step == 7;
            var bets = step == 7 ? new decimal[] { 10, 10 } : splits ? new decimal[] { 25 } : new decimal[] { 25, 10 }; Put(bets[0], bets.Length > 1 ? bets[1] : 0);
            if (splits) Rig(g => { if (!Turn(g)) return false; while (g.Phase == BlackjackPhase.PlayerActions && g.ActionOptions().Contains(BlackjackAction.Split)) g.Act(BlackjackAction.Split); return g.Hands.Count >= (step == 7 ? 5 : 3) && g.Phase == BlackjackPhase.PlayerActions; }, bets);
            else Rig(Turn, bets);
            if (step == 1 || step == 5) { Deal(); return; }
            if (step == 8 || step == 9) { var b2 = _bets.Spots.Select((s, i) => (i, s.Amount)).ToList(); _bets.Remember(); Tidy(); _open = true; Run(First(b2, step == 8 ? BlackjackAction.Double : BlackjackAction.Surrender, _gen)); return; }
            var boxes = _bets.Spots.Select((s, i) => (i, s.Amount)).Where(b => b.Amount > 0).ToList(); _bets.Remember(); Tidy(); _open = true; Run(Script(boxes, splits, step != 3 && step != 7, _gen));
        }

        /// <summary>Plays a rigged round by itself: split while it can, then (if asked) finish the hands.</summary>
        private IEnumerator Script(List<(int, decimal)> boxes, bool split, bool finish, int gen)
        {
            yield return Opening(boxes, gen); if (gen != _gen) yield break;
            while (split && _game.Phase == BlackjackPhase.PlayerActions && Choices().Contains(BlackjackAction.Split)) { yield return Acting(BlackjackAction.Split, gen); if (gen != _gen) yield break; }
            while (finish && _game.Phase == BlackjackPhase.PlayerActions)
            {
                var a = _game.CurrentHand.Total >= 12 ? BlackjackAction.Stand : split && Choices().Contains(BlackjackAction.Double) ? BlackjackAction.Double : BlackjackAction.Hit;
                yield return Acting(a, gen); if (gen != _gen) yield break;
            }
        }

        private IEnumerator First(List<(int, decimal)> boxes, BlackjackAction a, int gen)
        {
            yield return Opening(boxes, gen); if (gen != _gen) yield break; if (Choices().Contains(a)) yield return Acting(a, gen);
        }

        public override void AutoPlay()
        {
            if (Shared_) { NetAuto(); return; }
            if (_over) { NextRound(); return; }
            if (!_open)
            {
                decimal a = Rng.Next(1, 21), b = Rng.Next(0, 3) == 0 ? Rng.Next(1, 21) : 0; if (a + b > Session.ToBet) { a = Math.Floor(Session.ToBet); b = 0; }
                _bets.Put("left", a); _bets.Put("right", b); Deal(); return;
            }
            if (_game.Phase == BlackjackPhase.InsuranceDecision) { Insure(Rng.Next(0, 2) == 0 && MayPay(_game.InsuranceBet)); return; }
            if (_game.Phase != BlackjackPhase.PlayerActions) return;
            var can = Choices(); int total = _game.CurrentHand.Total;
            if (can.Contains(BlackjackAction.Split) && Rng.Next(0, 10) < 9) Act(BlackjackAction.Split);
            else if (can.Contains(BlackjackAction.Surrender) && Rng.Next(0, 12) == 0) Act(BlackjackAction.Surrender);
            else if (can.Contains(BlackjackAction.Double) && Rng.Next(0, 8) == 0) Act(BlackjackAction.Double);
            else Act(total < 12 || total < 17 && Rng.Next(0, 2) == 0 ? BlackjackAction.Hit : BlackjackAction.Stand);
        }
    }
}
