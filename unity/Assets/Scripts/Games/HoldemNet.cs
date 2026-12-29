using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Poker;
using Casino.Net;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>
    /// Hold'em with friends: one table at the host (SharedHoldem), friends on any of the six chairs, regulars of the house on the free ones. The host sends the hand as a list of steps
    /// (TableState.Acts); this side only plays the steps that are missing here, then the board, then the end. So playing, watching, coming late and a missed message are the same thing.
    /// Every screen looks from the own chair; the board is turned towards it. Cards of others are blank here until the host shows them.
    /// </summary>
    public sealed partial class Holdem : ITurnGame
    {
        /// <summary>The hand as it lay on this screen when it ended, for the tests: station, round, text.</summary>
        public static Action<string, int, string> Shown;
        /// <summary>The host's tables, for the tests.</summary>
        internal static readonly Dictionary<string, SharedHoldem> Hosted = new Dictionary<string, SharedHoldem>();

        private bool _net, _open, _seenIdle, _again; private int _netRound = -1, _done, _me = -1, _face, _asked = -1, _turnStep = -1, _hurried = -1, _played = -1; private float _askedAt; private TableState _s; private readonly decimal[] _put = new decimal[6]; private readonly string[] _who = new string[6];

        public override List<Transform> Places => _seats;
        public SharedTable NetMake(string id) => Hosted[id] = new SharedHoldem(id, SmallBlind, BigBlind, true, 6, BotNames) { Patient = true, TurnTime = 25, PauseTime = 10, BotTime = .9, DealTime = 2.6, StreetTime = 1.4 };
        public void NetMine(Dictionary<(int a, int b), decimal> into) { }
        public void NetFix(SeatState mine, TableState s) { }
        public void NetStart(TableState s) { }
        public (Vector3 at, float room)? NetSpot(int a, int b) => null;
        public void NetClean()
        {
            _gen++; _open = _seenIdle = _again = false; _netRound = -1; _me = -1; _s = null; _over = true; _shown = false; _banner = ""; PlayerSeat = 0; if (_face != 0) { _face = 0; Paint(); } if (!_net) return; _net = false;
            ClearCards(); for (int i = 0; i < 6; i++) { _people[i]?.Remove(); _people[i] = null; _who[i] = null; _stacks[i].Destroy(); _bets[i].Destroy(); } _pot.Destroy(); _button.SetActive(false);
        }
        private void NetReady() { if (_net) return; _net = true; for (int i = 0; i < 6; i++) { _hole[i] = new List<CardObj>(); _stacks[i] = new Pile(Root, At(StackAt[i])); _bets[i] = new Pile(Root, BetSpot(i)); _said[i] = ""; } _pot = new Pile(Root, PotSpot); }
        /// <summary>I got up, perhaps in the middle of the hand: it is played to its end without me, I see it like everybody who stands by.</summary>
        private void NetUp() { _open = false; _again = true; _hurry = false; }

        // ---------------------------------------------------------------- my chair

        private int Mine => Seated ? PlayerSeat : -1; /// <summary>My chair while cards of mine lie there: I can sit on a chair whose regular still has a hand in the game.</summary>
        private int Own => _open ? PlayerSeat : -1; private bool IWon => _over && _played >= 0 && _played == Mine && Won_(Mine) > 0;
        private bool Folded_ => Net?.MySeat == null || Net.MySeat.Out;
        protected override bool StillIn => Net != null && _open;
        private static int FaceOf(float yaw) => Mathf.RoundToInt(Mathf.DeltaAngle(0, yaw) / 90) * 90;
        private (Vector3 eye, Vector3 look) Turned((Vector3 eye, Vector3 look) v)
        {
            if (Net == null || !Seated || PlayerSeat == 0) return v; Transform a = _seats[0], b = _seats[PlayerSeat]; var q = b.localRotation * Quaternion.Inverse(a.localRotation); Vector3 A = a.localPosition, B = b.localPosition; return (B + q * (v.eye - A), Vector3.Lerp(B + q * (v.look - A), v.look, .8f));
        }
        private Quaternion Facing => Quaternion.Euler(0, _face, 0);
        private bool Side_ => _face % 180 != 0;
        /// <summary>Seen from the ends of the table the board lies the other way: pot and the first bet make room for it.</summary>
        private Vector3 PotSpot => Side_ ? new Vector3(.3f * Mathf.Sign(_face), FeltY, .03f) : PotAt;
        private Vector3 BetSpot(int i) => Side_ && i == 0 ? At(new Vector2(.22f * Mathf.Sign(_face), -.25f)) : At(BetAt[i]);
        private (Vector3 pos, Quaternion rot) BoardSpot(int i) => (new Vector3(0, FeltY + .002f, .02f) + Facing * new Vector3((i - 2) * .128f, 0, 0), CardObj.Rot(_face, true));
        private (Vector3 pos, Quaternion rot) HoleSpot(int seat, int k)
        {
            float side = k == 0 ? -1 : 1; if (seat == Own) { var q = Quaternion.Euler(0, Yaw(seat), 0); return (At(CardsAt[seat], .056f + k * .001f) + q * new Vector3(side * .061f, 0, 0), q * Quaternion.Euler(Tilt, 0, 0)); }
            if (_shown && !_s.Seats[seat].Out) return (At(CardsAt[seat] * (seat == 1 || seat == 5 ? .76f : .86f), .004f + k * .001f) + Facing * new Vector3(side * .06f, 0, 0), CardObj.Rot(_face, true));
            return (At(CardsAt[seat], .002f + k * .001f) + Quaternion.Euler(0, Yaw(seat), 0) * new Vector3(side * .044f, 0, 0), CardObj.Rot(Yaw(seat) + side * 5, false));
        }

        // ---------------------------------------------------------------- numbers of the hand that is shown

        private bool Ended_ => _s.Phase >= TablePhase.Running;
        private decimal PutAll(int i) => _s.Phase == TablePhase.Result ? _s.Seats[i].Staked : _s.Seats[i].Stake;
        private decimal Won_(int i) { if (_s == null || !Ended_) return 0; decimal other = 0; for (int k = 0; k < 6; k++) if (k != i) other = Math.Max(other, PutAll(k)); return Math.Max(0, _s.Seats[i].Returned - Math.Max(0, PutAll(i) - other)); }
        /// <summary>Chips in front of a seat at the step that is shown here.</summary>
        private decimal StackOf(int i) { if (_s == null || _over) { var now = Net.State ?? _s; return now == null ? 0 : now.Seats[i].Stack; } var x = _s.Seats[i]; return x.Stack - (Ended_ ? x.Returned : 0) + PutAll(i) - _put[i]; }
        private void NetChips() { for (int i = 0; i < 6; i++) { _bets[i].Set(_put[i] - _collected[i]); _stacks[i].Set(StackOf(i)); } }
        private bool There(int i) { var x = Net.State.Seats[i]; return x.Bot || x.Player != 0; }
        private string NameAt(int i) => _s == null || _s.Seats[i].Name == "" ? Net.State.Seats[i].Name : _s.Seats[i].Name;
        private string HandAt(int i) { if (_board.Count < 5 || _s.Seats[i].Out || _s.Seats[i].Hands.Count == 0 || _s.Seats[i].Hands[0].Cards.Contains(Cards.Back)) return null; return HandName(HandEvaluator.Evaluate(_s.Seats[i].Hands[0].Cards.Select(Cards.Card).Concat(_board.Select(c => c.Card.Value)).ToList())); }
        /// <summary>The body on a chair: a regular of the house, or a friend.</summary>
        private Person Body(int i) => _people[i] ?? (Net.State.Seats[i].Player != 0 && Net.State.Seats[i].Player != Friends.Me.Id ? Actors.Of(Net.State.Seats[i].Player)?.P : null);

        // ---------------------------------------------------------------- what the host says and what lies here

        public void NetTick(TableState s, SeatState mine)
        {
            NetReady(); bool cards = s.Phase >= TablePhase.Turns && s.Acts.Count > 0; if (!cards) _seenIdle = true; if (cards && s.Round == _netRound) _s = s; People(s);
            if (!Seated) { int best = -1; float near = 1e9f; for (int i = 0; i < 6; i++) if (s.Seats[i].Player == 0) { float d = (_seats[i].position - Stage.Cam.transform.position).sqrMagnitude; if (d < near) { near = d; best = i; } } PlayerSeat = Mathf.Max(0, best); } // the nearest free chair, for whoever wants to sit down
            if (Busy) { if (s.Round != _netRound && cards) _hurry = true; return; } _hurry = _hurried == s.Round;
            int me = mine != null ? Mine : -1; if (me != _me) { _me = me; _again = true; int face = me < 0 ? 0 : FaceOf(Yaw(me)); if (face != _face) { _face = face; Paint(face); } _pot.T.localPosition = PotSpot; for (int i = 0; i < 6; i++) _bets[i].T.localPosition = BetSpot(i); }
            if (cards && s.Round != _netRound) { bool late = !_seenIdle || s.ActsFrom > 0; Begin(s, mine); _again = false; if (late) Lie(); else Run(NetDeal(_gen)); return; }
            if (!cards && _s != null && !_over && !Ended_) { ClearCards(); _s = null; _over = true; _open = false; _button.SetActive(false); _banner = ""; for (int i = 0; i < 6; i++) { _said[i] = ""; _bets[i].Set(0); } _pot.Set(0); } // the line was gone and the hand ended without me
            if (_again) { _again = false; if (_s != null) Lie(); }
            if (_s != null && Missing) { Run(Follow(_gen)); return; }
            if (!_over) return; if (!cards && !s.Seats.Any(x => x.Player != 0) && _s != null) { ClearCards(); _s = null; _banner = ""; _shown = false; _button.SetActive(false); for (int i = 0; i < 6; i++) _said[i] = ""; } // everybody went away: the table is tidied
            for (int i = 0; i < 6; i++) { _bets[i].Set(0); _stacks[i].Set(There(i) ? i == me && Seated ? Session.ToBet : s.Seats[i].Stack : 0); }
        }
        private bool Missing => _done < _s.ActsFrom + _s.Acts.Count || _board.Count < _s.Board.Count || Ended_ && !_over;

        /// <summary>One body in a picture: five at once would be a small stop.</summary>
        private void People(TableState s)
        {
            for (int i = 0; i < 6; i++) { string want = s.Seats[i].Bot && s.Seats[i].Player == 0 ? s.Seats[i].Name : null; if (want == _who[i]) continue; _people[i]?.Remove(); _people[i] = null; _who[i] = want; if (want != null) { Regular(i, want); return; } }
        }

        private void Begin(TableState s, SeatState mine)
        {
            _gen++; ClearCards(); _s = s; _netRound = s.Round; _done = 0; _over = false; _shown = false; _banner = ""; _acting = -1; _turnStep = -1; _open = Seated && mine != null && !mine.Bot && mine.Hands.Count > 0; _played = Own;
            for (int i = 0; i < 6; i++) { _said[i] = ""; _put[i] = _collected[i] = 0; _mucked[i] = false; _bets[i].T.localPosition = BetSpot(i); } _pot.Set(0); Net.Begin(s); _button.SetActive(true); _seenIdle = false;
        }
        private CardObj Hole(int seat, int k) { int code = _s.Seats[seat].Hands[0].Cards[k]; bool known = code != Cards.Back; var c = new CardObj(Root, known ? Cards.Card(code) : (Card?)null, CardScale); _hole[seat].Add(c); return c; }

        /// <summary>Everything lies there at once: I came in the middle, took another chair or got up.</summary>
        private void Lie()
        {
            bool over = _over; ClearCards(); _over = false; _shown = Ended_ && _s.Seats.Count(x => x.Hands.Count > 0 && !x.Out) > 1; _done = _s.ActsFrom + _s.Acts.Count; _button.SetActive(true); _button.transform.localPosition = At(ButtonAt[Math.Max(0, _s.Button)], .001f);
            for (int i = 0; i < 6; i++)
            {
                Move(_bets[i].T, BetSpot(i), null, .01f, 0); var x = _s.Seats[i]; _put[i] = PutAll(i); _collected[i] = Ended_ || x.Hands.Count == 0 ? _put[i] : _put[i] - x.Hands[0].Bet; _mucked[i] = x.Hands.Count > 0 && x.Out; if (!over) _said[i] = ""; if (x.Hands.Count > 0) for (int k = 0; k < 2; k++) { var c = Hole(i, k); Put(c.T, _mucked[i] ? MuckPlace(i, k) : HoleSpot(i, k)); }
            }
            while (_board.Count < _s.Board.Count) { var c = new CardObj(Root, Cards.Card(_s.Board[_board.Count]), CardScale); Put(c.T, BoardSpot(_board.Count)); _board.Add(c); } _pot.Set(Ended_ ? 0 : _collected.Sum()); if (Ended_) { if (over) _over = true; else NetEnd(); } NetChips();
        }

        private IEnumerator NetDeal(int gen)
        {
            Say("card_shuffle"); Move(_button.transform, At(ButtonAt[Math.Max(0, _s.Button)], .001f), null, .35f, .05f); while (_done < _s.ActsFrom + _s.Acts.Count && _s.Acts[_done].Did == SharedHoldem.Blind) { var b = _s.Acts[_done++]; _put[b.Seat] += b.Put; } NetChips(); Say("chip_place");
            yield return Pause(.35f); if (gen != _gen) yield break; var dealt = Enumerable.Range(1, 6).Select(k => (Math.Max(0, _s.Button) + k) % 6).Where(i => _s.Seats[i].Hands.Count > 0).ToList();
            for (int k = 0; k < 2; k++) foreach (int i in dealt)
                {
                    var c = Hole(i, k); c.T.localPosition = DeckAt; c.T.localRotation = CardObj.Rot(0, false); float side = k == 0 ? -.061f : .061f; var to = i == Own ? (At(CardsAt[i], .003f + k * .001f) + Quaternion.Euler(0, Yaw(i), 0) * new Vector3(side, 0, 0), CardObj.Rot(Yaw(i), false)) : HoleSpot(i, k);
                    Move(c.T, to.Item1, to.Item2, .26f, .08f); Dealer?.Gesture(); Say("card_deal", .8f); yield return Pause(.09f); if (gen != _gen) yield break;
                }
            yield return Pause(.3f); if (gen != _gen) yield break; foreach (int i in dealt) if (_people[i] != null) _people[i].Visit(Root.TransformPoint(HoleSpot(i, 0).pos));
            if (Own >= 0 && _hole[Own].Count == 2) { int m = Own; for (int k = 0; k < 2; k++) { var p = HoleSpot(m, k); Move(_hole[m][k].T, p.pos, p.rot, .25f, .02f); } Say("card_flip"); yield return Pause(.3f); if (gen != _gen) yield break; }
            yield return Follow(gen);
        }

        /// <summary>Plays what is missing here, one step after the other, until nothing is.</summary>
        private IEnumerator Follow(int gen)
        {
            while (Missing)
            {
                int last = _s.ActsFrom + _s.Acts.Count; if (_done < _s.ActsFrom) { Lie(); yield break; }
                if (_done < last)
                {
                    var a = _s.Acts[_done - _s.ActsFrom]; if (a.Board > _board.Count) { yield return NextStreet(gen); if (gen != _gen) yield break; continue; }
                    _done++; Step(a); yield return Pause(last - _done > 3 ? .1f : .3f); if (gen != _gen) yield break; continue;
                }
                if (_board.Count < _s.Board.Count) { yield return NextStreet(gen); if (gen != _gen) yield break; continue; }
                yield return Finale(gen); yield break;
            }
        }
        private void Step(ActState a)
        {
            int i = a.Seat; _put[i] += a.Put; string to = Session.Money(a.To); bool raised = a.Did == SharedHoldem.Raise || a.Did == SharedHoldem.Bet; _said[i] = a.Did == SharedHoldem.Fold ? "folds" : a.Did == SharedHoldem.Check_ ? "checks" : a.Did == SharedHoldem.Call ? "calls " + Session.Money(a.Put) : a.Did == SharedHoldem.Blind ? "" : a.AllIn ? "all-in" : a.Did == SharedHoldem.Bet ? "bets " + to : "raises to " + to;
            if (a.Did == SharedHoldem.Fold) { _mucked[i] = true; for (int k = 0; k < _hole[i].Count; k++) { var p = MuckPlace(i, k); Move(_hole[i][k].T, p.pos, p.rot, .3f, .05f); } Say("card_deal", .5f); } else if (a.Did == SharedHoldem.Check_) Say("button", .5f); else Say(raised && a.AllIn ? "chip_stack" : "chip_place"); NetChips();
            var b = i == Mine ? null : Body(i); if (b != null && b.AtDesk) { if (a.Did == SharedHoldem.Check_) b.Tap(); else b.Visit(Root.TransformPoint(a.Did == SharedHoldem.Fold ? At(CardsAt[i]) : BetSpot(i))); } else b?.Gesture(0);
        }
        private IEnumerator Gather(int gen)
        {
            bool any = false; for (int i = 0; i < 6; i++) if (_put[i] > _collected[i]) { Move(_bets[i].T, PotSpot, null, .32f, .03f, i * .02f); any = true; } if (!any) yield break; Say("chip_slide"); yield return Pause(.5f); if (gen != _gen) yield break;
            for (int i = 0; i < 6; i++) { _collected[i] = _put[i]; _bets[i].Set(0); _bets[i].T.localPosition = BetSpot(i); } _pot.Set(_collected.Sum());
        }
        private IEnumerator NextStreet(int gen)
        {
            yield return Pause(.35f); if (gen != _gen) yield break; yield return Gather(gen); if (gen != _gen) yield break; int n = _board.Count == 0 ? 3 : 1;
            for (int k = 0; k < n && _board.Count < _s.Board.Count; k++) { int i = _board.Count; var c = new CardObj(Root, Cards.Card(_s.Board[i]), CardScale); _board.Add(c); c.T.localPosition = DeckAt; c.T.localRotation = CardObj.Rot(0, false); var p = BoardSpot(i); Move(c.T, p.pos, p.rot, .3f, .09f); Dealer?.Gesture(); Say("card_flip", .9f); yield return Pause(.12f); if (gen != _gen) yield break; }
            for (int i = 0; i < 6; i++) if (_said[i] != "folds" && _said[i] != "all-in") _said[i] = ""; yield return Pause(_done >= _s.ActsFrom + _s.Acts.Count && _board.Count < _s.Board.Count ? .6f : .35f);
        }
        private IEnumerator Finale(int gen)
        {
            yield return Pause(.35f); if (gen != _gen) yield break; yield return Gather(gen); if (gen != _gen) yield break;
            if (_s.Seats.Count(x => x.Hands.Count > 0 && !x.Out) > 1)
            {
                _shown = true; for (int i = 0; i < 6; i++)
                {
                    if (i == Own || _s.Seats[i].Out || _hole[i].Count < 2) continue; for (int k = 0; k < 2; k++) { int code = _s.Seats[i].Hands[0].Cards[k]; if (code != Cards.Back) _hole[i][k].Show(Cards.Card(code)); var p = HoleSpot(i, k); Move(_hole[i][k].T, p.pos, p.rot, .3f, .1f); }
                    Say("card_flip"); yield return Pause(.3f); if (gen != _gen) yield break;
                }
                yield return Pause(.7f); if (gen != _gen) yield break;
            }
            for (int i = 0; i < 6; i++) if (_s.Seats[i].Returned > 0) { var p = new Pile(Root, PotSpot); p.Set(_s.Seats[i].Returned); _pushed.Add(p); Move(p.T, BetSpot(i), null, .45f, .05f); } _pot.Set(0); Say("chip_slide"); Dealer?.Gesture(1); yield return Pause(.7f); if (gen != _gen) yield break; NetEnd();
        }
        /// <summary>The hand is over on this screen: who won, and my money may be booked now.</summary>
        private void NetEnd()
        {
            _over = true; _acting = -1; foreach (var p in _pushed) p.Destroy(); _pushed.Clear(); bool shown = _s.Seats.Count(x => x.Hands.Count > 0 && !x.Out) > 1; var winners = Enumerable.Range(0, 6).Where(i => Won_(i) > 0).OrderByDescending(Won_).ToList();
            foreach (int w in winners) { _said[w] = "wins " + Session.Money(Won_(w)); if (w != Mine) Body(w)?.Gesture(1); } _banner = Ending(winners, _open ? Mine : -1, shown, NameAt, HandAt); for (int i = 0; i < 6; i++) { _bets[i].Set(0); _stacks[i].Set(_s.Seats[i].Stack); }
            Shown?.Invoke(Plot.id, _s.Round, "board " + string.Join(",", _board.Select(c => Cards.Code(c.Card.Value))) + string.Concat(Enumerable.Range(0, 6).Select(i => $" | {i} {(_hole[i].Count == 0 ? "no cards" : _s.Seats[i].Out ? "folded" : i == Own && !shown ? "??" : string.Join(",", _hole[i].Select(c => c.Card.HasValue ? Cards.Code(c.Card.Value).ToString() : "?")))} put {_put[i]:0.00} back {_s.Seats[i].Returned:0.00}")));
            if (!_open) return; _open = false; decimal staked = _put[Mine], back = _s.Seats[Mine].Returned; Finish(staked, back, quiet: Won_(Mine) == 0); if (Won_(Mine) == 0 && staked > BigBlind) Say("lose");
        }

        // ---------------------------------------------------------------- the player

        private static ActionOptions NetOptions(TableState s) => new ActionOptions(true, s.Choices.Contains(SharedHoldem.Check_), s.Call > 0, s.Call, s.Choices.Contains(SharedHoldem.Raise), s.MinRaise, s.MaxRaise);
        private bool NetTurn(TableState s) => !Busy && _s == s && !Missing && s.Phase == TablePhase.Turns && s.Turn == Mine && s.Choices.Count > 0 && (_asked != s.Step || Time.unscaledTime - _askedAt > 3); // an answer can be lost with the line
        private void Tell(int what, decimal to = 0) { _asked = Net.State.Step; _askedAt = Time.unscaledTime; Friends.Me.Act(Plot.id, what, 0, to); }
        private void NetDealMe() { _asked = -1; Friends.Me.ReadyUp(Plot.id); }

        private void NetPlay(Ui ui)
        {
            var s = Net.State; var mine = Net.MySeat; if (s == null || mine == null) { string t = "Taking your seat"; float tw = Ui.Width(t, 32, Face.Serif) + 70; ui.Panel(ui.W / 2 - tw / 2, 24, tw, 62); ui.Center(t, ui.W / 2, 55, 32, Pal.Cream, Face.Serif); return; }
            NetLabels(ui, s); int sec = s.Until > 0 ? Mathf.CeilToInt((float)Friends.Me.SecondsLeft(s)) : 0; bool company = s.Seats.Any(x => x.Player != 0 && x.Player != Friends.Me.Id);
            if (_banner.Length > 0 || !_over)
            {
                decimal pot = 0; for (int i = 0; i < 6; i++) pot += _put[i]; string street = _board.Count == 0 ? "Before the flop   " : _board.Count == 3 ? "Flop   " : _board.Count == 4 ? "Turn   " : "River   ", line = _over ? _banner : street + "Pot " + Session.Money(pot);
                float w = Mathf.Clamp(Ui.Width(line, 32, Face.Serif) + 70, 320, 620), x = ui.W / 2 - w / 2; ui.Panel(x, 24, w, 62); ui.Center(line, ui.W / 2, 55, 32, IWon ? Pal.Gold : Pal.Cream, Face.Serif, w - 30);
            }
            void Hint(string t, Color? c = null) => ui.Center(t, ui.W / 2, ui.H - 130, 26, c ?? Pal.Cream, Face.Bold);
            if (NetTurn(s))
            {
                var o = NetOptions(s); if (_turnStep != s.Step) { _turnStep = s.Step; _raiseTo = o.MinRaiseTo; } string raise = (o.IsOpeningBet ? "Bet " : "Raise to ") + Session.Money(_raiseTo);
                int pick = Row(ui, (o.CanCheck ? "Check" : "Call " + Session.Money(o.CallAmount), true, Lbc.Act.Deal), (o.CanRaise ? _raiseTo >= o.MaxRaiseTo ? "All in" : raise : "Raise", o.CanRaise, Lbc.Act.Raise), ("Fold", !o.CanCheck, Lbc.Act.Fold)); if (o.CanRaise) RaisePanel(ui, o);
                if (pick == 0) Tell(o.CanCheck ? SharedHoldem.Check_ : SharedHoldem.Call); else if (pick == 1) Tell(SharedHoldem.Raise, Clamp(_raiseTo)); else if (pick == 2) Tell(SharedHoldem.Fold);
            }
            else if (_over && !Busy && (s.Phase <= TablePhase.Betting || s.Phase == TablePhase.Result))
            {
                bool can = Session.ToBet >= BigBlind; string wait = string.Join(" and ", s.Seats.Where(x => x.Player != 0 && x.Player != Friends.Me.Id && !x.Ready && !x.Away && !x.Leaving && x.Stack >= BigBlind).Select(x => x.Name)), next = s.Phase == TablePhase.Betting && sec > 0 ? "Next hand in " + sec : "";
                if (!mine.Ready) { if (Row(ui, ("Deal", can, Lbc.Act.Deal)) == 0) NetDealMe(); if (!can) Hint("You need at least $1 to play a hand."); else if (next != "") Hint(next + ". Press Deal to play it.", Pal.Gold); else if (_s == null) Hint("You play with your whole bankroll. Press Deal to post the blinds."); }
                else if (wait != "") Hint((next == "" ? "You play the next hand" : next) + ". Waiting for " + wait); else Hint("Here we go");
            }
            else if (!_over && !_open) Hint("You play in the next hand");
            else if (!_over && mine.Out)
            {
                bool friends = s.Seats.Any(x => x.Player != 0 && !x.Bot && !x.Out && x.Hands.Count > 0); if (ui.Key(Lbc.Act.Deal)) { _hurry = true; if (!friends && _hurried != s.Round) { _hurried = s.Round; Friends.Me.Act(Plot.id, SharedHoldem.Hurry); } }
                ui.Center("You folded. " + (friends ? "You may stand up" : Keys.Name(Lbc.Act.Deal) + " to hurry"), ui.W / 2, ui.H - 64, 24, Pal.Dim, Face.Bold);
            }
            if (!Busy && !_over && s.Phase == TablePhase.Turns && s.Turn >= 0 && (s.Turn == Mine || s.Seats[s.Turn].Player != 0 && !s.Seats[s.Turn].Bot) && (company || s.Turn != Mine)) { string t = (s.Turn == Mine ? "Your turn" : s.Seats[s.Turn].Name + " thinks") + (sec > 0 ? "   " + sec : ""); float w = Ui.Width(t, 26, Face.Bold) + 44; ui.Round(ui.W / 2 - w / 2, 94, w, 40, 12, Pal.Glass); ui.Center(t, ui.W / 2, 114, 26, sec > 0 && sec <= 5 ? Pal.Lose : s.Turn == Mine ? Pal.Gold : Pal.Cream, Face.Bold); }
            if (!_over && _open && !mine.Out && _board.Count >= 3 && _hole[Mine].Count == 2 && _hole[Mine][0].Card.HasValue) { string t = "You have " + HandName(HandEvaluator.Evaluate(_hole[Mine].Concat(_board).Select(c => c.Card.Value).ToList())); float w = Ui.Width(t, 26, Face.Bold) + 40; ui.Round(ui.W / 2 - w / 2, ui.H - 152, w, 40, 12, Pal.Glass); ui.Center(t, ui.W / 2, ui.H - 132, 26, Pal.Gold); }
        }

        /// <summary>Friends whose name and money stand on a plate at my table: no second sign over the head.</summary>
        internal static bool Plated(int player) => Time.frameCount - _platedAt <= 1 && _plated.Contains(player);
        private static readonly HashSet<int> _plated = new HashSet<int>(); private static int _platedAt = -9;
        private readonly Rect[] _plates = new Rect[6];
        private void NetLabels(Ui ui, TableState s)
        {
            var cam = Stage.Cam; Vector2 On(Vector3 local) { var v = cam.WorldToViewportPoint(Root.TransformPoint(local)); return new Vector2(v.x * ui.W, (1 - v.y) * ui.H); } const float w = 190, h = 92; bool showdown = _over && _shown; int turn = !_over && !Busy && s.Phase == TablePhase.Turns ? s.Turn : -1;
            float low = ui.H - 306; for (int i = 0; i < 6; i++) { if (i == Mine || !There(i)) { _plates[i] = default; continue; } bool near = Mathf.Abs(Mathf.DeltaAngle(Yaw(i), Yaw(Mine))) < 60; var p = On(_seats[i].localPosition + new Vector3(0, near ? 1.36f : 1.62f, 0)); float px = Mathf.Clamp(p.x - w / 2, 14, ui.W - w - 14); _plates[i] = new Rect(px, Mathf.Clamp(p.y - h, PlateTop(px), low), w, h); }
            for (int n = 0; n < 6; n++) for (int i = 0; i < 6; i++) for (int k = i + 1; k < 6; k++) if (_plates[i].width > 0 && _plates[k].width > 0) { float over = w + 8 - Mathf.Abs(_plates[i].x - _plates[k].x); if (over <= 0 || Mathf.Abs(_plates[i].y - _plates[k].y) >= h + 8) continue; float d = (_plates[i].x <= _plates[k].x ? -1 : 1) * over / 2; _plates[i].x = Mathf.Clamp(_plates[i].x + d, 14, ui.W - w - 14); _plates[k].x = Mathf.Clamp(_plates[k].x - d, 14, ui.W - w - 14); }
            _plated.Clear(); _platedAt = Time.frameCount; for (int i = 0; i < 6; i++) if (_plates[i].width > 0) { _plates[i].y = Mathf.Max(_plates[i].y, PlateTop(_plates[i].x)); if (s.Seats[i].Player != 0 && !s.Seats[i].Bot) _plated.Add(s.Seats[i].Player); }
            for (int i = 0; i < 6; i++)
            {
                if (_plates[i].width == 0) continue; var seat = s.Seats[i]; float x = _plates[i].x, y = _plates[i].y; bool won = _over && Won_(i) > 0, his = turn == i, guest = seat.Player != 0 && seat.Bot, playing = !_over && _s != null && _s.Seats[i].Hands.Count > 0, folded = playing && _mucked[i]; float a = folded || seat.Away ? .55f : 1; ui.Panel(x, y, w, h, a);
                if (his || won) ui.Outline(x - 2, y - 2, w + 4, h + 4, 18, won ? Pal.Win : Pal.Gold); ui.Center(guest ? seat.Name + "'s last hand" : seat.Name, x + w / 2, y + 18, 24, Pal.A(seat.Player != 0 ? Friends.ColourOf(seat.Player) : his ? Pal.Gold : Pal.Cream, a), Face.Bold, w - 16); ui.Center(Session.Money(StackOf(i)), x + w / 2, y + 45, 23, Pal.A(Pal.Cream, a), Face.Digits);
                string say = _said[i]; if (showdown && !won && _s.Seats[i].Hands.Count > 0) say = _s.Seats[i].Out ? "folds" : HandAt(i); if (his && string.IsNullOrEmpty(say)) say = "thinking"; if (seat.Leaving) say = "left"; else if (seat.Away) say = "away"; else if (_over && s.Phase != TablePhase.Running && seat.Ready) say = "ready"; else if (!_over && !playing && seat.Player != 0) say = "next hand";
                if (!string.IsNullOrEmpty(say)) ui.Center(say, x + w / 2, y + 72, 21, Pal.A(won ? Pal.Win : say == "folds" ? Pal.Dim : say == "all-in" || say.StartsWith("raises") || say.StartsWith("bets") ? Pal.Lose : Pal.Gold, a), Face.Bold, w - 14);
            }
            if (Mine >= 0) { bool won = IWon; string say = _played == Mine ? _said[Mine] : ""; if (_over && _shown && !won && _played == Mine) say = HandAt(Mine); if (!_over && _open && string.IsNullOrEmpty(say) && s.Button == Mine) say = "you deal"; MyPlate(ui, Friends.NameOf(Friends.Me.Id), _over || !_open ? Session.ToBet : StackOf(Mine), say, won, won || NetTurn(s)); }
            if (_over || _s == null) return; decimal pot = _collected.Sum(); if (pot > 0 && _pot != null && !_shown && _pushed.Count == 0) { var p = On(PotSpot + new Vector3(0, .13f, 0)); string t = Session.Money(pot); float pw = Ui.Width(t, 24, Face.Digits) + 28; ui.Round(p.x - pw / 2, p.y - 20, pw, 36, 12, Pal.Glass); ui.Center(t, p.x, p.y - 2, 24, Pal.Gold, Face.Digits); }
            for (int i = 0; i < 6; i++) { decimal bet = _put[i] - _collected[i]; if (bet <= 0) continue; var p = On(BetSpot(i) + Facing * (i == Mine ? new Vector3(.12f, 0, 0) : new Vector3(0, 0, -.075f))); ui.Center(Session.Money(bet), p.x, p.y + 6, 21, Pal.Cream, Face.Digits); }
        }

        private void NetAuto()
        {
            var s = Net.State; var mine = Net.MySeat; if (s == null || mine == null || Busy) return; if (_over && (s.Phase <= TablePhase.Betting || s.Phase == TablePhase.Result)) { if (!mine.Ready && Session.ToBet >= BigBlind) NetDealMe(); return; } if (!NetTurn(s)) return;
            var o = NetOptions(s); int roll = Rng.Next(0, 100); if (roll < 10 && !o.CanCheck) Tell(SharedHoldem.Fold); else if (roll < 72 || !o.CanRaise) Tell(o.CanCheck ? SharedHoldem.Check_ : SharedHoldem.Call); else { int size = Rng.Next(0, 9); Tell(SharedHoldem.Raise, size < 4 ? o.MinRaiseTo : size < 6 ? Clamp(PotNow * .5m + o.CallAmount) : size < 8 ? Clamp(PotNow + o.CallAmount) : o.MaxRaiseTo); }
        }
    }
}
