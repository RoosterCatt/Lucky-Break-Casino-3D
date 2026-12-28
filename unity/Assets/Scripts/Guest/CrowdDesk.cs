using System;
using System.Collections.Generic;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>Which guests of the crowd sit at a blackjack table where players play, so that the table deals to them (see BlackjackGuests.cs in Casino.Net).</summary>
    public static partial class Crowd
    {
        private static readonly decimal[] Units = { 5, 10, 10, 15, 25, 25, 30, 50, 100 }; private static float _deskT; private static readonly float[] _deskFar = new float[9]; // one for each floor
        private static Member On(Station s, int seat) { if (seat < 0 || seat >= s.Chairs.Count || s.Chairs[seat] == null || !_tables.TryGetValue(s, out var l)) return null; var p = Floor(s.Chairs[seat].position); foreach (var q in l) if (q.By != null && Flat(q.Pos - p) < .04f) return q.By; return null; }
        /// <summary>The guest who sits on this chair of the table now, or null.</summary>
        internal static Person Sitting(Station s, int seat) { var g = On(s, seat); return g != null && g.There && !g.Held && g.P.Go != null ? g.P : null; }
        /// <summary>Tells the table who sits there.</summary>
        internal static void Desk(Station s, SharedBlackjack t)
        {
            for (int k = 0; k < 5; k++) { var g = On(s, k); if (g != null && g.There && Friends.Has(s, k)) g.Wait = Mathf.Min(g.Wait, 0); /* a friend took this chair */ t.Guest(k, DeskOff || Sitting(s, k) == null ? 0 : Units[(g.Seed & 0x7fffffff) % Units.Length] * (t.Limit > 500 ? 5 : 1)); }
        }
        /// <summary>For tests: who sits on each chair and whether the table knows.</summary>
        internal static string DeskSay(Station s) { string t = "tables " + _tables.ContainsKey(s) + ", next look in " + _deskT.ToString("0.00"); for (int k = 0; k < 5; k++) { var g = On(s, k); t += $"; {k}: " + (g == null ? "nobody" : $"{(g.There ? "there" : "coming")}{(g.Held ? " HELD" : "")}{(g.P.Go == null ? " GONE" : "")} wait {g.Wait:0}") + (Friends.Has(s, k) ? " friend" : "") + (Games.Blackjack.Hosted.TryGetValue(s.Plot.id, out var h) ? h.Knows(k) : " no host table"); } return t; }
        /// <summary>For tests: guests get no cards.</summary>
        internal static bool DeskOff;
        /// <summary>For tests: exactly n guests at this table (never on the chair skip, nor on one of a player), who stay.</summary>
        internal static void SeatGuests(Station s, int n, int skip)
        {
            foreach (int k in new[] { 1, 3, 0, 4, 2 })
            {
                var g = On(s, k); bool want = k != skip && !Friends.Has(s, k) && !(s.Seated && k == s.PlayerSeat) && n-- > 0; if (g != null && !want) { Leave(g); g.P.Stop(); g.Then = null; g.Asked = false; g.P.Pose = Pose.Stand; g.P.T.position = Free(null); g.Wait = 3; } if (want && g != null && g.There) g.Wait = 9999; if (!want || g != null && g.There) continue; if (g != null) { Leave(g); g.P.Stop(); }
                var p = Floor(s.Chairs[k].position); var spot = _tables[s].Find(q => Flat(q.Pos - p) < .04f); var m = _all.Find(x => x.JobNo == 0 && !x.Held && !x.Fan && !x.Extra && !x.P.Moving && x.Seat?.At != s); if (spot == null || m == null) continue; Leave(m); m.P.Stop(); m.Then = null; m.Asked = false; m.Seat = spot; spot.By = m; m.There = true; m.P.T.SetPositionAndRotation(spot.Pos, Quaternion.Euler(0, spot.Yaw, 0)); Settle(m); m.Wait = 9999;
            }
        }
        /// <summary>The host's tables, four times a second. The people of a second floor (see FarFloors.cs) take their own turn and know only the tables of that floor.</summary>
        private static void Desks(float dt) { if (Friends.Host == null) return; ref float t0 = ref _lentTo != 0 ? ref _deskFar[_lentTo] : ref _deskT; if ((t0 -= dt) > 0) return; t0 = .25f; foreach (var s in GameRoot.Stations) if (s is Games.Blackjack && _tables.ContainsKey(s) && Games.Blackjack.Hosted.TryGetValue(s.Plot.id, out var t)) Desk(s, t); }
        /// <summary>This guest has cards on the table and stays until the round is over.</summary>
        private static bool Playing(Member g) => g.Seat?.At is Games.Blackjack b && b.InHand(b.Chairs.FindIndex(c => c != null && Flat(c.position - g.Seat.Pos) < .04f));
        /// <summary>The round of this guest is over: a face for it, and luck people talk about.</summary>
        internal static void Played(Station s, int seat, decimal staked, decimal returned)
        {
            var g = On(s, seat); if (g == null || !g.There) return; bool won = returned > staked; if (returned != staked) Lucky(g.Seat, s, won, staked, returned - staked); int q = R.Next(6);
            if (won) { if (q == 0) g.P.Feel(Mood.Cheer, Rnd(1.2f, 2.2f)); else if (q == 1) g.P.Feel(Mood.Clap, Rnd(1, 1.8f)); else if (q < 4) g.P.Feel(Mood.Talk, Rnd(1.5f, 3)); } else if (returned < staked && q < 2) g.P.Feel(Mood.Slump, Rnd(1.5f, 3));
        }
    }
}
