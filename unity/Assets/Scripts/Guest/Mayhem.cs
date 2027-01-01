using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>What happens when somebody jumps on a table: chips and cards fly, guests jump up, the dealer steps back, the house cleans up and sends a bill.
    /// Start is the one entrance; it takes the number of the player who did it. A round that has begun is always played to its end, so nobody wins or loses by it.</summary>
    public static class Mayhem
    {
        private sealed class Bit { public Transform T; public Vector3 V, Spin; public bool Card, Still; public Mess M; public float Rest, Lie; }
        private sealed class Mess { public Station S; public Block Table; public float T; public readonly List<Bit> Bits = new List<Bit>(); public readonly List<Renderer> Hidden = new List<Renderer>(); public Vector3 DealerHome; public bool Wait; }
        private sealed class Fallen { public Block Was, Now; public Transform Chair; public Quaternion Rot; public Vector3 Pos, Axis; public float T; }
        private static readonly List<Mess> _messes = new List<Mess>(); private static readonly Stack<Bit> _chips = new Stack<Bit>(), _cards = new Stack<Bit>(); private static readonly List<Fallen> _fallen = new List<Fallen>(); private static Transform _root; private static int _made; private const float Clean = 75; private static readonly System.Random R = new System.Random();
        private static readonly Dictionary<int, int> _times = new Dictionary<int, int>(); private static float _out = -1; private static bool _moved;
        /// <summary>The number of the player at this computer.</summary>
        public static int Local = 1;
        /// <summary>Player, table, how many times this evening. For the mob: a suspicious act with a high weight.</summary>
        public static event Action<int, Station, int> Done; /// <summary>Player and chair: somebody pulled a chair over.</summary>
        public static event Action<int, Station> ChairPulled;
        /// <summary>The second time the house throws the player out. The part with the car park may take over: return true.</summary>
        public static Func<int, bool> ThrownOut;
        public static int Times(int player) => _times.TryGetValue(player, out int n) ? n : 0;
        /// <summary>How fast somebody who runs after a player gets on here: 1 = free, less beside chairs that lie about.</summary>
        public static float SpeedAt(Vector3 p) { foreach (var f in _fallen) if ((f.Now.At.x - p.x) * (f.Now.At.x - p.x) + (f.Now.At.z - p.z) * (f.Now.At.z - p.z) < .6f) return .35f; return 1; }
        private static float Rnd(float a, float b) => a + (float)R.NextDouble() * (b - a);

        public static void Enter() { _times.Clear(); _out = -1; Move.Landed += Land; } public static void Exit() { Move.Landed -= Land; foreach (var m in _messes.ToList()) Tidy(m); foreach (var f in _fallen.ToList()) Upright(f); _shouts.Clear(); }
        private static void Land(Mover b, Block on, float height) { if (on?.Station != null && !on.Chair && on.Station.Shut <= 0) Start(b.Player, on.Station, b.Pos); }

        // ---- a table is jumped on

        public static void Start(int player, Station s, Vector3 at)
        {
            if (_messes.Any(m => m.S == s)) return; var table = Move.Blocks.FirstOrDefault(b => b.Station == s && !b.Chair && b.Stand); if (table == null) return; var mess = new Mess { S = s, Table = table, DealerHome = s.Dealer != null ? s.Dealer.T.localPosition : default }; _messes.Add(mess); /* with friends the host owns the table: it flies, but the round and the table go on */ bool alone = !Lbc.Friends.On; if (alone) s.Shut = Clean; s.ShutWhy = "They are still picking up the chips"; _times[player] = Times(player) + 1; int times = Times(player);
            if (!alone) mess.Wait = s.Seated; else if (s.Seated) { if (s.CanLeave) { (GameRoot.Mode as GuestMode)?.StandUp(); Hud.Toast("Your bets come back", Pal.Gold); } else { mess.Wait = true; Hud.Toast("Your round is still played to the end", Pal.Gold, 4); } }
            // what lies on the table flies: the things themselves are hidden and copies of the same kind take off
            if (!mess.Wait) foreach (Transform t in s.Root) if (t.name == "chips" || t.name.StartsWith("card") && !t.name.StartsWith("card_shoe")) foreach (var r in t.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; mess.Hidden.Add(r); }
            bool cards = s.Plot.kind == "blackjack" || s.Plot.kind == "threecard" || s.Plot.kind == "paigow" || s.Plot.kind == "war" || s.Plot.kind == "faro" || s.Plot.kind == "ultimate" || s.Plot.kind == "baccarat" || s.Plot.kind == "poker" || s.Plot.kind == "pazaak" || s.Plot.kind == "scoundrel"; int chips = s.Plot.kind == "keno" || s.Plot.kind == "bingo" ? 28 : 126; /* most of them in heaps, so that one sees them on the carpet */ var h0 = table.Half; for (int i = 0; i < chips; i++) { if (i % 7 == 0) { _heap = new Vector3(Rnd(-h0.x, h0.x) * .8f, 0, Rnd(-h0.y, h0.y) * .8f); _throw = new Vector3(Rnd(-.5f, .5f), Rnd(1.5f, 2.9f), Rnd(-.5f, .5f)); _force = Rnd(.35f, 1.15f); } Fly(mess, false, at, i % 7 < 5 ? i % 7 : -1); } if (cards) for (int i = 0; i < 18; i++) Fly(mess, true, at, -1);
            Sound.Play("chip_stack", at, 1); Sound.Play("chip_stack", at, .9f, .8f); Sound.Play("coin_burst", at, .5f); if (cards) Sound.Play("card_shuffle", at, .8f); Crowd.Startle(s, at); if (s.Dealer != null) { s.Dealer.Pose = Pose.Stand; s.Dealer.LookAt(at + Vector3.up * 1.5f, 8); Shout(s.Dealer, Dealers[R.Next(Dealers.Length)]); }
            if (player == Local)
            {
                decimal bill = Math.Min(Math.Floor(Session.Balance), 10 + 15 * times); if (bill > 0) { Purse.Move(-bill, "damages", s.Seated); Hud.Toast("The house sends you a bill: " + Session.Money(bill), Pal.Lose, 5); } if (times >= 2 && _out < 0) { _out = 0; _moved = false; }
            }
            Done?.Invoke(player, s, times);
        }
        private static readonly string[] Dealers = { "Hey! Down from there!", "Security! Table, please!", "Not on the felt!", "I just ordered those chips!" };

        private static Vector3 _heap, _throw; private static float _force;
        /// <summary>One chip or card takes off; those with a number belong to the last heap and come down close together, one on the other.</summary>
        private static void Fly(Mess m, bool card, Vector3 from, int inHeap)
        {
            var pool = card ? _cards : _chips; Bit b; if (pool.Count > 0) b = pool.Pop(); else if (_made < 440) b = Make(card); else return; var h = m.Table.Half; var p = m.Table.At + m.Table.Rot * new Vector3(Rnd(-h.x, h.x) * .8f, m.Table.Top + .03f, Rnd(-h.y, h.y) * .8f); var away = p - from; away.y = 0; float d = Mathf.Max(.25f, away.magnitude);
            b.T.gameObject.SetActive(true); b.T.SetPositionAndRotation(p, Quaternion.Euler(0, Rnd(0, 360), 0)); b.V = away / d * Rnd(.5f, 1.9f) / Mathf.Max(.6f, d) + new Vector3(Rnd(-.6f, .6f), Rnd(1.4f, card ? 3.6f : 3.1f), Rnd(-.6f, .6f)); b.Spin = new Vector3(Rnd(-700, 700), Rnd(-400, 400), Rnd(-700, 700)); b.Lie = .006f; if (inHeap >= 0) { p = m.Table.At + m.Table.Rot * (_heap + new Vector3(0, m.Table.Top + .03f + inHeap * .012f, 0)); away = p - from; away.y = 0; b.T.position = p; b.V = away.normalized * _force + _throw + new Vector3(Rnd(-.09f, .09f), 0, Rnd(-.09f, .09f)); b.Lie = .006f + inHeap * .007f; } b.Card = card; b.Still = false; b.Rest = 0; b.M = m; m.Bits.Add(b);
        }
        private static Bit Make(bool card)
        {
            if (_root == null) { _root = new GameObject("Mayhem").transform; UnityEngine.Object.DontDestroyOnLoad(_root.gameObject); } _made++; var b = new Bit { Card = card }; if (card) b.T = new CardObj(_root, new Casino.Core.Poker.Card((Casino.Core.Poker.Rank)R.Next(2, 15), (Casino.Core.Poker.Suit)R.Next(4)), 1.4f).Go.transform; else { decimal v = Casino.Core.CasinoRules.ChipDenominations[R.Next(7)]; var g = Kit.Model("chip", _root, default, 0, 2); var (body, spots) = Art.ChipColors(v); Kit.Tint(g, "tint_primary", body); Kit.Tint(g, "tint_secondary", spots); b.T = g.transform; } foreach (var r in b.T.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; b.T.gameObject.SetActive(false); return b;
        }

        // ---- chairs

        /// <summary>Pulls over the free chair beside a running player, so that it lies in the way of whoever follows. False when there is none.</summary>
        public static bool PullChair(Mover b)
        {
            if (b.Pos.y > .1f) return false; Block best = null; float bs = 1.15f; foreach (var c in Move.Blocks) if (c.Chair && c.T != null && c.Stand) { float d = new Vector2(c.At.x - b.Pos.x, c.At.z - b.Pos.z).magnitude; if (d < bs && !Person.All.Any(p => p.Go != null && p.Pose == Pose.Sit && (p.T.position - c.T.position).sqrMagnitude < .2f)) { bs = d; best = c; } } if (best == null) return false;
            var model = best.T.GetChild(0); var way = b.Vel.sqrMagnitude > .1f ? b.Vel : Quaternion.Euler(0, b.Yaw, 0) * Vector3.forward; way.y = 0; way.Normalize(); var f = new Fallen { Was = best, Chair = model, Rot = model.rotation, Pos = model.position, Axis = Vector3.Cross(Vector3.up, -way) }; best.Stand = false; best.Top = 0;
            var at = best.At - way * .25f; f.Now = new Block { At = at, Rot = Quaternion.LookRotation(way), Half = new Vector2(.2f, .3f), Top = .36f, Stand = true, Kind = "fallen chair" }; if (new Vector2(at.x - b.Pos.x, at.z - b.Pos.z).magnitude > .6f) Move.Extra.Add(f.Now); _fallen.Add(f); Sound.Play("button_back", best.At, 1, .5f); Sound.Play("footstep_marble_1", best.At, 1, .6f); ChairPulled?.Invoke(b.Player, best.Station); return true;
        }
        private static void Upright(Fallen f) { _fallen.Remove(f); Move.Extra.Remove(f.Now); if (f.Chair != null) f.Chair.SetPositionAndRotation(f.Pos, f.Rot); f.Was.Top = f.Was.Station != null ? f.Was.Station.SeatHeight : .62f; f.Was.Stand = true; }

        // ---- every frame

        /// <summary>Things that fly, the dealer, cleaning up. Called by the guest mode.</summary>
        public static void Tick(Ui ui, float dt, Mover me, Action<Vector3, float> put)
        {
            if (_made < 148) (_made % 4 == 3 ? _cards : _chips).Push(Make(_made % 4 == 3)); // a few in every frame, so that the first jump costs nothing
            for (int i = _messes.Count - 1; i >= 0; i--)
            {
                var m = _messes[i]; if (m.S.Shut > 0 && Mathf.Floor(m.T * 2) != Mathf.Floor((m.T + dt) * 2)) Crowd.KeepAway(m.S); m.T += dt; if (m.Wait && !Lbc.Friends.On && m.S.Seated && m.S.CanLeave) { (GameRoot.Mode as GuestMode)?.StandUp(); m.Wait = false; } if (!m.S.Seated) m.Wait = false; foreach (var b in m.Bits) if (!b.Still) Fall(b, dt);
                if (m.S.Dealer != null) { float back = Mathf.SmoothStep(0, 1, Mathf.Clamp01(m.T / .45f)) * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((m.T - Clean * .5f) / 1.2f))); m.S.Dealer.T.localPosition = m.DealerHome + new Vector3(0, 0, .5f * back); if (m.T > Clean * .5f && m.T - dt <= Clean * .5f) m.S.Dealer.Pose = Pose.Deal; }
                // the dealer picks everything up, one after the other
                if (m.T > Clean * .55f && m.Bits.Count > 0 && (m.T % .22f) < dt) { var b = m.Bits[m.Bits.Count - 1]; Drop(b); m.Bits.RemoveAt(m.Bits.Count - 1); if (m.S.Dealer != null && (m.S.Dealer.T.position - me.Pos).sqrMagnitude < 60 && m.Bits.Count % 4 == 0) { m.S.Dealer.Gesture(1); Sound.Play("chip_place", m.S.Root.position, .5f); } }
                if (m.T >= Clean && me.On != m.Table && !m.Wait) { Tidy(m); } else if (m.T >= Clean - 5 && !Lbc.Friends.On) m.S.Shut = Mathf.Max(m.S.Shut, 2);
            }
            for (int i = _fallen.Count - 1; i >= 0; i--) { var f = _fallen[i]; f.T += dt; if (f.Chair == null) { _fallen.RemoveAt(i); continue; } float k = Mathf.Clamp01(f.T / .45f); k = k * k; if (f.T < 1) { f.Chair.rotation = Quaternion.AngleAxis(k * 90, f.Axis) * f.Rot; f.Chair.position = Vector3.Lerp(f.Pos, new Vector3(f.Now.At.x, f.Pos.y + .2f, f.Now.At.z), k); } float d = (f.Now.At - new Vector3(me.Pos.x, 0, me.Pos.z)).sqrMagnitude; if (d > .6f && !Move.Extra.Contains(f.Now)) Move.Extra.Add(f.Now); if (f.T > 50 && d > 9) Upright(f); }
            Shouts(ui, dt); if (_out < 0) return; _out += dt; // out of the door
            const float when = 5; if (_out < when) return; if (ThrownOut != null && ThrownOut(Local)) { _out = -1; return; } float a = Mathf.Clamp01((_out - when) * 2.5f) * Mathf.Clamp01((when + 5 - _out) * 1.5f); ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, 0, a)); if (a > .95f && !_moved) { _moved = true; var q = World.Spawn.Pos; q.y = 0; put(q, 0); Sound.Play("door"); _shouts.Clear(); }
            ui.Center("Two large men carry you to the door.", ui.W / 2, ui.H / 2 - 24, 44, Pal.A(Pal.Gold, a), Face.Serif); ui.Center("“Once more, and we will be less polite.”", ui.W / 2, ui.H / 2 + 36, 28, Pal.A(Pal.Cream, a), Face.Text); if (_out > when + 5) _out = -1;
        }
        /// <summary>True while the player is being carried out: no walking.</summary>
        public static bool Carried => _out > 5 && _out < 9.4f;
        private static void Fall(Bit b, float dt)
        {
            var p = b.T.position; b.V.y -= 9.8f * dt; if (b.Card) { b.V *= 1 - Mathf.Min(.9f, 1.6f * dt); if (b.V.y < -1.3f) b.V.y = -1.3f; } p += b.V * dt; var t = b.M.Table; var l = Quaternion.Inverse(t.Rot) * (p - t.At); float floor = Mathf.Abs(l.x) < t.Half.x && Mathf.Abs(l.z) < t.Half.y && p.y > t.Top - .12f ? t.Top + b.Lie : b.Lie; b.T.rotation = Quaternion.Euler(b.Spin * dt) * b.T.rotation;
            if (p.y <= floor) { p.y = floor; if (b.V.y < -.9f && !b.Card) { b.V = new Vector3(b.V.x * .6f, -b.V.y * .32f, b.V.z * .6f); b.Spin *= .5f; } else { b.V = new Vector3(b.V.x, 0, b.V.z) * Mathf.Max(0, 1 - 7 * dt); b.Rest += dt; b.Spin *= Mathf.Max(0, 1 - 12 * dt); var flat = Quaternion.Euler(0, b.T.eulerAngles.y, 0); b.T.rotation = Quaternion.Slerp(b.T.rotation, flat, 14 * dt); if (b.Rest > .45f) { b.Still = true; b.T.rotation = flat; } } } b.T.position = p;
        }
        private static void Drop(Bit b) { b.T.gameObject.SetActive(false); (b.Card ? _cards : _chips).Push(b); }
        private static void Tidy(Mess m) { foreach (var b in m.Bits) if (b.T != null) Drop(b); foreach (var r in m.Hidden) if (r != null) r.forceRenderingOff = false; if (m.S.Dealer != null) { m.S.Dealer.T.localPosition = m.DealerHome; m.S.Dealer.Pose = Pose.Deal; } m.S.Shut = 0; _messes.Remove(m); }

        // ---- shouts over the heads

        private static readonly List<(Person p, string s, float t)> _shouts = new List<(Person, string, float)>(); private static readonly string[] Lines = { "Hey! My chips!", "Is that part of the show?", "Best seat in the house!", "I am filming this!", "Somebody call security!", "Ten dollars says he falls.", "My drink!", "Finally something happens here.", "That was my lucky stack!", "Bravo! Encore!" };
        internal static void Shout(Person p, string s = null) { if (_shouts.Count < 5) _shouts.Add((p, s ?? Lines[R.Next(Lines.Length)], -Rnd(.1f, 1.6f))); }
        private static readonly List<Rect> _drawn = new List<Rect>();
        private static void Shouts(Ui ui, float dt)
        {
            _drawn.Clear(); for (int i = _shouts.Count - 1; i >= 0; i--) { var (p, s, t) = _shouts[i]; t += dt; if (t > 3.2f || p.Go == null) { _shouts.RemoveAt(i); continue; } _shouts[i] = (p, s, t); if (t < 0 || !Options.Subtitles) continue; var v = Stage.Cam.WorldToViewportPoint(p.HeadAt + Vector3.up * .28f); if (v.z < .3f || v.z > 11) continue; float a = Mathf.Min(1, Mathf.Min(t * 6, (3.2f - t) * 3)), w = Ui.Width(s, 23, Face.Bold) + 30, x = Mathf.Clamp(v.x * ui.W, w / 2 + 10, ui.W - w / 2 - 10), y = Mathf.Clamp((1 - v.y) * ui.H, Mathf.Abs(v.x * ui.W - ui.W / 2) < 480 ? 270 : 150, ui.H - 260); foreach (var o in _drawn) if (Mathf.Abs(o.x - x) < (o.width + w) / 2 && Mathf.Abs(o.y - y) < 44) y = o.y - 46; _drawn.Add(new Rect(x, y, w, 40)); ui.Round(x - w / 2, y - 20, w, 40, 14, Pal.A(Pal.Cream, .94f * a)); ui.Center(s, x, y, 23, Pal.A(Pal.Ink, a)); }
        }
    }

    public static partial class Crowd
    {
        /// <summary>Guests on their way to a table that is being cleaned up turn round.</summary>
        internal static void KeepAway(Station s) { foreach (var g in _all) if (g.Seat?.At == s && !g.There && !g.Held && g.JobNo == (int)Job.Guest) { Leave(g); g.P.Stop(); g.Then = null; g.Asked = false; g.Wait = Rnd(1, 4); } }
        /// <summary>Somebody stands on the table: its guests jump up, the others look, clap, shout or film.</summary>
        internal static void Startle(Station s, Vector3 at)
        {
            var head = at + Vector3.up * 1.4f; int said = 0; foreach (var g in _all.ToList())
            {
                float d = (g.P.T.position - at).magnitude; if (d > 8 || g.Held || g.JobNo != (int)Job.Guest) continue; if (g.Seat?.At == s && g.There) { var seat = g.Seat; Leave(g); g.P.Stop(); var to = Before(seat, g, out int side) ?? Free(seat.Pos, 3); g.P.GetUp(to, side); g.Then = null; g.Asked = false; g.Wait = Rnd(7, 14); if (said < 3) { said++; Mayhem.Shout(g.P); } }
                else if (d < 5 && said < 4 && Chance(.35)) { said++; Mayhem.Shout(g.P); } g.P.LookAt(head, Rnd(4, 9)); if (g.P.Pose == Pose.Stand && Chance(.3)) g.P.Arms = Arms.Phone; else g.P.Feel(Chance(.5) ? Mood.Cheer : Mood.Clap, Rnd(1.5f, 4));
            }
        }
    }
}
