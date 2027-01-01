using System;
using System.Collections.Generic;
using System.IO;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>What the house hears: a suspicious phrase, spoken (Net\Words.cs) or written, who is near enough to hear it, the moment to talk or walk out of it, and the report to the guards. Only with friends, never in a quiet house.</summary>
    public static partial class GuestMob
    {
        private const int THeard = 25; private const float WalkOff = 10; private static readonly SaidOnce _once = new SaidOnce(); /// <summary>For tests: phrases of mine that counted, the same one again, what the host did with them.</summary>
        internal static int SpokenNew, SpokenAgain, WhispersBegun, WhispersTold, WhispersOver, WhispersWalked;
        /// <summary>Something I wrote.</summary>
        internal static void Spoken(string text) { if (!On) return; int n = Phrases.Check(text, out string p); if (n > 0) Spoken(n, p); }
        /// <summary>I said something like this, in the hall. The host learns only how serious it was.</summary>
        internal static void Spoken(int serious, string phrase)
        {
            if (!On || !_mob.Teamwork || Where != MobPlace.Floor) return; if (!_once.New(phrase, Time.unscaledTimeAsDouble)) { SpokenAgain++; return; } SpokenNew++; if (Remote && _line?.State != Casino.Net.ClientState.In) return; Do(m => m.Said(Me, serious));
        }

        // ---- host: who hears

        private static bool Stance(int player, out Vector3 eyes) { eyes = default; if (_host == null || Outside(player) || !_host.Where(player, out var s)) return false; eyes = Signs.Eyes(s, out _); return true; }
        private static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return (a - b).magnitude; }
        /// <summary>Everybody near this player without a wall between, the nearest first. Whoever is being talked to by the house already is not listened to.</summary>
        internal static IReadOnlyList<Ear> Listeners(int from)
        {
            if (!Stance(from, out var at) || Talks(from) || (from == Me ? Encounters.Holds : Lbc.Guards.FarBusy(from))) return new List<Ear>(); foreach (var p in _mob.Players) if (_host.Where(p.Number, out var s)) Stands(p.Number, s); // who stands beside the speaker is measured there
            var near = Near(at); if (GameRoot.Testing) Debug.Log($"EARS of {from} at {at}: " + string.Join(", ", near.ConvertAll(e => $"{(e.Observer != 0 ? Of(e.Observer)?.O.Name + " at " + Of(e.Observer)?.P.T.position : "guest")} {e.Distance:0.0} m"))); return near;
        }
        /// <summary>Everybody who would hear a word said here.</summary>
        internal static List<Ear> Near(Vector3 at)
        {
            var l = new List<Ear>();
            foreach (var w in _eyes) { if (w.Barrel != null || w.By != null || w.P?.Go == null) continue; float d = Flat(w.P.T.position, at); if (d <= Phrases.StaffReach && !Signs.Blocked(at, w.P.HeadAt)) l.Add(new Ear(w.O.Id, 0, d)); }
            Crowd.AtFloor(at, () => { foreach (var g in Crowd.Everybody) { if (g.P.Go == null || Crowd.JobOf(g) != "guest") continue; float d = Flat(g.P.T.position, at); int id = g.P.Go.GetInstanceID(); if (d > Phrases.GuestReach || !Phrases.Reports(id) || Watches(g) || Signs.Blocked(at, g.P.HeadAt)) continue; l.Add(new Ear(0, id, d)); } });
            l.Sort((a, b) => a.Distance.CompareTo(b.Distance)); return l;
        }
        private static bool Watches(Crowd.Member g) { foreach (var w in _eyes) if (w.M == g) return true; return false; }

        // ---- host: whoever has heard it

        private sealed class Hearer { public Whisper W; public Person P; public Crowd.Member M; public bool Kept; public float Next; }
        private static readonly List<Hearer> _hearers = new List<Hearer>(); private static readonly string[][] Lines_ = { new[] { "Hm?", "What was that?", "Sorry?" }, new[] { "What did you just say?", "I know that kind of talk.", "Say that again?" }, new[] { "I heard that.", "Did I hear that right?", "Oh. You are one of those." } }, Tell_ = { new[] { "Security? A word, please.", "I think the house should hear this.", "Excuse me. Somebody in charge?" } };
        private static bool Hears(Crowd.Member g) { for (int i = 0; i < _hearers.Count; i++) if (_hearers[i].M == g && _hearers[i].Kept) return true; return false; }
        private static void Talk(Person p, string t, int temper, float s, string who) { Encounters.Shout(p, t, temper, s, true); FarSay(p, t, temper, s, who); }
        private static Hearer Find(Whisper w)
        {
            var h = new Hearer { W = w }; if (w.Observer != 0) { var o = Of(w.Observer); h.P = o?.P; h.M = o?.M; } else if (Stance(w.Player, out var at)) Crowd.AtFloor(at, () => { foreach (var g in Crowd.Everybody) if (g.P.Go != null && g.P.Go.GetInstanceID() == w.Guest) { h.M = g; h.P = g.P; } });
            if (h.P?.Go == null) return h; if (h.M != null && !h.M.Held && !InCast(h.M) && !Lbc.Guards.InCast(h.M) && !Encounters.InPlay(h.P)) { Crowd.Keep(h.M); h.Kept = true; } return h;
        }
        /// <summary>Five times a second at the host: who has heard something stands still and looks at the speaker; then it is forgotten or told.</summary>
        private static void Hearers()
        {
            var m = Mob; foreach (var p in m.Players) { var w = m.WhisperOf(p.Number); if (w == null || _hearers.Exists(x => x.W == w)) continue; var h = Find(w); _hearers.Add(h); WhispersBegun++; if (h.P?.Go != null) { var l = Lines_[Mathf.Clamp(w.Serious, 1, 3) - 1]; Talk(h.P, l[UnityEngine.Random.Range(0, l.Length)], 1, 2.6f, w.Name); h.P.Gesture(w.Serious == 3 ? 4 : 1); } }
            foreach (var h in _hearers)
            {
                int who = h.W.Player; if (m.WhisperOf(who) != h.W) continue; if (!WalkedFar(h, out var at)) { if (h.P?.Go == null) continue; var d = at - h.P.T.position; if (h.P.Pose != Pose.Sit && !h.P.Moving) h.P.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); h.P.LookAt(at, 1); if (who != Me && (h.Next -= Beat) <= 0) { h.Next = 1; var top = h.P.HeadAt; var b = new MemoryStream(); var x = new BinaryWriter(b); x.Write(top.x); x.Write(top.y); x.Write(top.z); _host.Tell(who, THeard, b.ToArray()); } continue; }
                WhispersWalked++; var r = Do(g => g.WalkedOff(who)); if (who == Me) Say(r); else Answer(who, 0, r);
            }
            var told = m.TakeReports(); for (int i = _hearers.Count - 1; i >= 0; i--)
            {
                var h = _hearers[i]; if (m.WhisperOf(h.W.Player) == h.W) continue; _hearers.RemoveAt(i); bool tells = told.Exists(r => r.Player == h.W.Player); if (tells) WhispersTold++; else WhispersOver++; if (h.P?.Go != null) { if (tells) { Talk(h.P, Tell_[0][UnityEngine.Random.Range(0, 3)], 2, 3, h.W.Name); h.P.Gesture(8); } else h.P.Gesture(); } if (h.Kept && h.P?.Go != null) Crowd.Release(h.M, false);
            }
            foreach (var r in told) if (r.Player == Me) Lbc.Guards.Talked(); else Lbc.Guards.FarTalked(r.Player);
        }
        private static bool WalkedFar(Hearer h, out Vector3 at) => !Stance(h.W.Player, out at) || h.P?.Go != null && Flat(at, h.P.T.position) > WalkOff;
        private static bool WalkedFar(int player) { foreach (var h in _hearers) if (h.W.Player == player) return WalkedFar(h, out _); return false; }
        private static void NobodyHears() { foreach (var h in _hearers) if (h.Kept && h.P?.Go != null) Crowd.Release(h.M, false); _hearers.Clear(); _heardAt = null; _whisper = null; }

        // ---- on the speaker's screen

        private static Vector3? _heardAt; private static float _heardT; internal static Vector3? HeardAt => _heardAt; private static string _whisper; private static float _wLeft, _said3 = -9, _whisperT; internal static bool Whispered => _whisper != null && _whisperT > 0; /// <summary>For tests: seconds left as the page shows them.</summary>
        internal static float WhisperLeft => Whispered ? _wLeft : 0;
        private static void FarHeard(byte[] d) { if (d.Length != 12) return; var v = new Vector3(BitConverter.ToSingle(d, 0), BitConverter.ToSingle(d, 4), BitConverter.ToSingle(d, 8)); if (Mathf.Abs(v.x) < 2000 && Mathf.Abs(v.y) < 50 && Mathf.Abs(v.z) < 2000) { _heardAt = v; _heardT = Time.unscaledTime; } }
        private static readonly Excuse[] Excuses = { Excuse.Joke, Excuse.Story, Excuse.Drink, Excuse.Quiet };
        /// <summary>Who has heard me, the time left, and four ways to talk my way out. True: it has the keys for answers.</summary>
        private static bool WhisperUi(Ui ui, float dt)
        {
            var w = _mob.WhisperOf(Me); if (w == null || Where != MobPlace.Floor) { _whisper = null; if (!Remote || Time.unscaledTime - _heardT > 3) _heardAt = null; /* the place of whoever heard it can be here before the rest */ return false; } string key = w.Observer + "/" + w.Guest; float left = (float)w.Left * 60; if (_whisper != key) { _whisper = key; _wLeft = left; Sound.Play("blip", null, .6f, .7f); } _wLeft = Mathf.Max(0, _wLeft - dt); if (Mathf.Abs(_wLeft - left) > 2.5f) _wLeft = left;
            if (Time.unscaledTime - _said3 < 1.5f) return false; /* the answer is on its way */ _whisperT = 1; if (!Remote) { _heardAt = null; foreach (var h in _hearers) if (h.W == w && h.P?.Go != null) _heardAt = h.P.HeadAt; } var tone = w.Serious == 3 ? Pal.Lose : w.Serious == 2 ? Pal.Hex("#F08A3C") : Pal.Gold; if (_heardAt is Vector3 at) Mark(ui, at, w.Name, tone); if (_guard != null || Encounters.Holds) return false;
            bool sits = _mode.At != null; var keys = sits ? Chair : Foot; if (sits) Keys.AnswerAt = Time.frameCount; float pw = sits ? 430 : 900, ph = sits ? 334 : 214, x = sits ? 26 : ui.W / 2 - pw / 2, y = sits ? ui.H * .36f : ui.H - 412; ui.Panel(x, y, pw, ph); ui.Round(x + 20, y + 7, (pw - 40) * Mathf.Clamp01(_wLeft / 24), 5, 2, tone);
            ui.Text(w.Text, x + 24, y + 18, sits ? 21 : 25, tone, 0, Face.Bold); string far = _heardAt is Vector3 q ? "Say something, or walk away: " + Mathf.FloorToInt(Flat(q, _mode.Place)) + " of 10 m" : "Say something, or walk away"; ui.Text(far, sits ? x + 24 : x + pw - 24, y + (sits ? 50 : 20), 20, Pal.Dim, sits ? 0 : 1);
            decimal price = _mob.DrinkPrice(Me); float bw = sits ? pw - 40 : (pw - 52) / 2; for (int i = 0; i < 4; i++)
            {
                var e = Excuses[i]; bool can = e != Excuse.Drink || Wallet >= price; float bx = sits ? x + 20 : x + 20 + i % 2 * (bw + 12), by = y + (sits ? 84 + i * 60 : 62 + i / 2 * 72); string odds = GuestGame.Odds100(_mob.ExcuseChance(Me, e)) + (e == Excuse.Drink ? ", " + Session.Money(price) : "");
                if (ui.Button(bx, by, bw, sits ? 36 : 44, GuestGame.ExcuseText(e), can, keys[i])) { _said3 = Time.unscaledTime; Say(Do(m => m.TalkOut(Me, e))); return true; } ui.Center(can ? odds : "You have no money for that", bx + bw / 2, by + (sits ? 46 : 55), 17, Pal.Dim);
            }
            return true;
        }
        /// <summary>Over the head of whoever has heard it, or an arrow at the edge.</summary>
        private static void Mark(Ui ui, Vector3 head, string name, Color c)
        {
            var v = Stage.Cam.WorldToViewportPoint(head + Vector3.up * .22f); float beat = 1 + .1f * Mathf.Sin(Time.unscaledTime * 7); bool seen = v.z > .2f && v.x > .02f && v.x < .98f && v.y > .05f && v.y < 1; if (!seen) { bool right = Stage.Cam.transform.InverseTransformPoint(head).x > 0; float ex = right ? ui.W - 40 : 40, ey = ui.H * .5f; ui.Circle(ex, ey, 28 * beat, c); ui.Center("!", ex, ey, 36, Pal.Ink, Face.Bold); ui.Text(name, right ? ex - 40 : ex + 40, ey - 12, 21, c, right ? 1 : 0, Face.Bold); return; }
            float x = v.x * ui.W, y = Mathf.Max(40, (1 - v.y) * ui.H), k = Mathf.Clamp(3.2f / v.z, .7f, 1.2f); ui.Circle(x, y, 17 * k * beat, c); ui.Center("!", x, y, 25 * k, Pal.Ink, Face.Bold); float w = Ui.Width(name, 20, Face.Bold) + 20; ui.Round(x + 22 * k, y - 15, w, 30, 9, new Color(.04f, .03f, .02f, .85f)); ui.Text(name, x + 22 * k + 10, y - 12, 20, c, 0, Face.Bold);
        }
    }
}
