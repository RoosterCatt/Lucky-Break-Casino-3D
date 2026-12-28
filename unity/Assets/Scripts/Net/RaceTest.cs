using System.Collections;
using System.Linq;
using System.Net;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>Three friends at the horse race: quick.ps1 -Net "host,race,60;join,race,60;join,race,60" (fast rounds instead of seconds). Every screen writes each race as it ran there (line RACE); artifacts\extra\races.py compares them.</summary>
    public static partial class NetTest
    {
        private static IEnumerator RacePlay(System.Func<bool> until, float most, string name, bool bet = true)
        {
            double t = Now + most; int did = -1; while (Now < t && !until()) { var s = _bj.Net?.State; if (bet && s != null && _bj.Seated && _bj.Net.MySeat != null && _bj.Net.Open && did != s.Round) { did = s.Round; _bj.AutoPlay(); double w = Now + 5; while (Now < w && (_bj.Net.MySeat?.Bets.Count ?? 1) == 0) yield return null; Friends.Me.ReadyUp(_bj.Plot.id); } yield return null; } Check(until(), name);
        }
        /// <summary>Sits down; when that does not work it writes how the table stands.</summary>
        private static IEnumerator RaceSit()
        {
            yield return BjSit(); if (_bj.Net?.MySeat != null) yield break; var s = _bj.Net?.State; Note($"no seat: at {Guest.At?.Plot.id}, state {(s == null ? "none" : s.Phase + " round " + s.Round + " seats " + string.Join(" ", s.Seats.Select(x => x.Player)))}, known {string.Join(" ", Friends.Me.Table(_bj.Plot.id)?.Seats ?? new System.Collections.Generic.List<int>())}");
        }
        private static IEnumerator RaceAll(bool host, int rounds, int port)
        {
            GuestMob.TestOn = true; if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(5); Friends.Join("127.0.0.1", port, "secret", "Vance", 0); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count >= 2, 90, "in the game"); if (!Friends.On) yield break; _bjMe = Friends.Me.Id; Ledger(); Friends.Me.Chatted += (who, x) => { if (!_bjHeard.TryGetValue(x, out var l)) _bjHeard[x] = l = new System.Collections.Generic.HashSet<int>(); l.Add(who); }; Friends.Me.Denied += x => Note("the host says no: " + x);
            GuestMob.TestTold(); /* or the card of the first evening lies over the table */ Encounters.SetLevel(0); yield return Rest(10); int n = Friends.Me.Players.Count; _bj = GameRoot.Stations.First(s => s.Plot.kind == "race"); SharedRace desk = host ? (SharedRace)Friends.Host.Tables.First(t => t.Id == _bj.Plot.id) : null; Note($"number {_bjMe} of {n}, highest bet {_bj.MaxBetText}");

            // the last one comes while the first race runs
            if (_bjMe < n) { yield return RaceSit(); if (_bj.Net?.MySeat == null) { Friends.Stop(); yield break; } } else Guest.StandBefore(_bj); yield return BjAll("sat"); int r0 = BjRound; if (_bjMe == n) { yield return Until(() => _bj.Net?.State?.Phase == TablePhase.Running, 60, "I see their race"); yield return Rest(6); yield return Picture("race_behind"); yield return RaceSit(); yield return Until(() => Open_, 60, "I sat down in the middle and wait"); } else { yield return RacePlay(() => _bj.Net.State.Phase == TablePhase.Running && _bj.Busy, 60, "the race begins"); yield return Rest(11); yield return Picture("race_run" + _bjMe); yield return RacePlay(() => Open_, 60, "the first race is over", false); }
            yield return BjAll("one"); int r1 = BjRound; yield return RacePlay(() => BjRound > r1 && _bj.Net.State.Phase == TablePhase.Result && !_bj.Busy, 90, "all three in one race"); yield return Picture("race_result" + _bjMe);

            // above the limit of the floor the host says no
            yield return RacePlay(() => Open_, 30, "open", false); yield return BjAll("limit"); if (_bjMe == 2) { decimal lim = Floors.BetLimit(_bj); if (lim > 0) { string denied = null; void No(string s) => denied = s; Friends.Me.Denied += No; Friends.Me.Bet(_bj.Plot.id, 0, 0, lim + 1); yield return Until(() => denied != null, 10, "a bet over the limit is refused"); Friends.Me.Denied -= No; Note("refused: " + denied); } else Note("no limit on this floor"); } yield return BjAll("limit done");

            // cut line in the race, then taken away in the race
            for (int k = 0; k < 2; k++) { yield return BjAll("go" + k); int r = BjRound; yield return RacePlay(() => BjRound > r && _bj.Net.State.Phase == TablePhase.Running, 60, "race " + k); if (_bjMe == n) { yield return Rest(4); if (k == 0) { Cable(); yield return Rest(1); yield return Until(() => Friends.Me.State == ClientState.In, 25, "the line is back"); } else { Guest.StandUp(); yield return Until(() => Friends.Me.OnTables == 0, 45, "the race is booked without me"); yield return RaceSit(); } } yield return RacePlay(() => Open_, 60, "over " + k, false); }

            // fast races
            yield return BjAll("fast"); Station.Fast = true; if (host) { desk.BetTime = 3; desk.RunTime = .1; desk.ResultTime = .5; desk.AloneTime = .1; } int r3 = BjRound; double t0 = Now; yield return RacePlay(() => BjRound >= r3 + rounds, 300, rounds + " fast races"); Note($"{BjRound - r3} fast races in {Now - t0:0} s"); yield return BjAll("fast done"); Station.Fast = false; yield return RacePlay(() => Open_, 60, "quiet", false); Friends.Me.ClearBets(_bj.Plot.id); Guest.StandUp(); yield return Until(() => Friends.Me.OnTables == 0 && _nTold == _nShared, 30, "nothing lies"); yield return Rest(2);
            if (_nTold != _nShared || _told != _shared) Bad($"the host settled {_nTold} rounds for {_told}, here {_nShared} for {_shared}"); else Note($"{_nTold} rounds, {_told}: the host's bookings and mine are the same"); Check(Friends.Me.Balance == Session.ToBet, $"host reckons {Friends.Me.Balance}, I have {Session.ToBet}"); yield return BjAll("end"); yield return Rest(host ? 4 : 0); Friends.Stop();
        }
    }
}
