using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using Casino.Core.Training.Live;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>Guests with real hands at the blackjack table. Alone: quick.ps1 -Robot "shell:bjguests". Together: -Net "host,bjg,60;join,bjg,60" (bjg2 = second floor, bjgb and bjgc = the other rule sets; rounds instead of seconds).</summary>
    public static partial class NetTest
    {
        private static T Inside<T>(object o, string field) => (T)o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
        private static TableState Lies(Station s) => (TableState)s.GetType().GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(s);

        /// <summary>Milliseconds for one whole picture, waiting for the graphics card (60 of them; the best of three).</summary>
        private static double Drawing()
        {
            var px = new Texture2D(1, 1, TextureFormat.RGBA32, false); double best = 999; for (int k = 0; k < 3; k++) { var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 60; i++) { UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Stage.Cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = GameRoot.ShotTarget }); RenderTexture.active = GameRoot.ShotTarget; px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; } best = Math.Min(best, w.Elapsed.TotalMilliseconds / 60); } UnityEngine.Object.Destroy(px); return best;
        }
        internal static IEnumerator SoloGuests(Action<bool, string> Is)
        {
            GameRoot.ShotTarget = new RenderTexture(int.Parse(GameRoot.Arg("-w") ?? "1920"), int.Parse(GameRoot.Arg("-h") ?? "1080"), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Stage.Cam.targetTexture = GameRoot.ShotTarget; // robot tests have none, and drawing to the window that is not there crashes D3D12
            Encounters.SetLevel(0); GameRoot.Go("GuestMode"); for (int i = 0; i < 5; i++) yield return null; Session.Wallet.ApplyRound(0, 100000); if (GuestMob.On) GuestMob.Clock = 0; var g = (GuestMode)GameRoot.Mode; var all = GameRoot.Stations.Where(s => s.Plot.kind == "blackjack" && World.FloorOf(s.Root.position.x) == 0).OrderBy(s => s.Plot.id).Take(3).ToList(); var w = new System.Diagnostics.Stopwatch(); var rnd = new System.Random(5);
            foreach (var s in all)
            {
                g.StandUp(); yield return null; Crowd.SeatGuests(s, 0, 2); Crowd.TestOnly(s, 2); g.StandBefore(s); yield return null; Crowd.TestOnly(s, 2); g.SitAt(s); yield return null; Is(s.Seated && Lies(s) != null, "sits at " + s.Plot.id); if (!s.Seated) continue; bool first = s == all[0]; int shown = 0, bots = 0, seconds = 0; int without = 0; decimal net = 0, start = Session.Balance; int counted = -1;
                Games.Blackjack.Shown = (id, round, cards) => { shown++; var st = Lies(s); bots += st.Seats.Count(x => x.Bot && x.Hands.Count > 0); if (st.Seats.All(x => x.Player == 0 || x.Hands.Count == 0)) without++; foreach (var x in st.Seats) if (x.Player != 0) { net += x.Returned - x.Staked; if (x.Bets.Count > 1) seconds++; } string say = string.Join("/", st.Seats.Select(x => string.Join("|", x.Hands.Select(h => string.Join(",", h.Cards))))) + "/D" + string.Join(",", st.Dealer); if (say != cards) Is(false, $"round {round}: lies {cards}, table says {say}"); var c = Inside<LiveCountSession>(s, "_count"); int run = st.Numbers[3] - 128; if ((int)Math.Round(c.RunningCount) != run) Is(false, $"round {round}: count on the screen {c.RunningCount}, of the shoe {run}"); else counted++; };
                foreach (int n in first ? new[] { 0, 1, 2, 4, -4 } : new[] { 3 })
                {
                    Crowd.DeskOff = n < 0; Crowd.SeatGuests(s, Math.Abs(n), s.PlayerSeat); for (int i = 0; i < 40; i++) yield return null; double sum = 0, longest = 0; int rounds = 6, took = 0; long frames = 0; w.Reset(); bool mid = false, bet = false;
                    for (int r = 0; r < rounds; r++)
                    {
                        int was = shown; double t = 0; bool deals = false; for (int i = 0; i < 6000 && (shown == was || s.Busy); i++) { if (!s.Busy) s.AutoPlay(); if (Lies(s).Phase > TablePhase.Betting) deals = true; if (deals) t += Time.deltaTime; w.Start(); yield return null; w.Stop(); frames++; var st = Lies(s); if (n > 0 && !bet && st.Phase <= TablePhase.Betting && st.Seats.Any(x => x.Bot && x.Bets.Count > 0)) { bet = true; yield return Picture($"solo_{s.Plot.id}_{n}_bets"); } if (n > 0 && !mid && r > 0 && st.Phase == TablePhase.Turns && st.Choices.Count > 0 && !s.Busy) { mid = true; yield return Picture($"solo_{s.Plot.id}_{n}_turn"); } }
                        if (shown == was) { Is(false, $"{s.Plot.id} with {n} guests: the round does not end"); break; } sum += t; longest = Math.Max(longest, t); took++; if (r == 2 || r == 4) { yield return Picture($"solo_{s.Plot.id}_{n}_result{r}"); if (r == 4) Debug.Log($"SOAK SHELL bjguests {s.Plot.id}: {n} guests, {Drawing():0.00} ms to draw one picture"); }
                    }
                    Debug.Log($"SOAK SHELL bjguests {s.Plot.id}: {n} guests, {sum / Math.Max(1, took):0.0} s a round, longest {longest:0.0}; {w.Elapsed.TotalMilliseconds / Math.Max(1, frames):0.00} ms a picture"); Crowd.DeskOff = false;
                }
                // fast: guests come and go in the middle of rounds, one round is played without the player
                Station.Fast = true; int before = shown; for (int i = 0; i < 40000 && shown < before + 300; i++) { if (rnd.Next(60) == 0) Crowd.SeatGuests(s, rnd.Next(0, 5), s.PlayerSeat); if (!s.Busy) s.AutoPlay(); yield return null; } Is(shown >= before + 300, $"{s.Plot.id}: {shown - before} fast rounds"); for (int i = 0; i < 4000 && !(s.CanLeave && Lies(s).Phase <= TablePhase.Betting && !s.Busy); i++) { if (!s.Busy && Lies(s).Phase > TablePhase.Betting) s.AutoPlay(); yield return null; } Station.Fast = false;
                Is(Session.Balance == start + net, $"{s.Plot.id}: money {start} + {net} = {Session.Balance}"); Is(bots > 300 && seconds > 10, $"{s.Plot.id}: {bots} hands of guests, {seconds} rounds with two circles"); Debug.Log($"SOAK SHELL bjguests {s.Plot.id}: {shown} rounds, {bots} guests' places played, {seconds} with two circles, count right {counted + 1} times, money {net}");
                Is(without <= 2, $"{s.Plot.id}: {without} rounds without the player, who always bets"); Is(s.CanLeave, "may get up"); g.StandUp(); yield return null; Is(!s.Seated, "is up");
            }
            Games.Blackjack.Shown = null; Is(true, "blackjack guests done");
        }

        /// <summary>The host plays on the second floor, the friend on the first, each with three guests: the people of both floors must go on playing.</summary>
        private static IEnumerator BjApart(bool host, int rounds, int port)
        {
            if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(5); Friends.Join("127.0.0.1", port, "secret", "Vance", 0); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count >= 2, 90, "in the game"); if (!Friends.On) yield break; _bjMe = Friends.Me.Id; Ledger(); Friends.Me.Chatted += (who, t) => { if (!_bjHeard.TryGetValue(t, out var l)) _bjHeard[t] = l = new HashSet<int>(); l.Add(who); };
            Encounters.SetLevel(0); yield return Rest(12); if (host) Floors.Jump(2); yield return Rest(2); Station First(int f) => GameRoot.Stations.Where(s => s.Plot.kind == "blackjack" && World.FloorOf(s.Plot.Pos.x) + 1 == f).OrderBy(s => s.Plot.id).First(); _bj = First(host ? 2 : 1); if (GuestMob.On && !Friends.Remote) GuestMob.Clock = 0;
            int few = 0, seen = 0; Games.Blackjack.Shown = (id, round, cards) => { _bjShown++; Debug.Log("CARDS " + id + " " + round + " " + cards); var s = _bj.Net.State; if (id != _bj.Plot.id || s.Round != round) return; int n = s.Seats.Count(x => x.Bot && x.Hands.Count > 0); seen++; if (n < 3 && seen > 1) few++; };
            Crowd.TestOnly(_bj, 2); Guest.StandBefore(_bj); yield return Rest(.5f); Crowd.TestOnly(_bj, 2); Guest.SitAt(_bj, 0); yield return BjSit(); yield return BjAll("sat"); if (host) { yield return Until(() => Crowd.OtherFloor == 1, 30, "people downstairs"); yield return Rest(3); Crowd.SeatGuests(_bj, 3, 2); Crowd.Elsewhere(() => Crowd.SeatGuests(First(1), 3, 2)); }
            yield return BjAll("guests"); yield return Until(() => _bj.Net.State.Seats.Count(x => x.Bot) == 3, 20, "guests at the table"); if (host) { Note("chairs up: " + Crowd.DeskSay(_bj)); Crowd.Elsewhere(() => Note("chairs down: " + Crowd.DeskSay(First(1)))); } double t0 = Now; int r0 = BjRound;
            yield return BjPlay(() => _bjShown >= rounds && !_bj.Busy, 240, rounds + " rounds"); yield return Picture("bjgs" + _bjMe); Note($"{(Now - t0) / Math.Max(1, BjRound - r0):0.0} s a round, {seen} rounds seen, {few} with less than 3 guests"); Check(few == 0 && seen >= rounds - 1, $"always three guests: {seen} rounds, {few} with less");
            yield return BjAll("done"); yield return BjPlay(() => _bj.CanLeave, 60, "free"); Guest.StandUp(); yield return Rest(2); Check(Friends.Me.Balance == Session.ToBet, $"host reckons {Friends.Me.Balance}, I have {Session.ToBet}"); yield return BjAll("end"); yield return Rest(host ? 4 : 0); Friends.Stop();
        }

        private static IEnumerator BjGuests(bool host, int floor, int rounds, int port)
        {
            if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(5); Friends.Join("127.0.0.1", port, "secret", "Vance", 0); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count >= 2, 90, "in the game"); if (!Friends.On) yield break; _bjMe = Friends.Me.Id; Ledger(); Friends.Me.Chatted += (who, t) => { if (!_bjHeard.TryGetValue(t, out var l)) _bjHeard[t] = l = new HashSet<int>(); l.Add(who); };
            int bots = 0, counted = 0, wrong = 0; Games.Blackjack.Shown = (id, round, cards) => { _bjShown++; Debug.Log("CARDS " + id + " " + round + " " + cards); var s = _bj.Net.State; if (s.Round != round) return; bots += s.Seats.Count(x => x.Bot && x.Hands.Count > 0); string say = string.Join("/", s.Seats.Select(x => string.Join("|", x.Hands.Select(h => string.Join(",", h.Cards))))) + "/D" + string.Join(",", s.Dealer); if (say != cards) Bad($"round {round}: here lies {cards}, the host says {say}"); if (Inside<int>(_bj, "_missed") == 0 && s.Phase == TablePhase.Result) { if ((int)Math.Round(Inside<LiveCountSession>(_bj, "_count").RunningCount) == s.Numbers[3] - 128) counted++; else wrong++; } };
            Encounters.SetLevel(0); yield return Rest(12); int n = Friends.Me.Players.Count; if (floor == 2) Floors.Jump(2); yield return Rest(2); _bj = GameRoot.Stations.Where(s => s.Plot.kind == "blackjack" && World.FloorOf(s.Plot.Pos.x) + 1 == floor).OrderBy(s => s.Plot.id).ElementAt(_bjTable); Note(_bj.Plot.id + ": " + _bj.Info); if (GuestMob.On && !Friends.Remote) GuestMob.Clock = 0; int most = 4 - n;
            Crowd.TestOnly(_bj, new[] { 2, 0, 4 }[_bjMe - 1]); if (host) Crowd.SeatGuests(_bj, 0, 2); yield return BjAll("empty"); for (int i = 1; i < _bjMe; i++) yield return Rest(1.5f); Guest.StandBefore(_bj); yield return Rest(.5f); Crowd.TestOnly(_bj, new[] { 2, 0, 4 }[_bjMe - 1]); Guest.SitAt(_bj, 0); yield return BjSit(); yield return BjAll("sat"); if (host) Crowd.SeatGuests(_bj, most + 1, 2); yield return BjAll("guests"); if (host) { for (int i = 0; i < 3; i++) { yield return Rest(1); Note("chairs: " + Crowd.DeskSay(_bj)); } } yield return Until(() => _bj.Net.State.Seats.Count(x => x.Bot) == most + 1, 20, "guests at the table"); if (host) Note("chairs: " + Crowd.DeskSay(_bj)); yield return Rest(1);
            int r0 = BjRound; double t0 = Now; yield return BjPlay(() => BjRound > r0 && _bj.Net.State.Phase == TablePhase.Turns && !_bj.Busy, 60, "cards for everybody", false, true); yield return Picture("bjg_turn" + _bjMe); int shown = _bjShown; yield return BjPlay(() => _bjShown > shown && !_bj.Busy, 60, "the first round ends"); yield return Picture("bjg_result" + _bjMe); yield return BjPlay(() => BjRound >= r0 + 5, 200, "five rounds"); Note($"{(Now - t0) / (BjRound - r0):0.0} s a round with {most + 1} guests, all answer at once");
            yield return BjAll("fast"); Speed(true); if (host) Desk.GuestTime = Desk.DealTime = .02; t0 = Now; int r3 = BjRound; double next = 0; bool walker = _bjMe == n; while (BjRound < r3 + rounds && Now < t0 + 400 && Friends.On)
            {
                int stop = BjRound + 12 + _bjMe; if (host && Now > next) { next = Now + 4; int seats = _bj.Net.State.Seats.Count(x => x.Player != 0); Crowd.SeatGuests(_bj, UnityEngine.Random.Range(0, 5 - seats), 2); }
                yield return BjPlay(() => BjRound >= stop || BjRound >= r3 + rounds || host && Now > next, 90, "fast rounds to " + stop); if (host) Note("chairs: " + Crowd.DeskSay(_bj)); if (!walker || BjRound >= r3 + rounds) continue; yield return BjPlay(() => _bj.CanLeave, 20, "free to get up"); Guest.StandUp(); yield return Rest(.8f); yield return BjSit();
            }
            Note($"{BjRound - r3} fast rounds in {Now - t0:0} s, {bots} times a guest had cards, count right {counted}, wrong {wrong}"); Check(bots > rounds / 2, "guests played: " + bots); Check(wrong == 0 && counted > rounds / 4, $"count right {counted}, wrong {wrong}"); yield return BjAll("fast done"); Speed(false); yield return BjPlay(() => _bj.CanLeave, 60, "free"); yield return BjAll("up"); if (Guest.At != null) Guest.StandUp(); yield return Until(() => Friends.Me.OnTables == 0 && _nTold == _nShared, 30, "everything is booked"); yield return Rest(2);
            Check(_nTold == _nShared && _told == _shared, $"the host settled {_nTold} rounds for {_told}, here {_nShared} for {_shared}"); Note($"{_nTold} rounds, {_told}"); Check(Friends.Me.Balance == Session.ToBet, $"host reckons {Friends.Me.Balance}, I have {Session.ToBet}"); yield return BjAll("end"); yield return Rest(host ? 4 : 0); Friends.Stop();
        }
    }
}
