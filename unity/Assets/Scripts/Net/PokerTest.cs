using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using Casino.Core.Poker;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// Two or three friends at one poker table: quick.ps1 -Net "host,poker,45;join,poker,45;join,poker,45" (poker2 = second floor, pokers = one on each of two floors; hands instead of seconds).
    /// Every screen writes each hand as it lay on its table (line HAND); artifacts\pokerwork\hands.py compares the screens and adds up the chips.
    /// </summary>
    public static partial class NetTest
    {
        private static int _pkShown, _pkPeeks, _pkFrames, _pkShow, _pkAllIn, _pkFolds; /* all friends together, won or lost */ private static decimal _pkTeam;
        private static T Of<T>(string field) => (T)typeof(Games.Holdem).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_bj);
        private static SharedHoldem PkDesk => Games.Holdem.Hosted[_bj.Plot.id]; private static TableState Pk => _bj.Net?.State; private static bool PkTurn => Pk != null && _bj.Seated && !_bj.Busy && Pk.Phase == TablePhase.Turns && Pk.Turn == _bj.PlayerSeat && Pk.Choices.Count > 0;
        private static bool PkIn => _bj.Net?.MySeat is { } m && !m.Bot && !m.Out && m.Hands.Count > 0 && Pk.Phase >= TablePhase.Turns; private static int PkLast => Friends.Me.Players.Count;
        /// <summary>Every picture: no card of another one may be known here before the host has shown it, and the bodies sit on the chairs.</summary>
        private static void PkPeek()
        {
            var s = Pk; if (s == null || Of<bool>("_net") == false) return; _pkFrames++; bool shown = Of<bool>("_shown"); var hole = Of<List<CardObj>[]>("_hole"); int me = _bj.Seated ? _bj.PlayerSeat : -1; for (int i = 0; i < 6; i++) if (i != me && !shown && hole[i].Any(c => c.Card.HasValue)) { _pkPeeks++; if (_pkPeeks < 4) Bad($"round {s.Round}: the cards of chair {i} are known here"); }
            if (s.Phase < TablePhase.Running) foreach (var x in s.Seats) if (x.Player != Friends.Me.Id && x.Hands.Any(h => h.Cards.Any(c => c != Cards.Back))) { _pkPeeks++; if (_pkPeeks < 4) Bad($"round {s.Round}: the host tells cards of another"); }
        }
        private static IEnumerator PkPlay(Func<bool> until, float most, string name, bool act = true, bool calm = false)
        {
            double end = Now + most; int asked = -1; while (Now < end && !until() && Friends.On)
            {
                PkPeek(); if (act && _bj.Seated && !_bj.Busy && Friends.Me.State == ClientState.In)
                {
                    if (Session.ToBet < 20 && _bj.CanLeave && Friends.Me.OnTables == 0 && !TeamPot.In && !Of<bool>("_open")) { Money_(400); yield return Rest(.3f); }
                    if (!calm || !PkTurn) _bj.AutoPlay(); else if (asked != Pk.Step) { asked = Pk.Step; Friends.Me.Act(_bj.Plot.id, Pk.Choices.Contains(SharedHoldem.Call) ? SharedHoldem.Call : SharedHoldem.Check_); }
                }
                yield return null;
            }
            if (!until()) Note($"stuck: phase {Pk?.Phase} round {Pk?.Round} turn {Pk?.Turn} busy {_bj.Busy} seated {_bj.Seated} me {_bj.Net?.MySeat?.Ready}"); Check(until(), name);
        }
        private static void PkSpeed(bool fast) { Station.Fast = fast; if (_bjMe != 1) return; var d = PkDesk; d.TurnTime = fast ? 5 : 25; d.PauseTime = fast ? 3 : 10; d.BotTime = fast ? .03 : .9; d.DealTime = fast ? 0 : 2.6; d.StreetTime = fast ? 0 : 1.4; d.ShowTime = fast ? .3 : 3; d.ResultTime = fast ? .6 : 5; d.AloneTime = fast ? .1 : 1; }
        private static IEnumerator PkSit() { yield return BjSit(); }
        private static void PkSame(string id, int round, string text)
        {
            _pkShown++; Debug.Log("HAND " + id + " " + round + " " + text); var s = Of<TableState>("_s"); if (id != _bj.Plot.id || s.Round != round) return; if (!text.StartsWith("board " + string.Join(",", s.Board) + " |")) Bad($"round {round}: here lies {text}, the host says board {string.Join(",", s.Board)}"); var stacks = Of<decimal[]>("_put");
            for (int i = 0; i < 6; i++) if (stacks[i] != s.Seats[i].Staked) Bad($"round {round}: chair {i} put in {stacks[i]} here, the host says {s.Seats[i].Staked}"); if (s.Seats.Sum(x => x.Staked) != s.Seats.Sum(x => x.Returned)) Bad($"round {round}: the pot does not add up"); if (s.Seats.Count(x => x.Hands.Count > 0 && !x.Out) > 1) _pkShow++; _pkFolds += s.Seats.Count(x => x.Hands.Count > 0 && x.Out); _pkAllIn += s.Seats.Count(x => x.AllIn); _pkTeam += s.Seats.Where(x => x.Player != 0 && !x.Bot).Sum(x => x.Returned - x.Staked);
        }
        private static IEnumerator PkIn_(bool host, int port)
        {
            GuestMob.TestOn = true; if (host) { Session.Slot.Mob = "full"; string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(5); Friends.Join("127.0.0.1", port, "secret", "Vance", 0); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count >= 2, 90, "in the game"); if (!Friends.On) yield break; _bjMe = Friends.Me.Id; Ledger(); Friends.Me.Chatted += (who, t) => { if (!_bjHeard.TryGetValue(t, out var l)) _bjHeard[t] = l = new HashSet<int>(); l.Add(who); };
            Games.Holdem.Shown = PkSame; if (host) GuestMob.TestTold(); Encounters.SetLevel(0); yield return Rest(12); if (GuestMob.On && !Friends.Remote) GuestMob.Clock = 0;
        }
        private static Station PkTable(int floor) => GameRoot.Stations.First(s => s.Plot.kind == "poker" && World.FloorOf(s.Plot.Pos.x) + 1 == floor);
        private static void PkStand(int side) { Guest.StandBefore(_bj); var eye = _bj.Root.TransformPoint(new Vector3(side, 0, -2.5f)); Guest.PutAt(eye, _bj.Root.eulerAngles.y - side * 20); typeof(GuestMode).GetField("_pitch", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(Guest, 20f); }
        private static void PkBodies() { var p = Of<Person[]>("_people"); var s = Pk; for (int i = 0; i < 6; i++) { var x = s.Seats[i]; if (x.Bot && x.Player == 0) Check(p[i] != null && p[i].Go.activeInHierarchy, $"chair {i}: {x.Name} sits there"); else if (x.Player != 0 && x.Player != Friends.Me.Id && !x.Leaving) { var a = Actors.Of(x.Player); Check(a != null && a.P.Pose == Pose.Sit && Vector2.Distance(new Vector2(a.P.T.position.x, a.P.T.position.z), new Vector2(_bj.Places[i].position.x, _bj.Places[i].position.z)) < .15f, $"chair {i}: friend {x.Name} sits there"); } } }

        private static IEnumerator Poker(bool host, int floor, int hands, int port)
        {
            yield return PkIn_(host, port); if (!Friends.On) yield break; int n = PkLast; Note($"number {_bjMe} of {n}"); if (floor > 1) Floors.Jump(floor); yield return Rest(2); _bj = PkTable(floor); Note(_bj.Plot.id + ": " + _bj.Info); Note("version " + Friends.Version + ", protocol " + NetRules.Protocol);

            // the host alone with the regulars, the friends stand by and see it
            if (host) { yield return PkSit(); Check(!Pk.Seats.Any(x => x.Hands.Count > 0) && _bj.CanLeave, "no cards before Deal"); yield return BjAll("near"); yield return PkPlay(() => PkTurn && Pk.Board.Count >= 3, 240, "my turn after the flop", true, true); yield return BjAll("look"); yield return Rest(1); yield return Picture("pk_seat_alone"); yield return BjAll("looked"); }
            else { PkStand(_bjMe == 2 ? -1 : 1); yield return BjAll("near"); yield return PkPlay(() => _bjHeard.ContainsKey("look"), 240, "I watch", false); yield return BjAll("look"); yield return PkPlay(() => !_bj.Busy, 20, "quiet", false); yield return Rest(1); yield return Picture("pk_behind" + _bjMe); PkBodies(); Check(Of<List<CardObj>[]>("_hole").Sum(l => l.Count) >= 4 && Of<List<CardObj>>("_board").Count >= 3, "standing by I see cards and board"); yield return BjAll("looked"); }
            // the friends sit down in the middle of the hand and see its end
            if (host) yield return BjAll("sat"); else { for (int i = 2; i < _bjMe; i++) yield return Rest(2); yield return PkSit(); Check(Pk.Seats[_bj.PlayerSeat].Player == _bjMe, "my chair is " + _bj.PlayerSeat); yield return BjAll("sat"); }
            int r0 = Pk.Round; yield return PkPlay(() => Pk.Round > r0 && PkIn && !_bj.Busy, 200, "everybody in one hand", true, true); PkBodies(); yield return PkPlay(() => Pk.Board.Count >= 3 && !_bj.Busy || Pk.Round > r0 + 1, 120, "the flop", true, true); yield return Rest(.4f); yield return Picture("pk_flop" + _bjMe);
            for (int k = 0; k < 14; k++) { int was = _pkShown, sh = _pkShow; yield return PkPlay(() => _pkShown > was && !_bj.Busy, 200, "a hand ends", true, true); if (_pkShow > sh) { yield return Rest(.4f); yield return Picture("pk_showdown" + _bjMe); break; } }

            // many hands
            yield return BjAll("fast"); PkSpeed(true); double t0 = Now; int r1 = Pk.Round, seen = _pkShown; while (Pk.Round < r1 + hands && Now < t0 + 600 && Friends.On) { int stop = Pk.Round + 12 + _bjMe; yield return PkPlay(() => Pk.Round >= stop || Pk.Round >= r1 + hands, 200, "hands to " + stop); if (_bjMe == n && Pk.Round < r1 + hands) { yield return PkPlay(() => _bj.CanLeave && !Of<bool>("_open"), 60, "free to get up"); Guest.StandUp(); yield return Rest(.5f); yield return PkSit(); } }
            Note($"{Pk.Round - r1} hands in {Now - t0:0} s, {_pkShown - seen} seen to the end; showdowns {_pkShow}, all in {_pkAllIn}, folds {_pkFolds}; looked at {_pkFrames} pictures for hidden cards"); Check(_pkShow > 3 && _pkAllIn > 0 && _pkFolds > 10, "every kind of end"); yield return BjAll("fast done"); PkSpeed(false);

            // the line of the last one is cut: in the turn of another, then in the own turn
            for (int k = 0; k < 2; k++)
            {
                yield return BjAll("cut" + k); yield return PkPlay(() => Pk.Phase <= TablePhase.Betting || PkIn, 120, "quiet", true, true); if (_bjMe == n) { yield return PkPlay(() => PkIn && !_bj.Busy && Pk.Phase == TablePhase.Turns && (k == 0 ? !PkTurn : PkTurn), 200, "cut " + k, true, true); int r = Pk.Round; Cable(); Note("line cut in " + (k == 0 ? "another's" : "my own") + " turn"); yield return Rest(1); yield return Until(() => Friends.Me.State == ClientState.In, 25, "the line is back"); yield return PkPlay(() => Pk.Round > r || Pk.Phase >= TablePhase.Running && !_bj.Busy, 120, "the hand ends for me too", true, true); }
                yield return BjAll2("cut over" + k);
            }
            // up in the middle of a hand, and down one floor or up at once
            yield return BjAll("taken"); if (_bjMe == n) { yield return PkPlay(() => PkTurn && _bj.Net.MySeat.Stake > 0, 300, "my turn with money in the pot", true, true); int was = _nShared; decimal lies = _bj.Net.MySeat.Stake, had = Session.ToBet; Guest.StandUp(); Check(lies > 0, "taken away with " + lies + " in the pot"); yield return Rest(1.5f); yield return Picture("pk_taken"); PkStand(1); int went = floor == 1 ? 2 : 1; Floors.Jump(went); yield return PkPlay2(() => _nShared == was + 1 && Friends.Me.OnTables == 0, 120, "the hand is booked once without me"); Check(Session.ToBet >= had - lies, $"wallet {had} -> {Session.ToBet}"); Floors.Jump(floor); yield return Rest(2); _bj = PkTable(floor); Check(_nShared == was + 1, "and not twice"); yield return PkSit(); }
            yield return BjAll2("taken over");

            // shared money
            yield return PkPlay(() => _bj.CanLeave && !Of<bool>("_open"), 120, "free for the pot", true, true); if (Guest.At != null) Guest.StandUp(); yield return BjAll("pot"); yield return Rest(6); yield return Until(() => Friends.Me.OnTables == 0, 60, "nothing lies"); if (host) { var r = TeamPot.Switch(true); Check(r.Ok, "shared money: " + r.Message); }
            { double e = Now + 25, ask = 0; while (Now < e && !TeamPot.In) { if (Now > ask) { ask = Now + 2; if (Session.Balance < 1000) Money_(1000); TeamPot.Join(1000); } yield return null; } } yield return Until(() => TeamPot.Hand > 0, 25, "I carry chips of the team"); yield return BjAll("pot on"); yield return PkSit(); yield return BjAll("pot sat");
            { PkSpeed(true); int r7 = Pk.Round; decimal had = TeamPot.Page.Worth, told = _pkTeam; yield return PkPlay(() => Pk.Round >= r7 + 6 || TeamPot.Hand < 1, 200, "six hands with shared money", true, true); PkSpeed(false); yield return PkPlay(() => _bj.CanLeave && !Of<bool>("_open"), 120, "free", true, true); Guest.StandUp(); yield return Until(() => Friends.Me.OnTables == 0 && _told == _shared, 60, "booked"); yield return BjAll("pot booked"); yield return Rest(3); Check(TeamPot.Page.Worth - had == _pkTeam - told && _pkTeam != told, $"shared pot {had} -> {TeamPot.Page.Worth}, all friends together won {_pkTeam - told}"); }
            yield return BjAll("pot off"); if (host) { yield return Rest(8); var r = TeamPot.Switch(false); Check(r.Ok, "everybody for himself: " + r.Message); } yield return Until(() => TeamPot.Hand == 0, 40, "the chips are back"); yield return Rest(2);
            if (_nTold != _nShared || _told != _shared) { foreach (string b in _book) Debug.Log("BOOKED " + b); Bad($"the host settled {_nTold} rounds for {_told}, here {_nShared} for {_shared}"); } else Note($"{_nTold} rounds, {_told}: the host's bookings and mine are the same"); Check(Friends.Me.Balance == Session.ToBet, $"host reckons {Friends.Me.Balance}, I have {Session.ToBet}"); Check(_pkPeeks == 0, $"no hidden card known in {_pkFrames} pictures"); yield return BjAll("end"); yield return Rest(host ? 4 : 0); Friends.Stop();
        }
        /// <summary>As BjAll, but who waits goes on playing: the others at the table need it.</summary>
        private static IEnumerator BjAll2(string word) { int n = Friends.Me.Players.Count; if (!_bjHeard.ContainsKey(word)) _bjHeard[word] = new HashSet<int>(); double again = 0; yield return PkPlay(() => { if (Now > again && Friends.Me.State == ClientState.In) { again = Now + 2; Friends.Me.Chat(word); } return _bjHeard[word].Count(x => x != _bjMe) >= n - 1; }, 300, "everybody: " + word, true, true); Friends.Me.Chat(word); }
        private static IEnumerator PkPlay2(Func<bool> until, float most, string name) { double end = Now + most; while (Now < end && !until()) yield return null; Check(until(), name); }

        /// <summary>Host on the second floor, friend on the first: two tables at the same time, and nobody sees the other one's.</summary>
        private static IEnumerator PokerApart(bool host, int hands, int port)
        {
            yield return PkIn_(host, port); if (!Friends.On) yield break; if (host) Floors.Jump(2); yield return Rest(2); _bj = PkTable(host ? 2 : 1); yield return PkSit(); yield return BjAll("sat"); double t0 = Now; int r0 = Pk.Round; yield return PkPlay(() => _pkShown >= hands && !_bj.Busy, 400, hands + " hands"); Check(Pk.Seats.Count(x => x.Bot) == 5, "five regulars with me"); Check(Pk.Seats.Count(x => x.Player != 0) == 1, "my friend is not at this table"); yield return Picture("pks" + _bjMe); Note($"{(Now - t0) / Math.Max(1, Pk.Round - r0):0.0} s a hand");
            yield return BjAll2("done"); yield return PkPlay(() => _bj.CanLeave && !Of<bool>("_open"), 120, "free", true, true); Guest.StandUp(); yield return Until(() => Friends.Me.OnTables == 0 && _nTold == _nShared, 60, "booked"); yield return Rest(1);
            // now together upstairs: the friend comes and sits down there
            if (!host) { Floors.Jump(2); yield return Rest(2); _bj = PkTable(2); } yield return PkSit(); yield return BjAll("up sat"); int was = _pkShown; yield return PkPlay(() => _pkShown >= was + 2 && !_bj.Busy, 300, "two hands together upstairs", true, true); yield return BjAll2("up done"); yield return PkPlay(() => _bj.CanLeave && !Of<bool>("_open"), 120, "free", true, true); Guest.StandUp(); yield return Until(() => Friends.Me.OnTables == 0 && _nTold == _nShared, 60, "booked upstairs"); Check(Friends.Me.Balance == Session.ToBet, $"host reckons {Friends.Me.Balance}, I have {Session.ToBet}"); Check(_pkPeeks == 0, "no hidden card known"); yield return BjAll("end"); yield return Rest(host ? 4 : 0); Friends.Stop();
        }
    }
}
