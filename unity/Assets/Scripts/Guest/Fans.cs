using System;
using System.Collections.Generic;
using Casino.Core;
using UnityEngine;

namespace Lbc
{
    /// <summary>Attention for luck: heads turn at a big win, and a hot streak of the player or of a guest brings people who stand around, cheer and groan along.</summary>
    public static partial class Crowd
    {
        private sealed class Streak { public Member Who; /* null: the player */ public Station At; public Vector3 Pos, Look; public float Last, Until; public int Lost, Want; public bool Hot; public float Ask; public readonly List<Member> Fans = new List<Member>(); public readonly List<float> Since = new List<float>(); public float Next; }
        private static readonly List<Streak> _streaks = new List<Streak>(); private static readonly Dictionary<Member, int> _wins = new Dictionary<Member, int>(); private static readonly List<Vector3> _places = new List<Vector3>();
        private static readonly (float t, decimal net, decimal stake)[] _rounds = new (float, decimal, decimal)[10]; private static int _round, _inRow; private static Station _roundsAt; private static float _guestsRest, _toldHot = -999;
        private static void FansBegin() { FansEnd(); Session.RoundDone += Won; }
        private static void FansEnd() { Session.RoundDone -= Won; _streaks.Clear(); _wins.Clear(); _roundsAt = null; _toldHot = -999; }

        // ---- the player

        private static void Won(decimal staked, decimal returned, bool special)
        {
            var s = Table; if (s == null || Station.Fast || staked <= 0 || _all.Count == 0) return; float now = Time.time; if (_roundsAt != s) { _roundsAt = s; _inRow = 0; Array.Clear(_rounds, 0, _rounds.Length); } decimal net = returned - staked; _rounds[_round++ % _rounds.Length] = (now, net, staked); _inRow = net > 0 ? _inRow + 1 : net < 0 ? 0 : _inRow;
            decimal ahead = 0, stakes = 0; int wins = 0, n = 0; foreach (var r in _rounds) if (r.stake > 0 && now - r.t < 150) { ahead += r.net; stakes += r.stake; n++; if (r.net > 0) wins++; } bool hot = _inRow >= 4 || wins >= 3 && ahead >= 40 && ahead >= stakes / n * 12;
            int size = net >= 1000 || net >= 100 && net >= staked * 20 ? 2 : net >= 250 || net >= 25 && net >= staked * 5 ? 1 : 0; var at = s.GetUpAt; if (size > 0) Notice(s, at, size); var k = Of(null);
            if (k == null) { if (!hot && size < 2) return; k = Begin(null, s, at, s.Root.position + Vector3.up * .9f); } k.Last = now; if (hot && !k.Hot) { k.Hot = true; if (now - _toldHot > 240) { _toldHot = now; Hud.Toast("A hot streak! People come over to watch", Pal.Gold, 4); } }
            if (net > 0) { k.Lost = 0; Join(k, true); Gather(k, k.Hot ? Mathf.Clamp(_inRow, 3, 6) : 3); } else if (net < 0) { k.Lost++; int most = s.Plot.kind == "slot" ? 7 : 2; if (k.Lost == 1 || k.Lost >= most) Join(k, false); if (k.Lost >= most) Break(k); }
        }
        /// <summary>A big win is seen from far: 1 = the neighbours, 2 = half the hall.</summary>
        private static void Notice(Station s, Vector3 at, int size)
        {
            float reach = size == 2 ? 13 : 7; Heads(at + Vector3.up * 1.3f, reach, size == 2 ? .95 : .7); foreach (var g in _all) if (!g.Held && g.P.Go != null && (g.JobNo == (int)Job.Guest || size == 2 && g.JobNo == (int)Job.Waitress)) { float d = Flat(g.P.T.position - at); if (d < (size == 2 ? 49 : 10) && Chance(size == 2 ? .7 : .55)) g.P.Feel(Chance(.4) ? Mood.Cheer : Mood.Clap, Rnd(1.4f, size == 2 ? 4 : 2.4f)); } Sound.Play("far_cheer", at + Vector3.up * 1.5f, size == 2 ? 1 : .5f, Rnd(.95f, 1.05f));
        }

        // ---- guests

        /// <summary>A guest won or lost a round at a table that is shown.</summary>
        internal static void Lucky(Spot seat, Station at, bool won, decimal bet, decimal gain)
        {
            var g = seat.By; if (g == null || !g.There) return; _wins.TryGetValue(g, out int n); _wins[g] = n = won ? n + 1 : 0; if (_wins.Count > 200) _wins.Clear(); var k = Of(g); if (won && (gain >= 250 || gain >= bet * 10)) Notice(at, seat.Pos, 1);
            if (k == null) { if (n < 4 || Time.time < _guestsRest) return; foreach (var o in _streaks) if (o.Who != null) return; k = Begin(g, at, seat.Pos, at != null ? at.Root.position + Vector3.up * .9f : seat.Pos + seat.Fwd * .8f + Vector3.up * .8f); k.Hot = true; }
            k.Last = Time.time; g.Wait = Mathf.Max(g.Wait, 60); if (won) { k.Lost = 0; g.P.Feel(Mood.Cheer, 2.5f); Join(k, true); Gather(k, Mathf.Clamp(n - 1, 3, 5)); } else { Join(k, false); if (++k.Lost >= 2) Break(k); }
        }

        // ---- the people around

        private static Streak Of(Member who) { foreach (var k in _streaks) if (k.Who == who) return k; return null; }
        private static Streak Begin(Member who, Station at, Vector3 pos, Vector3 look) { var k = new Streak { Who = who, At = at, Pos = Floor(pos), Look = look, Last = Time.time, Until = Time.time + 40 }; _streaks.Add(k); return k; }
        /// <summary>Everybody who came cheers or groans.</summary>
        private static void Join(Streak k, bool won) { int n = 0; foreach (var f in k.Fans) if (f.There && f.P.Go != null) { n++; f.P.LookAt(k.Look, 2.5f); f.P.Feel(won ? Chance(.6) ? Mood.Cheer : Mood.Clap : Mood.Slump, Rnd(1.6f, 3)); } if (n > 0) Sound.Play(won ? "far_cheer" : "crowd_gasp", k.Pos + Vector3.up * 1.5f, won ? .35f + n * .08f : .4f, Rnd(.94f, 1.06f)); }
        private static void Gather(Streak k, int many)
        {
            k.Want = many; k.Ask = Time.time + 3; if (k.Fans.Count >= many) return; bool looked = false; while (k.Fans.Count < many)
            {
                Member best = null; float near = 30; foreach (var g in _all) { if (g.JobNo != (int)Job.Guest || g.Held || g.Fan || g.Extra || g == k.Who || g.P.Go == null || g.P.Moving && !(g.P.Walking && g.Seat == null) || g.Asked || g.Seat?.At != null && !(g.Seat.At is Games.Slot && g.There) || g.Seat?.Kind == "poker" || g.Seat?.Kind == "queue") continue; float d = Mathf.Sqrt(Flat(g.P.T.position - k.Pos)) + (g.P.Pose == Pose.Sit ? 5 : 0) + (g.Seat?.At != null ? 4 : 0); if (d < near) { near = d; best = g; } } if (best == null) { if (GameRoot.Testing) Debug.Log("SOAK FANS nobody free to come"); return; } if (!looked) { looked = true; Places(k); } if (_places.Count == 0) return;
                var to = _places[0]; _places.RemoveAt(0); var d2 = k.Look - to; var f = best; Leave(f); f.Seat = new Spot { Kind = "fan", Pos = to, Yaw = Quaternion.LookRotation(new Vector3(d2.x, 0, d2.z)).eulerAngles.y, At = k.At is Games.Slot ? null : k.At, By = f }; f.Fan = true; f.Slow = true; f.Tries = 0; k.Fans.Add(f); k.Since.Add(Time.time); f.P.LookAt(k.Look, 2);
                if (!Go(f, to, () => { if (!f.Fan || f.Seat == null) return; f.There = true; f.P.Pose = Pose.Stand; f.P.Face(f.Seat.Yaw); f.P.LookAt(k.Look, 4); f.P.Feel(Mood.Clap, 1.5f); })) Go_(k, k.Fans.Count - 1);
            }
        }
        /// <summary>Free floor round the lucky one with room between the people; what the seated player can see comes first.</summary>
        private static void Places(Streak k)
        {
            _places.Clear(); var all = new List<(float score, Vector3 at)>(); var eye = Stage.Cam.transform; for (float x = -3.2f; x <= 3.2f; x += .4f) for (float z = -3.2f; z <= 3.2f; z += .4f)
            {
                var p = k.Pos + new Vector3(x + Rnd(-.08f, .08f), 0, z + Rnd(-.08f, .08f)); float d = Mathf.Sqrt(Flat(p - k.Pos)); if (d < .95f || d > 3.3f) continue; if (k.At != null) { var l = k.At.Root.InverseTransformPoint(p); var h = World.Footprint(k.At.Plot.kind) / 2; if (l.z > h.y * .5f && k.At.Dealer != null || Mathf.Abs(l.x) < h.x + .5f && Mathf.Abs(l.z) < h.y + .5f) continue; } if (!World.Free(p) || Behind(p) || Crowded(p, null, .72f)) continue;
                bool chair = false; foreach (var s in _spots) if (s.H > .1f && Flat(s.Pos - p) < .5f) { chair = true; break; } if (chair) continue; float score = d; if (k.Who == null) { var v = p - eye.position; v.y = 0; var f = eye.forward; f.y = 0; float a = Vector3.Angle(f, v); score += a < 48 ? -1.5f : a / 60; if (v.sqrMagnitude < .8f) continue; } all.Add((score, p));
            }
            if (GameRoot.Testing) Debug.Log($"SOAK FANS places near {k.Pos.x:0.0},{k.Pos.z:0.0}: {all.Count} free"); all.Sort((a, b) => a.score.CompareTo(b.score)); foreach (var (_, p) in all) { bool room = true; foreach (var q in _places) if (Flat(q - p) < .62f) room = false; foreach (var f in k.Fans) if (f.Seat != null && Flat(f.Seat.Pos - p) < .62f) room = false; if (room) _places.Add(p); if (_places.Count >= 8) return; }
        }
        /// <summary>One of them goes on with the evening.</summary>
        private static void Go_(Streak k, int i) { var f = k.Fans[i]; k.Fans.RemoveAt(i); k.Since.RemoveAt(i); f.Fan = f.Slow = false; if (f.P.Go == null || f.Held) return; /* somebody else needs this person */ f.Asked = false; f.Then = null; _searches.Remove(f); if (f.P.Walking) f.P.Stop(); Leave(f); f.Wait = Rnd(.3f, 4); }
        private static void Break(Streak k) { while (k.Fans.Count > 0) Go_(k, k.Fans.Count - 1); _streaks.Remove(k); if (k.Who != null) _guestsRest = Time.time + 60; }
        private static void Fans()
        {
            for (int n = _streaks.Count - 1; n >= 0; n--)
            {
                var k = _streaks[n]; float now = Time.time; if (k.Who == null ? Table != k.At || now - k.Last > 80 || !k.Hot && now > k.Until : k.Who.P.Go == null || !k.Who.There || now - k.Last > 75) { Break(k); continue; }
                for (int i = k.Fans.Count - 1; i >= 0; i--) { var f = k.Fans[i]; if (f.P.Go == null || f.Held || f.Seat == null || f.Seat.Kind != "fan" || !f.There && now - k.Since[i] > 45) Go_(k, i); }
                if (k.Lost == 0 && now > k.Ask && k.Fans.Count < k.Want) Gather(k, k.Want); // nobody was free before
                if (now < k.Next || k.Fans.Count == 0) continue; k.Next = now + Rnd(1.2f, 3); var g = k.Fans[R.Next(k.Fans.Count)]; if (!g.There) continue; if (Chance(.3) && k.Fans.Count > 1) { var o = k.Fans[R.Next(k.Fans.Count)]; if (o != g && o.There) { g.P.LookAt(o.P.HeadAt, 2); g.P.Feel(Mood.Talk, 2); o.P.LookAt(g.P.HeadAt, 2); continue; } } g.P.LookAt(k.Who != null && Chance(.4) ? k.Who.P.HeadAt : k.Look, 5); if (Chance(.25)) g.P.Feel(Mood.Clap, 1.2f);
            }
        }
        /// <summary>For tests: a guest at this table wins or loses.</summary>
        internal static bool TestLucky(Station s, bool won) { foreach (var p in _tables[s]) if (p.By != null && p.By.There && (Of(p.By) != null || _streaks.Count == 0)) { Lucky(p, s, won, 25, 25); return true; } return false; }
        /// <summary>fans:craps-1:player:5:12 = five wins of the player (or of a guest) there, then 12 seconds; :lose behind it loses twice at the end.</summary>
        internal static System.Collections.IEnumerator TestFans(string name, string[] v, GuestMode g)
        {
            g.StandUp(); var s = GameRoot.Stations.Find(x => x.Plot.id == v[1]);
            if (v[2] == "rule") // fans:x:rule:0:1 = at every table: is the chair chosen really free, and what if there is none
            {
                _real = true; int ok = 0, bad = 0, none = 0; foreach (var q in _tables.Keys) if (q.Open) for (int i = 0; i < 6; i++) { var from = q.Root.TransformPoint(new Vector3(Rnd(-2.5f, 2.5f), 0, -2.4f)); if (!TakeChair(q, from, q.Root.eulerAngles.y)) { none++; continue; } bool taken = false; foreach (var p in _tables[q]) if (p.By != null && p.By.There && Flat(p.Pos - q.Chairs[q.PlayerSeat].position) < .04f) taken = true; if (taken) bad++; else ok++; }
                Fill(s.Root.position, 3.2f); int left = 0; foreach (var p in _tables[s]) if (p.By == null) left++; bool got = TakeChair(s, s.GetUpAt, 0); Debug.Log($"SOAK CHAIRS rule: {ok} free chairs chosen, {bad} taken ones, {none} times none; {s.Plot.id} filled up, {left} left: {(got ? "sat down" : "turned away")}"); _real = false; yield break;
            }
            if (v[2] == "bench") // fans:blackjack-1:bench:0:20 = pictures a second from every chair, three times round
            {
                var sum = new double[s.Chairs.Count]; for (int turn = 0; turn < 3; turn++) for (int c = 0; c < sum.Length; c++) { g.StandUp(); TestOnly(s, c); g.SitAt(s); for (int i = 0; i < 20; i++) yield return null; var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 40; i++) yield return null; sum[c] += w.Elapsed.TotalMilliseconds / 120; }
                string t2 = ""; for (int c = 0; c < sum.Length; c++) t2 += $"{c}{(c == s.Home ? " (old place)" : "")} {sum[c]:0.0} ms, "; Debug.Log($"SOAK BENCH {s.Plot.id} from chair " + t2); yield break;
            }
            bool me = v[2] == "player"; if (me) g.SitAt(s); else if (v[2] == "above") { g.PlaceAt(s.Root.TransformPoint(new Vector3(-1.1f, 0, -1.9f)), 0); var c = s.Root.TransformPoint(new Vector3(0, 2.25f, -.75f)); GameRoot.FreeCam = new[] { c.x, c.y, c.z, s.Root.eulerAngles.y, 60, 60 }; } else if (v[2] == "watch") { g.PlaceAt(s.Root.TransformPoint(new Vector3(-1.1f, 0, -1.9f)), 0); g.LookAt(s.Root.position + Vector3.up * .8f); } else { g.PlaceAt(s.Root.TransformPoint(new Vector3(-.6f, 0, -4.4f)), s.Root.eulerAngles.y + 8); } void One(bool won) { if (me) Session.Round(20, won ? 40 : 0); else if (!TestLucky(s, won)) Debug.Log("SOAK FANS nobody sits at " + s.Plot.id); }
            for (int i = 0; i < int.Parse(v[3]); i++) { One(true); yield return null; } float t = 0; while ((t += Time.deltaTime) < int.Parse(v[4])) yield return null; Debug.Log("SOAK FANS " + name + ": " + FansNow()); if (v.Length <= 5) { One(true); yield break; } One(false); yield return null; One(false); t = 0; while ((t += Time.deltaTime) < 2) yield return null; Debug.Log("SOAK FANS " + name + " after two losses: " + FansNow());
        }
        internal static string FansNow() { string t = ""; foreach (var k in _streaks) { int here = 0; float gap = 9; foreach (var f in k.Fans) if (f.There) { here++; foreach (var o in Person.All) if (o != f.P && o.Go != null && o.Go.activeInHierarchy) gap = Mathf.Min(gap, Mathf.Sqrt(Flat(o.T.position - f.P.T.position))); } t += $"{(k.Who == null ? "player" : "guest")} {k.Fans.Count} called, {here} there, nearest body {gap:0.00} m; "; } int held = 0; foreach (var g in _all) if (g.Fan) held++; return t + "fans " + held; }
    }
}
