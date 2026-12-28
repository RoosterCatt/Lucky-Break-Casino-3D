using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Scoundrel;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Lbc.Games
{
    /// <summary>
    /// The dungeon card game. Rooms of four cards, face three, the last one stays. The score meter (health minus the
    /// monsters still in the dungeon) decides what the ante pays. Flow and side bets as in the 2D game.
    /// </summary>
    [Game("scoundrel", "Scoundrel")]
    public sealed partial class Scoundrel : Station, IWatched
    {
        private const float CardScale = 2f, RoomZ = .05f, Top = .802f, CardW = CardObj.W * CardScale, CardD = CardObj.D * CardScale;
        private static readonly float[] SlotX = { -.335f, -.19f, -.045f, .1f };
        private static readonly int[] Marks = { -100, -75, -50, -25 };
        private static readonly Vector3 DeckAt = new Vector3(-.56f, Top, RoomZ), DiscardAt = new Vector3(-.73f, Top, RoomZ), WeaponAt = new Vector3(.31f, Top, RoomZ);

        private Felt _felt; private Bets _bets; private ScoundrelGame _game; private Spot _ante, _delve, _straight; private readonly Spot[] _reach = new Spot[4];
        private readonly CardObj[] _slot = new CardObj[4]; private readonly ScoundrelCard?[] _in = new ScoundrelCard?[4];
        private CardObj _weapon; private readonly List<CardObj> _kills = new List<CardObj>(), _discard = new List<CardObj>(), _deck = new List<CardObj>();
        private int _sel = -1, _hover = -1; private bool _settled; private object _owner; private GameObject _glow;
        private readonly Dictionary<Spot, decimal> _got = new Dictionary<Spot, decimal>(); private decimal _staked, _returned;
        private readonly List<(string text, Color color, float born)> _floats = new List<(string, Color, float)>(); private float _clock;
        private readonly List<Transform> _flames = new List<Transform>(); private Light _fire; private float _burn;

        public override string Info => "Fight through the dungeon. Your score is your payout";
        public override (Vector3 eye, Vector3 look)[] Views => new[] { (new Vector3(0, 1.8f, -.86f), new Vector3(0, .8f, -.04f)), (new Vector3(0, 1.45f, -1.12f), new Vector3(0, .82f, .02f)) };
        public override bool CanLeave => !Busy && _game.State != RunState.InProgress;
        public override string LeaveReason => "Finish your run first";
        public override float LampPower => 4.2f;

        private bool Betting => _game.State == RunState.NotStarted;
        private bool Running => _game.State == RunState.InProgress;

        // ---- building

        public override void Build()
        {
            var table = Kit.Model("scoundrel_table", Root); PlayerSeat = 0; SeatHeight = .62f; Seats(table, "stool", Pal.Hex("#2E2420"));
            _game = new ScoundrelGame(Rng);
            _felt = new Felt(this, 1.8f, 1f, .8f, 0, 0, 900); Kit.Canvas(table, "canvas_felt", _felt.Pad.Texture, .06f); _bets = new Bets(this, _felt);
            _delve = Circle("delve", 540, 628, 92, "Delve: clear the whole dungeon, " + ScoundrelPayout.DelveToOne + " to 1", ScoundrelSideBet.Delve);
            _ante = Circle("ante", 810, 628, 106, "Ante: pays by your final score, up to 31x", null);
            _straight = Circle("straight", 1080, 628, 92, "Weapon Straight: 5 or more values in a row on one weapon", ScoundrelSideBet.WeaponStraight);
            for (int i = 0; i < 4; i++) { _reach[i] = _bets.Add("reach" + i, 340 + i * 240, 752, 220, 104, "Reach " + Signed(Marks[i]) + " or better, " + ScoundrelPayout.ReachMarkToOne(Marks[i]) + " to 1", false, ScoundrelSideBet.ReachMark); _reach[i].ChipsAt = new Vector2(_reach[i].Px.xMax - 34, _reach[i].Px.yMax - 27); }
            _ante.ChipsAt = new Vector2(810, 702); _delve.ChipsAt = new Vector2(540, 690); _straight.ChipsAt = new Vector2(1080, 690);
            for (int i = 0; i < 8; i++)
            {
                var m = Kit.Find(table, "flame_" + i); if (m == null) continue;
                var f = Kit.Model("candle_flame", Root, Root.InverseTransformPoint(m.position)); _flames.Add(f.transform);
            }
            var go = new GameObject("firelight"); go.transform.SetParent(Root, false); go.transform.localPosition = new Vector3(0, 1.42f, .22f);
            _fire = go.AddComponent<Light>(); _fire.type = LightType.Point; _fire.color = new Color(1, .6f, .28f); _fire.range = 2.8f; _fire.intensity = 1.1f; _fire.shadows = LightShadows.None;
            go.AddComponent<UniversalAdditionalLightData>().renderingLayers = Stage.RoomLayer | Stage.BakedLayer;
            _glow = Kit.Flat(Root, Kit.Clear(new Color(1, .75f, .3f, .55f), Shapes.Soft.texture), "card glow"); _glow.SetActive(false);
            Paint();
        }

        private Spot Circle(string id, float x, float y, float r, string tip, object tag) => _bets.Add(id, x - r, y - r, r * 2, r * 2, tip, true, tag);

        public override void Tick(float dt, bool active)
        {
            if (_fire.enabled != active) _fire.enabled = active;
            if (!active) return;
            _burn += dt;
            for (int i = 0; i < _flames.Count; i++)
            {
                float n = Mathf.PerlinNoise(_burn * 7 + i * 3.1f, i * 1.7f) - .5f, s = Mathf.PerlinNoise(i * 2.3f, _burn * 4) - .5f;
                _flames[i].localScale = new Vector3(1 - n * .2f, 1 + n * .55f, 1 - n * .2f); _flames[i].localRotation = Quaternion.Euler(s * 9, 0, n * 9);
            }
            _fire.intensity = 1.1f * (.82f + .36f * Mathf.PerlinNoise(_burn * 5, .5f));
        }

        // ---- the felt

        private void Paint() { if ((Visitor != null || Far) && !Fast) PaintDue = true; else { PaintDue = false; Repaint(); } }
        protected override void Repaint() => _felt.Pad.Draw(Pal.Hex("#27201B"), g =>
        {
            var line = new Color(.72f, .58f, .38f, .55f); var faint = new Color(.72f, .58f, .38f, .22f);
            g.Sprite(Shapes.Soft, -100, -220, g.W + 200, g.H + 340, new Color(.45f, .3f, .16f, .42f));
            g.Outline(22, 22, g.W - 44, g.H - 44, 40, line); g.Outline(34, 34, g.W - 68, g.H - 68, 32, faint);
            g.Arc("THE DUNGEON", g.W / 2, 1290, 1210, 0, 62, Pal.Hex("#D9B46A"), Face.Serif);
            if (Betting)
            {
                g.Center("Black cards are monsters. Diamonds are weapons. Hearts are potions.", g.W / 2, 166, 31, Pal.Cream, Face.Bold);
                g.Center("Your score = health minus the monsters still in the dungeon", g.W / 2, 214, 28, Pal.A(Pal.Cream, .8f), Face.Text);
                g.Center("Ante pays:  -105 money back    -35  2.6x    0  8x    full clear  31x", g.W / 2, 258, 28, Pal.Hex("#D9B46A"), Face.Bold);
            }
            else
            {
                g.Text("HEALTH", 440, 160, 30, Pal.A(Pal.Cream, .8f), 0, Face.Bold); g.Text(_game.Health + " / " + ScoundrelGame.MaxHealth, 1180, 154, 40, Pal.Cream, 1, Face.Digits);
                for (int i = 0; i < ScoundrelGame.MaxHealth; i++) { bool on = i < _game.Health; g.Round(440 + i * 37.2f, 214, 32, 46, 8, on ? Pal.Hex(_game.Health > 7 ? "#B3202A" : "#E0552A") : new Color(0, 0, 0, .55f)); if (on) g.Rect(446 + i * 37.2f, 220, 20, 7, new Color(1, .7f, .6f, .45f)); }
                g.Text("SCORE", 1300, 122, 28, Pal.A(Pal.Cream, .7f), 0, Face.Bold); g.Text(Signed(_game.Score), 1300, 154, 66, ScoreColor(_game.Score), 0, Face.Digits); g.Text("ante " + ScoundrelPayout.AnteMultiplier(_game.Score).ToString("0.00") + "x", 1300, 232, 28, Pal.Hex("#D9B46A"), 0, Face.Bold);
                g.Text("CARDS LEFT", 130, 122, 28, Pal.A(Pal.Cream, .7f), 0, Face.Bold); g.Text(_game.CardsLeftInDeck.ToString(), 130, 154, 66, Pal.Cream, 0, Face.Digits); g.Text("room " + _game.RoomsEntered, 130, 232, 28, Pal.A(Pal.Cream, .7f), 0, Face.Bold);
            }
            void Place(Vector3 at, string label)
            {
                var c = Px(at); float w = CardW * 900 + 10, h = CardD * 900 + 10; g.Round(c.x - w / 2, c.y - h / 2, w, h, 14, new Color(0, 0, 0, .35f)); g.Outline(c.x - w / 2, c.y - h / 2, w, h, 14, faint);
                if (label != null) g.Center(label, c.x, c.y, 24, faint, Face.Bold, w - 10);
            }
            Place(DeckAt, "DUNGEON"); Place(DiscardAt, "SPENT"); Place(WeaponAt, "WEAPON");
            for (int i = 0; i < 4; i++) { Place(new Vector3(SlotX[i], Top, RoomZ), null); g.Center((i + 1).ToString(), Px(new Vector3(SlotX[i], 0, 0)).x, 512, 26, faint, Face.Bold); }
            if (!Betting && _game.Weapon is { } w) g.Text(w.LastSlain is int l ? "kills " + l + " or less" : "new: kills anything", 1068, 500, 26, Pal.A(Pal.Cream, .85f), 0, Face.Bold);
            SpotArt(g, _delve, "DELVE", ScoundrelPayout.DelveToOne + " to 1", -34);
            SpotArt(g, _ante, "ANTE", "up to 31x", -40);
            SpotArt(g, _straight, "STRAIGHT", "up to " + ScoundrelPayout.WeaponStraightMaxToOne + " to 1", -34);
            for (int i = 0; i < 4; i++)
            {
                var s = _reach[i]; var r = s.Px; var (tone, word) = Mark(s);
                g.Round(r.x, r.y, r.width, r.height, 18, tone); g.Outline(r.x, r.y, r.width, r.height, 18, line);
                g.Text("REACH " + Signed(Marks[i]), r.x + 18, r.y + 18, 30, Pal.Cream, 0, Face.Serif);
                g.Text(word ?? ScoundrelPayout.ReachMarkToOne(Marks[i]) + " to 1", r.x + 18, r.y + 62, 25, word == null ? Pal.Hex("#D9B46A") : Pal.Cream, 0, Face.Bold);
            }
        });

        private void SpotArt(Ui g, Spot s, string name, string odds, float up)
        {
            var c = s.Px.center; float r = s.Px.width / 2; var (tone, word) = Mark(s);
            g.Circle(c.x, c.y, r, tone); g.Ring(c.x, c.y, r, new Color(.72f, .58f, .38f, .75f));
            g.Center(name, c.x, c.y + up, name.Length > 5 ? 28 : 40, Pal.Cream, Face.Serif, r * 1.8f); g.Center(word ?? odds, c.x, c.y + up + 36, 24, word == null ? Pal.Hex("#D9B46A") : Pal.Cream, Face.Bold, r * 1.6f);
        }

        /// <summary>How a bet spot looks: after the run a winner glows and says so, a loser goes dark.</summary>
        private (Color, string) Mark(Spot s)
        {
            if (!_settled || !_got.TryGetValue(s, out var back)) return (new Color(0, 0, 0, .3f), null);
            decimal was = _paid[s]; return back > was ? (new Color(.75f, .55f, .15f, .7f), "WON " + Session.Money(back)) : back == was ? (new Color(.3f, .3f, .3f, .6f), "BACK") : back > 0 ? (new Color(.35f, .2f, .12f, .7f), "BACK " + Session.Money(back)) : (new Color(.3f, .05f, .05f, .6f), "LOST");
        }
        private readonly Dictionary<Spot, decimal> _paid = new Dictionary<Spot, decimal>();

        private Vector2 Px(Vector3 p) => new Vector2((p.x + .9f) * 900, (.5f - p.z) * 900);
        private static string Signed(int v) => v > 0 ? "+" + v : v.ToString();
        private static Color ScoreColor(int s) => s >= 0 ? Pal.Gold : s >= -105 ? Pal.Win : s > -140 ? Pal.Cream : Pal.Lose;

        // ---- card faces

        private static readonly Dictionary<int, Texture> _faces = new Dictionary<int, Texture>(); private static Texture _back;
        private static readonly Color Parch = Pal.Hex("#E9DDBE"), Ink = Pal.Hex("#2A1A14"), Blood = Pal.Hex("#8E1B1B"), Steel = Pal.Hex("#3F5874"), Herb = Pal.Hex("#23684A"), Brass = Pal.Hex("#C99A3C");

        /// <summary>Paints every card while the house loads.</summary>
        internal static System.Collections.IEnumerator WarmFaces() { _ = Back; int n = 0; foreach (var c in ScoundrelDeck.Build()) { CardFace(c); if (++n % 4 == 0) yield return null; } }

        private static Texture CardFace(ScoundrelCard c)
        {
            int key = (int)c.Kind * 100 + c.Value * 2 + (c.Suit == 'S' ? 1 : 0); if (_faces.TryGetValue(key, out var t)) return t;
            var tone = c.IsMonster ? Blood : c.IsWeapon ? Steel : Herb; var pad = new Pad(320, 448);
            pad.Draw(tone, g =>
            {
                g.Round(16, 16, 288, 416, 22, Parch); g.Outline(24, 24, 272, 400, 16, Pal.A(tone, .5f));
                g.Sprite(Shapes.Soft, 20, 90, 280, 290, Pal.A(tone, .28f));
                if (c.IsMonster) Skull(g, 164, 232, c.Value); else if (c.IsWeapon) Sword(g, 190, 0); else Flask(g, 178, 0);
                g.Circle(82, 84, 66, tone); g.Ring(82, 84, 66, Brass); g.Center(c.Value.ToString(), 82, 82, c.Value > 9 ? 82 : 102, Color.white, Face.Bold);
                g.Center(c.SuitGlyph, 262, 62, 66, c.IsMonster ? Ink : Blood);
                if (c.Value > 10) g.Center(c.Rank, 262, 122, 48, c.IsMonster ? Ink : Blood, Face.Serif);
                g.Round(34, 364, 252, 58, 14, tone); g.Center(c.IsMonster ? "MONSTER" : c.IsWeapon ? "WEAPON" : "POTION", 160, 392, 44, Parch, Face.Serif);
            });
            return _faces[key] = pad.Texture;
        }

        private static void Skull(Ui g, float x, float y, int value)
        {
            if (value >= 11)
            {
                for (int s = -1; s <= 1; s += 2) { g.Round(x + s * 82 - 17, y - 112, 34, 92, 16, Ink, s * 34); g.Circle(x + s * 108, y - 108, 9, Ink); }
            }
            if (value == 14) for (int i = -1; i <= 1; i++) { g.Rect(x + i * 34 - 15, y - 106 - (i == 0 ? 16 : 0), 30, 30, Brass, 45); }
            g.Circle(x, y - 8, 80, Ink); g.Round(x - 48, y + 30, 96, 72, 20, Ink);
            var eye = value >= 6 ? Pal.Hex("#E2402F") : Parch;
            for (int s = -1; s <= 1; s += 2) { g.Circle(x + s * 33, y - 4, 24, eye); g.Circle(x + s * 33, y - 4, 9, Ink); }
            g.Rect(x - 11, y + 27, 22, 22, Parch, 45);
            for (int i = -1; i <= 1; i++) g.Rect(x + i * 24 - 3, y + 66, 6, 36, Parch);
        }

        private static void Sword(Ui g, float x, float dy)
        {
            var steel = Pal.Hex("#7F93A8"); var light = Pal.Hex("#D5E0EA");
            g.Rect(x - 20, 138 + dy, 40, 150, Ink); g.Rect(x - 14.1f, 123.9f + dy, 28.2f, 28.2f, Ink, 45);
            g.Rect(x - 15, 140 + dy, 30, 148, steel); g.Rect(x - 10.6f, 129.4f + dy, 21.2f, 21.2f, steel, 45); g.Rect(x - 3, 140 + dy, 6, 140, light);
            g.Round(x - 72, 284 + dy, 144, 26, 12, Ink); g.Circle(x - 68, 297 + dy, 17, Brass); g.Circle(x + 68, 297 + dy, 17, Brass);
            g.Rect(x - 13, 310 + dy, 26, 36, Pal.Hex("#5A3520")); for (int i = 0; i < 3; i++) g.Rect(x - 13, 316 + i * 11 + dy, 26, 4, Brass);
            g.Circle(x, 350 + dy, 14, Brass);
        }

        private static void Flask(Ui g, float x, float dy)
        {
            var glass = Pal.Hex("#C8E0DA");
            g.Rect(x - 26, 160 + dy, 52, 70, Ink); g.Round(x - 38, 152 + dy, 76, 22, 8, Ink); g.Round(x - 20, 126 + dy, 40, 32, 8, Pal.Hex("#8A5A2B"));
            g.Circle(x, 276 + dy, 82, Ink); g.Circle(x, 276 + dy, 70, glass); g.Rect(x - 16, 170 + dy, 32, 52, glass);
            g.Wedge(x, 276 + dy, 66, 90, 180, Pal.Hex("#C0222C")); g.Rect(x - 66, 272 + dy, 132, 6, Pal.Hex("#F06A6A"));
            g.Circle(x - 22, 306 + dy, 10, new Color(1, .7f, .7f, .8f)); g.Circle(x + 18, 320 + dy, 6, new Color(1, .7f, .7f, .8f)); g.Circle(x - 44, 244 + dy, 9, new Color(1, 1, 1, .8f));
        }

        private static Texture Back
        {
            get
            {
                if (_back != null) return _back; var pad = new Pad(320, 448);
                pad.Draw(Pal.Hex("#100C0A"), g =>
                {
                    g.Round(14, 14, 292, 420, 22, Pal.Hex("#2B211B")); g.Outline(22, 22, 276, 404, 16, Brass);
                    for (int i = 0; i < 12; i++) { float a = i * 30 * Mathf.Deg2Rad; g.Rect(160 + Mathf.Sin(a) * 118 - 7, 224 - Mathf.Cos(a) * 118 - 7, 14, 14, Pal.A(Brass, .8f), i * 30 + 45); }
                    g.Ring(160, 224, 96, Brass); Skull(g, 160, 220, 2);
                    foreach (var (x, y) in new[] { (50f, 52f), (270f, 52f), (50f, 396f), (270f, 396f) }) { g.Circle(x, y, 13, Brass); g.Circle(x, y, 6, Ink); }
                });
                return _back = pad.Texture;
            }
        }

        private CardObj Make(ScoundrelCard? card, Vector3 at, bool up)
        {
            var c = new CardObj(Root, null, CardScale); Kit.Canvas(c.Go, "canvas_back", Back);
            Kit.Canvas(c.Go, "canvas_front", card.HasValue ? CardFace(card.Value) : Back, .2f);
            c.T.localPosition = at; c.T.localRotation = CardObj.Rot(0, up); return c;
        }

        // ---- table bookkeeping

        private static void Drop(CardObj c) { if (c != null) Object.Destroy(c.Go); }

        private void Tidy()
        {
            for (int i = 0; i < 4; i++) { Drop(_slot[i]); _slot[i] = null; _in[i] = null; }
            Drop(_weapon); _weapon = null; foreach (var l in new[] { _kills, _discard, _deck }) { l.ForEach(Drop); l.Clear(); }
            _sel = _hover = -1; _glow.SetActive(false); _floats.Clear();
        }

        /// <summary>The draw pile grows and shrinks with the cards left (one card shown for every four).</summary>
        private void Pile()
        {
            int want = (_game.CardsLeftInDeck + 3) / 4;
            while (_deck.Count < want) _deck.Add(Make(null, DeckAt + Vector3.up * (_deck.Count * .0022f), false));
            while (_deck.Count > want) { Drop(_deck[_deck.Count - 1]); _deck.RemoveAt(_deck.Count - 1); }
        }

        private void Put(CardObj c, Vector3 to, bool anim, float turn = 0, float seconds = .32f, float arc = .07f, float delay = 0)
        {
            if (anim) Move(c.T, to, CardObj.Rot(turn, true), seconds, arc, delay); else { c.T.localPosition = to; c.T.localRotation = CardObj.Rot(turn, true); }
        }

        private void Spend(CardObj c, bool anim, float delay = 0)
        {
            var at = DiscardAt + new Vector3(0, .0008f * _discard.Count, 0); float turn = (_discard.Count % 5 - 2) * 4;
            _discard.Add(c); Put(c, at, anim, turn, .34f, .09f, delay);
            if (_discard.Count > 6) { Drop(_discard[0]); _discard.RemoveAt(0); for (int i = 0; i < _discard.Count; i++) { var p = _discard[i].T.localPosition; if (!anim) _discard[i].T.localPosition = new Vector3(p.x, Top + .0008f * i, p.z); } }
        }

        private void LayKills(bool anim)
        {
            // the first one leaves most of the weapon to be seen, the rest close up as they pile on
            float step = Mathf.Min(.047f, .32f / Mathf.Max(1, _kills.Count - 1));
            for (int i = 0; i < _kills.Count; i++) Put(_kills[i], WeaponAt + new Vector3(.082f + step * i, .0011f * (i + 1), 0), anim && i == _kills.Count - 1, 0, .34f, .1f);
        }

        /// <summary>Puts the cards of the room that are not on the table yet into the free places. Returns how many came.</summary>
        private int Deal(bool anim, int most = 4)
        {
            int n = 0;
            foreach (var card in _game.Room)
            {
                if (_in.Any(x => x.HasValue && x.Value == card)) continue;
                int i = Array.FindIndex(_in, x => !x.HasValue); if (i < 0) break;
                var c = Make(card, DeckAt + Vector3.up * .03f, false); _in[i] = card; _slot[i] = c; var to = new Vector3(SlotX[i], Top, RoomZ);
                if (anim) Move(c.T, to, CardObj.Rot(0, true), .36f, .1f, n * .12f); else Put(c, to, false);
                if (++n == most) break;
            }
            Pile(); return n;
        }

        private IEnumerator Dealt()
        {
            if (Visitor != null) { while (Deal(true, 1) > 0) { Say("card_deal"); yield return .6f; } Paint(); yield break; }
            int n = Deal(true); for (int k = 0; k < n; k++) { Say("card_deal"); yield return .12f; }
            if (n > 0) yield return .28f;
            Paint();
        }

        // ---- the run

        private void Begin(IRng deck = null)
        {
            _bets.Remember(); _owner = Session.Player; Watched.New(this); _game = new ScoundrelGame(deck ?? Watched.Rng(this)); _game.StartRun(); _settled = false; _got.Clear(); Watched.Did(this, "b" + string.Concat(_bets.Spots.Where(s => s.Amount > 0).Select(s => ";" + s.Id + "=" + s.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture)))); Run(Open());
        }

        // ---- a friend plays, see Net\Watched.cs
        public IEnumerator Again(string step)
        {
            if (step[0] == 'b') { NewRun(); foreach (string p in step.Split(';').Skip(1)) { var s = p.Split('='); _bets.Put(s[0], decimal.Parse(s[1], System.Globalization.CultureInfo.InvariantCulture)); } _game = new ScoundrelGame(Watched.Rng(this)); _game.StartRun(); return Open(); }
            return step[0] == 'f' ? Flee() : Strike(step[1] - '0', step[2] == 'w');
        }
        public void AgainEnd() => NewRun();

        private IEnumerator Open() { Pile(); Say("card_shuffle"); Paint(); yield return .45f; yield return Dealt(); }

        private IEnumerator Strike(int i, bool useWeapon)
        {
            var card = _in[i].Value; var c = _slot[i]; int before = _game.Health; bool second = _game.PotionUsedThisTurn;
            bool armed = useWeapon && _game.CanUseWeaponOn(card);
            Watched.Did(this, "s" + i + (armed ? "w" : "h")); _game.Resolve(card, armed); _in[i] = null; _slot[i] = null; _sel = _hover = -1; _glow.SetActive(false);
            if (card.IsWeapon)
            {
                int k = 0; if (_weapon != null) Spend(_weapon, true); foreach (var old in _kills) Spend(old, true, ++k * .03f); _kills.Clear();
                _weapon = c; Put(c, WeaponAt, true, 0, .38f, .12f); Say("sword_hit", .55f, 1.3f);
            }
            else if (card.IsPotion)
            {
                Say("potion"); Spend(c, true, .05f);
                if (second) Float("Wasted: one potion per room", Pal.Dim); else Float("+" + (_game.Health - before), Pal.Win);
            }
            else
            {
                if (armed) { _kills.Add(c); LayKills(true); Say("sword_hit"); } else { Spend(c, true); Say("sword_hit", .85f, .72f); }
                int hurt = before - _game.Health; Float(hurt > 0 ? "-" + hurt : "No damage", hurt > 0 ? Pal.Lose : Pal.Win);
            }
            yield return .42f;
            Paint();
            if (Running) { if (_game.Room.Any(x => !_in.Any(y => y.HasValue && y.Value == x))) yield return Dealt(); }
            else { yield return .7f; if (Visitor == null) Settle(); }
        }

        private IEnumerator Flee()
        {
            Watched.Did(this, "f"); _game.Avoid(); _sel = _hover = -1; _glow.SetActive(false); Say("card_shuffle"); Float("Room avoided", Pal.Cream);
            var gone = new List<CardObj>();
            for (int i = 0; i < 4; i++) if (_slot[i] != null) { Move(_slot[i].T, DeckAt + Vector3.up * .002f, CardObj.Rot(0, false), .34f, .12f, gone.Count * .07f); gone.Add(_slot[i]); _slot[i] = null; _in[i] = null; }
            yield return .65f;
            gone.ForEach(Drop);
            yield return Dealt();
        }

        /// <summary>Books the run exactly once: ante by the score, then the side bets (as the 2D game does).</summary>
        private void Settle()
        {
            int score = _game.Score; var straight = _game.BestStraight; bool won = _game.State == RunState.Won;
            _got.Clear(); _paid.Clear(); _staked = _bets.Total; _returned = 0;
            foreach (var s in _bets.Spots.Where(s => s.Amount > 0))
            {
                decimal back = 0;
                if (s == _ante) back = ScoundrelPayout.AnteReturn(s.Amount, score);
                else if (s == _delve) back = won ? ScoundrelPayout.ToOneReturn(s.Amount, ScoundrelPayout.DelveToOne) : 0;
                else if (s == _straight) back = ScoundrelPayout.ToOneReturn(s.Amount, ScoundrelPayout.WeaponStraightToOne(straight));
                else { int mark = Marks[Array.IndexOf(_reach, s)]; back = score >= mark ? ScoundrelPayout.ToOneReturn(s.Amount, ScoundrelPayout.ReachMarkToOne(mark)) : 0; }
                _got[s] = back; _paid[s] = s.Amount; _returned += back;
            }
            _settled = true; _floats.Clear();
            foreach (var p in _got) _bets.Put(p.Key, Math.Floor(p.Value));
            Finish(_staked, _returned, won, !won); /* a death says everything in its own box */ if (!won) Say(_returned > _staked ? "win_small" : "lose", _returned > _staked ? 1 : .5f);
            Paint();
        }

        private void NewRun() { Tidy(); _bets.Sweep(); _settled = false; _got.Clear(); _game = new ScoundrelGame(Rng); Paint(); }

        protected override void OnSit() { if (!Betting && _owner != Session.Player) NewRun(); }
        protected override decimal AtRisk => _staked; protected override decimal Laid => Betting ? _bets.Total : 0; public override float TalkTop => Betting ? 22 : Running || Busy ? 136 : 178;
        protected override void OnLeave() { _bets.Clear(); _bets.Close(); if (!Betting) NewRun(); else Tidy(); }

        // ---- the player

        private void Float(string text, Color c) => _floats.Add((text, c, _clock));

        private void Click(int i)
        {
            if (i < 0 || !_in[i].HasValue) return;
            var card = _in[i].Value;
            if (card.IsMonster && _game.CanUseWeaponOn(card) && _sel != i) { _sel = i; Say("card_flip", .7f); return; }
            Run(Strike(i, _game.CanUseWeaponOn(card)));
        }

        private int Damage(ScoundrelCard m) => Math.Max(0, m.Value - (_game.Weapon?.Value ?? 0));

        public override void Play(Ui ui, float dt)
        {
            _clock += dt;
            if (Betting)
            {
                Chips.Draw(ui); if (Busy) return;
                _bets.Update(ui); _bets.Bar(ui);
                if (ui.Actions(("Enter dungeon", _ante.Amount > 0, Lbc.Act.Deal)) == 0) { Begin(); return; }
                if (_ante.Amount == 0) ui.Center("Pick a chip and put it on the Ante. Side bets are optional", ui.W / 2, ui.H - 130, 26, Pal.Cream, Face.Bold);
                return;
            }
            Status(ui);
            if (Running) { if (!Busy) Cards(ui, dt); }
            else
            {
                if (!Busy && ui.Actions(("New run", true, Lbc.Act.Deal)) == 0) NewRun();
            }
            for (int i = _floats.Count - 1; i >= 0; i--)
            {
                var f = _floats[i]; float age = _clock - f.born; if (age > 1.6f) { _floats.RemoveAt(i); continue; }
                float a = Mathf.Clamp01((1.6f - age) * 2), y = 230 - age * 40;
                ui.Center(f.text, ui.W / 2 + 2, y + 3, f.text.Length > 4 ? 34 : 70, new Color(0, 0, 0, .75f * a), Face.Bold);
                ui.Center(f.text, ui.W / 2, y, f.text.Length > 4 ? 34 : 70, Pal.A(f.color, a), Face.Bold);
            }
        }

        private void Cards(Ui ui, float dt)
        {
            var m = ui.Over ? new Vector2(-9999, -9999) : _felt.Mouse(ui);
            int over = -1;
            for (int i = 0; i < 4; i++) { var c = Px(new Vector3(SlotX[i], 0, RoomZ)); if (_in[i].HasValue && Mathf.Abs(m.x - c.x) <= CardW * 450 && Mathf.Abs(m.y - c.y) <= CardD * 450) over = i; }
            _hover = over;
            for (int i = 0; i < 4; i++) if (_slot[i] != null) { var p = _slot[i].T.localPosition; p.y = Mathf.Lerp(p.y, Top + (i == _sel ? .045f : i == _hover ? .018f : 0), 1 - Mathf.Exp(-dt * 14)); _slot[i].T.localPosition = p; }
            int lit = _sel >= 0 ? _sel : _hover; _glow.SetActive(lit >= 0);
            if (lit >= 0) { _glow.transform.localPosition = new Vector3(SlotX[lit], .8015f, RoomZ); _glow.transform.localScale = new Vector3(CardW * 1.7f, 1, CardD * 1.55f); }

            _potions = _in.Count(c => c.HasValue && c.Value.IsPotion) + (_game.PotionUsedThisTurn ? 1 : 0) > 1;
            for (int i = 0; i < 4; i++) if (ui.Key(Lbc.Act.Card1 + i)) { Click(i); return; }
            if (ui.Clicked && _hover >= 0) { Click(_hover); return; }

            if (_sel >= 0)
            {
                var card = _in[_sel].Value; int i = _sel;
                int hit = ui.Actions(("Weapon  -" + Damage(card), true, Lbc.Act.Deal), ("Bare hands  -" + card.Value, true, Lbc.Act.BareHands), ("Avoid room", _game.CanAvoid, Lbc.Act.AvoidRoom));
                if (hit == 0) Run(Strike(i, true)); else if (hit == 1) Run(Strike(i, false)); else if (hit == 2) Run(Flee());
                ui.Center("How do you fight the " + card.Value + "?", ui.W / 2, ui.H - 126, 26, Pal.Cream, Face.Bold);
            }
            else
            {
                if (ui.Actions(("Avoid room", _game.CanAvoid, Lbc.Act.AvoidRoom)) == 0) Run(Flee());
                ui.Center(_potions ? "Only the first potion in a room heals. The second one does nothing" : "Click a card. You face three; the last one stays for the next room", ui.W / 2, ui.H - 126, 24, Pal.Cream, Face.Bold);
            }
            if (_hover >= 0 && !ui.Over) Tip(ui, Explain(_in[_hover].Value));
        }

        private bool _potions; // two of them in this room: the rule is told before a click
        private string Explain(ScoundrelCard c)
        {
            if (c.IsWeapon) return "Weapon " + c.Value + ": take it" + (_game.Weapon is { } old ? " and drop your " + old.Value : "");
            if (c.IsPotion) return _game.PotionUsedThisTurn ? "Second potion in this room: no effect" : "Potion " + c.Value + ": heals " + Math.Min(c.Value, ScoundrelGame.MaxHealth - _game.Health);
            if (_game.CanUseWeaponOn(c)) return "Monster " + c.Value + ": choose weapon or bare hands";
            return "Monster " + c.Value + ": fight it, -" + c.Value + " health" + (_game.Weapon is { LastSlain: int l } && c.Value > l ? "  (weapon only kills " + l + " or less)" : "");
        }

        private static void Tip(Ui ui, string t)
        {
            float w = Ui.Width(t, 24, Face.Bold) + 30, x = Mathf.Min(ui.Mouse.x + 20, ui.W - w - 8), y = ui.Mouse.y - 56; ui.Round(x, y, w, 42, 12, Pal.Glass); ui.Center(t, x + w / 2, y + 21, 24, Pal.Gold);
        }

        private void Status(Ui ui)
        {
            float w = 700, x = ui.W / 2 - w / 2, y = 20;
            if (!Running && !Busy && _settled)
            {
                bool won = _game.State == RunState.Won; decimal up = _returned - _staked; ui.Panel(x, y, w, 150);
                ui.Center(won ? "Dungeon cleared" : up > 0 ? "You died, but you win " + Session.Money(up) : up == 0 ? "You died. Your bet comes back" : "You died. You lose " + Session.Money(-up), ui.W / 2, y + 36, 46, won || up > 0 ? Pal.Gold : up == 0 ? Pal.Cream : Pal.Lose, Face.Serif, w - 40);
                ui.Center("Score " + Signed(_game.Score) + "    Ante " + Session.Money(_paid.TryGetValue(_ante, out var a) ? a : 0) + " pays " + ScoundrelPayout.AnteMultiplier(_game.Score).ToString("0.00") + "x    Best weapon run: " + _game.BestStraight.Length, ui.W / 2, y + 86, 23, Pal.Cream, Face.Bold, w - 30);
                ui.Center("Staked " + Session.Money(_staked) + ", returned " + Session.Money(_returned), ui.W / 2, y + 122, 23, _returned >= _staked ? Pal.Win : Pal.Dim, Face.Bold);
                return;
            }
            ui.Panel(x, y, w, 108);
            void Cell(float cx, string head, string big, string small, Color c) { ui.Center(head, cx, y + 20, 19, Pal.Dim, Face.Bold); ui.Center(big, cx, y + 54, 40, c, Face.Digits, 165); ui.Center(small, cx, y + 90, 19, Pal.Cream, Face.Text, 165); }
            Cell(x + 90, "HEALTH", _game.Health + " / " + ScoundrelGame.MaxHealth, "", _game.Health > 7 ? Pal.Cream : Pal.Lose);
            ui.Bar(x + 24, y + 84, 132, 12, (float)_game.Health / ScoundrelGame.MaxHealth, _game.Health > 7 ? Pal.Red : Pal.Lose);
            var wv = _game.Weapon;
            Cell(x + 263, "WEAPON", wv.HasValue ? wv.Value.Value.ToString() : "none", !wv.HasValue ? "bare hands" : wv.Value.LastSlain is int l ? "last kill " + l : "not used yet", Pal.Cream);
            var ante = !_settled ? _ante.Amount : _paid.TryGetValue(_ante, out var was) ? was : 0;
            Cell(x + 437, "SCORE", Signed(_game.Score), "ante pays " + Session.Money(ScoundrelPayout.AnteReturn(ante, _game.Score)), ScoreColor(_game.Score));
            Cell(x + 610, "DUNGEON", _game.CardsLeftInDeck.ToString(), _straight.Amount > 0 ? "weapon run " + _game.BestStraight.Length + " of 5" : "cards left", Pal.Cream);
        }

        // ---- pictures and tests

        /// <summary>A sensible move for test pictures (the simple player of the 2D game).</summary>
        private (int slot, bool weapon, bool avoid) Think()
        {
            if (_script != null && _script.Count > 0)
            {
                var (card, armed) = _script.Dequeue();
                return card.HasValue ? (Array.FindIndex(_in, x => x.Equals(card)), armed, false) : (-1, false, true);
            }
            var room = Enumerable.Range(0, 4).Where(i => _in[i].HasValue).Select(i => (i, c: _in[i].Value)).ToList();
            if (_game.CanAvoid)
            {
                var mv = room.Where(p => p.c.IsMonster).Select(p => p.c.Value).OrderByDescending(v => v).ToList();
                if (mv.Count >= 3 && !room.Any(p => p.c.IsWeapon) && _game.Health < mv[0] + mv[1]) return (-1, false, true);
            }
            foreach (var p in room.Where(p => p.c.IsWeapon).OrderByDescending(p => p.c.Value)) if (_game.Weapon is null || p.c.Value > _game.Weapon.Value.Value) return (p.i, false, false);
            if (!_game.PotionUsedThisTurn && _game.Health <= 12) foreach (var p in room.Where(p => p.c.IsPotion).OrderByDescending(p => p.c.Value)) return (p.i, false, false);
            foreach (var p in room.Where(p => p.c.IsMonster).OrderByDescending(p => p.c.Value))
                return (p.i, _game.CanUseWeaponOn(p.c) && _game.Weapon is { } w && (p.c.Value >= w.Value || p.c.Value >= _game.Health - 2 || p.c.Value >= 8), false);
            // only potions and weaker weapons are left: the order of the slots must not decide, or a found shuffle plays out differently
            return (room.OrderByDescending(p => p.c.IsPotion).ThenByDescending(p => p.c.Value).First().i, false, false);
        }

        /// <summary>One move without any animation, for pictures.</summary>
        private void Jump()
        {
            var (i, armed, avoid) = Think();
            if (avoid) { _game.Avoid(); for (int k = 0; k < 4; k++) { Drop(_slot[k]); _slot[k] = null; _in[k] = null; } Deal(false); return; }
            var card = _in[i].Value; var c = _slot[i]; armed = armed && _game.CanUseWeaponOn(card);
            _game.Resolve(card, armed); _in[i] = null; _slot[i] = null;
            if (card.IsWeapon) { if (_weapon != null) Spend(_weapon, false); foreach (var old in _kills) Spend(old, false); _kills.Clear(); _weapon = c; Put(c, WeaponAt, false); }
            else if (armed) { _kills.Add(c); LayKills(false); }
            else Spend(c, false);
            if (Running) Deal(false); else Pile();
        }

        public override void Demo(int step)
        {
            NewRun(); _bets.Put(_ante, 10); _bets.Put(_delve, 2); _bets.Put(_straight, 5); _bets.Put(_reach[0], 3); _bets.Put(_reach[2], 2);
            if (step == 0) return;
            _bets.Remember(); _owner = Session.Player;
            // 1 = mid run, 2 = dead, 3 = choosing how to fight, 4 = dungeon cleared
            bool mid = step == 1 || step == 3 || step == 5; // 5 = two potions in one room
            bool Enough() => step == 5 ? _game.Room.Count == 4 && _game.Room.Count(c => c.IsPotion) > 1 : _kills.Count >= 3 && _discard.Count >= 2 && _game.Room.Count == 4 && (step == 1 || _game.Room.Any(_game.CanUseWeaponOn));
            for (int seed = 1; seed < 3000; seed++)
            {
                int use = step == 4 ? ClearLine.Seed : seed; _script = step == 4 ? new Queue<(ScoundrelCard?, bool)>(ClearLine.Moves) : null;
                Tidy(); _game = new ScoundrelGame(new SeededRng(use)); _game.StartRun(); Deal(false);
                int guard = 0; while (Running && guard++ < 200 && !(mid && Enough())) Jump();
                if (!mid || Running && Enough()) break;
            }
            if (step == 3) _sel = Array.FindIndex(_in, x => x.HasValue && _game.CanUseWeaponOn(x.Value));
            if (!Running) Settle(); else Paint();
        }

        // Rare endings (a cleared dungeon, a long weapon run) are far beyond the simple player, so pictures and tests
        // search for a shuffle and the moves that get there, on the real rules, and then play those moves on the table.
        private sealed class Line { public int Seed; public List<(ScoundrelCard? card, bool armed)> Moves; }

        private static Line Find(Func<ScoundrelGame, bool> goal, bool runs, int from)
        {
            var moves = new List<(ScoundrelCard? card, bool armed)>(); int seed = 0, nodes = 0; var game = (ScoundrelGame)null;
            void Replay()
            {
                game = new ScoundrelGame(new SeededRng(seed)); game.StartRun();
                foreach (var (card, armed) in moves) if (card.HasValue) game.Resolve(card.Value, armed); else game.Avoid();
            }
            bool Search()
            {
                Replay(); if (goal(game)) return true; if (game.State != RunState.InProgress) return false;
                if (++nodes > 600) return false;
                var options = new List<((ScoundrelCard? card, bool armed) move, int score)>(); var weapon = game.Weapon;
                bool worn = weapon == null || weapon.Value.LastSlain <= 5;
                foreach (var c in game.Room)
                {
                    if (c.IsWeapon) options.Add(((c, false), worn || c.Value > weapon.Value.Value ? 100 + c.Value : 1));
                    else if (c.IsPotion) options.Add(((c, false), !game.PotionUsedThisTurn && game.Health < 20 ? 40 + Math.Min(c.Value, 20 - game.Health) * 3 : 8));
                    else
                    {
                        options.Add(((c, false), 30 - c.Value * 3));
                        // building a run: put everything on the weapon, one step down at a time
                        if (game.CanUseWeaponOn(c)) options.Add(((c, true), runs ? (weapon.Value.LastSlain is { } prev && prev - c.Value > 1 ? 50 : 90) + c.Value : 60 + c.Value - Math.Max(0, c.Value - weapon.Value.Value) * 4 - (c.Value < 6 ? 35 : 0)));
                    }
                }
                if (game.CanAvoid) options.Add(((null, false), game.Room.Where(c => c.IsMonster).Sum(c => c.Value) >= game.Health + 6 ? 200 : -100));
                foreach (var o in options.OrderByDescending(o => o.score))
                {
                    moves.Add(o.move); if (Search()) return true;
                    moves.RemoveAt(moves.Count - 1); if (nodes > 600) break;
                }
                return false;
            }
            // "from" is the first shuffle known to work, so this normally ends at once
            for (seed = from; seed < from + 200; seed++) { moves.Clear(); nodes = 0; if (Search()) { Debug.Log($"SOAK {(runs ? "long run" : "clear")}: shuffle {seed}, {moves.Count} moves"); return new Line { Seed = seed, Moves = moves }; } }
            Debug.LogWarning("SOAK no shuffle found for " + (runs ? "a long weapon run" : "a clear")); return new Line { Seed = 1, Moves = new List<(ScoundrelCard?, bool)>() };
        }

        private static Line _clear, _long; private Queue<(ScoundrelCard? card, bool armed)> _script; private bool _guided;
        private static Line ClearLine => _clear ??= Find(g => g.State == RunState.Won, false, 944);
        private static Line LongLine => _long ??= Find(g => g.BestStraight.Qualifies, true, 88);

        private readonly int[] _seen = new int[11];
        public override void AutoPlay()
        {
            if (Betting)
            {
                _bets.Put(_ante, Rng.Next(1, 20));
                foreach (var s in _bets.Spots) if (s != _ante && Rng.Next(0, 3) == 0) _bets.Put(s, Rng.Next(1, 6));
                // every 40th run is a shuffle that can be cleared, another one a shuffle with a long weapon run
                _guided = Rounds % 40 == 5 || Rounds % 40 == 25; _script = null;
                if (!_guided) { Begin(); return; }
                var line = Rounds % 40 == 5 ? ClearLine : LongLine; _script = new Queue<(ScoundrelCard?, bool)>(line.Moves);
                if (_delve.Amount == 0) _bets.Put(_delve, 2); if (_straight.Amount == 0) _bets.Put(_straight, 2);
                Begin(new SeededRng(line.Seed)); return;
            }
            if (!Running)
            {
                _seen[_game.State == RunState.Won ? 0 : 1]++; if (_got.Any(p => p.Key != _ante && p.Value > 0)) _seen[2]++;
                if (_game.BestStraight.Qualifies) _seen[9]++;
                if (Fast && Rounds % 100 == 0) Debug.Log($"SOAK cover scoundrel: cleared {_seen[0]}, died {_seen[1]}, runs with a side bet won {_seen[2]}, weapons {_seen[3]}, potions {_seen[4]}, wasted potions {_seen[5]}, weapon fights {_seen[6]}, bare fights {_seen[7]}, avoids {_seen[8]}, weapon run of 5 or more {_seen[9]}");
                NewRun(); return;
            }
            // half the runs play sensibly, so that long runs, big kill stacks and clears happen too
            bool sensible = _guided || Rounds % 2 == 0;
            var (slot, armed, avoid) = Think();
            if (!sensible)
            {
                avoid = _game.CanAvoid && Rng.Next(0, 7) == 0;
                var have = Enumerable.Range(0, 4).Where(i => _in[i].HasValue).ToList(); slot = have[Rng.Next(0, have.Count)];
                armed = Rng.Next(0, 2) == 0;
            }
            if (avoid) { _seen[8]++; Run(Flee()); return; }
            var card = _in[slot].Value; armed = armed && _game.CanUseWeaponOn(card);
            if (card.IsWeapon) _seen[3]++; else if (card.IsPotion) _seen[_game.PotionUsedThisTurn ? 5 : 4]++; else _seen[armed ? 6 : 7]++;
            Run(Strike(slot, armed));
        }
    }
}
