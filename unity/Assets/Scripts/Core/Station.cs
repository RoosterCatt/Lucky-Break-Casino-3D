using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Poker;
using UnityEngine;

namespace Lbc
{
    /// <summary>Marks the class that plays the plots of one kind, e.g. [Game("roulette", "Roulette")].</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class GameAttribute : Attribute { public readonly string Kind, Title; public GameAttribute(string kind, string title) { Kind = kind; Title = title; } }

    /// <summary>
    /// One game standing in the room. The floor owns it from the start (Build, Tick); while somebody plays, Play is called
    /// every frame as well. Local space: origin on the floor in the middle, the player at -Z looking to +Z, dealer at +Z, x to the right.
    /// </summary>
    public abstract class Station
    {
        public Plot Plot; public string Title; public Transform Root;
        public bool Seated { get; private set; } /// <summary>Set while friends play here together: the host decides, see Net\Shared.cs. null in single player.</summary>
        public Shared Net;
        /// <summary>A friend plays here and the round is only played again for me to look at, see Net\Watched.cs. No money of mine is in it.</summary>
        internal bool Far; internal Action Replay(IEnumerator e) { var s = Start(e); return s.Clear; }
        /// <summary>True for tests: waiting takes almost no time.</summary>
        public static bool Fast;
        protected IRng Rng => Session.Rng;

        /// <summary>Second line on the sign when the player walks up, e.g. the rules of this table.</summary>
        public virtual string Info => null;
        /// <summary>The highest bet on one place of this game now, 0 = no limit. The house may lower it for somebody it watches.</summary>
        public virtual decimal MaxBet { get { decimal m = Floors.BetLimit(this), now = GameRoot.Mode is GuestMode g && g.At == this ? GuestMob.Limit : decimal.MaxValue; return now < decimal.MaxValue && (m == 0 || now < m) ? now : m; } }
        public string MaxBetText => MaxBet == 0 ? "No limit" : Session.Money(MaxBet);
        /// <summary>Put the models in place, draw the felt. Called once.</summary>
        public abstract void Build(); /// <summary>While the lift loads a floor, heavy tables are built in two pictures: Build leaves its second half here.</summary>
        internal Action Rest; internal static bool InHalves; protected void Second(Action half) { if (InHalves) Rest = half; else half(); }
        /// <summary>Every frame while anybody is near: things that move by themselves. active = close enough to be seen well.</summary>
        public virtual void Tick(float dt, bool active) { }
        /// <summary>The player sits down.</summary>
        protected virtual void OnSit() { }
        /// <summary>The player gets up. Only called when CanLeave is true.</summary>
        protected virtual void OnLeave() { }
        /// <summary>False while money is on the table. The reason is shown.</summary>
        public virtual bool CanLeave => !Busy; public virtual string LeaveReason => "Finish the round first";
        /// <summary>Every frame while the player sits here: draw the interface and react to it.</summary>
        public abstract void Play(Ui ui, float dt);
        /// <summary>Puts the game into a good-looking state for a picture: step 0 = before the round, 1 = in the middle, 2 = result.</summary>
        public virtual void Demo(int step) { }
        /// <summary>For tests: do the next sensible thing a player would do (bet, draw, stand ...). Called only when not Busy.</summary>
        public virtual void AutoPlay() { }
        /// <summary>Number of finished rounds, for tests. Count up in Finish.</summary>
        public int Rounds { get; private set; }

        /// <summary>The player's money in the running round. It is lost when the game is closed in the middle of it; 0 when the player may get up.</summary>
        public decimal Risk { get { if (Far) return 0; if (CanLeave && !StillIn) { _booked = false; return 0; } return _booked && !BetsStay ? 0 : AtRisk; } } private bool _booked;
        /// <summary>The player may get up although money of the round is still out (folded at the shared poker table).</summary>
        protected virtual bool StillIn => false;
        protected virtual decimal AtRisk => 0; /// <summary>Bets of a finished round stay on the table and go on working (craps).</summary>
        protected virtual bool BetsStay => false; /// <summary>Chips put down before the round starts; they can still be taken back.</summary>
        protected virtual decimal Laid => 0; /// <summary>Everything of the player that lies on this table now. The money box shows it beside what is free.</summary>
        public decimal OnTable { get { if (Far) return 0; decimal r = Risk; return r > 0 ? r : _booked ? 0 : Laid; } } /// <summary>Upper edge for speech and answers at the top of the screen while the player sits here: below the game's own box.</summary>
        public virtual float TalkTop => 22;
        /// <summary>Nobody can sit down here for so many seconds, and why.</summary>
        public float Shut; public string ShutWhy = "";

        /// <summary>Where the player's eyes are and what they look at, in local space. V goes through the views.</summary>
        public virtual (Vector3 eye, Vector3 look)[] Views => new[] { (new Vector3(0, 1.36f, -1.12f), new Vector3(0, .8f, .02f)), (new Vector3(0, 1.75f, -.42f), new Vector3(0, .8f, .05f)) };
        /// <summary>A view made for the table's first own chair, seen from the chair the player really took. hold: how far the eyes turn from the own place to the middle of the table (0 to 1).</summary>
        protected (Vector3 eye, Vector3 look) From((Vector3 eye, Vector3 look) v, float hold = .35f)
        {
            if (Home < 0 || Home == PlayerSeat || PlayerSeat >= Chairs.Count || Home >= Chairs.Count || Chairs[PlayerSeat] == null || Chairs[Home] == null) return v; Transform a = Chairs[Home], b = Chairs[PlayerSeat]; Vector3 A = a.localPosition, B = b.localPosition; A.y = B.y = 0; var q = b.localRotation * Quaternion.Inverse(a.localRotation); return (B + q * (v.eye - A), Vector3.Lerp(B + q * (v.look - A), v.look, hold));
        }
        /// <summary>The chair the table was drawn for; PlayerSeat is the one the player takes.</summary>
        internal int Home = -1; /// <summary>Tables where every chair is free for all: guests take any of them, and so does the player.</summary>
        public bool Open => Chairs.Count > 1 && Tables.Knows(Plot.kind);
        /// <summary>Where the player is on the floor when getting up: behind the own chair, or on the own standing place.</summary>
        public Vector3 GetUpAt { get { if (Net != null && Places != Chairs && PlayerSeat > 0 && PlayerSeat < Places.Count) return Places[PlayerSeat].position - Places[PlayerSeat].forward * .72f; if (!Open || PlayerSeat >= Chairs.Count || Chairs[PlayerSeat] == null) return Root.TransformPoint(StandAt); var c = Chairs[PlayerSeat]; return c.position - c.forward * (SeatHeight > .1f ? .72f : 0); } }
        public float GetUpYaw => Net != null && Places != Chairs && PlayerSeat > 0 && PlayerSeat < Places.Count ? Places[PlayerSeat].eulerAngles.y : Open && PlayerSeat < Chairs.Count && Chairs[PlayerSeat] != null ? Chairs[PlayerSeat].eulerAngles.y : Root.eulerAngles.y;
        public virtual float Fov => 52;
        /// <summary>The lamp above the game while the player sits here: height over the floor and strength.</summary>
        public virtual float LampHeight => 2.7f; public virtual float LampPower => 5.5f;
        /// <summary>Where the player stands when getting up.</summary>
        public virtual Vector3 StandAt => new Vector3(0, 0, -World.Footprint(Plot.kind).y / 2 - .75f);
        /// <summary>The dealer of this table, if there is one.</summary>
        public Person Dealer { get; protected set; }

        // ---- a guest plays here while the player does not: the real rules, no money, nothing is booked

        /// <summary>The guest on the player's chair whose game is shown now.</summary>
        public Person Visitor { get; private set; } private Stack<IEnumerator> _showRun;
        /// <summary>One game after the other, played by the guest Visitor. Runs beside the game, Busy stays false.</summary>
        protected virtual IEnumerator Show() => null; protected virtual void EndShow() { }
        /// <summary>Starts, changes or ends (null) the game of a guest.</summary>
        internal void ShowFor(Person p) { if (p == Visitor) return; if (Visitor != null) { _showRun?.Clear(); _showRun = null; Visitor.Fan(null); Dealer?.Fan(null); Visitor.Drop(); EndShow(); Visitor = null; } if (p == null || Seated || Busy) return; Visitor = p; var e = Show(); if (e != null) _showRun = Start(e); }
        public void Sit() { ShowFor(null); Seated = true; OnSit(); }
        public void Leave() { if (Busy) Drop(); OnLeave(); Seated = false; }

        // ---- things that take time: yield seconds, another routine, or null for one frame

        private readonly List<Stack<IEnumerator>> _runs = new List<Stack<IEnumerator>>(); private readonly Dictionary<Stack<IEnumerator>, float> _wait = new Dictionary<Stack<IEnumerator>, float>(); private int _main;
        /// <summary>True while a routine started with Run is going on.</summary>
        public bool Busy => _main > 0;
        /// <summary>Starts a routine; Busy until it ends.</summary>
        protected void Run(IEnumerator e) { _main++; _mains.Add(Start(Wrapped(e))); } private readonly List<Stack<IEnumerator>> _mains = new List<Stack<IEnumerator>>();
        /// <summary>Somebody was taken from the table in the middle of a round (only tests do that): the round stops, or it would go on with cards that are gone.</summary>
        private void Drop() { foreach (var s in _mains) if (_runs.Contains(s)) s.Clear(); _mains.Clear(); _main = 0; }
        /// <summary>Starts a routine beside the game: ambience, a light show. Does not set Busy.</summary>
        protected void Side(IEnumerator e) => Start(e);
        private IEnumerator Wrapped(IEnumerator e) { yield return e; _main--; }
        private Stack<IEnumerator> Start(IEnumerator e) { var s = new Stack<IEnumerator>(); s.Push(e); _runs.Add(s); _wait[s] = 0; return s; }

        private sealed class Flight { public Transform T; public Vector3 P0, P1; public Quaternion R0, R1; public float Time, Length, Delay, Arc; }
        private readonly List<Flight> _flights = new List<Flight>();
        /// <summary>Moves a thing in its parent's space; arc = height of the bow. A newer move of the same thing replaces the old one.</summary>
        protected void Move(Transform t, Vector3 to, Quaternion? turn = null, float seconds = .35f, float arc = .04f, float delay = 0)
        {
            _flights.RemoveAll(f => f.T == t); if (Fast) { t.localPosition = to; if (turn.HasValue) t.localRotation = turn.Value; return; }
            if (Dealer != null && Dealer.AtDesk && HandDeals && t.parent == Root && Mathf.Max(t.localPosition.z, to.z) > .1f) Dealer.Follow(t, seconds + delay); else if (Visitor != null && HandDeals) Visitor.Follow(t, seconds + delay); /* the dealer's hand goes along; the thing never waits for it */
            _flights.Add(new Flight { T = t, P0 = t.localPosition, P1 = to, R0 = t.localRotation, R1 = turn ?? t.localRotation, Length = seconds, Delay = delay, Arc = arc });
        }

        /// <summary>False where the table itself throws the cards.</summary>
        protected virtual bool HandDeals => true;
        /// <summary>Called by the floor every frame.</summary>
        /// <summary>A guest's table does not draw its surface at once: at most one such table draws in one picture (4 to 6 ms each).</summary>
        protected bool PaintDue; private static int _paintedAt; protected virtual void Repaint() { }
        public void Step(float dt, bool active)
        {
            if (PaintDue && _paintedAt != Time.frameCount) { PaintDue = false; _paintedAt = Time.frameCount; Repaint(); }
            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                var f = _flights[i]; if (f.T == null) { _flights.RemoveAt(i); continue; } if ((f.Delay -= dt) > 0) continue; f.Time += dt; float k = Mathf.Clamp01(f.Time / f.Length), s = k * k * (3 - 2 * k);
                f.T.localPosition = Vector3.Lerp(f.P0, f.P1, s) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * f.Arc); f.T.localRotation = Quaternion.Slerp(f.R0, f.R1, s); if (k >= 1) _flights.RemoveAt(i);
            }
            for (int i = 0; i < _runs.Count; i++)
            {
                var s = _runs[i]; int guard = 0; _wait[s] -= Fast ? 1000 : dt;
                while (s.Count > 0 && _wait[s] <= 0 && guard++ < 200)
                {
                    var top = s.Peek(); bool more; try { more = top.MoveNext(); } catch (Exception e) { Debug.LogException(e); GameRoot.Failed(this, e); s.Clear(); if (_main > 0) _main--; break; }
                    if (!more) { s.Pop(); continue; } object v = top.Current;
                    if (v is IEnumerator inner) s.Push(inner); else if (v is float sec) { _wait[s] = Fast ? 0 : sec; if (Fast) break; } else if (v is int n) { _wait[s] = Fast ? 0 : n; if (Fast) break; } else break;
                }
                if (s.Count == 0) { _runs.RemoveAt(i--); _wait.Remove(s); _mains.Remove(s); }
            }
            Tick(dt, active);
        }

        private int _visits;
        /// <summary>Chips change at a place of the table while the round runs: the dealer's hand goes there, the picture of the chips changes when it arrives. The money is decided already and never waits.</summary>
        internal void Touch(Vector3 local, Action show) { if (Fast || !Busy || Dealer == null || !Dealer.AtDesk || _visits > 4) { show(); return; } Side(Visit(Root.TransformPoint(local), show, _visits++)); }
        private IEnumerator Visit(Vector3 at, Action show, int before) { if (before > 0) yield return before * .28f; Dealer.Visit(at); yield return .3f; show(); _visits--; }

        // ---- money

        /// <summary>Money the player can still bet when "onTable" already lies there.</summary>
        protected static decimal CanBet(decimal onTable) => Math.Max(0, Session.ToBet - onTable);
        /// <summary>Books a finished round, plays the right sound and shows the win. Call exactly once per round.</summary>
        protected void Finish(decimal staked, decimal returned, bool special = false, bool quiet = false) { if (Far) { Watched.Result(this, returned - staked); return; } Rounds++; _booked = true; if (Net != null) { Net.Finished(special, quiet); return; } Session.Round(staked, returned, special); if (!quiet) Hud.Result(staked, returned, special); }

        // ---- helpers

        /// <summary>Sound from this table.</summary>
        protected void Say(string sound, float volume = 1, float pitch = 1) { if (!Fast) Sound.Play(sound, Root.position + Vector3.up, Visitor != null ? volume * .3f : volume, pitch); }
        protected Vector3 Marker(GameObject model, string name, Vector3 fallback) { var t = Kit.Find(model, name); return t != null ? Root.InverseTransformPoint(t.position) : fallback; }
        /// <summary>Puts stools or chairs at the seat_ markers of a table; skip = seat numbers left free of a chair.</summary>
        protected List<Transform> Seats(GameObject table, string model, Color leather, params int[] skip)
        {
            var list = new List<Transform>(); for (int i = 0; i < 9; i++)
            {
                var m = Kit.Find(table, "seat_" + i); if (m == null) break; var p = Root.InverseTransformPoint(m.position); p.y = 0; var look = -p; look.y = 0; if (Mathf.Abs(p.z) > .5f * Mathf.Abs(p.x)) look = new Vector3(-p.x * .35f, 0, -p.z); float yaw = Quaternion.LookRotation(look.sqrMagnitude < .01f ? Vector3.forward : look).eulerAngles.y;
                var seat = new GameObject("seat " + i).transform; seat.SetParent(Root, false); seat.localPosition = p; seat.localRotation = Quaternion.Euler(0, yaw, 0); list.Add(seat); if (Array.IndexOf(skip, i) < 0) { var c = Kit.Model(model, seat, default, model == "armchair" ? 180 : 0); Kit.Tint(c, "tint_primary", leather); }
            }
            Chairs = list; return list;
        }
        /// <summary>Seats other guests may take (all seats without the player's own). The crowd fills them.</summary>
        public List<Transform> Chairs = new List<Transform>(); /// <summary>The chairs that friends take. At the poker table these are not chairs for the crowd.</summary>
        public virtual List<Transform> Places => Chairs; public int PlayerSeat = 0; public float SeatHeight = .62f;
        protected Person AddDealer(Vector3 at, float turn = 180, string model = "person_dealer") { Dealer = Person.Make(model, Root, at, turn, Math.Abs(Plot.id.GetHashCode())); Dealer.Pose = Pose.Deal; return Dealer; }
    }

    /// <summary>
    /// The printed cloth (or screen) of a table: a live picture with a place in the room. Units on the picture are pixels
    /// from the top left (far left corner as the player sees it).
    /// </summary>
    public sealed class Felt
    {
        public readonly Pad Pad; private readonly Station _s; private readonly float _w, _d, _y; private readonly Vector2 _c;
        /// <summary>w and d in metres, centre (x, z) in the station's space, y = height of the cloth; pixels per metre decides the sharpness.</summary>
        public Felt(Station s, float w, float d, float y = .8f, float cx = 0, float cz = 0, int pixelsPerMetre = 900) { _s = s; _w = w; _d = d; _y = y; _c = new Vector2(cx, cz); Pad = new Pad(Mathf.RoundToInt(w * pixelsPerMetre), Mathf.RoundToInt(d * pixelsPerMetre)); }
        public int W => Pad.W; public int H => Pad.H; public float PerMetre => Pad.W / _w;
        /// <summary>Point of the picture in the station's space, lifted a little.</summary>
        public Vector3 At(float px, float py, float lift = .001f) => new Vector3(_c.x + (px / Pad.W - .5f) * _w, _y + lift, _c.y + (.5f - py / Pad.H) * _d);
        /// <summary>Where the mouse points on the picture.</summary>
        public Vector2 Mouse(Ui ui)
        {
            var r = GameRoot.MouseRay(ui); var o = _s.Root.InverseTransformPoint(r.origin); var d = _s.Root.InverseTransformDirection(r.direction); if (d.y > -.001f) return new Vector2(-9999, -9999); float k = (_y - o.y) / d.y; var p = o + d * k; return new Vector2(((p.x - _c.x) / _w + .5f) * Pad.W, (.5f - (p.z - _c.y) / _d) * Pad.H);
        }
    }

    /// <summary>A place on the felt that takes chips.</summary>
    public sealed class Spot
    {
        public string Id, Tip; public Rect Px; public bool Round, Hidden; public object Tag; public decimal Max = 0, Step = 1; public decimal Amount; internal ChipStack Chips; public Vector2? ChipsAt;
        /// <summary>Areas lit up together with this one (all the numbers of a dozen).</summary>
        public Rect[] Also; public int Priority;
        public bool Hit(Vector2 m) => Round ? ((m - Px.center) / (Px.size / 2)).sqrMagnitude <= 1 : Px.Contains(m);
    }

    /// <summary>All betting spots of a table: hover, chips by left click, back by right click, undo, clear and repeat.</summary>
    public sealed class Bets
    {
        private readonly Station _s; private readonly Felt _f; private readonly List<GameObject> _glow = new List<GameObject>(); private static Material _mat; private readonly Stack<Dictionary<string, decimal>> _undo = new Stack<Dictionary<string, decimal>>(); private Dictionary<string, decimal> _last = new Dictionary<string, decimal>();
        public readonly List<Spot> Spots = new List<Spot>(); public Spot Hover { get; private set; } public float ChipScale = 1.25f;
        public Bets(Station s, Felt f) { _s = s; _f = f; }
        public Spot Add(string id, float x, float y, float w, float h, string tip = null, bool round = false, object tag = null, int priority = 0) { var s = new Spot { Id = id, Px = new Rect(x, y, w, h), Tip = tip, Round = round, Tag = tag, Priority = priority, Max = Floors.BetLimit(_s) }; Spots.Add(s); return s; }
        public Spot this[string id] => Spots.FirstOrDefault(s => s.Id == id);
        public decimal Total => Spots.Sum(s => s.Amount);
        public bool CanRepeat => _last.Count > 0 && _last.Values.Sum() <= Session.ToBet; public bool CanUndo => _undo.Count > 0;

        /// <summary>Call every frame while betting is open. extra = money on the table outside these spots.</summary>
        public void Update(Ui ui, decimal extra = 0)
        {
            if (Ui.Robot) foreach (var s in Spots) if (!s.Hidden) { var v = Stage.Cam.WorldToViewportPoint(_s.Root.TransformPoint(_f.At(s.Px.center.x, s.Px.center.y))); if (v.z > 0 && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1) ui.Seen.Add(("spot " + s.Id, new Vector2(v.x * ui.W, (1 - v.y) * ui.H))); }
            var m = ui.Over ? new Vector2(-9999, -9999) : _f.Mouse(ui); Hover = Spots.Where(s => !s.Hidden && s.Hit(m)).OrderByDescending(s => s.Priority).FirstOrDefault(); Glow(Hover);
            if (Hover == null) return;
            if (ui.Clicked) { decimal chip = Chips.Selected, room = Math.Min(Session.ToBet, GuestMob.Limit) - Total - extra; if (Hover.Max > 0) room = Math.Min(room, Hover.Max - Hover.Amount); decimal put = Math.Min(chip, room); if (put != Math.Floor(put) && Hover.Step >= 1) put = Math.Floor(put); if (put > 0) { Keep(); Put(Hover, Hover.Amount + put); Sound.Play("chip_place"); if (put < chip && Hover.Max > 0 && Hover.Amount >= Hover.Max) Hud.Toast("Limit of this bet: " + Session.Money(Hover.Max)); } else { Sound.Play("button_back"); Hud.Toast(Session.ToBet - Total - extra < 1 ? "No more money to bet" : Hover.Max > 0 && Hover.Amount >= Hover.Max ? "Limit of this bet: " + Session.Money(Hover.Max) : "The limit here is " + Session.Money(GuestMob.Limit) + " now"); } }
            else if (Ui.RightClick && Hover.Amount > 0) { Keep(); Put(Hover, Math.Max(0, Hover.Amount - Chips.Selected)); Sound.Play("chip_slide"); }
            string t = Hover.Tip; if (Hover.Amount > 0) t = (t == null ? "" : t + "   ") + Session.Money(Hover.Amount); if (!string.IsNullOrEmpty(t)) { float w = Ui.Width(t, 24, Face.Bold) + 28, x = Mathf.Min(ui.Mouse.x + 18, ui.W - w - 8), y = ui.Mouse.y - 54; ui.Round(x, y, w, 40, 12, Pal.Glass); ui.Center(t, x + w / 2, y + 20, 24, Pal.Gold); }
        }
        private void Glow(Spot h)
        {
            if (_mat == null) _mat = Kit.Clear(new Color(1, .86f, .45f, .22f)); var areas = h == null ? new Rect[0] : h.Also ?? new[] { h.Px }; while (_glow.Count < areas.Length) { var g = Kit.Flat(_s.Root, _mat, "glow"); _glow.Add(g); }
            for (int i = 0; i < _glow.Count; i++) { bool on = i < areas.Length; if (_glow[i].activeSelf != on) _glow[i].SetActive(on); if (on) { var r = areas[i]; _glow[i].transform.localPosition = _f.At(r.center.x, r.center.y, .0014f); _glow[i].transform.localScale = new Vector3(r.width / _f.PerMetre, 1, r.height / _f.PerMetre); } }
        }
        /// <summary>Hide the hover light when betting closes.</summary>
        public void Close() { Hover = null; Glow(null); }
        private void Keep() { _undo.Push(Now()); if (_undo.Count > 60) { var l = _undo.Take(40).Reverse().ToList(); _undo.Clear(); l.ForEach(_undo.Push); } }
        private Dictionary<string, decimal> Now() => Spots.Where(s => s.Amount > 0).ToDictionary(s => s.Id, s => s.Amount);
        /// <summary>Sets the money on a spot and shows its chips.</summary>
        public void Put(Spot s, decimal amount) { s.Amount = amount; if (s.Chips == null) { if (amount == 0) return; var c = s.ChipsAt ?? s.Px.center; s.Chips = new ChipStack(_s.Root, _f.At(c.x, c.y), ChipScale); } var p = s.ChipsAt ?? s.Px.center; _s.Touch(_f.At(p.x, p.y), () => s.Chips.Set(s.Amount)); }
        public void Put(string id, decimal amount) { var s = this[id]; if (s != null) Put(s, amount); }
        public ChipStack ChipsOf(Spot s) => s.Chips;
        /// <summary>Another place on the felt for a spot: the box in front of the chair the player took.</summary>
        public void Shift(Spot s, Vector2 centre) { s.Px.center = centre; if (s.Chips != null) s.Chips.Tr.localPosition = _f.At(centre.x, centre.y); }
        private void Set(Dictionary<string, decimal> d) { foreach (var s in Spots) Put(s, d.TryGetValue(s.Id, out var a) ? a : 0); }
        public void Undo() { if (_undo.Count > 0) { Set(_undo.Pop()); Sound.Play("chip_slide"); } }
        public void Clear() { if (Total > 0) { Keep(); Set(new Dictionary<string, decimal>()); Sound.Play("chip_slide"); } }
        /// <summary>Call when the round starts, so that Repeat can put the same bets again.</summary>
        public void Remember() { _last = Now(); _undo.Clear(); Close(); }
        public void Repeat(decimal times = 1) { if (_last.Count == 0) return; var d = _last.ToDictionary(p => p.Key, p => p.Value * times); if (d.Values.Sum() > GuestMob.Limit) { Hud.Toast("The limit here is " + Session.Money(GuestMob.Limit) + " now"); return; } if (d.Values.Sum() > Session.ToBet) { Hud.Toast("Not enough money to repeat"); return; } if (d.Any(p => this[p.Key] is Spot q && q.Max > 0 && p.Value > q.Max)) { foreach (var k in d.Keys.ToList()) if (this[k] is Spot q && q.Max > 0) d[k] = Math.Min(q.Max, d[k]); Hud.Toast("Limit of this bet: " + Session.Money(Floors.HighestBet(_s.Plot))); } Keep(); Set(d); Sound.Play("chip_stack"); }
        public void Double() { var d = Now(); if (Total * 2 > GuestMob.Limit) { Hud.Toast("The limit here is " + Session.Money(GuestMob.Limit) + " now"); return; } if (Total * 2 > Session.ToBet) { Hud.Toast("Not enough money to double"); return; } Keep(); foreach (var k in d.Keys.ToList()) { var s = this[k]; d[k] = s.Max > 0 ? Math.Min(s.Max, d[k] * 2) : d[k] * 2; } Set(d); Sound.Play("chip_stack"); }
        /// <summary>Takes all chips off the felt without giving anything back (after the round was booked).</summary>
        public void Sweep() { foreach (var s in Spots) Put(s, 0); }
        /// <summary>Bet bar at the bottom left: Undo, Clear, Repeat. Draw while betting is open.</summary>
        public void Bar(Ui ui)
        {
            float x = 40, y = ui.H - 196; if (ui.Button(x, y, 112, 46, "Undo", CanUndo, Act.Undo)) Undo(); if (ui.Button(x + 122, y, 112, 46, "Clear", Total > 0, Act.Clear)) Clear(); if (ui.Button(x + 244, y, 122, 46, "Repeat", CanRepeat && Total == 0, Act.Repeat)) Repeat(); if (ui.Button(x + 376, y, 122, 46, "Double", Total > 0 && Total * 2 <= Session.ToBet, Act.Double)) Double();
        }
    }

    /// <summary>The player's chip rail at the bottom left. The chosen chip is used by all tables.</summary>
    public static class Chips
    {
        public static decimal Selected = 5; private static readonly decimal[] Dear = { 5, 25, 100, 500, 1000, 5000, 10000, 25000 }, Dearest = { 25, 100, 500, 1000, 5000, 10000, 25000, 100000 };
        /// <summary>The eight chips of this floor. Where fifty thousand can lie on a field the small ones stay downstairs.</summary>
        public static decimal[] All => GameRoot.Mode is GuestMode g && g.At != null && Floors.HighestBet(g.At.Plot) >= 100000 ? Dearest : GameRoot.Mode is GuestMode h && h.At != null && Floors.HighestBet(h.At.Plot) >= 50000 ? Dear : CasinoRules.ChipDenominations;
        public static void Draw(Ui ui)
        {
            var all = All; if (Array.IndexOf(all, Selected) < 0) { decimal had = Selected; Selected = all[0]; foreach (var v in all) if (v <= had) Selected = v; } float r = 38, x = 40 + r, y = ui.H - 82; ui.Panel(26, ui.H - 138, all.Length * 82 + 24, 112);
            for (int i = 0; i < all.Length; i++, x += 82) { decimal v = all[i]; bool can = v <= Session.ToBet, over = ui.Hover(x - r, y - r, r * 2, r * 2); if ((over && ui.Clicked || ui.Key(Act.Chip1 + i)) && can) { Selected = v; Sound.Play("chip_place", null, .7f); } float yy = y - (v == Selected ? 12 : over && can ? 5 : 0); if (v == Selected) ui.Sprite(Shapes.Soft, x - 62, yy - 62, 124, 124, new Color(1, .8f, .35f, .55f)); ui.Texture(Art.Chip(v), x - r, yy - r, r * 2, r * 2, can ? Color.white : new Color(.35f, .35f, .35f, .6f)); }
        }
    }
}
