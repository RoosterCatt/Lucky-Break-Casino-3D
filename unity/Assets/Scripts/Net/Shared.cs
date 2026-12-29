using System;
using System.Collections.Generic;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>What a game needs to be played by several people. The host's library decides; the game shows it with its own round.</summary>
    public interface ISharedGame
    {
        SharedTable NetMake(string id);
        /// <summary>The bets that lie here on my side: spot (as in docs\net-api.md) and amount.</summary>
        void NetMine(Dictionary<(int a, int b), decimal> into);
        /// <summary>Makes my side the same as the host has it (a bet came too late, or the connection was lost).</summary>
        void NetFix(SeatState mine, TableState s);
        /// <summary>The result is in s and nobody has seen it yet: play the round. Finish at the end, as always.</summary>
        void NetStart(TableState s);
        /// <summary>Takes the result away, betting is open again.</summary>
        void NetClean();
        /// <summary>Where chips of the others lie, in the station's space, and how far apart; null = not shown on the felt.</summary>
        (Vector3 at, float room)? NetSpot(int a, int b);
    }

    /// <summary>A game in which one after the other decides. It gets the newest state every picture and plays what is missing itself.</summary>
    public interface ITurnGame : ISharedGame { void NetTick(TableState s, SeatState mine); }

    /// <summary>One station of the room tied to one shared table of the host.</summary>
    public sealed class Shared
    {
        public readonly Station Station; public readonly string Id; private readonly ISharedGame _g; public bool Anybody; public int Index;
        /// <summary>The table as the host told it last, and as it was when the running round started.</summary>
        public TableState State { get; private set; } public TableState Round { get; private set; }
        private bool _watch, _result, _showing, _shown; private int _played = -1; private float _look; private Settlement _pending; private bool _over, _special, _quiet; private TableState _drawn; private readonly Dictionary<(int a, int b), decimal> _sent = new Dictionary<(int a, int b), decimal>(), _mine = new Dictionary<(int a, int b), decimal>(); private readonly List<(int, int)> _off = new List<(int, int)>(); private float _wait;
        private sealed class Pile { public ChipStack Chips; public GameObject Mark; public bool Used; } private readonly Dictionary<(int seat, int a, int b), Pile> _piles = new Dictionary<(int, int, int), Pile>(); private static readonly Dictionary<Color, Material> _paint = new Dictionary<Color, Material>();
        public Shared(Station s, ISharedGame g) { Station = s; _g = g; Id = s.Plot.id; _turns = g as ITurnGame; g.NetSpot(0, 0); /* works out its numbers now, not in the first round */ }

        private readonly ITurnGame _turns; /// <summary>A round begins on this screen (games with turns).</summary>
        public void Begin(TableState s) { Round = s; _over = false; _sent.Clear(); _wait = 0; if (GameRoot.Testing) Debug.Log("ROUND " + Id + " " + s.Round); }
        public SeatState MySeat { get { if (State != null) { int me = Friends.Me.Id; foreach (var s in State.Seats) if (s.Player == me && !s.Leaving) return s; } return null; } } private TableState _news;
        public void Told(TableState s) => _news = s; public bool Open => State != null && (State.Phase == TablePhase.Waiting || State.Phase == TablePhase.Betting) && !_result && !Station.Busy;
        /// <summary>Money of a finished round that is not booked yet, because the ball still rolls here.</summary>
        public decimal Waiting => _pending == null ? 0 : _pending.Net;
        /// <summary>After a lost connection.</summary>
        public void Again() { _watch = false; _news = null; _sent.Clear(); _wait = 0; }

        // ---- money: the host's numbers, once, and only when the round is over on this screen

        public void Booked(Settlement s) { Flush(); _pending = s; if (!Station.Busy || _over) Flush(); }
        /// <summary>Called by Station.Finish instead of booking.</summary>
        public void Finished(bool special, bool quiet = false) { _over = true; _special = special; _quiet = quiet; if (_pending != null) Flush(); }
        public void Flush() { if (_pending == null) return; var s = _pending; _pending = null; double from = Friends.Clock(); Session.Round(s.Staked, s.Returned, _special); if (Station.Seated && !_quiet) Hud.Result(s.Staked, s.Returned, _special); _special = _quiet = false; Friends.Own(from, "booking"); }

        // ---- every frame

        public void Tick(float dt)
        {
            var me = Friends.Me; if ((_look -= dt) < 0)
            {
                _look = .4f; float d = (Station.Root.position - Stage.Cam.transform.position).sqrMagnitude; bool want = Station.Seated || Anybody && d < 160; if (want != _watch && me.State == ClientState.In) { _watch = want; me.Watch(Id, want); if (!want) { State = _news = null; Drop(); if (_result && !Station.Busy || _turns != null) { _result = false; _g.NetClean(); } } }
            }
            if (_pending != null && !Station.Busy) Flush(); if (!_watch) return; var s = _news; if (s == null) return; bool news = s != State; State = s; var mine = MySeat;
            if (_turns != null) { double t1 = Friends.Clock(); _turns.NetTick(s, mine); Friends.Step(t1, "turns " + Id); if (mine == null || !Open || !Station.Seated) return; }
            if (news && s.Phase == TablePhase.Result && _played < s.Round && !Station.Busy) _played = s.Round; // came too late to see it
            if (_turns == null && s.Phase == TablePhase.Running && _played != s.Round && !Station.Busy)
            {
                _played = s.Round; if (_result) _g.NetClean(); if (Station.Seated) { Fix(mine, s); } Chips(s); Round = s; _over = false; _result = true; _sent.Clear(); if (GameRoot.Testing) Debug.Log("ROUND " + Id + " " + s.Round + ": " + string.Join(" ", s.Numbers) + " / " + string.Join(" ", s.Board) + " / " + string.Join(" ", s.Dealer)); double from = Friends.Clock(); _g.NetStart(s); Friends.Own(from, "start " + Id); return;
            }
            if (_result && !Station.Busy && s.Phase <= TablePhase.Betting) { _result = false; _g.NetClean(); _drawn = null; }
            if (_turns == null && _drawn != s && !_result) { double from = Friends.Clock(); Chips(s); Friends.Step(from, "chips of others"); } if (mine == null || !Open || !Station.Seated) return;

            // my bets: tell the host what changed; when the host keeps another opinion for a second, the host is right
            _mine.Clear(); double t0 = Friends.Clock(); _g.NetMine(_mine); Friends.Step(t0, "reading my bets"); bool same = true; foreach (var m in _mine) if (m.Key.a < Fixed && (!_sent.TryGetValue(m.Key, out var v) || v != m.Value)) { me.Bet(Id, m.Key.a, m.Key.b, m.Value, Ticket); _sent[m.Key] = m.Value; same = false; }
            _off.Clear(); foreach (var o in _sent) if (o.Value > 0 && !_mine.ContainsKey(o.Key)) _off.Add(o.Key); foreach (var k in _off) { me.Bet(Id, k.Item1, k.Item2, 0, Ticket); _sent.Remove(k); same = false; }
            if (!same || Agrees(mine)) _wait = 0; else if ((_wait += dt) > 1.2f + (float)me.Delay) { _wait = 0; double from = Friends.Clock(); Fix(mine, s); Friends.Step(from, "correcting bets"); }
        }
        /// <summary>Added to a spot whose bet cannot be changed any more; it only counts.</summary>
        public const int Fixed = 1000;
        public IEnumerable<int> Ticket;
        private bool Agrees(SeatState mine) { decimal a = 0, b = 0; foreach (var m in _mine) a += m.Value; foreach (var x in mine.Bets) b += x.Amount + x.Extra; return a == b; }
        private void Fix(SeatState mine, TableState s) { if (mine == null) return; _mine.Clear(); _g.NetMine(_mine); if (Agrees(mine)) return; _g.NetFix(mine, s); _mine.Clear(); _g.NetMine(_mine); _sent.Clear(); foreach (var m in _mine) if (m.Key.a < Fixed) _sent[m.Key] = m.Value; }

        // ---- chips of the others, on a disc in their colour

        private void Chips(TableState s)
        {
            _drawn = s; foreach (var p in _piles.Values) p.Used = false;
            for (int k = 0; k < s.Seats.Count; k++)
            {
                var seat = s.Seats[k]; if (seat.Player == 0 || seat.Player == Friends.Me.Id) continue;
                foreach (var b in seat.Bets)
                {
                    var spot = _g.NetSpot(b.A, b.B); if (!spot.HasValue || b.Amount <= 0) continue; var key = (k, b.A, b.B); if (!_piles.TryGetValue(key, out var p))
                    {
                        float a = (k * 45 + 20) * Mathf.Deg2Rad; var at = spot.Value.at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * spot.Value.room; _piles[key] = p = new Pile { Chips = new ChipStack(Station.Root, at, 1.1f), Mark = Disc(Friends.ColourOf(seat.Player)) }; p.Mark.transform.SetParent(Station.Root, false); p.Mark.transform.localPosition = at + Vector3.up * .001f;
                    }
                    p.Used = true; p.Chips.Set(b.Amount + b.Extra);
                }
            }
            _gone.Clear(); foreach (var p in _piles) if (!p.Value.Used) _gone.Add(p.Key); foreach (var k in _gone) { _piles[k].Chips.Destroy(); UnityEngine.Object.Destroy(_piles[k].Mark); _piles.Remove(k); }
        }
        private readonly List<(int, int, int)> _gone = new List<(int, int, int)>();
        private void Drop() { foreach (var p in _piles.Values) { p.Chips.Destroy(); UnityEngine.Object.Destroy(p.Mark); } _piles.Clear(); _drawn = null; }
        private static Mesh _disc;
        private static GameObject Disc(Color c)
        {
            if (!_paint.TryGetValue(c, out var m)) { m = new Material(Kit.Shader); var dark = c * .3f; dark.a = 1; /* the lamps over the felt are strong */ m.SetColor("_BaseColor", dark); _paint[c] = m; } if (_disc == null) { var t = GameObject.CreatePrimitive(PrimitiveType.Cylinder); _disc = t.GetComponent<MeshFilter>().sharedMesh; UnityEngine.Object.Destroy(t); }
            var g = new GameObject("owner"); g.AddComponent<MeshFilter>().sharedMesh = _disc; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; g.transform.localScale = new Vector3(.062f, .001f, .062f); return g;
        }
        /// <summary>Makes every chip and disc once while the picture changes anyway.</summary>
        public static void Prepare() { var t = new GameObject("chips once").transform; t.position = Vector3.down * 30; decimal[] all = { 1, 5, 10, 25, 50, 100, 500, 1000 }; foreach (decimal v in all) new ChipStack(t, Vector3.zero).Set(v); foreach (var c in Friends.Colours) Disc(c).transform.SetParent(t, false); UnityEngine.Object.Destroy(t.gameObject, .5f); }
        public void Close() { Drop(); if (_result && !Station.Busy || _turns != null) _g.NetClean(); Station.Net = null; }

        // ---- the interface at the table

        /// <summary>What a player shows above the head after a round: won or lost, once it can be seen here too.</summary>
        public decimal? ShownFor(int player) { if (State == null || State.Phase != TablePhase.Result || Station.Busy && !_over) return null; foreach (var s in State.Seats) if (s.Player == player && s.Staked > 0) return s.Returned - s.Staked; return null; }
        /// <summary>The clock and the button Ready, instead of the button that starts the round.</summary>
        public void Bar(Ui ui, bool bets, float y = -1)
        {
            var s = State; var mine = MySeat; if (s == null || mine == null) { Sign(ui, "Taking your seat", "", Pal.Dim); return; } if (!Open) return; double left = Friends.Me.SecondsLeft(s); int sec = Mathf.CeilToInt((float)left);
            if (s.Phase == TablePhase.Betting) { string others = ""; int n = 0; foreach (var x in s.Seats) if (x.Player != 0 && x.Player != Friends.Me.Id && !x.Away && !x.Ready) { n++; others = x.Name; } Sign(ui, "Place your bets", mine.Ready ? n == 1 ? "Waiting for " + others : n > 1 ? "Waiting for " + n + " players" : "Here we go" : n == 0 && Count(s) > 1 ? "Everybody waits for you" : "", sec <= 5 ? Pal.Lose : Pal.Gold, sec); } else if (bets) Sign(ui, "Your bet is on its way", "", Pal.Dim);
            if (s.Phase == TablePhase.Betting && ui.Actions((mine.Ready ? "Wait, not ready" : bets ? "Ready" : "Sit this one out", true, Act.Deal)) == 0) Friends.Me.ReadyUp(Id, !mine.Ready);
        }
        private static int Count(TableState s) { int n = 0; foreach (var x in s.Seats) if (x.Player != 0) n++; return n; }
        /// <summary>On the left under the money: the middle belongs to the table and to people who talk. Below it who plays along, in the colour of their chips.</summary>
        private static int _signAt = -9; private static float _signH; /// <summary>Room that the sign takes up on the left in this picture.</summary>
        internal static float SignRoom => Time.frameCount - _signAt <= 1 ? _signH : 0;
        private void Sign(Ui ui, string text, string sub, Color c, int sec = -1)
        {
            float x = 26, y = GuestMob.Below, w = 400, h = sub == "" ? 58 : 88; int n = 0; var s = State; if (s != null) foreach (var p in s.Seats) if (p.Player != 0 && p.Player != Friends.Me.Id) n++; float high = h + n * 30 + (n > 0 ? 8 : 0); _signAt = Time.frameCount; _signH = high + 8; ui.Panel(x, y, w, high); ui.Text(text, x + 20, y + 14, 28, Pal.Cream, 0, Face.Serif); if (sec >= 0) ui.Center(sec.ToString(), x + w - 42, y + 31, 40, c, Face.Digits); if (sub != "") ui.Text(sub, x + 20, y + 54, 20, Pal.Dim); if (n == 0) return; y += h;
            foreach (var p in s.Seats) { if (p.Player == 0 || p.Player == Friends.Me.Id) continue; var k = Friends.ColourOf(p.Player); ui.Circle(x + 30, y + 13, 7, k); ui.Text(p.Name, x + 48, y + 2, 21, k, 0, Face.Bold); ui.Text((p.Away ? "away" : p.Stake > 0 ? Session.Money(p.Stake) : "no bet") + (p.Ready ? "  ready" : ""), x + w - 18, y + 2, 21, Pal.Dim, 1); y += 30; }
        }
    }
}
