using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Poker;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>
    /// The private match: no-limit Hold'em against five house regulars, run by Casino.Core's HoldemTable and HoldemBot
    /// as in the 2D game. The player sits down with the whole bankroll; each hand is booked once, when it ends.
    /// </summary>
    [Game("poker", "Texas Hold'em")]
    public sealed partial class Holdem : Station
    {
        /// <summary>Chips standing on the felt, a column for each value.</summary>
        private sealed class Pile
        {
            private static readonly (decimal value, decimal keep)[] Values = { (1000, 900), (500, 400), (100, 80), (25, 20), (5, 5), (1, 0), (.5m, 0) };
            private const float Scale = 1.4f;
            private readonly List<GameObject> _chips = new List<GameObject>(); public readonly Transform T; public readonly Vector3 Home; private decimal _amount;
            public Pile(Transform parent, Vector3 at) { T = new GameObject("pile").transform; T.SetParent(parent, false); T.localPosition = Home = at; }
            public void Set(decimal amount)
            {
                if (amount == _amount) return; _amount = amount; foreach (var c in _chips) Object.Destroy(c); _chips.Clear();
                decimal left = amount; int column = 0;
                foreach (var (v, keep) in Values)
                {
                    // hold some back for smaller chips, so that a stack looks like a stack
                    int n = (int)Math.Floor(Math.Max(0, left - keep) / v); if (n <= 0) continue; left -= n * v;
                    var (body, spots) = Art.ChipColors(v);
                    for (int i = 0; i < Math.Min(n, 20); i++)
                    {
                        var g = Kit.Model("chip", T, new Vector3((column % 3 - 1) * .057f, i * .0034f * Scale, column / 3 * .057f), (column * 61 + i * 137) % 360, Scale);
                        Kit.Tint(g, "tint_primary", body); Kit.Tint(g, "tint_secondary", spots); Kit.Canvas(g, "canvas_face", Art.Chip(v)); _chips.Add(g);
                    }
                    column++;
                }
            }
            public void Destroy() { if (T != null) Object.Destroy(T.gameObject); }
        }

        private const decimal SmallBlind = .5m, BigBlind = 1m, BotBuyIn = 100m;
        private const float FeltY = .8f, CardScale = 1.8f, Tilt = -40;
        private static readonly string[] BotNames = { "Vinny", "Lola", "Ace", "Mabel", "Rex", "Ginny", "Sal", "Dot" };

        // where things lie on the felt for each seat (x, z); seat 0 is the player, then clockwise
        private static readonly Vector2[] CardsAt = { new Vector2(0, -.44f), new Vector2(-.8f, -.34f), new Vector2(-.95f, .14f), new Vector2(-.5f, .37f), new Vector2(.95f, .14f), new Vector2(.8f, -.34f) };
        private static readonly Vector2[] StackAt = { new Vector2(-.3f, -.45f), new Vector2(-.99f, -.19f), new Vector2(-.9f, .34f), new Vector2(-.76f, .39f), new Vector2(.9f, .34f), new Vector2(.99f, -.19f) };
        private static readonly Vector2[] BetAt = { new Vector2(0, -.19f), new Vector2(-.55f, -.2f), new Vector2(-.66f, .08f), new Vector2(-.34f, .22f), new Vector2(.66f, .08f), new Vector2(.55f, -.2f) };
        private static readonly Vector2[] ButtonAt = { new Vector2(.2f, -.45f), new Vector2(-.64f, -.44f), new Vector2(-1.08f, .02f), new Vector2(-.28f, .46f), new Vector2(1.08f, .02f), new Vector2(.64f, -.44f) };
        private static readonly Vector3 PotAt = new Vector3(0, FeltY, .23f), DeckAt = new Vector3(0, FeltY + .04f, .5f), MuckAt = new Vector3(.33f, FeltY + .002f, .44f);

        private Felt _felt; private List<Transform> _seats; private GameObject _button;
        private HoldemTable _table;
        private readonly Person[] _people = new Person[6];
        private readonly List<CardObj>[] _hole = new List<CardObj>[6];
        private readonly List<CardObj> _board = new List<CardObj>();
        private readonly Pile[] _stacks = new Pile[6], _bets = new Pile[6]; private Pile _pot; private readonly List<Pile> _pushed = new List<Pile>();
        private readonly decimal[] _collected = new decimal[6]; private readonly string[] _said = new string[6]; private readonly bool[] _mucked = new bool[6];
        private HandResult _result; private bool _over = true, _shown, _unpaid, _hurry; private int _gen, _acting = -1;
        private decimal _raiseTo; private string _banner = "";
        private int _actions, _showdowns, _splits, _sidePots, _wins, _losses, _refunds; private readonly int[] _kinds = new int[6], _mine = new int[6];

        public override decimal MaxBet => 0;
        public override string Info => "No-limit, blinds $0.50 / $1, five house regulars";
        public override (Vector3 eye, Vector3 look)[] Views => new[]
        {
            Turned((new Vector3(0, 1.98f, -1.66f), new Vector3(0, .74f, -.06f))),
            Turned((new Vector3(0, 2.55f, -.9f), new Vector3(0, .8f, -.04f))),
        };
        // wide enough to see all the seats on any screen shape
        public override float Fov => 2 * Mathf.Rad2Deg * Mathf.Atan(Mathf.Max(.4877f, 1.08f / Mathf.Max(1, Stage.Cam.aspect)));
        public override float TalkTop => 94;
        public override bool CanLeave => Net != null ? !_open || Folded_ : _over && !Busy;
        public override string LeaveReason => "Finish the hand first";

        private PokerSeat Me => _table.Seats[0];
        private bool CanDeal => _over && Session.ToBet >= BigBlind;
        private bool MyTurn => !_over && !Busy && _table.ToAct != null && _table.ToAct.IsHuman;
        private static Vector3 At(Vector2 v, float lift = 0) => new Vector3(v.x, FeltY + lift, v.y);

        // ---------------------------------------------------------------- build and sit

        public override void Build()
        {
            var table = Kit.Model("table_poker", Root);
            _felt = new Felt(this, 2.7f, 1.5f, FeltY, 0, 0, 800); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); Paint();
            SeatHeight = .48f; PlayerSeat = 0;
            _seats = Seats(table, "armchair", Floors.Cloth(Plot, Pal.Hex("#14462F")));
            Chairs = new List<Transform>(); // the chairs belong to the match; the crowd stays out
            AddDealer(Marker(table, "dealer", new Vector3(0, 0, 1.05f)));
            _button = Kit.Model("dealer_button", Root, default, 0, 1.6f);
            var face = new Pad(192, 192); face.Draw(Pal.Hex("#F4F1E6"), g => { g.Ring(96, 96, 90, Pal.Ink); g.Center("DEALER", 96, 98, 40, Pal.Ink, Face.Bold); });
            Kit.Canvas(_button, "canvas_face", face.Texture); _button.SetActive(false);
        }

        private void Paint(int face = 0) => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#0C5236")), g =>
        {
            g.Sprite(Shapes.Soft, -100, -200, g.W + 200, g.H + 400, Floors.Cloth(Plot, new Color(.12f, .55f, .36f, .5f)));
            void Oval(float rx, float ry, float thick, Color c)
            {
                const int n = 120; float cx = g.W / 2f, cy = g.H / 2f;
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2 / n, b = (i + 1) * Mathf.PI * 2 / n;
                    g.Line(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry, cx + Mathf.Cos(b) * rx, cy + Mathf.Sin(b) * ry, thick, c);
                }
            }
            Oval(806, 362, 7, Pal.A(Pal.Gold, .85f)); Oval(786, 344, 2, Pal.A(Pal.Gold, .45f));
            for (int i = 0; i < 5; i++) { bool side = face % 180 != 0; var p = Px(side ? new Vector2(0, .02f + (i - 2) * .128f) : new Vector2((i - 2) * .128f, .02f)); float w = side ? 134 : 98, h = side ? 98 : 134; g.Outline(p.x - w / 2, p.y - h / 2, w, h, 12, Pal.A(Pal.Cream, .3f)); }
            if (face % 180 != 0) return; // the cards lie where the name would be
            g.Center("LUCKY BREAK", g.W / 2, 708, 74, Pal.A(Pal.Gold, .8f), Face.Serif);
            g.Center("NO-LIMIT HOLD'EM    BLINDS $0.50 / $1", g.W / 2, 762, 27, Pal.A(Pal.Cream, .6f), Face.Bold);
        });
        private Vector2 Px(Vector2 at) => new Vector2((at.x / 2.7f + .5f) * _felt.W, (.5f - at.y / 1.5f) * _felt.H);

        protected override void OnSit() { if (Net == null) Open(); }

        private void Open()
        {
            Close();
            var names = BotNames.OrderBy(_ => Rng.Next(0, 1000)).Take(5).ToList();
            var seats = new List<PokerSeat> { new PokerSeat(Session.Player.Name, Session.ToBet, isHuman: true) };
            seats.AddRange(names.Select(n => new PokerSeat(n, BotBuyIn, isHuman: false)));
            _table = new HoldemTable(seats, SmallBlind, BigBlind, Rng);
            for (int i = 1; i < 6; i++)
            {
                Regular(i, names[i - 1]);
            }
            for (int i = 0; i < 6; i++) { _hole[i] = new List<CardObj>(); _stacks[i] = new Pile(Root, At(StackAt[i])); _bets[i] = new Pile(Root, At(BetAt[i])); _stacks[i].Set(seats[i].Stack); _said[i] = ""; }
            _pot = new Pile(Root, PotAt);
        }

        private void Regular(int seat, string name)
        {
            string[] models = { "person_man", "person_woman", "person_man2", "person_woman2" }; int n = Mathf.Max(0, Array.IndexOf(BotNames, name)); var chair = _seats[seat];
            var p = _people[seat] = Person.Make(models[n % 4], Root, chair.localPosition, chair.localEulerAngles.y, 977 + n * 31);
            p.SeatHeight = .48f; p.Pose = Pose.Sit; Crowd.Hands(p, chair.position, chair.forward, this, .045f, false);
        }

        private void Close()
        {
            _gen++; _over = true; _unpaid = false; _result = null; _banner = ""; _acting = -1;
            if (_table == null) return;
            ClearCards(); foreach (var p in _people) p?.Remove(); for (int i = 0; i < 6; i++) { _people[i] = null; _stacks[i].Destroy(); _bets[i].Destroy(); }
            _pot.Destroy(); _button.SetActive(false); _table = null;
        }

        protected override decimal AtRisk => Net != null ? _open ? _put[PlayerSeat] : 0 : Me.Committed;
        protected override void OnLeave() { if (Net == null) Close(); else NetUp(); }

        private void ClearCards()
        {
            foreach (var list in _hole) { if (list == null) continue; foreach (var c in list) Object.Destroy(c.Go); list.Clear(); }
            foreach (var c in _board) Object.Destroy(c.Go); _board.Clear();
            foreach (var p in _pushed) p.Destroy(); _pushed.Clear();
        }

        public override void Tick(float dt, bool active) { foreach (var p in _people) p?.Tick(dt); }

        // ---------------------------------------------------------------- where the cards lie

        private float Yaw(int seat) => seat == 0 ? 0 : _seats[seat].localEulerAngles.y;

        private (Vector3 pos, Quaternion rot) HolePlace(int seat, int k)
        {
            float side = k == 0 ? -1 : 1;
            if (seat == 0) // lifted a little so that the player can read them
                return (At(CardsAt[0], .056f + k * .001f) + new Vector3(side * .061f, 0, 0), Quaternion.Euler(Tilt, 0, 0));
            if (_shown && _table.Seats[seat].InHand)
                // pushed towards the middle, out from under the player's hands
                return (At(CardsAt[seat] * (seat == 1 || seat == 5 ? .76f : .86f), .004f + k * .001f) + new Vector3(side * .06f, 0, 0), CardObj.Rot(0, true));
            var turn = Quaternion.Euler(0, Yaw(seat), 0);
            return (At(CardsAt[seat], .002f + k * .001f) + turn * new Vector3(side * .044f, 0, 0), CardObj.Rot(Yaw(seat) + side * 5, false));
        }

        private static (Vector3 pos, Quaternion rot) MuckPlace(int seat, int k) => (MuckAt + new Vector3((seat - 3) * .012f, seat * .0012f + k * .0006f, k * .02f), CardObj.Rot(seat * 47 + k * 25, false));
        private static (Vector3 pos, Quaternion rot) BoardPlace(int i) => (new Vector3((i - 2) * .128f, FeltY + .002f, .02f), CardObj.Rot(0, true));

        private void Put(Transform t, (Vector3 pos, Quaternion rot) p) { t.localPosition = p.pos; t.localRotation = p.rot; }

        // ---------------------------------------------------------------- chips and words

        private decimal Winnings(int seat) => _result != null && _result.Winnings.TryGetValue(seat, out var w) ? w : 0;

        /// <summary>What a seat really won. Core also hands an uncalled bet back as winnings; that is not a win.</summary>
        private decimal Won(int seat)
        {
            decimal other = 0; for (int i = 0; i < 6; i++) if (i != seat) other = Math.Max(other, _table.Seats[i].Committed);
            return Math.Max(0, Winnings(seat) - Math.Max(0, _table.Seats[seat].Committed - other));
        }

        /// <summary>Stacks in front of the seats; winnings appear only once the pot has been pushed over.</summary>
        private void ShowStacks()
        {
            for (int i = 0; i < 6; i++) _stacks[i].Set(_table.Seats[i].Stack - (_unpaid ? Winnings(i) : 0));
        }
        private void ShowBets() { for (int i = 0; i < 6; i++) _bets[i].Set(_table.Seats[i].Committed - _collected[i]); ShowStacks(); }

        private string Describe(PokerAction a)
        {
            var opt = _table.Options();
            switch (a.Type)
            {
                case PokerActionType.Fold: return "folds";
                case PokerActionType.Check: return "checks";
                case PokerActionType.Call: return "calls " + Session.Money(opt.CallAmount);
                default: return a.ToAmount >= opt.MaxRaiseTo ? "all-in" : (opt.IsOpeningBet ? "bets " : "raises to ") + Session.Money(a.ToAmount);
            }
        }

        private static string HandName(HandValue v)
        {
            string[] plural = { "", "", "Twos", "Threes", "Fours", "Fives", "Sixes", "Sevens", "Eights", "Nines", "Tens", "Jacks", "Queens", "Kings", "Aces" };
            var t = v.Tiebreak;
            switch (v.Category)
            {
                case HandCategory.StraightFlush: return t.Count > 0 && t[0] == 14 ? "Royal Flush" : "Straight Flush";
                case HandCategory.FourOfAKind: return "Four " + plural[t[0]];
                case HandCategory.FullHouse: return "Full House";
                case HandCategory.Flush: return "Flush";
                case HandCategory.Straight: return "Straight";
                case HandCategory.ThreeOfAKind: return "Three " + plural[t[0]];
                case HandCategory.TwoPair: return "Two Pair";
                case HandCategory.OnePair: return "Pair of " + plural[t[0]];
                default: return "High Card";
            }
        }

        private string HandOf(int seat) => _table.Seats[seat].InHand && _table.Board.Count == 5 && _board.Count == 5
            ? HandName(HandEvaluator.Evaluate(_table.Seats[seat].Hole.Concat(_table.Board).ToList())) : null;

        // ---------------------------------------------------------------- the hand

        /// <summary>Sets up a new hand in the rules. Returns the result if the blinds already ended it.</summary>
        private HandResult NewHand()
        {
            _gen++; ClearCards();
            Me.BuyIn(Session.ToBet);
            foreach (var s in _table.Seats) if (!s.IsHuman && s.Stack < BigBlind) s.BuyIn(BotBuyIn);
            _result = null; _over = false; _shown = false; _unpaid = false; _hurry = false; _banner = ""; _acting = -1;
            for (int i = 0; i < 6; i++) { _said[i] = ""; _collected[i] = 0; _mucked[i] = false; _bets[i].T.localPosition = _bets[i].Home; _bets[i].Set(0); }
            _pot.Set(0);
            var r = _table.StartHand();
            if (r != null) { _result = r; _unpaid = true; }
            _button.SetActive(true);
            return r;
        }

        private void StartHand() { if (!CanDeal) return; var r = NewHand(); Run(Dealing(r, _gen)); }

        private IEnumerator Pause(float seconds) { yield return _hurry ? seconds * .2f : seconds; }

        private IEnumerator Dealing(HandResult r, int gen)
        {
            Say("card_shuffle"); Move(_button.transform, At(ButtonAt[_table.ButtonIndex], .001f), null, .35f, .05f);
            ShowBets(); Say("chip_place");
            yield return Pause(.35f); if (gen != _gen) yield break;
            var funded = Enumerable.Range(1, 6).Select(k => (_table.ButtonIndex + k) % 6).Where(i => _table.Seats[i].HasCards).ToList();
            for (int k = 0; k < 2; k++)
                foreach (int i in funded)
                {
                    var card = new CardObj(Root, _table.Seats[i].Hole[k], CardScale); _hole[i].Add(card);
                    card.T.localPosition = DeckAt; card.T.localRotation = CardObj.Rot(0, false);
                    var to = i == 0 ? (At(CardsAt[0], .003f + k * .001f) + new Vector3(k == 0 ? -.061f : .061f, 0, 0), CardObj.Rot(0, false)) : HolePlace(i, k);
                    Move(card.T, to.Item1, to.Item2, .26f, .08f); Dealer?.Gesture(); Say("card_deal", .8f);
                    yield return Pause(.09f); if (gen != _gen) yield break;
                }
            yield return Pause(.3f); if (gen != _gen) yield break;
            for (int i = 1; i < 6; i++) if (_table.Seats[i].HasCards) _people[i]?.Visit(Root.TransformPoint(HolePlace(i, 0).pos));
            // the player peeks: the own two cards come up towards the eyes
            for (int k = 0; k < _hole[0].Count; k++) { var p = HolePlace(0, k); Move(_hole[0][k].T, p.pos, p.rot, .25f, .02f); }
            Say("card_flip");
            yield return Pause(.3f); if (gen != _gen) yield break;
            yield return Advance(r, gen);
        }

        /// <summary>Everything after an action: bets to the pot, new board cards, the other players, the end.</summary>
        private IEnumerator Advance(HandResult r, int gen)
        {
            while (true)
            {
                Muck();
                if (r != null || _table.Board.Count > _board.Count)
                {
                    yield return Pause(.35f); if (gen != _gen) yield break;
                    yield return Collect(gen); if (gen != _gen) yield break;
                    while (_board.Count < _table.Board.Count)
                    {
                        int group = _board.Count == 0 ? 3 : 1;
                        for (int k = 0; k < group; k++) { DealBoard(); yield return Pause(.12f); if (gen != _gen) yield break; }
                        yield return Pause(_board.Count < _table.Board.Count ? .6f : .35f); if (gen != _gen) yield break;
                    }
                    for (int i = 0; i < 6; i++) if (_table.Seats[i].CanAct) _said[i] = "";
                }
                if (r != null) { yield return Finishing(gen); yield break; }
                if (_table.ToAct == null || _table.ToAct.IsHuman) break;
                _acting = _table.ToActIndex;
                yield return Pause(Me.Folded ? .3f : .6f); if (gen != _gen) yield break;
                r = BotAct(); ShowBets();
            }
            _acting = 0; _hurry = false;
            var opt = _table.Options(); _raiseTo = opt.MinRaiseTo;
        }

        private HandResult BotAct()
        {
            int i = _table.ToActIndex; var s = _table.Seats[i];
            var action = HoldemBot.Decide(new BotView(s.Hole, _table.Board, _table.Options(), _table.Pot, s.Stack, _table.BigBlind), Rng);
            return Apply(i, action);
        }

        private HandResult Apply(int i, PokerAction action)
        {
            _said[i] = Describe(action); _actions++; _kinds[(int)action.Type]++; if (_said[i] == "all-in") _kinds[5]++;
            if (i == 0) { _mine[(int)action.Type]++; if (_said[i] == "all-in") _mine[5]++; }
            var r = _table.Act(action);
            if (r != null) { _result = r; _unpaid = true; _acting = -1; }
            if (action.Type == PokerActionType.Fold) Say("card_deal", .5f);
            else if (action.Type == PokerActionType.Check) Say("button", .5f);
            else Say(_said[i] == "all-in" ? "chip_stack" : "chip_place");
            var p = _people[i]; if (p != null && p.AtDesk) { if (action.Type == PokerActionType.Check) p.Tap(); else p.Visit(Root.TransformPoint(At(action.Type == PokerActionType.Fold ? CardsAt[i] : BetAt[i]))); } else p?.Gesture(0);
            return r;
        }

        /// <summary>Cards of folded players go to the middle.</summary>
        private void Muck()
        {
            for (int i = 0; i < 6; i++)
                if (_table.Seats[i].Folded && !_mucked[i])
                {
                    _mucked[i] = true;
                    for (int k = 0; k < _hole[i].Count; k++) { var p = MuckPlace(i, k); Move(_hole[i][k].T, p.pos, p.rot, .3f, .05f); }
                }
        }

        private IEnumerator Collect(int gen)
        {
            bool any = false;
            for (int i = 0; i < 6; i++) if (_table.Seats[i].Committed > _collected[i]) { _bets[i].Set(_table.Seats[i].Committed - _collected[i]); Move(_bets[i].T, PotAt, null, .32f, .03f, i * .02f); any = true; }
            if (!any) yield break;
            Say("chip_slide");
            yield return Pause(.5f); if (gen != _gen) yield break;
            for (int i = 0; i < 6; i++) { _collected[i] = _table.Seats[i].Committed; _bets[i].Set(0); _bets[i].T.localPosition = _bets[i].Home; }
            _pot.Set(_table.Pot);
        }

        private void DealBoard()
        {
            int i = _board.Count; var card = new CardObj(Root, _table.Board[i], CardScale); _board.Add(card);
            card.T.localPosition = DeckAt; card.T.localRotation = CardObj.Rot(0, false);
            var p = BoardPlace(i); Move(card.T, p.pos, p.rot, .3f, .09f); Dealer?.Gesture(); Say("card_flip", .9f);
        }

        private IEnumerator Finishing(int gen)
        {
            _acting = -1;
            if (_result.WentToShowdown)
            {
                _shown = true;
                for (int i = 1; i < 6; i++)
                {
                    if (!_table.Seats[i].InHand) continue;
                    for (int k = 0; k < _hole[i].Count; k++) { var p = HolePlace(i, k); Move(_hole[i][k].T, p.pos, p.rot, .3f, .1f); }
                    Say("card_flip"); yield return Pause(.3f); if (gen != _gen) yield break;
                }
                yield return Pause(.7f); if (gen != _gen) yield break;
            }
            // push the pot over to the winners
            var winners = _result.Winnings.Where(p => p.Value > 0).ToList();
            foreach (var w in winners)
            {
                var p = new Pile(Root, PotAt); p.Set(w.Value); _pushed.Add(p); Move(p.T, At(BetAt[w.Key]), null, .45f, .05f);
            }
            _pot.Set(0); Say("chip_slide"); Dealer?.Gesture(1);
            yield return Pause(.7f); if (gen != _gen) yield break;
            End();
        }

        /// <summary>The hand is over: show who won and book the player's money.</summary>
        private void End()
        {
            _unpaid = false; _over = true; _acting = -1;
            foreach (var p in _pushed) p.Destroy(); _pushed.Clear();
            ShowStacks();
            decimal committed = Me.Committed, returned = Winnings(0), net = returned - committed;
            var winners = Enumerable.Range(0, 6).Where(i => Won(i) > 0).OrderByDescending(Won).ToList();
            foreach (int w in winners) { _said[w] = "wins " + Session.Money(Won(w)); if (w != 0) _people[w]?.Gesture(1); }
            _banner = Ending(winners, 0, _result.WentToShowdown, k => _table.Seats[k].Name, HandOf);
            if (GameRoot.Testing)
            {
                if (_result.WentToShowdown) _showdowns++; if (winners.Count > 1) _splits++; if (_result.Pots.Count > 1) _sidePots++; if (net > 0) _wins++; else if (net < 0) _losses++;
                for (int i = 0; i < 6; i++) if (Winnings(i) > 0 && Won(i) == 0) _refunds++;
            }
            if (committed > 0 || returned > 0)
            {
                // no pop-up over the table for a hand the player did not win: the banner already says who did
                Finish(committed, returned, quiet: Won(0) == 0);
                if (Won(0) == 0 && committed > BigBlind) Say("lose");
                if (GameRoot.Testing && Rounds % 50 == 0) Debug.Log($"SOAK poker cover after {Rounds} booked hands: {_actions} actions (fold {_kinds[0]}, check {_kinds[1]}, call {_kinds[2]}, bet {_kinds[3]}, raise {_kinds[4]}, all-in {_kinds[5]}), showdowns {_showdowns}, split pots {_splits}, side pots {_sidePots}, won {_wins}, lost {_losses}, uncalled bets handed back to a loser {_refunds}; the player alone: fold {_mine[0]}, check {_mine[1]}, call {_mine[2]}, bet {_mine[3]}, raise {_mine[4]}, all-in {_mine[5]}");
            }
        }

        /// <summary>The line at the top after a hand.</summary>
        private static string Ending(List<int> winners, int me, bool shown, Func<int, string> name, Func<int, string> handOf)
        {
            string names = string.Join(" and ", winners.Select(k => k == me ? "you" : name(k)));
            // one hand name only if every winner holds it (side pots can go to different hands)
            var hands = shown ? winners.Select(handOf).Distinct().ToList() : new List<string>();
            string hand = hands.Count == 1 ? hands[0] : null, with = hand != null ? " with " + hand : "";
            if (winners.Count == 0) return "Hand over";
            if (!winners.Contains(me)) return names + (winners.Count > 1 ? " win" : " wins") + (shown ? with : ", everyone folded");
            if (!shown) return "Everyone folds. The pot is yours";
            return winners.Count > 1 ? "Pot shared by " + names : "You win" + with;
        }

        private void Act(PokerAction action)
        {
            if (!MyTurn) return;
            var r = Apply(0, action); ShowBets(); _acting = -1;
            Run(Advance(r, _gen));
        }

        private decimal PotNow => Net != null ? Net.State.Pot : _table.Pot;
        private decimal Clamp(decimal to) { var o = Net != null ? NetOptions(Net.State) : _table.Options(); return Math.Min(Math.Max(Math.Round(to, 2), o.MinRaiseTo), o.MaxRaiseTo); }

        // ---------------------------------------------------------------- the interface

        public override void Play(Ui ui, float dt)
        {
            if (Net != null) { NetPlay(ui); return; } if (_table == null) return;
            if (_over && !Busy && Me.Stack != Session.ToBet && _result == null) _stacks[0].Set(Session.ToBet);
            Labels(ui);
            if (_banner.Length > 0 || !_over)
            {
                string line = _over ? _banner : (_table.Board.Count > _board.Count || _result != null ? "" : _table.Street == Street.Preflop ? "Before the flop   " : _table.Street + "   ") + "Pot " + Session.Money(_table.Pot);
                float w = Mathf.Clamp(Ui.Width(line, 32, Face.Serif) + 70, 320, 620), x = ui.W / 2 - w / 2; ui.Panel(x, 24, w, 62); ui.Center(line, ui.W / 2, 55, 32, _over && Won(0) > 0 ? Pal.Gold : Pal.Cream, Face.Serif, w - 30);
            }

            if (MyTurn)
            {
                var o = _table.Options();
                string check = o.CanCheck ? "Check" : "Call " + Session.Money(o.CallAmount);
                string raise = (o.IsOpeningBet ? "Bet " : "Raise to ") + Session.Money(_raiseTo);
                int pick = Row(ui, (check, true, Lbc.Act.Deal), (o.CanRaise ? _raiseTo >= o.MaxRaiseTo ? "All in" : raise : "Raise", o.CanRaise, Lbc.Act.Raise), ("Fold", !o.CanCheck, Lbc.Act.Fold)); // never throw a hand away for free
                if (o.CanRaise) RaisePanel(ui, o);
                if (pick == 0) Act(o.CanCheck ? PokerAction.Check : PokerAction.Call);
                else if (pick == 1) Act(PokerAction.Raise(Clamp(_raiseTo)));
                else if (pick == 2) Act(PokerAction.Fold);
            }
            else if (_over && !Busy)
            {
                if (Row(ui, ("Deal", CanDeal, Lbc.Act.Deal)) == 0) StartHand();
                if (!CanDeal) ui.Center("You need at least $1 to play a hand.", ui.W / 2, ui.H - 130, 26, Pal.Cream, Face.Bold);
                else if (_result == null) ui.Center("You play with your whole bankroll. Press Deal to post the blinds.", ui.W / 2, ui.H - 130, 26, Pal.Cream, Face.Bold);
            }
            else
            {
                if (Keys.Down(Lbc.Act.Deal)) _hurry = true;
                if (!_over && Me.Folded) ui.Center("You folded. " + Keys.Name(Lbc.Act.Deal) + " to hurry", ui.W / 2, ui.H - 64, 24, Pal.Dim, Face.Bold);
            }

            if (!_over && !Me.Folded && _board.Count >= 3 && _table.Board.Count >= 3)
            {
                string mine = "You have " + HandName(HandEvaluator.Evaluate(Me.Hole.Concat(_table.Board.Take(_board.Count)).ToList()));
                float w = Ui.Width(mine, 26, Face.Bold) + 40; ui.Round(ui.W / 2 - w / 2, ui.H - 152, w, 40, 12, Pal.Glass); ui.Center(mine, ui.W / 2, ui.H - 132, 26, Pal.Gold);
            }
        }

        /// <summary>The bottom buttons, always in the middle: this table has no chip bar that they would have to avoid.</summary>
        private static int Row(Ui ui, params (string label, bool enabled, Act key)[] items)
        {
            float x = ui.W / 2 - (items.Length * 214 - 14) / 2f; int hit = -1;
            for (int i = 0; i < items.Length; i++, x += 214) if (ui.Button(x, ui.H - 96, 200, 66, items[i].label, items[i].enabled, items[i].key, i == 0)) hit = i;
            return hit;
        }

        private void RaisePanel(Ui ui, ActionOptions o)
        {
            const float w = 500, h = 176; bool beside = ui.W / 2 + 330 + w + 26 < ui.W;
            float x = beside ? ui.W - w - 26 : ui.W / 2 - w / 2, y = beside ? ui.H - h - 26 : ui.H - h - 172;
            ui.Panel(x, y, w, h);
            float span = (float)(o.MaxRaiseTo - o.MinRaiseTo), value = span <= 0 ? 1 : (float)(_raiseTo - o.MinRaiseTo) / span;
            float now = ui.Slider(x + 30, y + 62, w - 60, value, o.IsOpeningBet ? "Bet" : "Raise to", Session.Money(_raiseTo));
            if (Mathf.Abs(now - value) > .0005f) _raiseTo = now >= .999f ? o.MaxRaiseTo : Clamp(Math.Round((o.MinRaiseTo + (o.MaxRaiseTo - o.MinRaiseTo) * (decimal)now) * 2) / 2);
            float bw = (w - 60 - 24) / 3, by = y + 102;
            if (ui.Button(x + 30, by, bw, 52, "Half pot", true, Lbc.Act.HalfPot)) _raiseTo = Clamp(PotNow * .5m + o.CallAmount);
            if (ui.Button(x + 42 + bw, by, bw, 52, "Pot", true, Lbc.Act.Pot)) _raiseTo = Clamp(PotNow + o.CallAmount);
            if (ui.Button(x + 54 + bw * 2, by, bw, 52, "All in", true, Lbc.Act.AllIn)) _raiseTo = o.MaxRaiseTo;
        }

        /// <summary>Highest place of a name plate: on the left it stays below the bar that shows who watches the player.</summary>
        private static float PlateTop(float x) => x < 340 ? Mathf.Max(136, GuestMob.Below + 8) : 136;

        /// <summary>The player's own plate, bottom left.</summary>
        private static void MyPlate(Ui ui, string name, decimal stack, string say, bool won, bool lit)
        {
            float x = 30, y = ui.H - (Friends.On ? 156 : 140); /* with friends the line with the keys lies below it */ ui.Panel(x, y, 300, 112); if (lit) ui.Outline(x - 2, y - 2, 304, 116, 18, won ? Pal.Win : Pal.Gold);
            ui.Text(name, x + 20, y + 12, 26, Pal.Cream, 0, Face.Bold); ui.Text("Stack " + Session.Money(stack), x + 20, y + 46, 24, Pal.Cream, 0, Face.Digits);
            if (!string.IsNullOrEmpty(say)) ui.Text(say, x + 20, y + 78, 22, won ? Pal.Win : Pal.Gold, 0, Face.Bold);
        }

        private void Labels(Ui ui)
        {
            var cam = Stage.Cam;
            Vector2 Screen_(Vector3 local) { var v = cam.WorldToViewportPoint(Root.TransformPoint(local)); return new Vector2(v.x * ui.W, (1 - v.y) * ui.H); }
            for (int i = 1; i < 6; i++)
            {
                var s = _table.Seats[i]; var p = Screen_(_seats[i].localPosition + new Vector3(0, 1.62f, 0));
                const float w = 190, h = 92; bool near = i == 1 || i == 5;
                if (near) p = Screen_(_seats[i].localPosition + new Vector3(0, 1.36f, 0));
                float x = Mathf.Clamp(p.x - w / 2, 14, ui.W - w - 14), y = Mathf.Clamp(p.y - h, PlateTop(x), ui.H - 306); // stays clear of the raise panel
                bool won = _over && Won(i) > 0, turn = !_over && _acting == i, folded = !_over && s.Folded;
                float a = folded ? .55f : 1;
                ui.Panel(x, y, w, h, a);
                if (turn || won) ui.Outline(x - 2, y - 2, w + 4, h + 4, 18, won ? Pal.Win : Pal.Gold);
                ui.Center(s.Name, x + w / 2, y + 18, 24, Pal.A(turn ? Pal.Gold : Pal.Cream, a), Face.Bold, w - 16);
                ui.Center(Session.Money(s.Stack - (_unpaid ? Winnings(i) : 0)), x + w / 2, y + 45, 23, Pal.A(Pal.Cream, a), Face.Digits);
                string say = _said[i];
                if (_over && _result != null && _result.WentToShowdown && s.InHand) say = won ? say : HandOf(i);
                if (turn && string.IsNullOrEmpty(say)) say = "thinking";
                if (!string.IsNullOrEmpty(say)) ui.Center(say, x + w / 2, y + 72, 21, Pal.A(won ? Pal.Win : say == "folds" ? Pal.Dim : say == "all-in" || say.StartsWith("raises") || say.StartsWith("bets") ? Pal.Lose : Pal.Gold, a), Face.Bold, w - 14);
            }
            string own = _said[0]; if (_over && _result != null && _result.WentToShowdown && Me.InHand && Won(0) == 0) own = HandOf(0); if (!_over && !Me.Folded && _table.ButtonIndex == 0 && string.IsNullOrEmpty(own)) own = "you deal";
            MyPlate(ui, _table.Seats[0].Name, _over ? Session.ToBet : Me.Stack, own, _over && Won(0) > 0, _over && Won(0) > 0 || MyTurn);
            if (!_over || _pushed.Count > 0)
            {
                decimal pot = 0; for (int i = 0; i < 6; i++) pot += _collected[i];
                if (pot > 0 && !_unpaid) { var p = Screen_(PotAt + new Vector3(0, .13f, 0)); string t = Session.Money(pot); float w = Ui.Width(t, 24, Face.Digits) + 28; ui.Round(p.x - w / 2, p.y - 20, w, 36, 12, Pal.Glass); ui.Center(t, p.x, p.y - 2, 24, Pal.Gold, Face.Digits); }
                for (int i = 0; i < 6; i++)
                {
                    decimal bet = _table.Seats[i].Committed - _collected[i]; if (bet <= 0 || _unpaid) continue;
                    var p = Screen_(At(BetAt[i], 0) + (i == 0 ? new Vector3(.12f, 0, 0) : new Vector3(0, 0, -.075f))); ui.Center(Session.Money(bet), p.x, p.y + 6, 21, Pal.Cream, Face.Digits);
                }
            }
        }

        // ---------------------------------------------------------------- tests

        /// <summary>Places cards and chips for the state of the rules at once, for pictures.</summary>
        private void Snap()
        {
            _button.SetActive(true); _button.transform.localPosition = At(ButtonAt[_table.ButtonIndex], .001f);
            for (int i = 0; i < 6; i++)
            {
                var s = _table.Seats[i]; _mucked[i] = s.Folded;
                for (int k = 0; k < s.Hole.Count; k++) { var c = new CardObj(Root, s.Hole[k], CardScale); _hole[i].Add(c); Put(c.T, s.Folded ? MuckPlace(i, k) : HolePlace(i, k)); }
                _collected[i] = _table.Board.Count > 0 || _over ? s.Committed - (_over ? 0 : s.StreetBet) : 0;
            }
            for (int i = 0; i < _table.Board.Count; i++) { var c = new CardObj(Root, _table.Board[i], CardScale); _board.Add(c); Put(c.T, BoardPlace(i)); }
            ShowBets(); _pot.Set(_over ? 0 : _collected.Sum());
        }

        /// <summary>0 = the player's first turn, 1 = the player's turn after the flop, 2 = a showdown, 3 = the deal itself.</summary>
        public override void Demo(int step)
        {
            Open(); if (GameRoot.Testing && Session.ToBet < 100) Session.Wallet.ApplyRound(0, 200);
            if (step == 3) { StartHand(); return; }
            for (int hand = 0; hand < 200; hand++)
            {
                var r = NewHand();
                while (r == null)
                {
                    bool me = _table.ToAct.IsHuman;
                    if (me && (step == 0 || step == 1 && _table.Board.Count >= 3)) break;
                    if (me) r = Apply(0, _table.Options().CanCheck ? PokerAction.Check : PokerAction.Call); else r = BotAct();
                }
                if (step < 2 && r == null) break;
                if (step == 2 && r != null && r.WentToShowdown && Me.InHand && _table.Seats.Count(s => s.InHand) >= 3) break;
            }
            if (_result != null)
            {
                _shown = _result.WentToShowdown; _unpaid = false; _over = true; Snap();
                for (int i = 0; i < 6; i++) if (_table.Seats[i].CanAct) _said[i] = "";
                End();
            }
            else { Snap(); _acting = 0; _raiseTo = _table.Options().MinRaiseTo; }
        }

        public override void AutoPlay()
        {
            if (Net != null) { NetAuto(); return; } if (_table == null) return;
            if (_over) { StartHand(); return; }
            if (!MyTurn) return;
            var o = _table.Options(); int roll = Rng.Next(0, 100);
            if (roll < 10 && !o.CanCheck) Act(PokerAction.Fold);
            else if (roll < 68 || !o.CanRaise) Act(o.CanCheck ? PokerAction.Check : PokerAction.Call);
            else
            {
                int size = Rng.Next(0, 5);
                decimal to = size == 0 ? o.MinRaiseTo : size == 1 ? Clamp(_table.Pot * .5m + o.CallAmount) : size == 2 ? Clamp(_table.Pot + o.CallAmount) : size == 3 ? Clamp(o.MinRaiseTo + Rng.Next(0, 40)) : o.MaxRaiseTo;
                Act(PokerAction.Raise(to));
            }
        }
    }
}
