using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Casino.Core;
using Casino.Core.Pazaak;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>
    /// Pazaak: first to three sets against the house dealer, on a glowing sci-fi table. The match, the side deck,
    /// the dealer levels and the payouts are those of the 2D game.
    /// </summary>
    [Game("pazaak", "Pazaak")]
    public sealed partial class Pazaak : Station, IWatched
    {
        private const float CardScale = 1.75f, Top = .802f;
        private static readonly float[] YouX = { 325, 450, 575 }, ThemX = { 1025, 1150, 1275 }, RowY = { 225, 390, 555 }, MineX = { 235, 360, 485, 610 }, FoeX = { 990, 1115, 1240, 1365 };
        private const float HandY = 790;
        private static readonly Rect[] Buttons = { new Rect(680, 222, 240, 76), new Rect(680, 312, 240, 76), new Rect(680, 402, 240, 76), new Rect(680, 532, 240, 82) };

        private sealed class Shown { public CardObj Card; public string Face; }

        private Felt _felt; private Bets _bets; private Spot _ante; private PazaakGame _game; private PazaakDifficulty _skill = PazaakDifficulty.Normal; private List<PazaakCard> _sideDeck = PazaakLibrary.DefaultPlayerDeck(); private object _owner;
        private readonly List<Shown> _you = new List<Shown>(), _them = new List<Shown>();
        private readonly CardObj[] _hand = new CardObj[4]; private readonly List<int> _places = new List<int>(); private readonly List<CardObj> _foe = new List<CardObj>(); private CardObj _flying; private GameObject _glow;
        private int _sel = -1, _hover = -1, _button = -1, _youSets, _themSets; private bool _settled, _builder, _closing; private List<PazaakCard> _draft = new List<PazaakCard>(); private decimal _stake, _back;

        public override string Info => "First to three sets. Closest to 20 wins";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { (new Vector3(0, 1.68f, -1f), new Vector3(0, .9f, .06f)), (new Vector3(0, 1.93f, -.5f), new Vector3(0, .8f, -.02f)) };
        public override float Fov => 56;
        public override float LampPower => 3.2f;
        private bool InMatch => _game.Phase != PazaakPhase.NotStarted;
        public override bool CanLeave => !Busy && !_builder && (!InMatch || _game.IsMatchOver);
        public override string LeaveReason => _closing ? "Side deck closed" : _builder ? "Close the side deck first" : "Finish the match first";

        public override void Build()
        {
            var table = Kit.Model("pazaak_table", Root); PlayerSeat = 0; SeatHeight = .62f; Seats(table, "stool", Pal.Hex("#1B3A44"));
            var chair = Marker(table, "dealer", new Vector3(0, 0, .95f)); var stool = Kit.Model("stool", Root, chair); Kit.Tint(stool, "tint_primary", Pal.Hex("#4A2A1C"));
            AddDealer(chair, 180, Plot.extra ? Person.Guests[(Plot.variant * 3 + 4) % Person.Guests.Length] : "person_man"); Dealer.Pose = Pose.Sit; Dealer.SeatHeight = .62f;
            _felt = new Felt(this, 1.6f, 1f, .8f, 0, 0, 1000); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture, .2f); _bets = new Bets(this, _felt);
            _ante = _bets.Add("ante", 712, 702, 176, 176, "Ante: paid if you win the match", true); _ante.ChipsAt = new Vector2(800, 838);
            _glow = Kit.Flat(Root, Kit.Clear(new Color(.3f, .95f, 1, .7f), Shapes.Soft.texture), "card glow"); _glow.SetActive(false);
            _game = new PazaakGame(Rng); Paint();
        }

        // ---- the screen table

        private void Paint() { if ((Visitor != null || Far) && !Fast) PaintDue = true; else { PaintDue = false; Repaint(); } }
        protected override void Repaint() => _felt.Pad.Draw(Pal.Hex("#071019"), g =>
        {
            var cyan = Pal.Hex("#3FD8F0"); var amber = Pal.Hex("#F0A93C");
            for (int x = 0; x <= g.W; x += 80) g.Rect(x, 0, 2, g.H, Pal.A(cyan, .06f));
            for (int y = 0; y <= g.H; y += 80) g.Rect(0, y, g.W, 2, Pal.A(cyan, .06f));
            g.Sprite(Shapes.Soft, 100, 0, 700, 800, Pal.A(cyan, .09f)); g.Sprite(Shapes.Soft, 800, 0, 700, 800, Pal.A(amber, .07f));
            g.Outline(14, 14, g.W - 28, g.H - 28, 36, Pal.A(cyan, .6f));

            Board(g, _you, YouX, _game.Player, Far ? "PLAYER" : "YOU", cyan); Board(g, _them, ThemX, _game.Dealer, "HOUSE", amber);
            for (int i = 0; i < 3; i++) { Lamp(g, 196, RowY[i], i < _youSets); Lamp(g, 1404, RowY[i], i < _themSets); }
            foreach (var x in MineX) g.Outline(x - 57, HandY - 80, 114, 160, 12, Pal.A(cyan, .3f));
            foreach (var x in FoeX) g.Outline(x - 57, HandY - 80, 114, 160, 12, Pal.A(amber, .3f));
            g.Center("YOUR HAND", 422, 915, 34, Pal.A(cyan, .85f), Face.Digits); g.Center("HOUSE HAND", 1178, 915, 34, Pal.A(amber, .85f), Face.Digits);

            g.Center("PAZAAK", 800, 80, 50, Pal.Hex("#DDF8FF"), Face.Digits);
            if (!InMatch)
            {
                g.Center("DEALER SKILL", 800, 190, 28, Pal.A(Pal.Cream, .8f), Face.Digits);
                for (int i = 0; i < 3; i++) { var d = (PazaakDifficulty)i; Key(g, Buttons[i], d.ToString().ToUpperInvariant(), "wins pay " + PazaakPayout.WinMultiplier(d).ToString("0.00") + "x", d == _skill, _button == i); }
                Key(g, Buttons[3], "SIDE DECK", "choose ten cards", false, _button == 3);
                g.Center("ANTE", 800, 790, 40, Pal.A(amber, .9f), Face.Digits); g.Ring(800, 790, 88, Pal.A(amber, .9f));
            }
            else
            {
                g.Center("SET " + _game.SetNumber, 800, 190, 40, Pal.Cream, Face.Digits);
                g.Center(_skill.ToString().ToUpperInvariant() + " DEALER", 800, 250, 28, Pal.A(amber, .9f), Face.Digits);
                g.Center("pays " + PazaakPayout.WinMultiplier(_skill).ToString("0.00") + "x", 800, 290, 28, Pal.A(Pal.Cream, .75f), Face.Digits);
                var (word, tone) = State();
                g.Round(678, 350, 244, 90, 18, Pal.A(tone, .18f)); g.Outline(678, 350, 244, 90, 18, tone); g.Center(word, 800, 395, 38, Pal.Cream, Face.Digits, 224);
                g.Center(_youSets + "  :  " + _themSets, 800, 500, 70, Pal.Cream, Face.Digits); g.Center("first to 3 sets", 800, 556, 24, Pal.A(Pal.Cream, .6f), Face.Digits);
                g.Ring(800, 790, 88, Pal.A(amber, .5f));
            }
        });

        private (string, Color) State()
        {
            var cyan = Pal.Hex("#3FD8F0"); var amber = Pal.Hex("#F0A93C");
            if (Busy) return ("...", amber);
            if (_game.Phase == PazaakPhase.PlayerTurn) return (Far ? "THINKING" : "YOUR TURN", cyan);
            if (_game.Phase == PazaakPhase.MatchOver) return _game.PlayerWonMatch ? (Far ? "PLAYER WINS" : "YOU WIN", Pal.Win) : ("HOUSE WINS", Pal.Lose);
            return _game.LastSetResult == PazaakSetResult.PlayerWon ? (Far ? "SET: PLAYER" : "SET: YOU", Pal.Win) : _game.LastSetResult == PazaakSetResult.DealerWon ? ("SET: HOUSE", Pal.Lose) : ("SET TIED", amber);
        }

        private void Board(Ui g, List<Shown> shown, float[] xs, PazaakSide side, string who, Color tone)
        {
            for (int i = 0; i < 9; i++) { float x = xs[i % 3], y = RowY[i / 3]; g.Round(x - 57, y - 80, 114, 160, 12, new Color(0, 0, 0, .45f)); g.Outline(x - 57, y - 80, 114, 160, 12, Pal.A(tone, .28f)); }
            int total = side.Table.Take(shown.Count).Sum(c => c.Effective); float cx = xs[1];
            var ink = total > 20 ? Pal.Lose : total == 20 ? Pal.Gold : tone;
            g.Round(cx - 90, 30, 180, 108, 14, new Color(0, 0, 0, .75f)); g.Outline(cx - 90, 30, 180, 108, 14, ink); g.Center(total.ToString(), cx, 88, 92, ink, Face.Digits);
            g.Text(who, cx - 100, 58, 40, tone, 1, Face.Digits);
            if (side.Stood && InMatch) g.Text("STANDS", cx + 102, 62, 34, Pal.Gold, 0, Face.Digits);
            else if (total > 20) g.Text("BUST", cx + 102, 62, 34, Pal.Lose, 0, Face.Digits);
        }

        private static void Lamp(Ui g, float x, float y, bool on)
        {
            if (on) g.Sprite(Shapes.Soft, x - 60, y - 60, 120, 120, new Color(1, .25f, .2f, .8f));
            g.Circle(x, y, 26, on ? Pal.Hex("#FF5A45") : Pal.Hex("#2A1214")); g.Ring(x, y, 27, Pal.A(Pal.Hex("#FF7A66"), .7f));
            if (on) g.Circle(x - 7, y - 8, 7, new Color(1, .85f, .8f, .9f));
        }

        private static void Key(Ui g, Rect r, string name, string sub, bool chosen, bool over)
        {
            var tone = chosen ? Pal.Hex("#F0A93C") : Pal.Hex("#3FD8F0");
            g.Round(r.x, r.y, r.width, r.height, 14, Pal.A(tone, chosen ? .38f : over ? .28f : .1f)); g.Outline(r.x, r.y, r.width, r.height, 14, Pal.A(tone, chosen || over ? 1 : .55f));
            g.Center(name, r.center.x, r.y + r.height * .36f, 36, Pal.Cream, Face.Digits); g.Center(sub, r.center.x, r.y + r.height * .74f, 22, Pal.A(Pal.Cream, .8f), Face.Text);
        }

        // ---- glowing card faces

        private static readonly Dictionary<string, Texture> _faces = new Dictionary<string, Texture>(); private static Texture _rear;
        private static readonly Color Blue = Pal.Hex("#2E8CFF"), Red = Pal.Hex("#FF4D4D"), Green = Pal.Hex("#2BD98A"), Gold = Pal.Hex("#FFC23C"), Violet = Pal.Hex("#B36BFF");

        private static Texture Glow(string label, string foot, Color upper, Color lower)
        {
            string key = label + "|" + foot + "|" + ColorUtility.ToHtmlStringRGB(upper) + ColorUtility.ToHtmlStringRGB(lower); if (_faces.TryGetValue(key, out var t)) return t;
            var pad = new Pad(256, 358); pad.Draw(Pal.Hex("#03070D"), g =>
            {
                g.Round(4, 4, 248, 350, 28, upper); g.Rect(4, 179, 248, 146, lower); g.Round(4, 290, 248, 64, 28, lower);
                g.Round(17, 17, 222, 324, 20, Pal.Hex("#0B1628"));
                g.Sprite(Shapes.Soft, 0, -40, 256, 260, Pal.A(upper, .42f)); g.Sprite(Shapes.Soft, 0, 140, 256, 260, Pal.A(lower, .42f));
                for (int i = 0; i < 5; i++) { g.Rect(42 + i * 38, 34, 20, 7, Pal.A(upper, .9f)); g.Rect(42 + i * 38, 260, 20, 7, Pal.A(lower, .9f)); }
                g.Center(label, 131, 156, 150, new Color(0, 0, 0, .8f), Face.Bold, 208); g.Center(label, 128, 152, 150, Color.white, Face.Bold, 208);
                g.Center(foot, 128, 306, 46, Pal.Hex("#DDF2FF"), Face.Digits, 200);
            });
            return _faces[key] = pad.Texture;
        }

        /// <summary>A side-deck card as it looks in the hand and in the deck builder.</summary>
        private static Texture HandFace(PazaakCard c) => c.Kind switch
        {
            PazaakKind.Plus => Glow(c.Label, "PLUS", Blue, Blue),
            PazaakKind.Minus => Glow(c.Label, "MINUS", Red, Red),
            PazaakKind.Dual => Glow(c.Label, "PLUS / MINUS", Blue, Red),
            PazaakKind.Flip => Glow(c.Label, "FLIP", Gold, Gold),
            PazaakKind.Double => Glow(c.Label, "DOUBLE", Gold, Gold),
            PazaakKind.Tiebreak => Glow(c.Label, "TIEBREAK", Gold, Violet),
            _ => Glow(c.Label, "1 OR 2", Violet, Violet)
        };

        private static string Signed(int v) => v < 0 ? "−" + -v : "+" + v;

        /// <summary>A card as it lies on the board; flips and doubles change its number.</summary>
        private static (string key, Texture tex) TableFace(PazaakTableCard t)
        {
            var c = t.Card;
            return c.IsModifier ? (c.Label, HandFace(c)) : (c.Kind + " " + t.Effective, TableFace(t.Effective, c.Kind));
        }

        private static Texture TableFace(int v, PazaakKind kind)
        {
            if (kind == PazaakKind.Main) { var tone = v < 0 ? Red : Green; return Glow(v < 0 ? "−" + -v : v.ToString(), v < 0 ? "FLIPPED" : "MAIN", tone, tone); }
            var side = kind == PazaakKind.Tiebreak ? Gold : kind == PazaakKind.DualPair ? Violet : v < 0 ? Red : Blue;
            return Glow(Signed(v), kind == PazaakKind.Tiebreak ? "TIEBREAK" : v < 0 ? "MINUS" : "PLUS", side, side);
        }

        /// <summary>Paints every card while the house loads; painted at first sight they stopped the picture.</summary>
        internal static System.Collections.IEnumerator WarmFaces()
        {
            _ = Rear; int n = 0; var side = new List<PazaakCard> { PazaakCard.Flip24, PazaakCard.Flip36, PazaakCard.DoubleCard, PazaakCard.TiebreakCard, PazaakCard.DualPairCard }; for (int v = 1; v <= 6; v++) { side.Add(PazaakCard.Plus(v)); side.Add(PazaakCard.Minus(v)); side.Add(PazaakCard.DualN(v)); }
            foreach (var c in side) { HandFace(c); if (++n % 4 == 0) yield return null; }
            for (int v = 1; v <= 10; v++) { TableFace(v, PazaakKind.Main); TableFace(-v, PazaakKind.Main); if (v <= 6) { TableFace(v, PazaakKind.Plus); TableFace(-v, PazaakKind.Plus); } if (v == 1) { TableFace(1, PazaakKind.Tiebreak); TableFace(-1, PazaakKind.Tiebreak); } if (v <= 2) { TableFace(v, PazaakKind.DualPair); TableFace(-v, PazaakKind.DualPair); } yield return null; }
        }

        private static Texture Rear
        {
            get
            {
                if (_rear != null) return _rear; var pad = new Pad(256, 358); pad.Draw(Pal.Hex("#03070D"), g =>
                {
                    g.Round(4, 4, 248, 350, 28, Pal.Hex("#8A5A22")); g.Round(17, 17, 222, 324, 20, Pal.Hex("#101B2C"));
                    for (int i = 0; i < 9; i++) { g.Rect(30, 36 + i * 36, 196, 3, Pal.A(Gold, .18f)); }
                    g.Ring(128, 179, 76, Gold); g.Ring(128, 179, 52, Pal.A(Gold, .7f)); g.Rect(104, 155, 48, 48, Gold, 45); g.Rect(116, 167, 24, 24, Pal.Hex("#101B2C"), 45);
                });
                return _rear = pad.Texture;
            }
        }

        private CardObj Make(Texture face, Vector3 at, bool up)
        {
            var c = new CardObj(Root, null, CardScale); Kit.Canvas(c.Go, "canvas_back", Rear); Kit.Canvas(c.Go, "canvas_front", face, .55f);
            c.T.localPosition = at; c.T.localRotation = CardObj.Rot(0, up); return c;
        }

        private Vector3 At(float x, float y, float lift = .002f) => _felt.At(x, y, lift);
        private Vector3 Emitter => At(800, 130, .06f);
        private static void Drop(CardObj c) { if (c != null) Object.Destroy(c.Go); }

        private void Put(CardObj c, Vector3 to, bool anim, float seconds = .3f, float arc = .08f, float delay = 0)
        {
            if (anim) Move(c.T, to, CardObj.Rot(0, true), seconds, arc, delay); else { c.T.localPosition = to; c.T.localRotation = CardObj.Rot(0, true); }
        }

        // ---- cards on the table

        private void ClearBoards() { foreach (var s in _you.Concat(_them)) Drop(s.Card); _you.Clear(); _them.Clear(); }

        private void ClearTable()
        {
            ClearBoards(); for (int i = 0; i < 4; i++) { Drop(_hand[i]); _hand[i] = null; }
            _foe.ForEach(Drop); _foe.Clear(); _places.Clear(); Drop(_flying); _flying = null; _sel = _hover = -1; _youSets = _themSets = 0; _glow.SetActive(false);
        }

        private void DealHands(bool anim)
        {
            for (int i = 0; i < _game.PlayerHand.Count; i++) { var c = Make(HandFace(_game.PlayerHand[i]), Emitter, true); _hand[i] = c; _places.Add(i); Put(c, At(MineX[i], HandY), anim, .32f, .1f, i * .07f); }
            for (int i = 0; i < 4; i++) { var c = Make(Rear, Emitter, true); _foe.Add(c); Put(c, At(FoeX[i], HandY), anim, .32f, .1f, i * .07f); }
        }

        /// <summary>Shows the next thing the rules have done that is not on the table yet: the house first, then you.</summary>
        private bool Step(bool anim)
        {
            foreach (bool house in new[] { true, false })
            {
                var side = house ? _game.Dealer : _game.Player; var shown = house ? _them : _you; var xs = house ? ThemX : YouX;
                int i = shown.Count; if (i >= side.Table.Count) continue;
                var t = side.Table[i]; var (key, tex) = TableFace(t); var to = At(xs[i % 3], RowY[i / 3]);
                var from = Emitter; bool up = true;
                if (!t.Card.IsMain)
                {
                    var source = house ? (_foe.Count > 0 ? _foe[_foe.Count - 1] : null) : _flying;
                    if (source != null) { from = Root.InverseTransformPoint(source.T.position); if (house) { _foe.Remove(source); up = false; } else _flying = null; Drop(source); }
                }
                var c = Make(tex, from, up); shown.Add(new Shown { Card = c, Face = key }); Put(c, to, anim, .32f, t.Card.IsMain ? .06f : .14f);
                if (anim) { if (!t.Card.IsMain) (house ? Dealer : Visitor)?.Follow(c.T, .34f); else if (house && Visitor == null) Dealer?.Gesture(); Say(t.Card.IsMain ? "card_deal" : "card_flip"); Say("blip", .35f, house ? .8f : 1.15f); }
                return true;
            }
            bool changed = false;
            foreach (bool house in new[] { true, false })
            {
                var side = house ? _game.Dealer : _game.Player; var shown = house ? _them : _you;
                for (int i = 0; i < shown.Count && i < side.Table.Count; i++)
                {
                    var (key, tex) = TableFace(side.Table[i]); if (shown[i].Face == key) continue;
                    var at = shown[i].Card.T.localPosition; Drop(shown[i].Card); shown[i] = new Shown { Card = Make(tex, at, true), Face = key };
                    Put(shown[i].Card, at, anim, .34f, .05f); changed = true;
                }
            }
            if (changed && anim) Say("blip", 1, 1.4f);
            return changed;
        }

        private IEnumerator Reveal()
        {
            _sel = _hover = -1; _glow.SetActive(false); Paint();
            while (Step(true)) { Paint(); if (!Fast) yield return .34f; }
            Settled();
        }

        /// <summary>Everything is on the table: light the set lamps, and book the match once when it is over.</summary>
        private void Settled()
        {
            _youSets = _game.PlayerSets; _themSets = _game.DealerSets;
            if (_game.IsMatchOver && !_settled) { if (Visitor != null) _settled = true; else Settle(); }
            else if (_game.Phase == PazaakPhase.SetOver) { bool mine = _game.LastSetResult == PazaakSetResult.PlayerWon; Say("blip", 1, mine ? 1.6f : .55f); Dealer?.Gesture(1); }
        }

        // the screen says "..." while cards move, so it is drawn once more when they have landed
        private bool _wasBusy;
        public override void Tick(float dt, bool active) { if (_wasBusy && !Busy) Paint(); _wasBusy = Busy; }

        private IEnumerator Open()
        {
            Say("card_shuffle"); DealHands(true); Paint();
            if (!Fast) yield return .65f;
            yield return Reveal();
        }

        private IEnumerator Clearing()
        {
            var old = _you.Concat(_them).ToList(); _you.Clear(); _them.Clear(); Say("card_shuffle");
            for (int i = 0; i < old.Count; i++) Move(old[i].Card.T, Emitter, CardObj.Rot(0, false), .32f, .06f, i * .025f);
            if (!Fast) yield return .7f;
            foreach (var s in old) Drop(s.Card);
            _game.NextSet(); Watched.Did(this, "x");
            yield return Reveal();
        }

        // ---- the match

        private void Begin()
        {
            _bets.Remember(); ClearTable(); _stake = _ante.Amount; _settled = false; _owner = Session.Player;
            Watched.New(this); _game = new PazaakGame(Watched.Rng(this), new PazaakDealer(_skill)); _game.StartMatch(_sideDeck); Watched.Did(this, "b;" + _stake.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";" + (int)_skill + ";" + string.Join(";", _sideDeck.Select(c => (int)c.Kind + "." + c.Value + "." + c.FlipA + "." + c.FlipB))); Run(Open());
        }

        // ---- a friend plays, see Net\Watched.cs
        public IEnumerator Again(string step)
        {
            var p = step.Split(';'); switch (p[0])
            {
                case "b": ClearTable(); _settled = false; _stake = decimal.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); _skill = (PazaakDifficulty)int.Parse(p[2]); _bets.Put(_ante, _stake); _game = new PazaakGame(Watched.Rng(this), new PazaakDealer(_skill)); _game.StartMatch(p.Skip(3).Select(c => c.Split('.').Select(int.Parse).ToArray()).Select(c => new PazaakCard((PazaakKind)c[0], c[1], c[2], c[3])).ToList()); return Open();
                case "x": return Clearing();
                case "c": Play_(int.Parse(p[1]), p[2] == "1", int.Parse(p[3])); return Reveal();
                default: if (p[0] == "s") _game.Stand(); else _game.EndTurn(); Say("blip"); return Reveal();
            }
        }
        public void AgainEnd() { NewMatch(); _stake = 0; _owner = null; }
        private void Play_(int h, bool positive, int value) { int place = _places[h]; Drop(_flying); _flying = _hand[place]; _hand[place] = null; _places.RemoveAt(h); _game.PlayHandCard(h, positive, value); }

        private void Act(bool stand) { if (stand) _game.Stand(); else _game.EndTurn(); Watched.Did(this, stand ? "s" : "t"); Say("blip"); Run(Reveal()); }
        private void Next() => Run(Clearing());

        private void Use(int h, bool positive, int value)
        {
            if (!_game.CanPlayHandCard || h < 0 || h >= _places.Count) return;
            Play_(h, positive, value); Watched.Did(this, "c;" + h + (positive ? ";1;" : ";0;") + value); Run(Reveal());
        }

        private void Settle()
        {
            bool won = _game.PlayerWonMatch; _back = PazaakPayout.AnteReturn(_stake, won, _skill); _settled = true;
            _bets.Put(_ante, Math.Floor(_back)); Finish(_stake, _back); Dealer?.Gesture(1);
        }

        private void NewMatch() { ClearTable(); _bets.Sweep(); _settled = false; _game = new PazaakGame(Rng); Paint(); }

        private string DeckFile => Path.Combine(Session.Folder, "pazaak-p" + (Session.Player?.Id ?? 1) + ".json");
        private PazaakSideDeckStore Store => new PazaakSideDeckStore(DeckFile);

        private void Save()
        {
            try { Store.Save(new PazaakSideDeck(_sideDeck) { Difficulty = _skill }); }
            catch (Exception e) { Debug.LogWarning("Side deck not saved: " + e.Message); Hud.Toast("Your side deck could not be saved"); }
        }

        private void Load() { var s = Store.Load(); _sideDeck = s.Cards.ToList(); _skill = s.Difficulty; }

        protected override void OnSit()
        {
            if (_owner == Session.Player) return;
            if (InMatch) NewMatch(); else _bets.Sweep();
            _owner = Session.Player; Load(); Paint();
        }

        protected override decimal AtRisk => _stake;
        protected override void OnLeave() { _bets.Clear(); _bets.Close(); _builder = _closing = false; _button = -1; NewMatch(); }

        // ---- the player

        public override void Play(Ui ui, float dt)
        {
            if (_closing) { _closing = _builder = false; Paint(); }
            if (_builder) { Builder(ui); return; }
            if (!InMatch) Betting(ui);
            else
            {
                Banner(ui);
                if (!Busy)
                {
                    if (_game.Phase == PazaakPhase.PlayerTurn) Turn(ui, dt);
                    else if (_game.Phase == PazaakPhase.SetOver) { if (ui.Actions(("Next set", true, Lbc.Act.Deal)) == 0) Next(); }
                    else if (ui.Actions(("New match", true, Lbc.Act.Deal)) == 0) NewMatch();
                }
            }
        }

        private void Betting(Ui ui)
        {
            Chips.Draw(ui); if (Busy) return;
            var m = ui.Over ? new Vector2(-999, -999) : _felt.Mouse(ui);
            int over = Array.FindIndex(Buttons, r => r.Contains(m)); if (over != _button) { _button = over; Paint(); }
            _bets.Update(ui); _bets.Bar(ui);
            if (over >= 0 && ui.Clicked)
            {
                Say("blip");
                if (over == 3) { OpenBuilder(); return; }
                _skill = (PazaakDifficulty)over; Save(); Paint();
            }
            int hit = ui.Actions(("Deal match", _ante.Amount > 0, Lbc.Act.Deal), ("Side deck", true, Lbc.Act.SideDeck));
            if (hit == 0) { _button = -1; Begin(); return; }
            if (hit == 1) { Say("blip"); OpenBuilder(); return; }
            if (_ante.Amount == 0) ui.Center("Put a chip on the Ante, then deal. Win three sets to get paid", ui.W / 2, ui.H - 126, 26, Pal.Cream, Face.Bold);
        }

        private int Preview(PazaakCard c, bool positive, int value)
        {
            var me = _game.Player;
            if (c.Kind == PazaakKind.Double) return me.Total + (me.CardCount > 0 ? me.Table[me.CardCount - 1].Effective : 0);
            if (c.Kind == PazaakKind.Flip) return me.Total - 2 * me.Table.Where(t => Math.Abs(t.Effective) == c.FlipA || Math.Abs(t.Effective) == c.FlipB).Sum(t => t.Effective);
            return me.Total + c.SignedValue(positive, value);
        }

        private static string Describe(PazaakCard c) => c.Kind switch
        {
            PazaakKind.Plus => "Adds " + c.Value + " to your total",
            PazaakKind.Minus => "Takes " + c.Value + " off your total",
            PazaakKind.Dual => "Plus " + c.Value + " or minus " + c.Value + ", you choose",
            PazaakKind.Tiebreak => "Plus or minus 1, and it wins a tied set",
            PazaakKind.Flip => "Flips the sign of your " + c.FlipA + "s and " + c.FlipB + "s",
            PazaakKind.Double => "Doubles your last card",
            _ => "Plus or minus " + c.FlipA + " or " + c.FlipB + ", you choose"
        };

        private void Click(int place)
        {
            int h = _places.IndexOf(place); if (h < 0) return;
            if (!_game.CanPlayHandCard) { Hud.Toast("One hand card each turn"); return; }
            var card = _game.PlayerHand[h];
            if (card.ChoosesSign) { _sel = _sel == h ? -1 : h; Say("blip", 1, 1.2f); }
            else Use(h, true, 0);
        }

        private void Turn(Ui ui, float dt)
        {
            var m = ui.Over ? new Vector2(-999, -999) : _felt.Mouse(ui);
            _hover = -1; for (int p = 0; p < 4; p++) if (_hand[p] != null && Mathf.Abs(m.x - MineX[p]) <= 58 && Mathf.Abs(m.y - HandY) <= 80) _hover = p;
            int chosen = _sel >= 0 && _sel < _places.Count ? _places[_sel] : -1;
            for (int p = 0; p < 4; p++) if (_hand[p] != null) { var pos = _hand[p].T.localPosition; pos.y = Mathf.Lerp(pos.y, Top + (p == chosen ? .04f : p == _hover ? .018f : 0), 1 - Mathf.Exp(-dt * 14)); _hand[p].T.localPosition = pos; }
            int lit = chosen >= 0 ? chosen : _hover; _glow.SetActive(lit >= 0);
            if (lit >= 0) { _glow.transform.localPosition = At(MineX[lit], HandY, .0012f); _glow.transform.localScale = new Vector3(.19f, 1, .24f); }

            for (int p = 0; p < 4; p++) if (ui.Key(Lbc.Act.Card1 + p)) { Click(p); return; }
            if (ui.Clicked && _hover >= 0) { Click(_hover); return; }

            int total = _game.Player.Total;
            if (chosen >= 0)
            {
                var c = _game.PlayerHand[_sel];
                string Label(bool plus, int v) => (plus ? "+" : "−") + v + "  → " + Preview(c, plus, v);
                if (c.ChoosesValue)
                {
                    int hit = ui.Actions((Label(true, c.FlipA), true, Lbc.Act.Deal), (Label(true, c.FlipB), true, Lbc.Act.PzMinus), (Label(false, c.FlipA), true, Lbc.Act.PzSecond), (Label(false, c.FlipB), true, Lbc.Act.PzSecondMinus), ("Cancel", true, Lbc.Act.PzCancel));
                    if (hit == 4) _sel = -1; else if (hit >= 0) Use(_sel, hit < 2, hit % 2 == 0 ? c.FlipA : c.FlipB);
                }
                else
                {
                    int hit = ui.Actions((Label(true, c.Value), true, Lbc.Act.Deal), (Label(false, c.Value), true, Lbc.Act.PzMinus), ("Cancel", true, Lbc.Act.PzCancel));
                    if (hit == 2) _sel = -1; else if (hit >= 0) Use(_sel, hit == 0, 0);
                }
                ui.Center("Play it as plus or minus?", ui.W / 2, ui.H - 126, 26, Pal.Cream, Face.Bold);
            }
            else
            {
                bool over = total > PazaakLibrary.Target;
                int hit = ui.Actions((over ? "End turn (bust)" : "End turn", true, Lbc.Act.Deal), (over ? "Stand (bust)" : "Stand on " + total, true, Lbc.Act.PzStand));
                if (hit == 0) Act(false); else if (hit == 1) Act(true);
                string hint = over ? "Over 20: play a card that brings you back, or you lose the set" : _game.CanPlayHandCard && _places.Count > 0 ? "You may play one card from your hand" : "";
                ui.Center(hint, ui.W / 2, ui.H - 126, 24, over ? Pal.Lose : Pal.Cream, Face.Bold);
            }
            if (_hover >= 0 && !ui.Over && _places.IndexOf(_hover) >= 0)
            {
                var c = _game.PlayerHand[_places.IndexOf(_hover)];
                string tip = Describe(c) + (c.ChoosesSign ? "" : ": you would have " + Preview(c, true, 0));
                float w = Ui.Width(tip, 24, Face.Bold) + 30, x = Mathf.Min(ui.Mouse.x + 20, ui.W - w - 8), y = ui.Mouse.y - 56; ui.Round(x, y, w, 42, 12, Pal.Glass); ui.Center(tip, x + w / 2, y + 21, 24, Pal.Gold);
            }
        }

        private void Banner(Ui ui)
        {
            if (Busy || _game.Phase == PazaakPhase.PlayerTurn) return;
            float w = 600, x = Mathf.Max(10, ui.W / 2 - 180 - w), mid = x + w / 2; ui.Panel(x, 128, w, 112);
            string score = "Sets " + _game.PlayerSets + " to " + _game.DealerSets;
            if (_game.IsMatchOver)
            {
                bool won = _game.PlayerWonMatch; ui.Center(won ? "YOU WIN THE MATCH" : "THE HOUSE WINS", mid, 168, 44, won ? Pal.Gold : Pal.Lose, Face.Serif);
                ui.Center(score + (won ? ". " + Session.Money(_stake) + " pays " + Session.Money(_back) : ". You lost " + Session.Money(_stake)), mid, 214, 23, Pal.Cream, Face.Bold, w - 30);
            }
            else
            {
                var r = _game.LastSetResult; int you = _game.Player.Total, house = _game.Dealer.Total;
                ui.Center(r == PazaakSetResult.PlayerWon ? "YOU WIN THE SET" : r == PazaakSetResult.DealerWon ? "THE HOUSE WINS THE SET" : "SET TIED, PLAY IT AGAIN", mid, 168, 38, r == PazaakSetResult.PlayerWon ? Pal.Gold : r == PazaakSetResult.DealerWon ? Pal.Lose : Pal.Cream, Face.Serif, w - 30);
                ui.Center("You " + you + ", house " + house + ". " + score, mid, 214, 23, Pal.Cream, Face.Bold, w - 30);
            }
        }

        // ---- the side deck builder

        private void OpenBuilder() { _draft = _sideDeck.ToList(); _builder = true; _button = -1; _bets.Close(); Paint(); }
        private int Copies(PazaakCard c) => _draft.Count(x => x.Equals(c));
        private bool CanAdd(PazaakCard c) => _draft.Count < PazaakLibrary.SideDeckSize && Copies(c) < PazaakLibrary.MaxCopiesPerCard;
        private void Add(PazaakCard c) { if (CanAdd(c)) _draft.Add(c); }
        private bool SaveDraft() { if (!PazaakLibrary.IsLegalDeck(_draft)) return false; _sideDeck = _draft.ToList(); Save(); _closing = true; return true; }

        private void Builder(Ui ui)
        {
            var cyan = Pal.Hex("#3FD8F0");
            ui.Modal(.75f); float w = 1240, x = ui.W / 2 - w / 2, y = 96; ui.Panel(x, y, w, 884);
            ui.Center("Build your side deck", ui.W / 2, y + 48, 46, Pal.Gold, Face.Serif);
            ui.Center("Ten cards, at most two of each. Four of them are dealt to you for each match", ui.W / 2, y + 94, 23, Pal.Cream, Face.Text);
            ui.Text("Cards you can take", x + 40, y + 118, 22, Pal.Dim, 0, Face.Bold); ui.Text("Your deck  " + _draft.Count + " / " + PazaakLibrary.SideDeckSize, x + 786, y + 118, 22, _draft.Count == 10 ? Pal.Win : Pal.Gold, 0, Face.Bold);
            string tip = _draft.Count >= PazaakLibrary.SideDeckSize ? "Your deck is full. Click one of your cards to take it out" : "Click a card to take it, click one of yours to put it back";
            var all = PazaakLibrary.Catalog;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i]; float cx = x + 40 + i % 6 * 118, cy = y + 154 + i / 6 * 160; bool can = CanAdd(c), over = ui.Hover(cx, cy, 108, 151);
                if (over) { tip = c.Label + ": " + Describe(c); ui.Round(cx - 5, cy - 5, 118, 161, 16, can ? cyan : Pal.Dim); }
                bool gone = Copies(c) >= PazaakLibrary.MaxCopiesPerCard;
                ui.Texture(HandFace(c), cx, cy, 108, 151, can ? Color.white : gone ? new Color(.25f, .25f, .3f, 1) : new Color(.62f, .62f, .66f, 1));
                ui.Circle(cx + 96, cy + 12, 16, Pal.Ink); ui.Center((PazaakLibrary.MaxCopiesPerCard - Copies(c)).ToString(), cx + 96, cy + 12, 22, gone ? Pal.Dim : Pal.Cream);
                if (over && ui.Clicked && can) { Add(c); Say("blip", 1, 1.25f); }
            }
            int remove = -1;
            for (int i = 0; i < PazaakLibrary.SideDeckSize; i++)
            {
                float cx = x + 786 + i % 2 * 108, cy = y + 154 + i / 2 * 128;
                if (i >= _draft.Count) { ui.Round(cx, cy, 86, 120, 10, new Color(0, 0, 0, .45f)); ui.Outline(cx, cy, 86, 120, 10, Pal.A(cyan, .35f)); continue; }
                bool over = ui.Hover(cx, cy, 86, 120); if (over) { tip = "Put " + _draft[i].Label + " back"; ui.Round(cx - 4, cy - 4, 94, 128, 12, Pal.Lose); }
                ui.Texture(HandFace(_draft[i]), cx, cy, 86, 120, Color.white);
                if (over && ui.Clicked) remove = i;
            }
            if (remove >= 0) { _draft.RemoveAt(remove); Say("blip", 1, .8f); }
            float bx = x + 1016;
            if (ui.Button(bx, y + 170, 190, 62, "Standard deck")) { _draft = PazaakLibrary.DefaultPlayerDeck(); Say("blip"); }
            if (ui.Button(bx, y + 248, 190, 62, "Clear", _draft.Count > 0)) { _draft.Clear(); Say("blip"); }
            if (ui.Button(bx, y + 640, 190, 66, "Save", _draft.Count == 10, Lbc.Act.Confirm, true)) { Say("blip", 1, 1.4f); if (SaveDraft()) Hud.Toast("Side deck saved", Pal.Gold); }
            if (ui.Button(bx, y + 724, 190, 62, "Cancel", true, Lbc.Act.Menu)) { Say("blip", 1, .8f); _closing = true; }
            ui.Center(tip, ui.W / 2, y + 838, 25, Pal.Gold, Face.Bold, w - 60);
        }

        // ---- pictures and tests

        private void Instant()
        {
            while (Step(false)) { }
            _youSets = _game.PlayerSets; _themSets = _game.DealerSets; if (_game.IsMatchOver && !_settled) Settle();
        }

        /// <summary>One simple move without animation, for pictures.</summary>
        private void Jump()
        {
            if (_game.Phase == PazaakPhase.SetOver) { ClearBoards(); _game.NextSet(); }
            else if (_game.Player.Total >= 18 && _game.Player.Total <= 20) _game.Stand();
            else _game.EndTurn();
            Instant();
        }

        public override void Demo(int step)
        {
            _builder = _closing = false; _owner = Session.Player; NewMatch(); _skill = PazaakDifficulty.Normal;
            _sideDeck = new List<PazaakCard> { PazaakCard.Plus(3), PazaakCard.Minus(4), PazaakCard.DualN(2), PazaakCard.Flip24, PazaakCard.DoubleCard, PazaakCard.DualPairCard, PazaakCard.TiebreakCard, PazaakCard.DualN(5), PazaakCard.Plus(1), PazaakCard.Minus(2) };
            _bets.Put(_ante, 10); Paint();
            if (step == 0) return;
            if (step == 3) { OpenBuilder(); return; }
            _bets.Remember(); _stake = 10;
            for (int seed = 1; seed < 400; seed++)
            {
                ClearTable(); _settled = false; _game = new PazaakGame(new SeededRng(seed), new PazaakDealer(_skill)); _game.StartMatch(_sideDeck); DealHands(false); Instant();
                if (step == 2) { for (int i = 0; i < 300 && !_game.IsMatchOver; i++) Jump(); break; }
                if (step == 5) { for (int i = 0; i < 30 && _game.Phase == PazaakPhase.PlayerTurn; i++) Jump(); if (_game.Phase == PazaakPhase.SetOver) break; continue; }
                bool Mid() => _game.Phase == PazaakPhase.PlayerTurn && _game.PlayerSets + _game.DealerSets >= 1 && _game.Player.CardCount >= 2 && _game.Player.Total <= 17;
                for (int i = 0; i < 40 && !_game.IsMatchOver && !Mid(); i++) Jump();
                if (!Mid()) continue;
                int fixedCard = _game.PlayerHand.ToList().FindIndex(c => c.Kind == PazaakKind.Plus && Preview(c, true, 0) <= 20), signed = _game.PlayerHand.ToList().FindIndex(c => c.ChoosesValue);
                if (step == 4) { if (signed < 0) continue; _sel = signed; break; }
                if (fixedCard < 0) continue;
                int place = _places[fixedCard]; _flying = _hand[place]; _hand[place] = null; _places.RemoveAt(fixedCard); _game.PlayHandCard(fixedCard); Instant(); break;
            }
            Paint();
        }

        private readonly int[] _seen = new int[16];
        public override void AutoPlay()
        {
            if (!InMatch)
            {
                if (Rng.Next(0, 6) == 0)
                {
                    OpenBuilder(); _draft.Clear(); var all = PazaakLibrary.Catalog;
                    for (int i = 0; i < 500 && _draft.Count < PazaakLibrary.SideDeckSize; i++) Add(all[Rng.Next(0, all.Count)]);
                    if (!SaveDraft()) throw new InvalidOperationException("The built side deck was not legal");
                    _builder = _closing = false; _seen[12]++;
                    var back = Store.Load(); if (!back.Cards.SequenceEqual(_sideDeck) || back.Difficulty != _skill) throw new InvalidOperationException("The side deck did not come back from its file");
                }
                if (Rng.Next(0, 4) == 0) { _skill = (PazaakDifficulty)Rng.Next(0, 3); Save(); }
                _bets.Put(_ante, Rng.Next(1, 20)); Begin(); return;
            }
            if (_game.IsMatchOver)
            {
                _seen[_game.PlayerWonMatch ? 10 : 11]++; _seen[13 + (int)_skill]++;
                if (Fast && Rounds % 100 == 0) Debug.Log($"SOAK cover pazaak: plus {_seen[1]}, minus {_seen[2]}, dual {_seen[3]}, flip {_seen[4]}, double {_seen[5]}, tiebreak {_seen[6]}, pair {_seen[7]}, stands {_seen[8]}, end turns {_seen[9]}, matches won {_seen[10]} lost {_seen[11]}, decks built {_seen[12]}, easy/normal/hard {_seen[13]}/{_seen[14]}/{_seen[15]}");
                NewMatch(); return;
            }
            if (_game.Phase == PazaakPhase.SetOver) { Next(); return; }
            if (_game.CanPlayHandCard && _places.Count > 0 && Rng.Next(0, _game.Player.Total > 20 ? 1 : 4) == 0)
            {
                int h = Rng.Next(0, _places.Count); var c = _game.PlayerHand[h]; _seen[(int)c.Kind]++;
                Use(h, Rng.Next(0, 2) == 0, c.ChoosesValue ? (Rng.Next(0, 2) == 0 ? c.FlipA : c.FlipB) : 0); return;
            }
            int total = _game.Player.Total;
            if (total <= 20 && (total >= 17 || Rng.Next(0, 30) == 0)) { _seen[8]++; Act(true); }
            else { _seen[9]++; Act(false); }
        }
    }
}
