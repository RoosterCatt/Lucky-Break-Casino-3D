using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Blackjack;
using Casino.Core.Poker;
using Casino.Core.Training;
using Casino.Net;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>
    /// Blackjack with friends: one shoe and one dealer at the host (SharedBlackjack). This side never decides anything: it compares what lies here with what the host
    /// says and plays the missing step (a card, a split, the dealer's hand), one after the other. So it is the same whether somebody plays, watches, comes late or missed a state.
    /// Alone at the table there are two circles before the chair; with company, friends or guests of the house, every chair has its own circle and the second one is that of a free chair.
    /// </summary>
    public sealed partial class Blackjack : ITurnGame
    {
        private const float CardT = .608f, BetT = .754f;
        private bool _slots, _seenBets, _go, _same; private int _netRound = -1, _shoeNo = -1, _acted = -1, _missed; private double _trueStart; private readonly ChipStack[] _laid = new ChipStack[8], _ins = new ChipStack[8];
        /// <summary>What was dealt in each round as this screen showed it, for the tests.</summary>
        public static Action<string, int, string> Shown;

        /// <summary>The host's tables, for the tests.</summary>
        internal static readonly Dictionary<string, SharedBlackjack> Hosted = new Dictionary<string, SharedBlackjack>(); internal static bool TestBet(Station s, decimal m) { var b = (Blackjack)s; if (b.Busy || b._bets.Total > 0 && b._go) return false; if (b._bets.Total == 0) b._bets.Put("left", m); if (b._company) b.Ready(); else b._go = true; return true; }
        public SharedTable NetMake(string id) => Hosted[id] = new SharedBlackjack(id, _rules, Mathf.Clamp(Chairs.Count, 1, 5)) { Patient = true };
        private static (int, int) Code(Spot s) => (s.Id == "left" ? 0 : 1, 0);
        public void NetMine(Dictionary<(int a, int b), decimal> into) => NetBets.Mine(_bets, Code, into);
        public void NetFix(SeatState mine, TableState s) => NetBets.Fix(_bets, Code, mine);
        public (Vector3 at, float room)? NetSpot(int a, int b) => null; // the chips of the others lie in their own circles, drawn here
        public void NetStart(TableState s) { }
        public void NetClean() { Tidy(); Lay(null); _open = _go = _same = _seenBets = false; _netRound = _shoeNo = -1; NewShoe(); _count.NewShoe(); if (_slots) { _slots = false; Paint(); } }

        // ---- places: a chair has a direction from the dealer, t = how far out (0 the dealer, 1 the edge)

        private static float Yaw(int seat) { float a = (seat - 2) * 31 * Mathf.Deg2Rad; return Mathf.Atan2(-1.05f * Mathf.Sin(a), 1.2f * Mathf.Cos(a)) * Mathf.Rad2Deg; }
        private static Vector3 At(int seat, float t, float side = 0, float y = HalfMoon.Y + .001f) { float a = (seat - 2) * 31 * Mathf.Deg2Rad; return new Vector3(1.05f * Mathf.Sin(a) * t, y, .6f - 1.2f * Mathf.Cos(a) * t) + Quaternion.Euler(0, Yaw(seat), 0) * new Vector3(side, 0, 0); }
        private static Vector3 In(int seat, float d) => Quaternion.Euler(0, Yaw(seat), 0) * new Vector3(0, 0, d);
        private int Me => Seated ? PlayerSeat : -1;

        private void Arrange() { if (_bets == null) return; _bets.Spots[1].Hidden = _slots && _second < 0; /* no free chair, no second circle: it must not be hit beside the table either */ if (!_slots) { for (int i = 0; i < 2; i++) _bets.Shift(_bets.Spots[i], HalfMoon.Px(BetAt(i == 0 ? -BoxX : BoxX))); } else { _bets.Shift(_bets.Spots[0], HalfMoon.Px(At(Mathf.Max(0, Me), BetT))); if (_second < 0) _bets.Put("right", 0); _bets.Shift(_bets.Spots[1], _second < 0 ? new Vector2(-900, -900) : HalfMoon.Px(At(_second, BetT))); } }
        /// <summary>With guests at the table the second circle is the nearest one of a free chair.</summary>
        private void SecondCircle(TableState s) { int k = _company || !Seated ? -1 : SharedBlackjack.Second(s.Seats, Me, true); if (k == _second) return; _second = k; if (_slots) Arrange(); }
        /// <summary>Alone: the table as in single player. With company, or seen from outside: a circle for every chair. Only changes while no cards lie there.</summary>
        private void Mode(TableState s, SeatState mine)
        {
            if (Seated && mine == null) return; bool others = false; for (int k = 0; k < s.Seats.Count; k++) others |= s.Seats[k].Player != 0 && k != Me; _company = others || !Seated; for (int k = 0; k < s.Seats.Count; k++) others |= s.Seats[k].Bot; _guests = s.Seats.Any(x => x.Bot); bool want = !Seated || others; if (Seated && want && _slots) SecondCircle(s); if (want == _slots) return;
            _slots = want; _second = -1; if (want && Seated) SecondCircle(s); Arrange(); Paint();
        }
        private void PaintSlots(Ui g, Color gold, Color cream) { int n = State?.Seats.Count ?? Chairs.Count; for (int k = 0; k < n; k++) { var p = HalfMoon.Px(At(k, BetT)); g.Circle(p.x, p.y, 60, new Color(0, 0, 0, .18f)); g.Ring(p.x, p.y, 62, gold); } g.Center("$1 to " + Session.Money(MaxBet), 690, 330, 26, cream, Face.Bold); g.Center((_rules.DeckCount == 1 ? "1 deck" : _rules.DeckCount + " decks") + (_rules.SurrenderAllowed ? ", surrender" : ""), 1410, 330, 26, cream, Face.Bold); }

        private float RowWide(Row r, float scale, float dx) { float w = CardObj.W * scale, d = CardObj.D * scale; return r.Doubled ? d + .008f : w + Math.Max(0, r.Cards.Count - 1) * dx; }
        private void PlaceSlots()
        {
            for (int k = 0; k < 8; k++)
            {
                var l = _rows.Where(r => r.Place == k).ToList(); if (l.Count == 0) continue; bool near = _rows.Any(r => Math.Abs(r.Place - k) == 1); float full = l[0].Seat == Me ? 1.5f : 1.3f, room = near ? .33f : .5f, scale = full, dx = 0, gap = 0, need = 0;
                for (int n = 0; n < 12; n++) { dx = (l.Count > 1 ? .0147f : .02f) * scale; gap = l.Count > 2 ? .012f : .02f; need = l.Sum(r => Mathf.Max(.056f, RowWide(r, scale, dx))) + gap * (l.Count - 1); if (need <= room) break; scale *= .94f; }
                float left = -need / 2, yaw = Yaw(k); foreach (var r in l)
                {
                    r.Width = Mathf.Max(.056f, RowWide(r, scale, dx)); r.X = left + r.Width / 2; left += r.Width + gap; int plain = r.Doubled && r.Cards.Count > 2 ? 2 : r.Cards.Count; float first = r.X - (plain - 1) * dx / 2, size = scale / 1.5f;
                    for (int j = 0; j < r.Cards.Count; j++) { bool across = j >= plain; r.Cards[j].T.localScale = Vector3.one * scale; Slide(r.Cards[j], At(k, CardT, across ? r.X : first + j * dx, HalfMoon.Y + .0015f + j * .001f) + In(k, (across ? -.04f : j * .011f) * size), CardObj.Rot(yaw + (across ? 90 : 0), true)); }
                    var chips = At(k, BetT, r.X); if (r.Chips != null && r.Chips.Tr.localPosition != chips) Move(r.Chips.Tr, chips, null, .3f, .02f); if (r.Extra != null) Move(r.Extra.Tr, chips + In(k, .049f), null, .3f, .04f);
                }
            }
        }

        // ---- what the host says and what lies here

        private static double True(TableState s, int decks) { if (s.Numbers.Count < 4) return 0; double left = Math.Max(1, s.Numbers[1] * 100 + s.Numbers[2]); return CountMath.TrueCount(s.Numbers[3] - 128, left / 52); }
        private bool Eyes => Seated || (Stage.Cam.transform.position - Root.position).sqrMagnitude < 30;
        private void See(CardObj c) { if (c.Card.HasValue && Eyes) _count.Observe(c.Card.Value); }
        private int Left(TableState s) => s.Numbers.Count < 4 ? 0 : s.Numbers[1] * 100 + s.Numbers[2];

        private void Lay(TableState s) { for (int k = 0; k < _laid.Length; k++) { decimal m = 0; bool guest = s != null && k < s.Seats.Count && s.Seats[k].Bot; if (s != null && k < s.Seats.Count && k != Me && (s.Seats[k].Player != 0 || guest)) foreach (var b in s.Seats[k].Bets) m += b.Amount; if (m > 0) { if (_laid[k] == null) _laid[k] = new ChipStack(Root, At(k, BetT), 1.25f); if (_laid[k].Amount != m) { _laid[k].Set(m); if (guest) PutDown(k, _laid[k]); else Say("chip_place", .5f); } } else if (_laid[k] != null) { if (_carried[k] != null) { _carried[k].Drop(); _carried[k] = null; } _laid[k].Destroy(); _laid[k] = null; } } }

        public void NetTick(TableState s, SeatState mine)
        {
            Glow(s); if (Busy) return; bool lies = _rows.Count > 0 || _dealer.Count > 0;
            if (s.Phase <= TablePhase.Betting)
            {
                if (lies) { Tidy(true); Array.Clear(_ins, 0, 8); } _open = false; _seenBets = true; Mode(s, mine); Lay(s); if (mine == null || !Seated) return;
                if (GuestMob.WantsShuffle(Plot.id)) Send(SharedBlackjack.HouseShuffles); if (_same) { _same = false; _bets.Repeat(); }
                if (_go && _company) _go = false; if (_go && (s.Phase == TablePhase.Betting || _bets.Total == 0) && !mine.Ready) { decimal m = 0; foreach (var b in mine.Bets) m += b.Amount; if (m == _bets.Total) { _go = false; Ready(); } } return;
            }
            if (_netRound != s.Round) { if (lies) Tidy(); Begin(s, mine); return; }
            for (int k = 0; k < s.Seats.Count; k++)
            {
                var hands = s.Seats[k].Hands; if (hands.Count == 0) continue; var rows = _rows.Where(r => r.Seat == k).ToList(); if (rows.Count > hands.Count) { Snap(s); return; }
                if (rows.Count < hands.Count) { int i = 0; while (i < rows.Count && !(rows[i].Cards.Count == 2 && rows[i].Codes[0] == hands[i].Cards[0] && rows[i].Codes[1] == hands[i + 1].Cards[0])) i++; if (i == rows.Count) { Snap(s); return; } Run(NetSplit(rows[i], hands[i + 1], _gen)); return; }
                for (int i = 0; i < rows.Count; i++) { rows[i].Surrendered = hands[i].Surrendered; int n = rows[i].Cards.Count; if (n >= hands[i].Cards.Count) continue; if (n > 0 && rows[i].Codes[n - 1] != hands[i].Cards[n - 1]) { Snap(s); return; } Run(NetCard(rows[i], hands[i], n, _gen)); return; }
                decimal insured = s.Phase == TablePhase.Result || s.Seats[k].Bot ? 0 : s.Seats[k].Stake - hands.Sum(h => h.Bet); if (insured > 0 && _ins[k] == null) { _ins[k] = Stack(_slots ? At(k, .49f) : Mine(new Vector3(0, HalfMoon.Y + .001f, .002f)), insured); Say("chip_place"); }
                if (_ins[k] != null && s.Phase == TablePhase.Turns) { Sweep(_ins[k], HalfMoon.Tray); _ins[k] = null; }
            }
            if (s.Dealer.Count >= 2 && s.Dealer[1] != Cards.Back && !_holeUp) { Run(NetHole(s.Dealer[1], _gen)); return; }
            if (_dealer.Count < s.Dealer.Count) { Run(NetDealer(s.Dealer[_dealer.Count], .2f, _gen)); return; }
            if (s.Phase == TablePhase.Result && !_over) Run(NetEnding(s, _gen));
        }

        private void Begin(TableState s, SeatState mine)
        {
            _netRound = s.Round; _go = false; /* a second click on Deal must not start the next round without a bet */ Mode(s, mine); Array.Clear(_ins, 0, 8); bool shoe = _shoeNo != s.Numbers[0], late = !_seenBets; if (shoe) { _count.NewShoe(); _shoeNo = s.Numbers[0]; } _missed = Math.Max(0, _rules.DeckCount * 52 - Left(s) - _count.CardsSeen); _trueStart = True(s, _rules.DeckCount); Net?.Begin(s); _hurry = _own != null && Fast;
            _open = Seated && mine != null && mine.Hands.Count > 0; if (_open) { _bets.Remember(); _bets.Sweep(); GuestMob.Opening(mine.Hands.Sum(h => h.Bet), _trueStart, _showCount); }
            Lay(null); if (late || s.Seats.Any(x => x.Hands.Count > x.Bets.Count)) { Snap(s); return; } NewRows(s, h => h.Bet / (h.Doubled ? 2 : 1)); Run(NetDeal(s, shoe && _rules.DeckCount > 1, _gen));
        }
        private void NewRows(TableState s, Func<HandState, decimal> bet)
        {
            for (int k = 0; k < s.Seats.Count; k++) for (int i = 0; i < s.Seats[k].Hands.Count; i++) { int c = i < s.Seats[k].Numbers.Count ? s.Seats[k].Numbers[i] : 0; float x = _slots ? 0 : c == 0 ? -BoxX : BoxX; int at = c == 0 ? k : Math.Max(0, SharedBlackjack.Second(s.Seats, k, false)); _rows.Add(new Row { Seat = k, Circle = c, Place = at, X = x, Chips = Stack(_slots ? At(at, BetT) : BetAt(x), bet(s.Seats[k].Hands[i])) }); }
        }
        private IEnumerator NetDeal(TableState s, bool shoe, int gen)
        {
            if (shoe) { Say("card_shuffle"); if (Seated) Hud.Toast("The dealer shuffles a new shoe"); yield return Wait(.6f); if (gen != _gen) yield break; }
            var all = s.Seats.SelectMany(x => x.Hands).ToList(); for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < _rows.Count && i < all.Count; i++) { yield return NetCard(_rows[i], all[i], pass, gen, true); if (gen != _gen) yield break; }
                yield return NetDealer(s.Dealer[pass], 0, gen); if (gen != _gen) yield break;
            }
            yield return Wait(.15f);
        }
        /// <summary>Everything lies there at once: I came in the middle.</summary>
        private void Snap(TableState s)
        {
            var counted = _rows.SelectMany(x => x.Codes).ToList(); for (int j = 0; j < _dealer.Count; j++) if (j != 1 || _holeUp) counted.Add(Cards.Code(_dealer[j].Card.Value)); bool first = _rows.Count == 0; void New(CardObj o, int code) { if (!counted.Remove(code)) See(o); } // several steps came at once: what lay there before is counted already
            if (!first) { bool open = _open; Tidy(); _open = open; } Array.Clear(_ins, 0, 8); NewRows(s, h => h.Doubled ? h.Bet / 2 : h.Bet); var all = s.Seats.SelectMany(x => x.Hands).ToList();
            for (int i = 0; i < all.Count; i++) { var r = _rows[i]; r.FromSplit = s.Seats[r.Seat].Hands.Count > s.Seats[r.Seat].Bets.Count; r.Doubled = all[i].Doubled; if (r.Doubled) { r.Extra = Stack(HalfMoon.Tray, all[i].Bet / 2); } foreach (int c in all[i].Cards) { var o = new CardObj(Root, Cards.Card(c), HalfMoon.CardScale); r.Cards.Add(o); r.Codes.Add(c); New(o, c); } }
            for (int j = 0; j < s.Dealer.Count; j++) { bool back = s.Dealer[j] == Cards.Back; var o = new CardObj(Root, back ? (Card?)null : Cards.Card(s.Dealer[j]), HalfMoon.CardScale); _dealer.Add(o); if (!back) New(o, s.Dealer[j]); } _holeUp = s.Dealer.Count > 1 && s.Dealer[1] != Cards.Back; bool fast = Fast; Fast = true; try { Layout(); LayDealer(); } finally { Fast = fast; }
        }
        private IEnumerator NetCard(Row r, HandState h, int n, int gen, bool first = false)
        {
            if (h.Doubled && !r.Doubled && n == 2 && !first) { _doubles++; r.Doubled = true; r.Extra = Stack(HalfMoon.Tray, h.Bet / 2); r.Extra.Tr.localPosition = _slots ? At(r.Place, 1) : BetAt(r.X) + new Vector3(0, 0, -.14f); Say("chip_place"); Layout(); yield return Wait(.3f); if (gen != _gen) yield break; }
            var c = FromShoe(Cards.Card(h.Cards[n])); r.Cards.Add(c); r.Codes.Add(h.Cards[n]); Layout(); See(c); if (!first && State?.Seats[r.Seat].Bot == true) Crowd.Sitting(this, r.Seat)?.Tap(); yield return Wait(.3f);
        }
        private IEnumerator NetSplit(Row r, HandState other, int gen)
        {
            var second = new Row { Seat = r.Seat, Circle = r.Circle, Place = r.Place, FromSplit = true, X = r.X }; r.FromSplit = true; second.Cards.Add(r.Cards[1]); second.Codes.Add(r.Codes[1]); r.Cards.RemoveAt(1); r.Codes.RemoveAt(1); _rows.Insert(_rows.IndexOf(r) + 1, second); _splits++;
            second.Chips = Stack(r.Chips.Tr.localPosition, other.Bet / (other.Doubled ? 2 : 1)); Say("chip_place"); Layout(); yield return Wait(.4f);
        }
        private IEnumerator NetDealer(int code, float rest, int gen)
        {
            CardObj c; if (code == Cards.Back) { c = new CardObj(Root, null, HalfMoon.CardScale); c.T.localPosition = HalfMoon.Shoe; c.T.localRotation = CardObj.Rot(-20, false); Dealer?.Gesture(); Say("card_deal"); } else c = FromShoe(Cards.Card(code)); bool hidden = _dealer.Count == 1 && !_holeUp;
            if (hidden) c.Show(null); _dealer.Add(c); LayDealer(); if (!hidden) See(c); yield return Wait(.32f + rest);
        }
        private IEnumerator NetHole(int code, int gen) { _glow.SetActive(false); yield return Wait(.25f); if (gen != _gen || _dealer.Count < 2) yield break; _dealer[1].Show(Cards.Card(code)); _holeUp = true; LayDealer(); See(_dealer[1]); Say("card_flip"); Dealer?.Gesture(); yield return Wait(.6f); }

        private IEnumerator NetEnding(TableState s, int gen)
        {
            _over = true; Dealer?.Gesture(1); Shown?.Invoke(Plot.id, s.Round, string.Join("/", Enumerable.Range(0, s.Seats.Count).Select(k => string.Join("|", _rows.Where(r => r.Seat == k).Select(r => string.Join(",", r.Cards.Select(c => Cards.Code(c.Card.Value))))))) + "/D" + string.Join(",", _dealer.Select(c => c.Card.HasValue ? Cards.Code(c.Card.Value) : Cards.Back)));
            for (int k = 0; k < s.Seats.Count; k++)
            {
                var seat = s.Seats[k]; var rows = _rows.Where(r => r.Seat == k).ToList(); decimal sum = 0; for (int i = 0; i < rows.Count && i < seat.Hands.Count; i++)
                {
                    var r = rows[i]; decimal bet = seat.Hands[i].Bet; var how = (HandOutcome)Math.Max(0, seat.Hands[i].Outcome - 1); decimal net = how == HandOutcome.Blackjack ? bet * _rules.BlackjackPayoutMultiple : how == HandOutcome.Win ? bet : how == HandOutcome.Push ? 0 : how == HandOutcome.Surrender ? -bet / 2 : -bet; sum += net; // only for the words and chips; the money is the host's
                    string money = (net > 0 ? "+" : "") + Session.Money(net); r.Outcome = _slots && (k != Me || rows.Count > 2) ? net == 0 ? "PUSH" : money : how == HandOutcome.Blackjack ? "BLACKJACK " + money : how == HandOutcome.Win ? "WIN " + money : how == HandOutcome.Push ? "PUSH" : how == HandOutcome.Surrender ? "SURRENDER " + money : "LOSE " + money; r.Tone = net > 0 ? Pal.Win : net < 0 ? Pal.Lose : Pal.Cream; var chips = _slots ? At(r.Place, BetT, r.X) : BetAt(r.X);
                    if (net > 0) { var pay = Stack(HalfMoon.Tray, net); Move(pay.Tr, chips + (_slots ? In(r.Place, -.049f) : Quaternion.Euler(0, -_turn, 0) * new Vector3(-.047f, 0, -.012f)), null, .45f, .1f); }
                    else if (net < 0) { Sweep(r.Extra, HalfMoon.Tray); r.Extra = null; decimal back = bet + net; if (back > 0) { r.Chips.Set(Math.Floor(back)); Sweep(Stack(chips, bet - Math.Floor(back)), HalfMoon.Tray); } else { Sweep(r.Chips, HalfMoon.Tray); r.Chips = null; } }
                }
                if (seat.Bot && rows.Count > 0) Crowd.Played(this, k, seat.Staked, seat.Returned); decimal ins = seat.Returned - seat.Staked - sum; if (_ins[k] != null) { if (ins > 0) { var pay = Stack(HalfMoon.Tray, ins); Move(pay.Tr, _ins[k].Tr.localPosition + (_slots ? In(k, 0) + Quaternion.Euler(0, Yaw(k), 0) * new Vector3(.055f, 0, 0) : new Vector3(.06f, 0, 0)), null, .45f, .1f); } else { Sweep(_ins[k], HalfMoon.Tray); _ins[k] = null; } }
                if (k != Me || !_open) continue; var (total, _) = CardTotal(_dealer); _summary = _dealer.Count == 2 && total == 21 ? "Dealer has blackjack" : total > 21 ? "Dealer busts" : "Dealer has " + total; if (ins != 0) _summary += ins > 0 ? ". Insurance pays " + Session.Money(ins) : ". Insurance lost";
                _open = false; Finish(seat.Staked, seat.Returned);
            }
            _open = false; yield return Wait(.5f);
        }
        private Row Turning(TableState s) { if (s == null || s.Phase != TablePhase.Turns || s.Turn < 0) return null; int n = 0; foreach (var r in _rows) if (r.Seat == s.Turn && n++ == s.TurnHand) return r; return null; }
        private void Glow(TableState s)
        {
            var r = Busy ? null : Turning(s); if (_glow.activeSelf != (r != null)) _glow.SetActive(r != null); if (r == null) return;
            _glow.transform.localPosition = _slots ? At(r.Place, CardT, r.X, HalfMoon.Y + .0012f) : Mine(new Vector3(r.X, HalfMoon.Y + .0012f, CardZ + .01f)); _glow.transform.localRotation = Quaternion.Euler(0, _slots ? Yaw(r.Place) : -_turn, 0); _glow.transform.localScale = new Vector3(r.Width + (_slots ? .07f : .12f), 1, HalfMoon.CardD + (_slots ? .08f : .11f));
        }

        // ---- the player

        private void Do(int what) { _hurry = false; _acted = State.Step; Send(what); }
        private void NetPlay(Ui ui)
        {
            var s = State; var mine = MySeat; Plates(ui); CountPanel(ui); if (s == null || mine == null) { Net?.Bar(ui, false); return; } if (Busy) { if (ui.Key(Lbc.Act.Deal)) { _hurry = true; Faster(s); } return; } int sec = Net == null ? 0 : Mathf.CeilToInt((float)Friends.Me.SecondsLeft(s)); string clock = _company && s.Until > 0 ? "   " + sec : "";
            if (s.Phase <= TablePhase.Betting)
            {
                Chips.Draw(ui); _bets.Update(ui); _bets.Bar(ui); if (_company) { Net.Bar(ui, _bets.Total > 0); if (_guests && s.Phase == TablePhase.Waiting && _bets.Total == 0 && !mine.Ready && SitOut(ui)) Ready(); if (_bets.Total == 0) HalfMoon.Hint(ui, "Pick a chip and click your circle", true); return; }
                if (HalfMoon.MainButton(ui, "Deal", !_go && _bets.Total > 0 && _bets.Total <= Session.ToBet)) _go = true; else if (_bets.Total == 0) HalfMoon.Hint(ui, _slots ? "Pick a chip and click your circle" : "Pick a chip and click a betting circle", true); if (_guests && !_go && _bets.Total == 0 && SitOut(ui)) _go = true; return;
            }
            if (s.Phase == TablePhase.Result && _over)
            {
                if (_summary != null) HalfMoon.Hint(ui, _summary); if (_company) { if (!mine.Ready && ui.Actions(("Go on", true, Lbc.Act.Deal)) == 0) Ready(); return; }
                int k = ui.Actions(("New round", !mine.Ready, Lbc.Act.Deal), ("Same bet", !mine.Ready && _bets.CanRepeat, Lbc.Act.Repeat)); if (k == 1) _same = _go = true; if (k >= 0) Ready(); return;
            }
            if (_acted == s.Step) return; string next = _open ? "" : "   You play in the next round";
            if (s.Phase == TablePhase.Insurance)
            {
                if (!s.Choices.Contains(SharedBlackjack.NoInsurance)) { HalfMoon.Hint(ui, "Insurance: the others decide" + clock + next); return; } HalfMoon.Hint(ui, "The dealer shows an ace. Insurance pays 2 to 1." + clock);
                int k = ui.Actions(("No insurance", true, Lbc.Act.Deal), ("Insure " + Session.Money(s.Call), s.Choices.Contains(SharedBlackjack.Insure), Lbc.Act.BjInsurance)); if (k >= 0) Do(k == 1 ? SharedBlackjack.Insure : SharedBlackjack.NoInsurance); return;
            }
            if (s.Phase != TablePhase.Turns) return; if (s.Turn != Me || s.Choices.Count == 0) { if (s.Turn >= 0 && s.Turn < s.Seats.Count) { bool guest = s.Seats[s.Turn].Bot; HalfMoon.Hint(ui, guest ? "The others play.   " + Keys.Name(Lbc.Act.Deal) + ": faster" + next : s.Seats[s.Turn].Name + " plays" + clock + next); if (guest && ui.Key(Lbc.Act.Deal)) Faster(s); } return; }
            int hands = mine.Hands.Count; if (_company || hands > 1) HalfMoon.Hint(ui, "Your turn" + (hands > 1 ? ": hand " + (s.TurnHand + 1) + " of " + hands : "") + clock);
            bool Can(int a) => s.Choices.Contains(a); var list = new List<(string, bool, Act)> { ("Hit", Can(1), Lbc.Act.Deal), ("Stand", Can(2), Lbc.Act.BjStand), ("Double", Can(3), Lbc.Act.BjDouble), ("Split", Can(4), Lbc.Act.BjSplit) }; if (_rules.SurrenderAllowed) list.Add(("Surrender", Can(5), Lbc.Act.BjSurrender)); int p = ui.Actions(list.ToArray()); if (p >= 0) Do(p + 1);
        }

        private void SlotPlates(Ui ui)
        {
            var s = State; if (s == null) return; var now = Busy ? null : Turning(s); Vector2 On(int k, float t, float x) { var p = At(k, t, x); return HalfMoon.OnScreen(ui, Root, p.x, p.z); }
            for (int k = 0; k < s.Seats.Count; k++)
            {
                var rows = _rows.Where(r => r.Seat == k).ToList(); bool mine = k == Me; for (int i = 0; i < rows.Count; i++)
                {
                    var r = rows[i]; if (r.Cards.Count == 0) continue; var (total, soft) = CardTotal(r.Cards); bool turn = r == now, brief = !mine || rows.Count > 2; string text = r.Surrendered ? brief ? "Gave up" : "Surrender" : brief ? total > 21 ? "Bust" : r.Cards.Count == 2 && total == 21 && !r.FromSplit ? "BJ" : total.ToString() : TotalText(r.Cards.Count, total, soft, r.FromSplit); var ink = turn ? Pal.Ink : total > 21 ? Pal.Lose : Pal.Cream; if (r.Outcome != null && brief) { text = r.Outcome; ink = r.Tone; }
                    HalfMoon.Pill(ui, On(r.Place, .69f, r.X), text, turn ? Pal.Gold : Pal.Glass, ink, rows.Count > 2 ? 17 : mine ? 23 : 19); if (r.Outcome != null && !brief) HalfMoon.Pill(ui, On(r.Place, .815f, r.X), r.Outcome, Pal.Glass, r.Tone, rows.Count > 1 ? 18 : 23);
                }
                if (!mine && s.Seats[k].Player != 0) HalfMoon.Pill(ui, On(k, .87f, 0), s.Seats[k].Name + (s.Seats[k].Away ? ", away" : ""), Pal.Glass, Friends.ColourOf(s.Seats[k].Player), 19);
            }
        }

        private void NetAuto()
        {
            var s = State; var mine = MySeat; if (s == null || mine == null || _acted == s.Step && s.Phase > TablePhase.Betting) return;
            if (s.Phase == TablePhase.Result) { if (!mine.Ready && _over) Ready(); return; }
            if (s.Phase <= TablePhase.Betting) { if (_bets.Total == 0) { decimal a = Math.Min(Math.Floor(Session.ToBet), Rng.Next(1, 21)); _bets.Put("left", a); if (!_company && (!_slots || _second >= 0) && Rng.Next(0, 3) == 0 && a + 20 < Session.ToBet) _bets.Put("right", Rng.Next(1, 21)); } if (!_company) _go = true; else if (!mine.Ready && mine.Bets.Count > 0) Ready(); return; }
            if (s.Choices.Count == 0) return; if (s.Phase == TablePhase.Insurance) { Do(s.Choices[Rng.Next(0, s.Choices.Count)]); return; } if (s.Turn != Me) return; var h = mine.Hands[s.TurnHand]; int total = h.Cards.Sum(c => BlackjackHand.BlackjackValue(Cards.Card(c))); for (int i = h.Cards.Count(c => Cards.Card(c).Rank == Rank.Ace); i > 0 && total > 21; i--) total -= 10;
            Do(s.Choices.Contains(4) && Rng.Next(0, 10) < 9 ? 4 : s.Choices.Contains(5) && Rng.Next(0, 12) == 0 ? 5 : s.Choices.Contains(3) && Rng.Next(0, 6) == 0 ? 3 : total < 12 || total < 17 && Rng.Next(0, 2) == 0 ? 1 : 2);
        }
    }
}
