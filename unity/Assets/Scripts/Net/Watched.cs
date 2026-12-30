using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Casino.Core;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>A game for one player that friends can watch. Again does one step of a friend's round here (the same words that went to Watched.Did), AgainEnd clears the table.</summary>
    public interface IWatched { IEnumerator Again(string step); void AgainEnd(); }

    /// <summary>
    /// Friends see the games that one of them plays alone (Dungeon, Pazaak, Ultimate, slots). The computer of the player writes down the running round: the numbers that
    /// were drawn and every step. The host passes it on, and the others play the same round again with the same game class, without money.
    /// Always the whole round is sent, and again every few seconds: whoever comes later or lost a message still gets everything.
    /// </summary>
    public static class Watched
    {
        private const int WShow = 45, TShow = 45, Most = 12000; private const float Near = 13, Repeat = 3; private static Parts _parts = new Parts(); /* a long match does not fit into one message; tests cut it small, so that every round takes this way */ private static int Cut => GameRoot.Testing ? 90 : 1000;

        /// <summary>The numbers of a game: written down while the player plays, given out once more while a friend is watched.</summary>
        private sealed class Tap : IRng
        {
            public readonly StringBuilder Text = new StringBuilder(); public string Again; public int At;
            public int Next(int a, int b) { if (Again != null) return (int)Read(); int v = Session.Rng.Next(a, b); Write(v.ToString(CultureInfo.InvariantCulture)); return v; }
            public double NextDouble() { if (Again != null) return Read(); double v = Session.Rng.NextDouble(); Write(v.ToString("R", CultureInfo.InvariantCulture)); return v; }
            private void Write(string s) { if (Friends.On && Text.Length < Most) Text.Append(s).Append(','); }
            private double Read() { int to = Again.IndexOf(',', At); if (to < 0) throw new InvalidOperationException("a friend's round has no more numbers"); double v = double.Parse(Again.Substring(At, to - At), CultureInfo.InvariantCulture); At = to + 1; return v; }
        }
        private sealed class One
        {
            public Station S; public IWatched G; public readonly Tap Rng = new Tap(); // mine
            public readonly List<string> Steps = new List<string>(); public int Round; public bool News; public float SentT; public int Long;
            public string Told; public int By, TheirRound, Done; public string[] Theirs = new string[0]; public Action Stop; public decimal? Won; public float WonT; // a friend's
        }
        private static readonly Dictionary<Station, One> _all = new Dictionary<Station, One>(); private static readonly Dictionary<string, string> _host = new Dictionary<string, string>(); private static NetClient _me; private static NetHost _h; private static float _again;
        private static One Of(Station s) { if (!_all.TryGetValue(s, out var o)) _all[s] = o = new One { S = s, G = s as IWatched }; return o; }

        // ---- called by the games

        /// <summary>The numbers for the round of this game. Nothing else may draw from it.</summary>
        public static IRng Rng(Station s) => Of(s).Rng;
        /// <summary>A new round begins; call it before the first number is drawn.</summary>
        public static void New(Station s) { if (s.Far) return; var o = Of(s); o.Round++; o.Steps.Clear(); o.Rng.Text.Clear(); }
        /// <summary>A step was done and all its numbers are drawn.</summary>
        public static void Did(Station s, string step) { if (s.Far || !Friends.On || s.Visitor != null) return; /* a guest of the house plays here by the same steps */ var o = Of(s); o.Steps.Add(step); o.News = true; }
        /// <summary>The round of a friend is over on this screen.</summary>
        internal static void Result(Station s, decimal net) { var o = Of(s); o.Won = net; o.WonT = Time.unscaledTime + 5; if (GameRoot.Testing) Debug.Log("WATCHED " + s.Plot.id + " of player " + o.By + ": " + net.ToString(CultureInfo.InvariantCulture)); }
        /// <summary>For the sign above the head: won or lost.</summary>
        internal static decimal? WonBy(int player) { foreach (var o in _all.Values) if (o.By == player && o.Won.HasValue && Time.unscaledTime < o.WonT) return o.Won; return null; }
        /// <summary>The figure of the friend who plays here.</summary>
        internal static Person Player(Station s) => Actors.Of(Of(s).By)?.P;

        // ---- messages: station | round | steps | numbers, on the way to the others with the number of the player in front

        internal static void Begin(NetClient me, NetHost host) { _me = me; _h = host; _host.Clear(); _parts = new Parts(); if (host == null) me.Told += Hear; else host.Wished += Heard; }
        internal static void End() { if (_me == null) return; if (_h == null) _me.Told -= Hear; else _h.Wished -= Heard; foreach (var o in _all.Values) Clear(o); _all.Clear(); _host.Clear(); _me = null; _h = null; }
        private static void Hear(int code, byte[] d) { if (code == TShow) Take(Encoding.UTF8.GetString(d)); }
        private static void Heard(int id, int code, byte[] d) { if (code == WShow && _parts.Take(id, d) is byte[] all) Pass(id, Encoding.UTF8.GetString(all)); }
        private static void Pass(int id, string text)
        {
            int bar = text.IndexOf('|'); if (bar < 1 || text.Length > Most) return; string at = text.Substring(0, bar); if (!_me.Places.TryGetValue(at, out int who) || who != id) return;
            _host[at] = text = id.ToString(CultureInfo.InvariantCulture) + "|" + text; Tell(text, id); if (id != _me.Id) Take(text);
        }
        private static void Tell(string text, int but) { var d = Encoding.UTF8.GetBytes(text); foreach (var p in _h.Players) if (p.Id != but && p.Id != _me.Id) _h.Tell(p.Id, TShow, d); }
        private static void Take(string text)
        {
            var p = text.Split('|'); if (p.Length != 5 || !int.TryParse(p[0], out int by) || !int.TryParse(p[2], out int round) || by == _me.Id) return; var s = GameRoot.Stations.FirstOrDefault(x => x.Plot.id == p[1]); if (!(s is IWatched)) return;
            var o = Of(s); if (o.By != by || o.TheirRound != round) { o.Stop?.Invoke(); o.Stop = null; o.Done = 0; o.Rng.At = 0; o.By = by; o.TheirRound = round; } o.Theirs = p[3].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); o.Told = p[4]; if (s.Far) o.Rng.Again = p[4];
        }

        // ---- every picture

        internal static void Tick(float dt)
        {
            if (_me == null) return; var at = (GameRoot.Mode as GuestMode)?.At; if (at is IWatched)
            {
                var o = Of(at); if (o.Steps.Count > 0 && (o.News && Time.unscaledTime - o.SentT > o.Long / 10000f /* a long one not after every step: the host takes only so much a second */ || Time.unscaledTime - o.SentT > Repeat) && _me.State == ClientState.In && _me.Places.TryGetValue(at.Plot.id, out int mine) && mine == _me.Id)
                {
                    o.News = false; o.SentT = Time.unscaledTime; string text = at.Plot.id + "|" + o.Round + "|" + string.Join(" ", o.Steps) + "|" + o.Rng.Text; o.Long = text.Length; if (text.Length > Most) { if (GameRoot.Testing) Debug.LogError("FAILED round too long for friends: " + text.Length); } else if (_h != null) Pass(_me.Id, text); else { var d = Encoding.UTF8.GetBytes(text); foreach (var part in Parts.Split(d, Mathf.Max(Cut, d.Length / Parts.Many + 1))) _me.Wish(WShow, part); }
                }
            }
            if (_h != null && (_again -= dt) < 0) { _again = Repeat; foreach (var k in _host.Keys.ToList()) { string t = _host[k]; int id = int.Parse(t.Substring(0, t.IndexOf('|'))); if (!_me.Places.TryGetValue(k, out int who) || who != id) _host.Remove(k); else Tell(t, id); } }
            var eye = Stage.Cam.transform.position; foreach (var o in _all.Values)
            {
                if (o.By == 0) continue; bool there = _me.Places.TryGetValue(o.S.Plot.id, out int who) && who == o.By, near = there && !o.S.Seated && !o.S.Busy && o.S.Root.gameObject.activeInHierarchy && (o.S.Root.position - eye).sqrMagnitude < Near * Near;
                if (!near) { Clear(o); if (!there) o.By = 0; continue; } if (o.S.Far && o.S is Games.Slot machine && Player(o.S) is Person p) machine.GuestTick(p, dt); if (o.Stop != null) continue;
                if (!o.S.Far) { o.S.ShowFor(null); o.S.Far = true; o.Done = 0; o.Rng.At = 0; } o.Rng.Again = o.Told; o.Stop = o.S.Replay(Play(o));
            }
        }
        private static void Clear(One o) { o.Stop?.Invoke(); o.Stop = null; if (o.S.Far) { o.Rng.Again = null; try { o.G.AgainEnd(); } finally { o.S.Far = false; } } o.Done = 0; o.Rng.At = 0; }
        /// <summary>Step after step as they come. Whoever comes late sees at once how it stands now.</summary>
        private static IEnumerator Play(One o) { while (true) { while (o.Done >= o.Theirs.Length) yield return null; bool late = o.Theirs.Length - o.Done > 2; var e = o.G.Again(o.Theirs[o.Done++]); if (late) Rush(e); else yield return e; } }
        private static void Rush(IEnumerator e) { for (int n = 0; n < 3000 && e.MoveNext(); n++) if (e.Current is IEnumerator inner) Rush(inner); }

        /// <summary>For the tests: how the table looks, the same words on both computers.</summary>
        internal static string Look(Station s) => string.Join(" ", s.Root.GetComponentsInChildren<Transform>().Where(t => t.parent == s.Root && t.name == "card" && t.gameObject.activeSelf).Select(t => Mathf.RoundToInt(t.localPosition.x * 100) + ":" + Mathf.RoundToInt(t.localPosition.z * 100) + (t.up.y > 0 ? "u" : "d")).OrderBy(x => x));
        internal static int StepsOf(Station s) => s.Far ? Of(s).Done : 0;
    }
}
