using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using Casino.Core.Blackjack;
using Casino.Core.Poker;
using Casino.Mob;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// Two or three friends at one blackjack table: quick.ps1 -Net "host,bj,220;join,bj,220;join,bj,220" (bj2 = second floor, bjb and bjc = the tables with the other two rule sets, there without the part for the house; rounds instead of seconds).
    /// Every screen writes each round as it lay on its table (line CARDS); artifacts\bjwork\cards.py compares the screens.
    /// </summary>
    public static partial class NetTest
    {
        private static readonly Dictionary<string, HashSet<int>> _bjHeard = new Dictionary<string, HashSet<int>>(); private static int _bjMe, _bjShown, _bjTable; private static Station _bj;
        private static SharedBlackjack Desk => Games.Blackjack.Hosted[_bj.Plot.id];
        private static IEnumerator BjAll(string word) { int n = Friends.Me.Players.Count; double t = Now + 90, again = 0; if (!_bjHeard.ContainsKey(word)) _bjHeard[word] = new HashSet<int>(); while (Now < t && Friends.On && _bjHeard[word].Count(x => x != _bjMe) < n - 1) { if (Now > again && Friends.Me.State == ClientState.In) { again = Now + 2; Friends.Me.Chat(word); } yield return null; } if (_bjHeard[word].Count(x => x != _bjMe) < n - 1) Bad("not everybody came to: " + word); if (Friends.Me.State == ClientState.In) Friends.Me.Chat(word); }
        private static IEnumerator BjSit() { for (int i = 0; i < 6 && !(Guest.At == _bj && _bj.Net?.MySeat != null); i++) { if (Guest.At != _bj) { Guest.StandBefore(_bj); yield return Rest(.4f + .5f * _bjMe); Guest.SitAt(_bj, 0); } double t = Now + 5; while (Now < t && Guest.At == _bj && _bj.Net?.MySeat == null) yield return null; } Check(_bj.Net?.MySeat != null, "a chair at " + _bj.Plot.id); }
        /// <summary>Plays by itself until the condition holds. split = like a picture book: split, double eleven, else stand.</summary>
        private static IEnumerator BjPlay(Func<bool> until, float most, string name, bool book = false, bool act = true)
        {
            double t = Now + most; int did = -1; while (Now < t && !until())
            {
                var s = _bj.Net?.State; if (act && !_bj.Busy && _bj.Seated && s != null && Friends.Me.State == ClientState.In) { if (!book || s.Phase <= TablePhase.Betting || s.Phase == TablePhase.Result) _bj.AutoPlay(); else if (s.Choices.Count > 0 && did != s.Step) { did = s.Step; Friends.Me.Act(_bj.Plot.id, s.Choices.Contains(7) ? 7 : s.Choices.Contains(4) ? 4 : s.Choices.Contains(3) && s.Seats[s.Turn].Hands[s.TurnHand].Cards.Sum(c => BlackjackHand.BlackjackValue(Cards.Card(c))) == 11 ? 3 : 2); } }
                yield return null;
            }
            Check(until(), name);
        }
        private static int BjRound => _bj.Net?.State?.Round ?? 0; private static bool Open_ => _bj.Net?.State != null && _bj.Net.State.Phase <= TablePhase.Betting && !_bj.Busy; private static bool MyTurn_ => _bj.Net?.State != null && _bj.Net.State.Phase == TablePhase.Turns && _bj.Net.MySeat != null && _bj.Net.State.Turn == _bj.PlayerSeat;
        private static void Rig(params int[] ranks) { var g = (BlackjackGame)typeof(SharedBlackjack).GetField("_game", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Desk); if (g == null) { Bad("no game to rig"); return; } int k = 0; typeof(Shoe).GetMethod("StackForTest", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g.Shoe, new object[] { ranks.Select(r => new Card((Rank)r, (Suit)(k++ % 4))).ToArray() }); }
        private static void Speed(bool fast) { Station.Fast = fast; if (_bjMe != 1) return; Desk.BetTime = fast ? 3 : 25; Desk.TurnTime = fast ? 3 : 20; Desk.ResultTime = fast ? .7 : 5; Desk.CardTime = fast ? .02 : 1; Desk.AloneTime = fast ? .1 : 1; }

        private static IEnumerator Bj(bool host, int floor, int rounds, int port)
        {
            GuestMob.TestOn = true; Crowd.DeskOff = true; /* stacked shoes: no guests between the players */ if (host) { Session.Slot.Mob = "full"; string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(5); Friends.Join("127.0.0.1", port, "secret", "Vance", 0); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count >= 2, 90, "in the game"); if (!Friends.On) yield break; _bjMe = Friends.Me.Id; Ledger(); Friends.Me.Chatted += (who, t) => { if (!_bjHeard.TryGetValue(t, out var l)) _bjHeard[t] = l = new HashSet<int>(); l.Add(who); };
            Games.Blackjack.Shown = (id, round, cards) => { _bjShown++; Debug.Log("CARDS " + id + " " + round + " " + cards); var s = _bj.Net.State; if (s.Round != round) return; string say = string.Join("/", s.Seats.Select(x => string.Join("|", x.Hands.Select(h => string.Join(",", h.Cards))))) + "/D" + string.Join(",", s.Dealer); if (say != cards) Bad($"round {round}: here lies {cards}, the host says {say}"); };
            if (host) GuestMob.TestTold(); if (host) Application.logMessageReceived += (t, st, ty) => { if (t.StartsWith("ACT of ") && (t.Contains(": Round") || t.Contains(": Sit"))) { _bjRounds.Add(t); if (_bjRounds.Count > 3) _bjRounds.RemoveAt(0); } };
            Encounters.SetLevel(0); yield return Rest(12); int n = Friends.Me.Players.Count; Note($"number {_bjMe} of {n}"); if (floor == 2) Floors.Jump(2); yield return Rest(2); _bj = GameRoot.Stations.Where(s => s.Plot.kind == "blackjack" && World.FloorOf(s.Plot.Pos.x) + 1 == floor).OrderBy(s => s.Plot.id).ElementAt(_bjTable); Note(_bj.Plot.id + ": " + _bj.Info); if (GuestMob.On && !Friends.Remote) GuestMob.Clock = 0;

            // the host alone with two circles, a friend behind the table sees the cards
            if (host) { yield return BjSit(); yield return Until(() => Open_, 10, "the table is open"); int r0 = BjRound; yield return BjPlay(() => BjRound >= r0 + 2 && MyTurn_ && !_bj.Busy, 60, "two rounds alone", true); yield return BjAll("behind"); yield return Rest(2); yield return Picture("bj_alone_host"); yield return BjAll("seen"); yield return BjPlay(() => Open_, 40, "my round ends", true); }
            else { Guest.StandBefore(_bj); yield return BjAll("behind"); yield return Rest(2); { float side = _bjMe == 2 ? -.62f : .62f; var eye = _bj.Root.TransformPoint(new Vector3(side, 0, -1.75f)); Guest.PutAt(eye, _bj.Root.eulerAngles.y - side * 24); typeof(GuestMode).GetField("_pitch", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(Guest, 26f); } yield return Rest(.6f); yield return Picture("bj_behind" + _bjMe); var s = _bj.Net.State; Check(s != null && s.Dealer.Count >= 2 && s.Seats.Any(x => x.Hands.Count > 0), "behind the table I see the running round"); yield return BjAll("seen"); yield return BjSit(); yield return Until(() => Open_, 60, "sat down in the middle, wait for the next round"); }
            yield return BjAll("sat"); if (host) Rig(Enumerable.Repeat(8, n).Append(6).Concat(Enumerable.Repeat(8, n)).Append(10).Concat(Enumerable.Range(0, n).SelectMany(_ => new[] { 8, 9, 3, 10, 5 })).Append(10).Append(10).ToArray());
            yield return BjAll("rigged"); int r1 = BjRound, shown1 = _bjShown; yield return BjPlay(() => BjRound > r1 && _bj.Net.State.Phase == TablePhase.Turns && !_bj.Busy, 60, "everybody has eights", true); yield return Rest(.3f); yield return Picture("bj_first_turn" + _bjMe); yield return BjPlay(() => _bj.Net.State.Turn != _bj.Net.State.Seats.FindIndex(x => x.Player != 0) && !_bj.Busy, 60, "the first one is done", true); yield return Picture("bj_next_turn" + _bjMe); if (_bjMe == 1) { var shows = typeof(Games.Blackjack).GetField("_showCount", BindingFlags.NonPublic | BindingFlags.Instance); shows.SetValue(_bj, true); yield return Rest(.3f); yield return Picture("bj_count"); shows.SetValue(_bj, false); }
            yield return BjPlay(() => _bjShown > shown1 && !_bj.Busy, 90, "the round ends", true); Check(_bj.Net.State.Seats.Where(x => x.Player != 0).All(x => x.Hands.Count == 3), "three hands each"); yield return Picture("bj_result" + _bjMe); yield return BjPlay(() => Open_, 20, "next round", true);

            // time runs out: the last one does nothing
            if (host) Desk.TurnTime = 4; yield return BjAll("slow"); int r2 = BjRound; bool asleep = _bjMe == n; int stood = 0; if (host) Rig(Enumerable.Repeat(10, n).Append(6).Concat(Enumerable.Repeat(4, n)).Append(10).ToArray()); yield return BjAll("slow go"); yield return BjPlay(() => BjRound > r2 && _bj.Net.State.Phase == TablePhase.Turns, 60, "cards for the slow one"); if (asleep) { yield return Until(() => _bj.Net.State.Phase >= TablePhase.Running, 60, "the round goes on without my answer"); stood = _bj.Net.MySeat?.Did ?? 0; Check(stood == SharedBlackjack.Stand, "I stood: " + stood); } yield return BjPlay(() => BjRound > r2 && Open_, 60, "the slow round is over");

            // fast rounds, one gets up and sits down again and again
            yield return BjAll("fast"); Speed(true); if (host) Desk.Shuffle(); double t0 = Now; int r3 = BjRound, seen = _bjShown; bool walker = _bjMe == n; while (BjRound < r3 + rounds && Now < t0 + 400 && Friends.On) { int stop = BjRound + 25 + _bjMe; yield return BjPlay(() => BjRound >= stop || BjRound >= r3 + rounds, 90, "fast rounds to " + stop); if (walker && BjRound < r3 + rounds) { yield return BjPlay(() => _bj.CanLeave, 20, "free to get up"); Guest.StandUp(); yield return Rest(.5f); yield return BjSit(); } } Note($"{BjRound - r3} fast rounds in {Now - t0:0} s, {_bjShown - seen} seen to the end"); yield return BjAll("fast done"); Speed(false); yield return BjPlay(() => Open_ && Friends.Me.OnTables == 0 || _bj.Net.MySeat?.Bets.Count > 0 && Open_, 60, "quiet again");

            // the line of the last one is cut: in the turn of another, then in the own turn
            for (int k = 0; k < 2; k++) { yield return BjAll("cut" + k); int r4 = BjRound; if (host) Rig(Enumerable.Repeat(10, n).Append(6).Concat(Enumerable.Repeat(4, n)).Append(10).ToArray()); yield return BjAll("cut go" + k); if (_bjMe == n) { yield return BjPlay(() => BjRound > r4 && _bj.Net.State.Phase == TablePhase.Turns && !_bj.Busy && (k == 0 ? !MyTurn_ : MyTurn_), 60, "cut " + k, false); Cable(); Note("line cut in " + (k == 0 ? "another's" : "my own") + " turn"); yield return Rest(1); yield return Until(() => Friends.Me.State == ClientState.In, 25, "the line is back"); } else yield return BjPlay(() => BjRound > r4 && _bj.Net.State.Phase == TablePhase.Turns, 60, "cards"); if (_bjMe != n) yield return Rest(k == 0 ? 2.5f : 0); yield return BjPlay(() => BjRound > r4 && Open_, 60, "the round is over " + k); }

            // taken away in the middle of a hand
            yield return BjAll("taken"); { int r5 = BjRound; if (host) Rig(Enumerable.Repeat(10, n).Append(6).Concat(Enumerable.Repeat(4, n)).Append(10).ToArray()); yield return BjAll("taken go"); if (_bjMe == n) { yield return BjPlay(() => MyTurn_ && !_bj.Busy, 60, "my turn"); int was = _nShared; decimal lies = Friends.Me.OnTables; Guest.StandUp(); Check(lies > 0, "taken away with " + lies + " on the table"); yield return Until(() => _nShared == was + 1 && Friends.Me.OnTables == 0, 25, "the hand is booked once without me"); yield return BjSit(); } else yield return BjPlay(() => BjRound > r5 && Open_, 60, "the round went on"); }

            // the big player comes to a good shoe: small steady host, then a friend bets big at once
            yield return BjAll("team"); if (_bjMe != 1 && _bj.CanLeave) { yield return BjPlay(() => _bj.CanLeave, 30, "free"); Guest.StandUp(); } yield return BjAll("team go"); if (_bjTable > 0) yield return BjAll("other rules"); else if (host && GuestMob.On)
            {
                var m = GuestMob.Mob; Check(m.Teamwork, "teamwork is on"); GuestMob.Clock = 0; Speed(true); Desk.Shuffle(); double tc() => Games.Blackjack.TrueNow(_bj) ?? 0; for (int i = 0; i < 9; i++) { m.Tick(1); yield return null; } double end = Now + 200; int least = BjRound + 8; bool good() => tc() >= 2.5 && BjRound >= least && Open_; while (Now < end && !good()) { var s = _bj.Net.State; if (!_bj.Busy && s != null) { if (s.Phase <= TablePhase.Betting) { if (Games.Blackjack.TestBet(_bj, 5)) { } } else _bj.AutoPlay(); } yield return null; } Check(good(), $"a good shoe: {tc():0.0}"); Speed(false); double was = m.TiesOf(1).FirstOrDefault(x => x.Player == 2)?.Strength ?? 0; yield return BjAll("hot"); yield return Until(() => _bj.Net.State.Seats.Count(x => x.Player != 0) > 1, 30, "the friend sits down"); int r6 = BjRound; Games.Blackjack.TestBet(_bj, 5);
                yield return BjPlay(() => BjRound > r6 && _bj.Net.State.Phase == TablePhase.Result && !_bj.Busy, 90, "the hot round", true); yield return BjAll("hot done"); yield return Rest(2); var p = m.Player(2); var tie = m.TiesOf(1).FirstOrDefault(x => x.Player == 2); Note($"tie before {was:0.0}, after {tie?.Strength ?? 0:0.0}; the rounds the house knows: {string.Join(" ", _bjRounds)}"); Check(_bjRounds.Any(x => x.StartsWith("ACT of 2") && x.Contains("200")), "the house saw the friend's big bet with its count"); GuestMob.Clock = 1;
            }
            else if (GuestMob.On) { while (!_bjHeard.ContainsKey("hot") && Now < t0 + 900) yield return null; if (_bjMe == 2) { yield return BjSit(); yield return Until(() => Open_, 30, "open"); double c = Games.Blackjack.TrueNow(_bj) ?? -99; Check(c >= 2, $"the count says {c:0.0} when I sit down"); int r6 = BjRound; Games.Blackjack.TestBet(_bj, 200); yield return BjAll("hot"); yield return BjPlay(() => BjRound > r6 && _bj.Net.State.Phase == TablePhase.Result && !_bj.Busy, 90, "my big bet", true); } else yield return BjAll("hot"); yield return BjAll("hot done"); }
            else yield return BjAll("nobody watches");

            // the same with shared money
            yield return BjAll("pot"); yield return BjPlay(() => _bj.CanLeave || Guest.At == null, 60, "free for the pot"); if (Guest.At != null) Guest.StandUp(); yield return Rest(6); yield return Until(() => Friends.Me.OnTables == 0, 20, "nothing lies"); if (host) { var r = TeamPot.Switch(true); Check(r.Ok, "shared money: " + r.Message); } { double e = Now + 25, ask = 0; while (Now < e && !TeamPot.In) { if (Now > ask) { ask = Now + 2; TeamPot.Join(1000); } yield return null; } } yield return Until(() => TeamPot.Hand > 0, 25, "I carry chips of the team"); yield return BjAll("pot on"); yield return BjSit(); yield return BjAll("pot sat"); { Speed(true); if (host) Desk.Shuffle(); int r7 = BjRound; decimal had = TeamPot.Hand, told = _told, own = Session.Balance; yield return BjPlay(() => BjRound >= r7 + 40, 120, "forty rounds with shared money"); Speed(false); yield return BjPlay(() => _bj.CanLeave, 60, "free"); Guest.StandUp(); yield return Until(() => Friends.Me.OnTables == 0 && _told == _shared, 25, "booked"); yield return Rest(2); Check(TeamPot.Hand - had == _told - told, $"team chips {had} -> {TeamPot.Hand}, the host settled {_told - told}"); }
            yield return BjAll("pot off"); if (host) { yield return Rest(2); var r = TeamPot.Switch(false); Check(r.Ok, "everybody for himself: " + r.Message); } yield return Until(() => TeamPot.Hand == 0, 25, "the chips are back"); yield return Rest(2);
            if (_nTold != _nShared || _told != _shared) { foreach (string b in _book) Debug.Log("BOOKED " + b); Bad($"the host settled {_nTold} rounds for {_told}, here {_nShared} for {_shared}"); } else Note($"{_nTold} rounds, {_told}: the host's bookings and mine are the same"); Check(Friends.Me.Balance == Session.ToBet, $"host reckons {Friends.Me.Balance}, I have {Session.ToBet}"); yield return BjAll("end"); yield return Rest(host ? 4 : 0); Friends.Stop();
        }
        private static readonly List<string> _bjRounds = new List<string>();
    }
}
