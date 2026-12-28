using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Casino.Mob;
using Casino.Net;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>For tests of signals: what the rules do not show outside.</summary>
    public static partial class GuestMob
    {
        internal static List<MobNews> NewsOf(int player, int after) => _mob.News.Where(n => n.Player == player && n.Number > after).ToList();
        internal static int LastNews => _mob.News.Count == 0 ? 0 : _mob.News[_mob.News.Count - 1].Number;
        internal static void TestTab(int tab) { _tab = tab; _card = tab < 0 ? Card.None : Card.Journal; }
    }
    public static partial class NetTest
    {
        // the steps of the plan "signal": -Net "host,signal;join,signal" or with a third player "host,signal;join,signal;late,signal". The host leads, the others stand where the step says and report what they read.
        private static double _t0; private static IEnumerator Step_(double s) { while (Friends.On && Friends.Me.HostMs < _t0 + s * 1000) yield return null; }
        private static KeyCode Wheel => Lbc.Keys.Of(Act.Signal).Now[0];
        /// <summary>Makes a signal the way a player does: hold the key, move the mouse or press a number, let go.</summary>
        private static IEnumerator Make(Signal what, bool clear, bool mouse, string picture = "")
        {
            Ui.Robot = true; Ui.RobotMouse = new Vector2(-999, -999); yield return null; var g = Guest; float yaw = g.Yaw; decimal bets = g.At?.OnTable ?? 0; Ui.RobotHeld.Add(Wheel); Ui.RobotRight = clear; yield return null; yield return null; Check(Signs.Open, "the wheel is open");
            if (mouse) { float d = (int)what * Mathf.PI * 2 / 7; Lbc.Keys.RobotLook = new Vector2(Mathf.Sin(d), -Mathf.Cos(d)) * 5; for (int i = 0; i < 4; i++) yield return null; Lbc.Keys.RobotLook = Vector2.zero; Ui.RobotClick = true; yield return null; Ui.RobotClick = false; yield return null; Check(Signs.Picked == (int)what, "the mouse is on " + what + ", not " + Signs.Picked); }
            if (picture != "") { yield return Rest(.4f); yield return Picture(picture); } if (mouse) { Ui.RobotHeld.Clear(); yield return null; yield return null; } else { Ui.RobotKey = KeyCode.Alpha1 + (int)what; yield return null; Ui.RobotKey = KeyCode.None; yield return null; Ui.RobotHeld.Clear(); yield return null; }
            Ui.RobotRight = false; Check(!Signs.Open && Signs.Now > 0, $"signal {what} {(clear ? "clear" : "small")} is made"); Check(Mathf.Abs(Mathf.DeltaAngle(yaw, g.Yaw)) < .5f && (g.At?.OnTable ?? 0) == bets, "the wheel turns no head and bets nothing");
        }
        private static readonly List<string> _read = new List<string>();
        /// <summary>What the house told me since then, only lines about somebody's gesture.</summary>
        private static string Heard(int from) { var l = GuestMob.NewsOf(GuestMob.Me, from).Where(n => n.Icon == Icon.Eye && (n.Text.Contains(": ") || n.Text.Contains("not in your code"))).Select(n => n.Text).ToList(); return string.Join(" | ", l); }
        private static IEnumerator SignalPart(bool host, int port)
        {
            GuestMob.TestOn = true; bool late = _role == "late"; if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } yield return Until(() => GuestMob.On, 60, "the host is in"); GuestMob.TestTold(); GuestMob.Clock = 0; }
            else { yield return Rest(late ? 9 : 5); if (!late) Session.Wallet.ApplyRound(0, 20000); /* enough for the second floor */ Friends.Join("127.0.0.1", port, "secret", late ? "Mimi" : "Vance", late ? 3 : 0); yield return Until(() => GuestMob.On, 90, "the mirror is there"); }
            Encounters.SetLevel(0); if (host) { Check(!GuestMob.Mob.Teamwork, "alone nothing of the team runs"); } double wait = Now + 25; while (Now < wait && Friends.Me.Players.Count < 3) yield return null; bool three = Friends.Me.Players.Count == 3; Note("players: " + Friends.Me.Players.Count);
            // the host tells everybody when it begins, so that a slow start of one copy does no harm
            if (host) { yield return Rest(3); double t = Math.Ceiling(Friends.Me.HostMs / 1000) * 1000 + 3000; FriendsUi.Say("t0 " + t); _t0 = t; } else { yield return Until(() => FriendsUi.LastSaid.StartsWith("t0 "), 90, "the start"); _t0 = double.Parse(FriendsUi.LastSaid.Substring(3)); }
            var g = Guest; var o = World.Spawn.Pos + new Vector3(0, 0, 8); int me = GuestMob.Me; int[] ids = Friends.Me.Players.Select(p => p.Id).OrderBy(i => i).ToArray(); int second = ids[1]; void At(float x, float z, float yaw) => g.PutAt(o + new Vector3(x, 0, z), yaw);
            // one line of the table below: where the friend stands and looks, what is expected
            double at = 0; IEnumerator Try(string name, Vector3 spot, float yaw, float head, Signal what, bool clear, bool mouse, string wantSecond, string wantThird, Vector3 spot3, float yaw3, string pic = "")
            {
                double from = at; at += 8; if (host) { At(0, 0, 0); } else if (late) At(spot3.x, spot3.z, yaw3); else At(spot.x, spot.z, yaw); yield return Step_(from + 1); int n = GuestMob.LastNews; if (!host && !late && head != 0) { g.Turn(head); }
                yield return Step_(from + 2.5); if (host) { yield return Make(what, clear, mouse, pic); yield return Rest(1.2f); if (pic != "") yield return Picture(pic + "_hint"); }
                else { var a = Actors.Of(1); float t = 0; int seen = 0; while (t < 3 && Friends.On) { t += Time.deltaTime; if (a != null && a.P.SignNow > 0) seen = a.P.SignNow; yield return null; } string want = late ? wantThird : wantSecond, got = Heard(n); Check(want == "" ? got == "" : got.Contains(want), $"{name}: I read \"{got}\", expected \"{want}\""); Check(seen == Signs.IdOf(Signals.GestureOf(GuestMob.Mob.CodeOf(1).Code, what, clear)), $"{name}: the figure moves ({seen})"); if (want != "" && pic != "") yield return Picture("sees_" + _role + "_" + pic); }
            }
            string count4 = "The count is about +4.", big = "Come here and bet big.";
            yield return Try("near, looks", new Vector3(0, 0, 4), 180, 0, Signal.CountFour, false, true, count4, "", new Vector3(3, 0, 3), 45, "wheel_small"); // the third looks away
            yield return Try("near, looks away", new Vector3(0, 0, 4), 0, 0, Signal.CountFour, false, false, "", count4, new Vector3(3, 0, 3), 225);
            yield return Try("body away, head turned to it", new Vector3(0, 0, 4), 235, -55, Signal.CountFour, false, false, count4, "", new Vector3(.5f, 0, -9), 0); // the third is 9 m away
            yield return Try("small, too far", new Vector3(0, 0, 9), 180, 0, Signal.ComeBetBig, false, false, "", big, new Vector3(-4, 0, 0), 90);
            yield return Try("clear, the same place", new Vector3(0, 0, 9), 180, 0, Signal.ComeBetBig, true, true, big, big, new Vector3(.5f, 0, -9), 0, "wheel_clear");
            // a new code: the friend is outside and learns it, the third stays and does not
            double b = at; at += 14; yield return Step_(b); if (!late) { GuestMob.Do(m => m.Go(me, MobPlace.CarPark)); yield return Until(() => GuestMob.Where == MobPlace.CarPark, 6, "in the car park"); yield return Rest(1); Ui.RobotHeld.Add(Wheel); yield return null; yield return null; Check(!Signs.Open, "no wheel in the car park"); Ui.RobotHeld.Clear(); }
            yield return Step_(b + 4); if (host) { GuestMob.TestTab(4); yield return Rest(.5f); yield return Picture("team_park"); GuestMob.Do(m => m.NewCode(me)); Check(GuestMob.CodeNow == 0 || GuestMob.Mob.CodeOf(1).Code == 1, "a new code"); GuestMob.TestTab(-1); GuestMob.Pass(.01); } yield return Step_(b + 8); if (!late) { Check(GuestMob.Mob.CodeOf(me).Code == 1, "I know the new code"); GuestMob.Do(m => m.Go(me, MobPlace.Floor)); yield return Until(() => GuestMob.Where == MobPlace.Floor, 6, "back in the hall"); } else { Check(GuestMob.Mob.CodeOf(me).Old, "my code is old"); GuestMob.TestTab(4); yield return Rest(.5f); yield return Picture("team_old"); GuestMob.TestTab(-1); }
            yield return Step_(at); yield return Try("the new code", new Vector3(0, 0, 4), 180, 0, Signal.CountFour, false, false, count4, "That is not in your code.", new Vector3(3, 0, 3), 225);
            // a wall in between: the cage beside the entrance hall
            if (host) { bool wall = Signs.Blocked(new Vector3(-20, 1.6f, 0), new Vector3(-30, 1.6f, 0)); Check(wall, "the outer wall blocks"); Check(!Signs.Blocked(o + Vector3.up * 1.6f, o + new Vector3(0, 1.6f, 4)), "open floor does not"); }
            // both sit at blackjack: the wheel with the chips under it
            double c = at; at += 16; yield return Step_(c); var table = GameRoot.Stations.First(x => x.Plot.id == (host || late ? "blackjack-1" : "blackjack-2")); if (!late) { g.StandBefore(table); yield return Rest(host ? .5f : 1.5f); g.SitAt(table); } else { var p = table.Root.TransformPoint(new Vector3(0, 0, 3.4f)); g.PutAt(p, Quaternion.LookRotation(table.Root.position - p).eulerAngles.y); }
            yield return Step_(c + 5); int n0 = GuestMob.LastNews; if (!late && !host) { Ui.RobotHeld.Add(Lbc.Keys.Of(Act.LookAround).Now[0]); float to = Mathf.DeltaAngle(g.Body, Quaternion.LookRotation(Actors.Of(1).P.T.position - Actors.Me_(g)).eulerAngles.y); Lbc.Keys.RobotLook = new Vector2(Mathf.Clamp(to, -78, 78), 0); yield return null; Lbc.Keys.RobotLook = Vector2.zero; } yield return Step_(c + 7);
            if (host) { Check(g.At == table, "I sit"); yield return Make(Signal.CountSix, false, true, "wheel_table"); yield return Rest(1); yield return Picture("table_hint"); } else { yield return Rest(3.5f); yield return Picture("table_" + _role); string got = Heard(n0); if (!late) Check(got.Contains("The count is +6 or more."), "at the table: I read \"" + got + "\""); else Note("behind the dealer I read: " + got); Ui.RobotHeld.Clear(); }
            yield return Step_(at); if (g.At != null) { yield return Until(() => g.At.CanLeave, 10, "I may get up"); g.StandUp(); }
            // connection lost, then the same signal again
            double d2 = at; at += 14; yield return Step_(d2 + 1); if (!host && !late) { Cable(); yield return Rest(1); yield return Until(() => Friends.Me.State == ClientState.In, 20, "back again"); } yield return Step_(d2 + 13); yield return Try("after a lost connection", new Vector3(0, 0, 4), 180, 0, Signal.Careful, false, false, "Careful. Somebody is watching.", "That is not in your code.", new Vector3(3, 0, 3), 225);
            // a slot machine in between: taller than people
            Vector3 pa = Vector3.zero, pb = pa; string pair = ""; foreach (var x in GameRoot.Stations) foreach (var z in GameRoot.Stations) if (pair == "" && x != z && x.Plot.kind == "slot" && z.Plot.kind == "slot" && (x.Root.position - z.Root.position).magnitude < 1.2f && Vector3.Dot(x.Root.forward, z.Root.forward) < -.9f) for (float k = 1.1f; k < 2.4f && pair == ""; k += .2f) { var dir = (x.Root.position - z.Root.position).normalized; pa = x.Root.position + dir * k; pb = z.Root.position - dir * k; pa.y = pb.y = 0; if (Move.Fits(pa) && Move.Fits(pb)) pair = x.Plot.id + " and " + z.Plot.id; } Check(pair != "", "two machines back to back with room before both"); if (pair != "") { Vector3 p = pa - o, q = pb - o; float yaw = Quaternion.LookRotation(p - q).eulerAngles.y; Note($"machines {pair}, {Vector3.Distance(p, q):0.0} m between us, blocked {Signs.Blocked(pa + Vector3.up * 1.6f, pb + Vector3.up * 1.6f)}"); double s0 = at; at += 8; if (host) At(p.x, p.z, yaw + 180); else if (!late) At(q.x, q.z, yaw); yield return Step_(s0 + 1.5); int n = GuestMob.LastNews; if (host) yield return Make(Signal.CountTwo, false, false); else if (!late) { yield return Step_(s0 + 6); Check(Heard(n) == "", "behind a machine: I read \"" + Heard(n) + "\""); } yield return Step_(at); }
            // shared money: the signal works, and moves no money
            { double s0 = at; at += 26; yield return Step_(s0); if (host) TeamPot.Switch(true); yield return Until(() => TeamPot.Page.On && TeamPot.Wait == "", 8, "shared money is on"); if (!late) { Check(TeamPot.Join(500), "in the pot"); yield return Until(() => TeamPot.In && TeamPot.Hand > 0 && TeamPot.Settled, 10, "chips in the hand"); } decimal hand = TeamPot.Hand, own = Session.Balance; yield return Step_(s0 + 12); double back = at; at = s0 + 12; yield return Try("with shared money", new Vector3(0, 0, 4), 180, 0, Signal.Leave, false, false, "Leave", "", new Vector3(3, 0, 3), 45); at = back; Check(TeamPot.Hand == hand && Session.Balance == own, $"no money moved: hand {hand} -> {TeamPot.Hand}, wallet {own} -> {Session.Balance}"); if (host) { yield return Step_(s0 + 21); TeamPot.Switch(false); } yield return Until(() => !TeamPot.Page.On && !TeamPot.In, 10, "it is off"); yield return Step_(at); }
            // another floor: too far for the rules, whatever the friend looks at
            { double s0 = at; at += 75; yield return Step_(s0); if (!host && !late) yield return Lift(2); yield return Step_(s0 + 35); int n = GuestMob.LastNews; if (host) { At(0, 0, 0); yield return Make(Signal.GetOut, true, false); } else if (!late) { Check(Floors.Now == 2, "I am upstairs"); yield return Rest(3); Check(Heard(n) == "", "upstairs I read \"" + Heard(n) + "\""); yield return Lift(1); } yield return Step_(at); }
            // for fun: together at one table for an hour, small bets. Then the work: a signal that they see, then the big bet
            double e = at; at += 24; yield return Step_(e); if (host) { yield return Links(second); } yield return Step_(at); if (!host) { var ties = GuestMob.Mob.TiesOf(me).FirstOrDefault(t => t.Player == 1); Note($"the mirror says: {ties?.Strength:0.0} {ties?.Text}"); if (!late) { Check(ties != null && ties.Strength >= 35, "the link stands on my page too"); GuestMob.TestTab(4); yield return Rest(.6f); yield return Picture("team_page"); GuestMob.TestTab(-1); } }
            if (!host && !late) { Check(GuestMob.My.Talk != null, "the house talks to me"); int was = GuestMob.LastNews; Ui.RobotHeld.Add(Wheel); yield return null; yield return null; yield return null; Check(!Signs.Open, "no wheel in a talk"); Ui.RobotHeld.Clear(); GuestMob.Sign(Signal.ComeBetBig, false); yield return Rest(1); }
            yield return Rest(host ? 6 : 1); Check(GuestMob.Errors == 0, "no errors in the mob"); Friends.Stop();
        }
        /// <summary>-Net "host,signalq;join,signalq": a quiet house, nobody watches, the first code.</summary>
        private static IEnumerator Quiet(bool host, int port)
        {
            if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(5); Friends.Join("127.0.0.1", port, "secret", "Vance", 0); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count == 2 && Actors.All.Any(a => a.Player), 90, "two are here"); Encounters.SetLevel(0); Check(!GuestMob.On, "no mob"); _t0 = Math.Ceiling(Friends.Me.HostMs / 5000) * 5000 + 5000; var o = World.Spawn.Pos + new Vector3(0, 0, 8); Guest.PutAt(o + new Vector3(0, 0, host ? 0 : 4), host ? 0 : 180);
            yield return Step_(3); if (host) yield return Make(Signal.CountFour, false, false); yield return Step_(6.5); if (!host) { Check(Signs.SawLast == "CountFour", "I see and understand: " + Signs.SawLast); yield return Picture("quiet_join"); Guest.PutAt(o + new Vector3(0, 0, 4), 0); Signs.SawLast = ""; } yield return Step_(9); if (host) yield return Make(Signal.GetOut, true, false); yield return Step_(13); if (!host) Check(Signs.SawLast == "", "looking away I see nothing"); yield return Rest(host ? 3 : 0); Friends.Stop();
        }
        /// <summary>Links and what they do, in the rules of the running game with the real cameras; the minutes are given by hand.</summary>
        private static IEnumerator Links(int friend)
        {
            var m = GuestMob.Mob; int me = 1; var id = "blackjack-1"; double Tie() => m.TiesOf(me).FirstOrDefault(t => t.Player == friend)?.Strength ?? 0; Friends.Host.Where(friend, out var there);
            // where cameras see both well: the best of a few places
            float bestX = 0, bestZ = 0; double best = -1; for (float x = -12; x <= 12; x += 2) for (float z = -12; z <= 12; z += 2) { double s = Sight.Together(m.Observers, x, z, .8, 0, out _); if (s > best) { best = s; bestX = x; bestZ = z; } } Note($"seen best at {bestX}, {bestZ}: {best:0.00}, {m.Observers.Count(q => q.Kind == EyeKind.Camera)} cameras");
            void Spots() { m.Move(me, bestX, bestZ, .8, 0); m.Move(friend, bestX + 1, bestZ, .8, 0); } void Bet(int who, decimal b) { m.SetPocket(who, 5000); m.Round(who, new RoundSeen { Game = Game.Blackjack, PlotId = id, Stake = b, Returned = b, OpeningBet = b, Count = 0 }); }
            m.Sit(me, id, Game.Blackjack, 0); m.Sit(friend, id, Game.Blackjack, 0); for (int i = 0; i < 120; i++) { Spots(); m.Tick(.5); Bet(me, 10); Bet(friend, 10); } double fun = Tie(), d1 = m.Danger(me), d2 = m.Danger(friend); Check(fun > 0 && fun <= TeamBook.MostCompany && d1 < 25 && d2 < 25, $"an hour for fun: link {fun:0.0}, danger {d1:0} and {d2:0}"); yield return null;
            // the same big bet without a signal
            Spots(); Bet(friend, 200); double plain = Tie(); Check(plain <= TeamBook.MostCompany, $"a big bet without a signal: link {plain:0.0}"); for (int i = 0; i < 10; i++) { Spots(); m.Tick(.5); Bet(friend, 10); }
            double before = Tie(); int rounds = 0; for (int round = 0; round < 14 && (round < 4 || Tie() < 36); round++) { rounds++; var r = m.Signal(me, Signal.ComeBetBig, true, out var sent, new[] { new Viewer(friend, 270, false) }); double b = Tie(); Spots(); Bet(friend, 200); Note($"signal {round + 1}: seen by friends {sent.Read.Count}, by the house {sent.House:0.00} ({sent.By}), link {b:0.0} -> {Tie():0.0}"); if (round == 0) { Check(sent.Read.Contains(friend) && sent.House > 0, "the friend and the house see it"); Check(Tie() > b + 1, "the big bet after it raises the link"); } for (int i = 0; i < 10; i++) { Spots(); m.Tick(.5); Bet(friend, 10); } }
            bool Room(MobNews n) => n.Text.Contains("The camera room:") || n.Text.Contains("Two photographs") || n.Text.Contains("those two"); double tie = Tie(); Check(tie > before + 10 && tie >= 35, $"{rounds} times: link {before:0.0} -> {tie:0.0}, {m.TiesOf(me)[0].Text}"); Check(m.News.Any(Room), "the camera room says so: " + m.News.LastOrDefault(Room)?.Text); yield return null;
            // one is caught: the other feels it
            double mine = m.Danger(me), top = mine; string way = ""; for (int i = 0; i < 120 && m.Player(friend).TimesCaught == 0; i++) { Spots(); if (m.Player(friend).Talk != null) { var l = m.Answers(friend); m.Answer(friend, l[i % l.Count].Index); way += "t"; } else if (m.HuntFor(friend) != null) { m.Caught(friend); way += "h"; } else { m.Warned(friend, 15, 1, false); way += "w"; } m.Tick(.1); top = Math.Max(top, m.Danger(me)); } Check(m.Player(friend).Talk != null && !m.Signal(friend, Signal.ComeBetBig, false, out _, new[] { new Viewer(me, 0, false) }).Ok, "nobody signals while the house talks to them"); Check(m.Player(friend).TimesCaught > 0 && top > mine + 5, $"the friend is caught {m.Player(friend).TimesCaught} time ({way}): my danger {mine:0} -> {top:0}; " + m.News.LastOrDefault(n => n.Player == me && n.Icon == Icon.Eye)?.Text); yield return Rest(1); yield return Picture("caught_host");
        }
        /// <summary>-Net "host,signs": every signal on two men and two women, standing and sitting, for looking at the hands.</summary>
        private static IEnumerator SignRow()
        {
            GameRoot.Go("GuestMode"); for (int i = 0; i < 60; i++) yield return null; Encounters.SetLevel(0); var at = World.Spawn.Pos + new Vector3(0, 0, 6); string[] who = { "person_man2", "person_woman", "person_man4", "person_woman5" }; float[] turn = { 180, 180, 135, 235 }; var all = new List<Person>();
            for (int i = 0; i < 4; i++) { var p = Person.Make(who[i], null, at, 180, 100 + i); p.Drive = at + new Vector3((i - 1.5f) * .8f, 0, 0); p.DriveYaw = turn[i]; p.Gaze = Vector2.zero; all.Add(p); }
            foreach (bool sits in new[] { false, true })
            {
                foreach (var p in all) { p.Pose = sits ? Pose.Sit : Pose.Stand; p.SeatHeight = .48f; } GameRoot.FreeCam = new[] { at.x, sits ? 1.15f : 1.5f, at.z - 2.05f, 0, sits ? 3 : 4, 50f }; for (int k = 0; k < 40; k++) { foreach (var p in all) p.Tick(1 / 30f); yield return null; }
                for (int n = 1; n <= 18; n++) { foreach (var p in all) p.Sign(n); for (int k = 0; k < 45; k++) { foreach (var p in all) p.Tick(1 / 30f); yield return null; } yield return Picture($"{(sits ? "sit" : "stand")}{n:00}"); for (int k = 0; k < 66; k++) foreach (var p in all) p.Tick(1 / 30f); }
            }
            GameRoot.FreeCam = null; foreach (var p in all) p.Remove();
        }
    }
}
