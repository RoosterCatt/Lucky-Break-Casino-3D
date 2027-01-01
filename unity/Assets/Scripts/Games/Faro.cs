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
    /// <summary>
    /// The old bank game: two cards a turn, the first loses, the second wins. A round is one turn: only what it decides is booked, the other bets stay on the cloth and
    /// may be moved or taken back until the next turn. The rules are in Casino.Extra.
    /// </summary>
    [Game("faro", "Faro")]
    public sealed class Faro : Station, IWatched
    {
        private const float Y = .8f, CardW = .145f, CardD = .2f, Step_ = .165f, Scale = 1.7f, BankX = -.215f, PlayersX = 0, SodaX = .205f, PileZ = .345f, HighX = -.80f; private static readonly Vector3 Box = new Vector3(.36f, .852f, .35f), Tray = new Vector3(.1f, .815f, .56f);
        // the case keeper, the same numbers as in tools/blender/faro.py
        private const float KX = -.66f, KZ = .400f, KY = .908f, Tilt = 52 * Mathf.Deg2Rad, RodStep = .048f, Rod = .160f, Gap = .0180f, Slide = .080f;
        private static readonly string[] Names = { "", "", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "jack", "queen", "king", "ace" };
        private static readonly int[] InOrder = { 14, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 }; private static string Label(int r) => r == 14 ? "A" : r == 13 ? "K" : r == 12 ? "Q" : r == 11 ? "J" : r.ToString();

        private FaroGame _game; private FaroTurn _turn; private Felt _felt; private Bets _bets; private readonly Dictionary<int, Spot> _rank = new Dictionary<int, Spot>(); private Spot _high; private readonly Spot[] _call = new Spot[6]; private IReadOnlyList<(Rank Bank, Rank Players, Rank Hock)> _calls = new (Rank, Rank, Rank)[0];
        private readonly Dictionary<Spot, GameObject> _coins = new Dictionary<Spot, GameObject>(); private readonly HashSet<Spot> _copper = new HashSet<Spot>(), _had = new HashSet<Spot>(); private bool _token;
        private readonly List<CardObj> _pair = new List<CardObj>(); private CardObj _soda, _hock; private GameObject _bankPile, _playersPile; private string _printed; private decimal _risk; private int _gen; private bool _hurry; private IRng _rig; private string _word; private float _wordT;
        private Mesh _beads; private Vector3[] _at, _now; private int[] _bead; private readonly float[] _slid = new float[52];

        /// <summary>For the test with a friend: something is decided on every turn.</summary>
        internal static bool TestHigh;

        public override string Info => "Two cards a turn: the first loses, the second wins";
        private static readonly (Vector3 eye, Vector3 look) Middle = (new Vector3(0, 1.72f, -1.02f), new Vector3(0, .8f, .005f)); // from the outer chairs one leans to the middle, or the far end can not be read
        public override (Vector3 eye, Vector3 look)[] Views => new[] { (Vector3.Lerp(From(Middle, .8f).eye, Middle.eye, .72f), From(Middle, .8f).look), (new Vector3(0, 1.92f, -.5f), new Vector3(0, .8f, .02f)) }; public override float Fov => 58;
        public override bool CanLeave => !Busy; public override string LeaveReason => "The cards are being turned";
        /// <summary>During a turn everything that lies there, as at the craps table: the money box must not tell before the cards do.</summary>
        protected override decimal AtRisk => Math.Max(_risk, _bets.Total); protected override decimal Laid => _bets.Total; protected override bool BetsStay => true; public override float TalkTop => _word != null && _wordT > 0 ? 100 : 22;

        // ---- the table

        /// <summary>The middle of the printed card of a rank: king to eight far away, ace to six near, the seven at the end.</summary>
        internal static Vector3 At(int r) { if (r == 7) return new Vector3(.42f, Y, -.035f); bool far = r >= 8 && r <= 13; int i = far ? 13 - r : r == 14 ? 0 : r - 1; return new Vector3(-.585f + i * Step_, Y, far ? .085f : -.155f); }
        private static Vector3 CallAt(int i) => new Vector3(.675f + i / 3 * .225f, Y, .115f - i % 3 * .15f);
        internal static Vector3 HighAt => new Vector3(HighX, Y, -.035f); internal static Vector3 BankAt => new Vector3(BankX, Y + .003f, PileZ); internal static Vector3 PlayersAt => new Vector3(PlayersX, Y + .003f, PileZ); internal static Vector3 BoxAt => Box;
        private float Px(float x) => (x + 1.05f) * 900; private float Py(float z) => (.5f - z) * 900;

        public override void Build()
        {
            var table = Kit.Model("table_faro", Root); Seats(table, "stool", Pal.Hex("#3A2A1C")); PlayerSeat = 2; SeatHeight = .62f; _felt = new Felt(this, 2.1f, 1, Y, 0, 0, 900); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture); _bets = new Bets(this, _felt);
            Spot Add(string id, Vector3 at, float w, float d, string tip) { var s = _bets.Add(id, Px(at.x - w / 2), Py(at.z + d / 2), w * 900, d * 900, tip); s.ChipsAt = new Vector2(Px(at.x), Py(at.z - d * .16f)); return s; }
            foreach (int r in InOrder) _rank[r] = Add("r" + r, At(r), CardW, CardD, null); _high = Add("high", HighAt, .2f, .44f, null); for (int i = 0; i < 6; i++) { _call[i] = Add("c" + i, CallAt(i), .205f, .135f, null); _call[i].Hidden = true; }
            var names = new Pad(1224, 80); names.Draw(Pal.Hex("#15100A"), g => { for (int i = 0; i < 13; i++) g.Center(Label(InOrder[i]), 612 + (i - 6) * RodStep * 1843, 41, 62, Pal.Hex("#E9C77A"), Face.Bold); }); Kit.Canvas(table, "canvas_keeper", names.Texture);
            var part = Kit.Find(table, "beads"); if (part != null) Keeper(part); GameObject Pile(float x) { var go = Kit.Model("card", Root, new Vector3(x, Y, PileZ), 0, Scale); go.name = "pile"; Kit.Canvas(go, "canvas_back", Art.CardBack); Kit.Canvas(go, "canvas_front", Art.CardBack); go.SetActive(false); return go; }
            _bankPile = Pile(BankX); _playersPile = Pile(PlayersX); AddDealer(Marker(table, "dealer", new Vector3(0, 0, .95f))); _game = new FaroGame(Rng); Shown();
        }
        /// <summary>One mesh for all 52 beads: each point belongs to the bead of its rod and height, and a bead slides down when a card of its rank has come.</summary>
        private void Keeper(Transform part)
        {
            var f = part.GetComponentInChildren<MeshFilter>(); _beads = f.mesh; _at = _beads.vertices; _now = (Vector3[])_at.Clone(); _bead = new int[_at.Length];
            for (int i = 0; i < _at.Length; i++) { var p = Root.InverseTransformPoint(f.transform.TransformPoint(_at[i])); int rod = Mathf.Clamp(Mathf.RoundToInt((p.x - KX) / RodStep) + 6, 0, 12); float s = (p.z - KZ) * Mathf.Cos(Tilt) + (p.y - KY) * Mathf.Sin(Tilt); _bead[i] = rod * 4 + Mathf.Clamp(Mathf.FloorToInt((Rod / 2 - .004f - s) / Gap), 0, 3); }
            var b = _beads.bounds; b.Expand(.2f); _beads.bounds = b; _beads.MarkDynamic(); _down = f.transform.InverseTransformVector(Root.TransformVector(new Vector3(0, -Mathf.Sin(Tilt), -Mathf.Cos(Tilt)) * Slide));
        }
        private Vector3 _down;
        public override void Tick(float dt, bool active)
        {
            if (_beads == null || _game == null) return; bool moved = false; for (int i = 0; i < 52; i++) { float to = i % 4 >= _left[i / 4] ? 1 : 0; if (_slid[i] != to) { _slid[i] = Fast ? to : Mathf.MoveTowards(_slid[i], to, dt * 3.5f); moved = true; } }
            if (!moved) return; for (int i = 0; i < _at.Length; i++) { float k = _slid[_bead[i]]; _now[i] = _at[i] + _down * (k * k * (3 - 2 * k)); } _beads.vertices = _now;
        }
        private readonly int[] _left = { 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4 };
        /// <summary>The case keeper, the piles, the closed cards and the calls as the game stands now. The cloth is printed again only when something on it changed.</summary>
        private void Shown()
        {
            for (int i = 0; i < 13; i++) { int r = InOrder[i], n = _left[i] = _game.LeftOf((Rank)r); _rank[r].Hidden = n == 0; _rank[r].Tip = "The " + Names[r] + ": " + (n == 1 ? "one card left, a fair bet." : n + " cards left.") + " Pays 1 to 1"; }
            _high.Hidden = _game.Over; _high.Tip = "The players' card is higher than the bank's. Ace is low. Pays 1 to 1"; _calls = _game.Calls(); for (int i = 0; i < 6; i++) { _call[i].Hidden = i >= _calls.Count; if (i < _calls.Count) { var c = _calls[i]; _call[i].Tip = $"First {Names[(int)c.Bank]}, then {Names[(int)c.Players]}, last {Names[(int)c.Hock]}. Pays {(_calls.Count == 6 ? FaroGame.CallPays : FaroGame.PairCallPays)} to 1"; } }
            float high = Mathf.Max(0, _game.Turns - 1) * .0004f; foreach (var p in new[] { _bankPile, _playersPile }) { p.SetActive(high > 0); if (high > 0) { p.transform.localPosition = new Vector3(p.transform.localPosition.x, Y + high / 2 + .0005f, PileZ); p.transform.localScale = new Vector3(Scale, Mathf.Max(1, high / .0004f), Scale); } }
            string print = string.Concat(_left.Select(n => n == 0 && !_game.Over ? "0" : "1")) + string.Join(",", _calls.Select(c => (int)c.Bank + "-" + (int)c.Players)); if (print != _printed) { _printed = print; if (Seated || Far) Paint(); else PaintDue = true; }
        }
        protected override void Repaint() => Paint();
        private void Paint() => _felt.Pad.Draw(Floors.Cloth(Plot, Pal.Hex("#0E2A20")), g =>
        {
            Color gold = Pal.Gold, cream = Pal.A(Pal.Cream, .92f), ink = Pal.Hex("#14110D"); g.Sprite(Shapes.Soft, -100, -100, g.W + 200, g.H + 200, new Color(1, .95f, .8f, .07f)); g.Outline(14, 14, g.W - 28, g.H - 28, 16, Pal.A(gold, .55f));
            foreach (int r in InOrder)
            {
                var c = At(r); float x = Px(c.x), y = Py(c.z), w = CardW * 900, h = CardD * 900; bool dead = !_game.Over && _game.LeftOf((Rank)r) == 0; g.Round(x - w / 2, y - h / 2, w, h, 9, dead ? Pal.Hex("#59564E") : Pal.Hex("#E8DFC8")); g.Outline(x - w / 2 + 4, y - h / 2 + 4, w - 8, h - 8, 7, Pal.A(ink, .55f));
                var tone = dead ? Pal.A(ink, .45f) : ink; g.Center(Label(r), x, y - h * .27f, 66, tone, Face.Serif); g.Center("♠", x, y + h * .17f, 84, Pal.A(tone, dead ? .3f : .85f)); if (dead) g.Center("GONE", x, y + h * .17f, 34, Pal.A(Pal.Cream, .9f), Face.Bold);
            }
            void Frame(Vector3 at, float w, float d, float a) => g.Outline(Px(at.x - w / 2), Py(at.z + d / 2), w * 900, d * 900, 12, Pal.A(gold, a)); float hx = Px(HighX); Frame(HighAt, .2f, .44f, .9f); g.Center("HIGH", hx, Py(.125f), 44, gold, Face.Serif); g.Center("CARD", hx, Py(.077f), 44, gold, Face.Serif); g.Center("players' card", hx, Py(.03f), 25, cream, Face.Bold); g.Center("above bank's", hx, Py(.002f), 25, cream, Face.Bold); g.Center("1 to 1", hx, Py(-.215f), 34, gold, Face.Bold);
            void Place(float x, string top, string low) { g.Outline(Px(x) - 54, Py(PileZ) - 74, 108, 148, 10, Pal.A(gold, .75f)); g.Center(top, Px(x), Py(PileZ + .1f), 25, gold, Face.Serif); if (low != null) g.Center(low, Px(x), Py(PileZ - .103f), 27, cream, Face.Bold); } Place(BankX, "BANK", "loses"); Place(PlayersX, "PLAYERS", "wins"); Place(SodaX, "BURNED", null);
            float cx = Px(.787f); g.Center("THE LAST TURN", cx, Py(.255f), 36, gold, Face.Serif); g.Center(_calls.Count == 3 ? "right order pays " + FaroGame.PairCallPays + " to 1" : "right order pays " + FaroGame.CallPays + " to 1", cx, Py(.202f), 26, cream, Face.Bold); if (_calls.Count == 0) { Frame(new Vector3(.787f, Y, -.035f), .43f, .435f, .35f); g.Center("Opens when three", cx, Py(-.02f), 30, Pal.A(cream, .55f), Face.Bold); g.Center("cards are left", cx, Py(-.06f), 30, Pal.A(cream, .55f), Face.Bold); }
            for (int i = 0; i < _calls.Count; i++) { var c = CallAt(i); Frame(c, .205f, .135f, .9f); int k = 0; foreach (var r in new[] { _calls[i].Bank, _calls[i].Players, _calls[i].Hock }) { float x = Px(c.x) + (k++ - 1) * 58, y = Py(c.z) - 26; g.Round(x - 25, y - 28, 50, 56, 6, Pal.Hex("#E8DFC8")); g.Center(Label((int)r), x, y, 42, ink, Face.Serif); } }
            g.Center("FARO", Px(-.17f), Py(-.32f), 58, gold, Face.Serif, 0); g.Center("First card loses  ·  second card wins  ·  two alike: the bank takes half", Px(-.17f), Py(-.372f), 26, cream, Face.Bold);
        });

        // ---- the copper

        private bool CanCopper(Spot s) => s != null && !s.Hidden && (s == _high || s.Id[0] == 'r');
        private void Copper(Spot s, bool on)
        {
            if (on) _copper.Add(s); else _copper.Remove(s); if (!_coins.TryGetValue(s, out var c)) { if (!on) return; _coins[s] = c = Kit.Model("faro_copper", Root, default, 0, 1.45f); }
            c.SetActive(on); if (on) Coin(s);
        }
        private void Coin(Spot s) { var p = s.ChipsAt ?? s.Px.center; float h = _bets.ChipsOf(s)?.Height ?? 0; _coins[s].transform.localPosition = _felt.At(p.x, p.y, .001f + h); }
        /// <summary>A copper lies on chips and goes with them. Bets that come back by Undo or Repeat bring theirs along.</summary>
        private void Coppers(bool byButton) { foreach (var s in _bets.Spots) if (s.Hidden && s.Amount > 0) _bets.Put(s, 0); /* Repeat knows nothing of cards that are gone */ foreach (var s in _bets.Spots) if (CanCopper(s) || _copper.Contains(s)) { bool lies = _copper.Contains(s); if (s.Amount == 0) { if (lies) { _had.Add(s); Copper(s, false); } } else if (lies) Coin(s); else if (byButton && _had.Contains(s)) Copper(s, true); if (s.Amount > 0) _had.Remove(s); } }

        // ---- the round

        private void Tidy() { _gen++; foreach (var c in _pair) Object.Destroy(c.Go); _pair.Clear(); if (_hock != null) Object.Destroy(_hock.Go); if (_soda != null) Object.Destroy(_soda.Go); _hock = _soda = null; _turn = null; _word = null; _token = false; Hud.Quiet(); }
        private void NoBets() { _bets.Sweep(); foreach (var s in _bets.Spots) { s.Chips?.Set(0); Home_(s); } foreach (var s in _copper.ToList()) Copper(s, false); _risk = 0; }
        private void Home_(Spot s) { if (s.Chips == null) return; var p = s.ChipsAt ?? s.Px.center; Move(s.Chips.Tr, _felt.At(p.x, p.y), null, .01f, 0); }
        /// <summary>Getting up gives all bets back that are still open: only decided ones were booked. The next player finds a new deck.</summary>
        protected override void OnLeave() { Tidy(); NoBets(); _had.Clear(); _game = new FaroGame(Rng); Shown(); }
        protected override void OnSit() { Tidy(); NoBets(); NewDeck(); }
        private void NewDeck()
        {
            Tidy(); _game = new FaroGame(Rng); Shown(); Say("card_shuffle"); _soda = new CardObj(Root, _game.Soda, Scale); _soda.Go.name = "soda"; _soda.T.localPosition = Box; _soda.T.localRotation = CardObj.Rot(0, true); Move(_soda.T, new Vector3(SodaX, Y + .002f, PileZ), CardObj.Rot(0, true), .4f, .05f); Tell("A new deck. The first card is burned.");
        }
        private void Burned(Card card) { _soda = new CardObj(Root, card, Scale); _soda.Go.name = "soda"; _soda.T.localPosition = new Vector3(SodaX, Y + .002f, PileZ); }
        private float Wait(float seconds) => _hurry ? seconds * .35f : seconds;
        private void Tell(string words, float seconds = 3.4f) { _word = "\"" + words + "\""; _wordT = seconds; }
        private List<(Spot spot, FaroBet bet)> Laying()
        {
            var all = new List<(Spot, FaroBet)>(); foreach (int r in InOrder) if (_rank[r].Amount > 0) all.Add((_rank[r], FaroBet.Card((Rank)r, _rank[r].Amount, _copper.Contains(_rank[r])))); if (_high.Amount > 0) all.Add((_high, FaroBet.High(_high.Amount, _copper.Contains(_high))));
            for (int i = 0; i < _calls.Count; i++) if (_call[i].Amount > 0) all.Add((_call[i], FaroBet.Call(_calls[i].Bank, _calls[i].Players, _calls[i].Hock, _call[i].Amount))); return all;
        }
        private void Turn()
        {
            if (Busy || _game.Over) return; if (_bets.Total > Session.ToBet) { Hud.Toast("Not enough money for these bets. Take some back"); return; } if (_bets.Total > GuestMob.Limit) { Hud.Toast("The limit here is " + Session.Money(GuestMob.Limit) + " now"); return; }
            _bets.Remember(); _had.Clear(); foreach (var s in _copper) _had.Add(s); _token = false; _hurry = false; Watched.New(this); string left = _game.Write(); var lies = Laying(); _risk = _bets.Total; _turn = _game.Deal(lies.Select(l => l.bet).ToList(), _rig ?? Watched.Rng(this)); _rig = null;
            Watched.Did(this, "t;" + PlayerSeat + ";" + left + ";" + string.Join(",", lies.Select(l => l.spot.Id + ":" + l.spot.Amount.ToString(Inv) + (_copper.Contains(l.spot) ? "c" : "")))); Run(Turning(lies.Select(l => l.spot).ToList(), _gen));
        }
        // a friend plays, see Net\Watched.cs: every turn is a round of its own and brings the cards that were left and all bets
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public IEnumerator Again(string step)
        {
            var p = step.Split(';'); Tidy(); NoBets(); _game = FaroGame.Read(p[2]); Shown(); Burned(_game.Soda); foreach (string b in p[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { int colon = b.IndexOf(':'); var s = _bets[b.Substring(0, colon)]; bool c = b.EndsWith("c"); _bets.Put(s, decimal.Parse(b.Substring(colon + 1).TrimEnd('c'), Inv)); if (c) Copper(s, true); }
            var lies = Laying(); _turn = _game.Deal(lies.Select(l => l.bet).ToList(), Watched.Rng(this)); return Turning(lies.Select(l => l.spot).ToList(), _gen);
        }
        public void AgainEnd() => OnLeave();

        private CardObj Throw(Card card, Vector3 at) { var c = new CardObj(Root, card, Scale); c.T.localPosition = Box; c.T.localRotation = CardObj.Rot(0, true); /* the deck lies open in the box, as it was done */ Say("card_deal"); Move(c.T, at + Vector3.up * _game.Turns * .0004f, CardObj.Rot(0, true), _hurry ? .2f : .36f, .035f); return c; }
        private IEnumerator Turning(List<Spot> spots, int gen)
        {
            var t = _turn; foreach (var c in _pair) Object.Destroy(c.Go); _pair.Clear(); for (int i = 0; i < 2; i++) { var card = i == 0 ? t.Bank : t.Players; _pair.Add(Throw(card, i == 0 ? BankAt : PlayersAt)); if (i == 0) Tell(Cap(Names[(int)card.Rank]) + " loses."); else Tell(t.Split ? "Two " + Many((int)card.Rank) + ". The bank takes half." : Cap(Names[(int)t.Bank.Rank]) + " loses, " + Names[(int)card.Rank] + " wins."); yield return Wait(i == 0 ? .75f : .55f); if (gen != _gen) yield break; }
            if (t.Hock is Card last) { _hock = Throw(last, new Vector3(SodaX, Y + .003f, PileZ)); yield return Wait(.5f); if (gen != _gen) yield break; } Shown(); Say("blip", .35f);
            var done = spots.Select((s, i) => (s, back: t.Returned[i])).Where(x => x.back.HasValue).ToList(); var lost = done.Where(x => x.back == 0).ToList(); if (lost.Count > 0) { foreach (var (s, _) in lost) { Copper(s, false); if (s.Chips != null) Move(s.Chips.Tr, Tray, null, .4f, .08f); } Say("chip_slide", .7f); yield return Wait(.42f); if (gen != _gen) yield break; }
            foreach (var (s, _) in lost) Off(s); var won = done.Where(x => x.back > 0).ToList(); if (won.Count > 0) { foreach (var (s, back) in won) { s.Chips?.Set(back.Value); if (_copper.Contains(s)) Coin(s); } Say("chip_stack", .8f); yield return Wait(.6f); if (gen != _gen) yield break; }
            var home = won.Select(x => x.s).ToList(); if (_game.Over) home.AddRange(spots.Where(s => s.Amount > 0 && !home.Contains(s))); /* the deck is over: what is still open goes back, nothing of it is booked */
            if (home.Count > 0) { var me = Chairs.Count > PlayerSeat ? Chairs[PlayerSeat].localPosition : new Vector3(0, 0, -1); foreach (var s in home) { Copper(s, false); if (s.Chips != null) Move(s.Chips.Tr, new Vector3(Mathf.Clamp(me.x, -.8f, .8f), Y + .002f, -.46f), null, .4f, .03f); } yield return Wait(.45f); if (gen != _gen) yield break; foreach (var s in home) Off(s); }
            if (t.TotalStaked > 0) Finish(t.TotalStaked, t.TotalReturned); _risk = 0;
        }
        /// <summary>The chips are gone at once. Not Put: it waits for the hand of the dealer, and they would jump back to their field for a moment.</summary>
        private void Off(Spot s) { s.Amount = 0; s.Chips?.Set(0); Home_(s); }
        private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1); private static string Many(int r) => r == 6 ? "sixes" : Names[r] + "s";

        // ---- the player

        public override void Play(Ui ui, float dt)
        {
            if (_word != null && (_wordT -= dt) > 0) HalfMoon.Pill(ui, new Vector2(ui.W / 2, Mathf.Max(48, Encounters.Low + 34)), _word, Pal.A(Pal.Glass, Mathf.Clamp01(_wordT * 3)), Pal.A(Pal.Cream, Mathf.Clamp01(_wordT * 3)), 28);
            if (Busy) { if (ui.Key(Act.Deal)) _hurry = true; return; } Results(ui); Chips.Draw(ui);
            if (_game.Over) { if (HalfMoon.MainButton(ui, "New deck", true)) { NewDeck(); return; } HalfMoon.Hint(ui, "The deck is over. Open bets came back to you", true); return; }
            if (_token) { _bets.Close(); var m = ui.Over ? new Vector2(-9999, -9999) : _felt.Mouse(ui); var at = _bets.Spots.FirstOrDefault(s => CanCopper(s) && s.Hit(m)); if (Ui.RightClick) _token = false; else if (ui.Clicked && at != null) { if (at.Amount > 0) { Copper(at, !_copper.Contains(at)); Say("chip_place"); _token = false; } else Hud.Toast("Put chips there first"); } }
            else { _bets.Update(ui); Coppers(false); } _bets.Bar(ui); Coppers(true);
            bool any = _bets.Spots.Any(s => s.Amount > 0 && CanCopper(s)); if (!any) _token = false; if (HalfMoon.MainButton(ui, "Turn cards", true)) { Turn(); return; } if (ui.Button(Mathf.Max(ui.W / 2 - 100, 730) + 214, ui.H - 96, 170, 66, _token ? "Cancel" : "Copper", any)) _token = !_token;
            HalfMoon.Hint(ui, _token ? "Click a bet: with a copper on it you win when the bank's card is that card" : _calls.Count > 0 ? "Last turn. You may also bet on the order of the last three cards" : _game.LastTurn ? "The last three cards are alike: a bet on them loses half" : _bets.Total == 0 ? "Click a card on the cloth to bet that it comes second" : "Turn two cards. A bet stays until its card comes", true);
        }
        private void Results(Ui ui)
        {
            if (_turn == null || _turn.TotalStaked == 0) return; var lines = _turn.Bets.Select((b, i) => (b, back: _turn.Returned[i])).Where(x => x.back.HasValue).ToList(); float w = 330, x = 26, y = 170; ui.Panel(x, y, w, 60 + lines.Count * 32 + (lines.Count > 1 ? 38 : 0)); ui.Text("This turn", x + 18, y + 12, 28, Pal.Gold, 0, Face.Serif); float yy = y + 50; Color Tone(decimal v) => v > 0 ? Pal.Win : v < 0 ? Pal.Lose : Pal.Cream;
            foreach (var (b, back) in lines) { decimal net = back.Value - b.Amount; string name = b.Kind == FaroKind.High ? "High card" : b.Kind == FaroKind.Call ? $"{Label((int)b.Rank)} {Label((int)b.Second)} {Label((int)b.Third)}" : Cap(Names[(int)b.Rank]); ui.Text(name + (b.Copper ? ", copper" : ""), x + 18, yy, 24, Pal.Cream, 0, Face.Bold); ui.Text((net > 0 ? "+" : "") + Session.Money(net), x + w - 18, yy, 24, Tone(net), 1, Face.Digits); yy += 32; }
            if (lines.Count > 1) { decimal all = _turn.TotalReturned - _turn.TotalStaked; ui.Text("Total", x + 18, yy + 5, 25, Pal.Gold, 0, Face.Bold); ui.Text((all > 0 ? "+" : "") + Session.Money(all), x + w - 18, yy + 5, 26, Tone(all), 1, Face.Digits); }
        }

        // ---- a table of guests: Guest\Tables.cs plays, the case keeper shows it

        internal void GuestShow(FaroGame g) { if (Seated || Busy || Far) return; _game = g; Shown(); }

        // ---- pictures and tests

        /// <summary>0 the first bets, 1 later in the deck with a copper, 2 a turn that wins and loses, 3 a split, 4 the last turn with calls, 5 the right call, 6 a last turn with a pair.</summary>
        public override void Demo(int step)
        {
            Tidy(); NoBets(); void Lay(int r, decimal a, bool copper = false) { if (_game.LeftOf((Rank)r) == 0) r = InOrder.First(x => _game.LeftOf((Rank)x) > 0 && _rank[x].Amount == 0); _bets.Put(_rank[r], a); if (copper) Copper(_rank[r], true); }
            int turns = step == 0 ? 0 : step < 3 ? 9 : step == 3 ? 16 : 24; for (int seed = 1; seed < 60000; seed++)
            {
                var rng = new SeededRng(seed); var g = new FaroGame(rng); var soda = g.Soda; for (int i = 0; i < turns; i++) g.Deal(new FaroBet[0], rng); if (step >= 4 && g.Calls().Count != (step == 6 ? 3 : 6)) continue;
                string at = g.Write(); var t = g.Deal(new FaroBet[0], new SeededRng(seed + 1)); var before = FaroGame.Read(at); if (step == 3 && !t.Split || step == 2 && (t.Split || before.LeftOf(t.Bank.Rank) + before.LeftOf(t.Players.Rank) < 4)) continue;
                _game = before; Shown(); Burned(soda);
                if (step < 2) { Lay(13, 25); Lay(5, 10); Lay(9, 15, step == 1); if (step == 1) _bets.Put(_high, 5); return; } Lay((int)t.Bank.Rank, 25); if (!t.Split && step < 4) { Lay((int)t.Players.Rank, 50); Lay(InOrder.First(x => before.LeftOf((Rank)x) > 0 && x != (int)t.Bank.Rank && x != (int)t.Players.Rank), 10); } if (step == 2) _bets.Put(_high, 5);
                if (step >= 4) for (int i = 0; i < _calls.Count; i++) if (_calls[i].Bank == t.Bank.Rank && _calls[i].Players == t.Players.Rank) _bets.Put(_call[i], 20); else if (i == 2) _bets.Put(_call[i], 5); if (step == 4) return; _rig = new SeededRng(seed + 1); Turn(); return;
            }
        }
        public override void AutoPlay()
        {
            if (GameRoot.Testing && Wrong() is string bad) Debug.LogError("FAILED faro: " + bad);
            if (_game.Over) { NewDeck(); return; } _token = false; if (_bets.Total > 0 && Rng.Next(0, 9) == 0) { NoBets(); return; } // taking everything back is allowed between two turns
            decimal most = Math.Floor(Session.ToBet / 8); if (most < 1) { Turn(); return; } decimal Some() => Math.Min(Rng.Next(1, 41), most); if (_bets.Total < Session.ToBet / 3) for (int i = Rng.Next(1, 4); i > 0; i--) { int r = Rng.Next(2, 15); if (_rank[r].Hidden || _rank[r].Amount > 0) continue; _bets.Put(_rank[r], Some()); if (Rng.Next(0, 3) == 0) Copper(_rank[r], true); }
            if ((TestHigh || Rng.Next(0, 3) == 0) && _high.Amount == 0) { _bets.Put(_high, Some()); if (Rng.Next(0, 3) == 0) Copper(_high, true); } if (_calls.Count > 0 && _call[0].Amount == 0) { var s = _call[Rng.Next(0, _calls.Count)]; if (s.Amount == 0) _bets.Put(s, Some()); } Turn();
        }
        /// <summary>For the soak: the cards on the table, the case keeper and the rules tell the same.</summary>
        internal string Wrong() { if (Busy) return null; if (_turn != null && _pair.Count == 2 && (!_pair[0].Card.Equals((Card?)_turn.Bank) || !_pair[1].Card.Equals((Card?)_turn.Players))) return "other cards on the table"; for (int i = 0; i < 13; i++) if (_left[i] != _game.LeftOf((Rank)InOrder[i])) return "case keeper wrong"; if (_copper.Any(s => s.Amount == 0)) return "a copper without chips"; foreach (var s in _bets.Spots) if (s.Hidden && s.Amount > 0) return "a bet on a closed field"; return null; }
    }
}
