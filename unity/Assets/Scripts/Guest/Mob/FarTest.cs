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
    /// <summary>Friends in one story, over 127.0.0.1: tools\quick.ps1 -Net "host,far,150;join,far,110" (or "host,far:story,150;join,far:story,40;late,far:story,60" for three).
    /// Parts: far:story, far:floors, far:talk, or one step: far:ride, both, follow, cut, limit, guard, reply, bribe, fight. Without a name all of them. The seconds are for the story only.</summary>
    public static partial class NetTest
    {
        private static IEnumerator Until(Func<bool> what, float most, string name) { double t = Now + most; while (Now < t && !what()) yield return null; if (!what()) Bad("waited in vain for: " + name); else if (GameRoot.Testing) Note($"{name}: after {most - (t - Now):0.0} s"); }
        private static double _talkAt; /// <summary>Friend: somebody of the house may come for a talk at any time. Until it is answered the page holds everything else, as for a player.</summary>
        private static bool Answer() { if (Friends.Hosting || !GuestMob.On || GuestMob.My.Talk == null) return false; if (Now > _talkAt) { _talkAt = Now + 1.5; var l = GuestMob.Mob.Answers(GuestMob.Me); int k = 0; foreach (var o in l) if (o.Tone.ToString() != "Pay") { k = o.Index; break; } /* one that costs nothing, or the check of the money below sees a payment */ Note("somebody of the house talks to me, I answer"); GuestMob.Do(m => m.Answer(GuestMob.Me, k)); } return true; }
        private static IEnumerator Rest(float s) { double t = Now + s; while (Now < t) yield return null; }
        private static void Cable() { var line = typeof(NetClient).GetField("_link", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(Friends.Me); line.GetType().GetMethod("Close").Invoke(line, new object[] { "test" }); }
        private static decimal Own => Session.Balance + (GuestMob.On ? GuestMob.My.Boot : 0);
        private static IEnumerator Far(string what, bool host, float seconds, int port)
        {
            GuestMob.TestOn = true; decimal start = Session.Balance; var steps = _role == "late" ? new string[0] : Steps(what); bool story = what == "" || what == "story"; if (!story && steps.Length == 0) { Bad("no such part: " + what); yield break; } double end = Now + seconds; if (host) PotMoney(steps);
            if (host)
            {
                string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } yield return Until(() => GuestMob.On, 40, "host is in"); if (Friends.Me.Id != 1) Bad("the host is not player 1"); GuestMob.Clock = 6; ((GuestMode)GameRoot.Mode).Put(new Vector3(0, 0, 0), 180); /* far from the friends, who begin at the door */
                if (steps.Length > 0) { yield return FarSteps(true, steps); end = Now + seconds; } if (!story) { yield return Until(() => GuestMob.Mob.Players.Count == 1, 60, "the friend has gone home"); if (Session.Balance != start + Purse.Total + _farWon) Bad($"money of the host: {start} + {Purse.Total} + rounds {_farWon} is not {Session.Balance}"); if (GuestMob.Errors > 0) Bad("errors in the mob"); yield break; }
                yield return Until(() => GuestMob.Mob.Players.Count > 1, 90, "a friend is in the story"); Friends.ResetCost(); bool hunted = false, started = false, caught = false; int most = 0; float danger = 0; double t0 = Now; long b0 = 0; bool pic = false, sent = false; int warned = 0, visited = 0; double sentAt = 0;
                while (Now < end)
                {
                    yield return null; if (!GuestMob.On) { Bad("the host lost the mob"); break; } var m = GuestMob.Mob; most = Math.Max(most, m.Players.Count); started |= m.Story.On; foreach (var p in m.Players) if (p.Number != 1) { hunted |= m.HuntFor(p.Number) != null; caught |= p.TimesCaught > 0; danger = Mathf.Max(danger, (float)m.Danger(p.Number)); }
                    if (Guards.FarWarnings >= warned && Now - t0 > 12) { sent = false; var f = m.Players.FirstOrDefault(p => p.Number > warned + 1 && p.Place == MobPlace.Floor); if (f != null) sent = Guards.FarCome(f.Number, Crowd.Everybody.FirstOrDefault(c => Crowd.JobOf(c) == "guest" && c.P.Go != null && GuestMob.At(f.Number, out var near) && (c.P.T.position - near).magnitude < 9)); if (sent) { warned++; visited = f.Number; sentAt = Now; } } else if (Guards.FarWarnings < warned && Now > sentAt + 10 && !Guards.FarBusy(visited) && m.Players.Any(p => p.Number == visited && p.Place == MobPlace.Floor)) { sentAt = Now; Guards.FarCome(visited, null); /* the friend went to the car before the guard was there */ } if (hunted && !pic) { pic = true; yield return Picture("far_host_hunt"); } b0 = GuestMob.StateBytes; if (most > 1 && m.Players.Count == 1 && Friends.Me.Players.Count == 1) break;
                }
                var g = GuestMob.Mob; double secs = Now - t0; Note($"players at most {most}, story {started}, friend hunted {hunted}, caught {caught}, friend's danger {danger:0}, my own {g.Danger(1):0}; acts {GuestMob.ActsDone} done, {GuestMob.ActsRefused} refused"); Note($"state {b0 / 1024.0 / secs:0.0} KB a second in {GuestMob.States / secs:0.0} pictures, worked out beside the game in at most {GuestMob.SnapMs:0.0} ms; net {Friends.Cost / Math.Max(1, Friends.Frames):0.00} ms a picture, worst {Friends.CostWorst:0.0}");
                if (!started) Bad("the story never began"); if (!hunted && !caught) Bad("nobody hunted the friend"); if (g.Danger(1) > 25) Bad("the host is blamed for the friend: " + g.Danger(1)); if (Guards.FarWarnings == 0) Bad("no friend was warned"); if (g.Players.Count != 1) Bad("friends stay in the story: " + g.Players.Count); if (Session.Balance != start + Purse.Total) Bad($"money of the host: {start} + {Purse.Total} is not {Session.Balance}"); if (GuestMob.Errors > 0) Bad("errors in the mob"); yield break;
            }
            yield return Rest(_role == "late" ? 45 : 6); if (steps.Length > 0 && !PotMoney(steps) && Session.Balance < 1250000) Session.Wallet.ApplyRound(0, 1250000 - Session.Balance); /* floor 2 costs 10,000 */ Friends.Join("127.0.0.1", port, "secret", _role == "late" ? "Mimi" : "Vance", _role == "late" ? 3 : 0); yield return Until(() => GuestMob.On, 60, "the mirror is there"); if (!GuestMob.On) yield break; int me = GuestMob.Me; Session.Slot.State.TryGetValue("mob", out var mineBefore); if (me < 2 || me != Friends.Me.Id) Bad("my number is " + me); if (steps.Length > 0) { yield return FarSteps(false, steps); end = Now + seconds; } if (!story) { yield return Home(mineBefore); yield break; } start = Session.Balance + 0; decimal booked = Purse.Total;
            void Even(string at) { decimal a = start + Purse.Total - booked; if (Session.Balance != a) Bad($"{at}: wallet {Session.Balance}, booked {a}"); }
            // the story, begun by one, for all
            if (!GuestMob.Mob.Story.On) { GuestMob.StartStory(); } yield return Until(() => GuestMob.Mob.Story.On, 6, "the story runs for me"); yield return Rest(1); yield return Picture("far_" + _role + "_floor");
            // the car: money in, clothes, money out
            for (double t = Now + 60; Now < t && Answer();) yield return null;
            decimal own = Own; GuestMob.Do(m => m.Go(me, MobPlace.CarPark)); GuestMob.Do(m => m.Go(me, MobPlace.Car)); yield return Until(() => GuestMob.Where == MobPlace.Car, 6, "at the car"); GuestMob.Do(m => m.ToBoot(me, 1000)); yield return Until(() => GuestMob.My.Boot == 1000, 6, "money in the boot"); if (Own != own) Bad($"money changed: {own} -> {Own}"); yield return Picture("far_" + _role + "_car");
            var item = Disguises.All.First(i => i.Price > 0 && i.Price < 500); GuestMob.Do(m => m.Buy(me, item.Id)); yield return Until(() => GuestMob.My.Wardrobe.Contains(item.Id), 6, "bought " + item.Id); yield return Rest(1); if (Own != own - item.Price) Bad($"after buying for {item.Price}: {own} -> {Own}"); GuestMob.Do(m => m.FromBoot(me, 300)); GuestMob.Do(m => m.FromBoot(me, 99999999)); yield return Rest(2); if (Own != own - item.Price) Bad($"after taking money: {Own}"); Even("car");
            GuestMob.Do(m => m.Go(me, MobPlace.CarPark)); GuestMob.Do(m => m.Go(me, MobPlace.Floor)); yield return Until(() => GuestMob.Where == MobPlace.Floor, 6, "back on the floor");
            // a guard comes to me, I read it and answer, the warning is mine
            yield return Until(() => GuestMob.GuardWaits, 60, "a guard asks me"); yield return Rest(.5f); yield return Picture("far_" + _role + "_guard"); double bar = GuestMob.Mob.Danger(me); GuestMob.GuardSay(Manner.Cheeky); yield return Until(() => GuestMob.Mob.Danger(me) > bar + 3, 8, "the warning moves my bar");
            // trouble until they come
            double before = GuestMob.Mob.Danger(me); int caughtB = GuestMob.My.TimesCaught; for (int i = 0; i < 160 && !GuestMob.Hunted && GuestMob.My.Talk == null; i++) { int k = i; GuestMob.Do(m => { m.Do(me, Wicked[k % Wicked.Length], 2); return 0; }); /* the same deed again and again counts less */ yield return Rest(.5f); } yield return Until(() => GuestMob.Hunted || GuestMob.My.Talk != null || GuestMob.My.TimesCaught > caughtB, 40, $"they come for me (danger {before:0} -> {GuestMob.Mob.Danger(me):0})"); yield return Picture("far_" + _role + "_hunted");
            // the cable is pulled in the middle of it
            Cable(); yield return Rest(1); yield return Until(() => Friends.Me != null && Friends.Me.State == ClientState.In, 20, "back after a lost connection"); int s0 = GuestMob.Swaps; yield return Until(() => GuestMob.Swaps > s0, 6, "news after coming back");
            yield return Until(() => GuestMob.My.Talk != null, 60, "caught, and somebody talks to me"); yield return Rest(1); yield return Picture("far_" + _role + "_talk"); int said = 0; for (int i = 0; i < 25 && GuestMob.My.Talk != null; i++) { int n = GuestMob.My.Talk.GetHashCode(); var l = GuestMob.Mob.Answers(me); if (l.Count == 0) { Bad("no answers in the talk"); break; } GuestMob.Do(m => m.Answer(me, 0)); said++; int was = GuestMob.Swaps; yield return Until(() => GuestMob.Swaps > was + 1, 5, "an answer counts"); }
            if (GuestMob.My.Talk != null) Bad("the talk never ends"); Even("after the talk"); Note($"answers {said}, {GuestMob.Overheard} sentences of others heard, the last \"{GuestMob.LastSaid}\", slowest answer of the host {GuestMob.SlowestAct:0.00} s, danger {GuestMob.Mob.Danger(me):0}, place {GuestMob.Where}, wallet {Session.Balance}, car {GuestMob.My.Boot}");
            while (Now < end) yield return null; yield return Home(mineBefore);
        }
        private static IEnumerator Home(string mineBefore)
        {
            if (_potOver) yield break; decimal boot = GuestMob.My.Boot, had = Session.Balance; Friends.Stop(); GameRoot.Go("MenuMode"); yield return Rest(1); if (Session.Balance != had + boot) Bad($"going home: wallet {had}, car {boot}, now {Session.Balance}"); else Note($"home with {Session.Balance}, {boot} of it from the car"); Session.Slot.State.TryGetValue("mob", out var mineAfter); if (mineAfter != mineBefore) Bad("the host's story got into my save"); if (Mayhem.Local != 1) Bad("my number stayed " + Mayhem.Local); if (GuestMob.Errors > 0) Bad("errors in the mob");
        }

        // ---- floors and encounters, step by step: both copies do the same step at the same time and wait for each other with written words

        private static readonly string[] FloorSteps = { "ride", "both", "follow", "cut", "limit", "guard", "third" }, TalkSteps = { "reply", "bribe", "fight", "page" }, PauseSteps = { "page", "fightwait", "fightout" }, JumpSteps = { "jump" }; /* the last ones only by name: after many fights the house comes for the friend first */ private static int _farWho, _farRounds; private static decimal _farWon;
        private static readonly HashSet<string> _farHeard = new HashSet<string>(), _farPassed = new HashSet<string>(); private static readonly Dictionary<string, decimal> _farNum = new Dictionary<string, decimal>();
        private static string[] Steps(string what) => what.StartsWith("mend") ? what == "mend" ? MendSteps : what.Split('+') : what == "" ? FloorSteps.Concat(TalkSteps).ToArray() : what == "floors" ? FloorSteps : what.Contains("+") ? FloorSteps.Concat(TalkSteps).Union(PauseSteps).Where(s => what.Split('+').Contains(s)).ToArray() : what == "talk" ? TalkSteps : what == "pot" ? PotSteps : what == "pothome" || PotSteps.Contains(what) ? new[] { what } : FloorSteps.Concat(TalkSteps).Concat(JumpSteps).Where(s => s == what).ToArray();
        private static void Check(bool ok, string what) { if (ok) Note("ok: " + what); else Bad(what); }
        private static GuestMode Guest => (GuestMode)GameRoot.Mode;
        private static int Level(Vector3 p) => World.FloorOf(p.x) + 1;
        /// <summary>People of the house whom this copy draws on that floor, as figures of the host.</summary>
        private static int Seen(int floor) => Actors.All.Count(a => !a.Player && a.P.Go != null && Level(a.P.T.position) == floor);
        private static bool SeesPlayer(int floor) => Actors.All.Any(a => a.Player && a.P.Go != null && Level(a.P.T.position) == floor);
        private static List<Station> Shareds(int floor) => GameRoot.Stations.Where(s => s is ISharedGame && World.FloorOf(s.Plot.Pos.x) + 1 == floor).ToList();
        private static int Book(string at) { int lift = Floors.FloorOfFriend(_farWho), mob = GuestMob.Mob.Floors.FloorOf(_farWho).Number; if (lift != mob) Bad($"{at}: the lift book says floor {lift}, the mob says {mob}"); return lift; }
        private static void Listen2()
        {
            _farHeard.Clear(); _farPassed.Clear(); _farNum.Clear(); _farRounds = 0; _farWon = 0; Session.RoundDone += (staked, back, _) => { _farRounds++; if (TeamPot.In) _potWon += back - staked; else _farWon += back - staked; }; Ears();
        }
        /// <summary>Hears the other one; again after joining a second time.</summary>
        private static void Ears()
        {
            Friends.Me.Chatted += (who, t) => { if (who == Friends.Me.Id) return; var f = t.Split(' '); if (f.Length == 3 && f[0] == "num") _farNum[f[1]] = decimal.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture); else if (t.StartsWith("re ")) _farHeard.Add(t.Substring(3)); else { _farHeard.Add(t); if (_farPassed.Contains(t)) Friends.Me.Chat("re " + t); /* the other one still waits: my word came before it could hear */ } };
        }
        private static void Say(string name, decimal n) => Friends.Me.Chat("num " + name + " " + n.ToString(System.Globalization.CultureInfo.InvariantCulture));
        /// <summary>Goes on when both have come to this place.</summary>
        private static IEnumerator Meet(string word)
        {
            double t = Now + 120, again = 0; bool said = false; /* the host drops chat that comes too fast: my word counts when it comes back to me */ var me = Friends.Me; void Echo(int who, string w) { if (who == me.Id && w == word) said = true; } void No(string why) { if (!said) Note($"{word}: {why}"); } if (me == null) { Bad("no friends at: " + word); yield break; } me.Chatted += Echo; me.Denied += No;
            while (Now < t && Friends.On && !(said && _farHeard.Contains(word))) { if (Now > again && Friends.Me.State == ClientState.In) { again = Now + 2.5; Friends.Me.Chat(word); } yield return null; } me.Chatted -= Echo; me.Denied -= No;
            if (!_farHeard.Contains(word)) Bad("the other one never came to: " + word); _farPassed.Add(word);
        }
        private static IEnumerator Lift(int to, float z = 1.4f)
        {
            var g = Guest; if (Floors.Now == to) yield break; g.Set(Floors.LiftAt(z), Floors.LiftYaw); yield return Until(() => { Answer(); return Floors.Rules.Why(to) == ""; }, 45, $"floor {to} is open for me"); if (Floors.Rules.Why(to) != "") Note($"the lift to {to} says: {Floors.Rules.Why(to)}; bar {GuestMob.StageWord}{(Friends.Host != null && GuestMob.On ? $" {GuestMob.Mob.Danger(Mayhem.Local):0}, friend {GuestMob.Mob.Danger(_farWho):0} {GuestMob.Mob.StageOf(_farWho)}" : "")}, own {HouseRules.OwnMoney}, best {HouseRules.Highest}, guard {Guards.Busy}, talk {Encounters.Holds}, house talks {GuestMob.On && GuestMob.My.Talk != null}, rule: {(GuestMob.On ? GuestMob.CanRide(to).Message : "")}"); yield return Rest(1.5f); int asked = 0;
            for (double t = Now + 25; Now < t && !Floors.Riding && Floors.Now != to; asked++) { Floors.Go(to); yield return Rest(1); } if (asked > 1) Note($"asked {asked} times for floor {to}"); yield return Until(() => Floors.Now == to && !Floors.Riding, 60, "arrived on floor " + to); Check(Level(g.Feet) == to && Floors.Cabin(g.Feet), $"in the lift of floor {to}, at {g.Feet}");
        }
        private static IEnumerator SitDown(Station s) { Guest.StandBefore(s); yield return Rest(.5f); Guest.SitAt(s, 0); yield return Until(() => Guest.At == s && s.Net?.MySeat != null, 10, "a chair at " + s.Plot.id); }
        private static IEnumerator GetUp() { yield return Until(() => Guest.At == null || Guest.At.CanLeave, 90, "free to get up"); Guest.StandUp(); yield return Until(() => Friends.Me.OnTables == 0, 20, "no money left on a table"); }

        private static IEnumerator FarSteps(bool host, string[] steps)
        {
            Listen2(); if (host) Encounters.SetLevel(0); /* no encounter by itself */ yield return Until(() => Friends.Me.Players.Count > 1, 90, "two players are here"); _farWho = Friends.Me.Players.Where(p => p.Id != Friends.Me.Id).Select(p => p.Id).FirstOrDefault(); if (host) yield return Until(() => GuestMob.Mob.Players.Any(p => p.Number == _farWho), 30, "the friend is in the story"); decimal had = Session.Balance, purse = Purse.Total;
            foreach (string s in steps)
            {
                yield return Meet("begin " + s); Note("---- " + s); double t0 = Now; int given = Floors.RidesGiven, refused = Floors.RidesRefused; decimal booked = Purse.Total; if (Floors.Now != 1) yield return Lift(1); if (host) Guest.Put(Vector3.zero, 180); /* out of the cabin, or the next ride takes me along */ yield return Meet("ready " + s);
                yield return s == "ride" ? StepRide(host) : s == "both" ? StepBoth(host) : s == "follow" ? StepFollow(host) : s == "cut" ? StepCut(host) : s == "limit" ? StepLimit(host) : s == "guard" ? StepGuard(host) : s == "third" ? StepThird(host) : s == "jump" ? StepJump(host) : s.StartsWith("pot") ? StepPot(host, s) : s.StartsWith("mend") ? StepMend(host, s) : StepTalk(host, s);
                if (_potOver) yield break;
                // money on both sides, after everything that was on the way has arrived
                if (Session.Balance != had + Purse.Total - purse + _farWon) Bad($"{s}: my wallet {Session.Balance} is not {had} + bookings {Purse.Total - purse} + rounds {_farWon}"); if (FloorSteps.Contains(s) && Purse.Total != booked) Bad($"{s}: the house moved {Purse.Total - booked} of my money, and nobody bought or paid anything (a round booked twice?)");
                if (host) { yield return Until(() => _farNum.TryGetValue("wallet", out var w) && Friends.Host.AccountOf(_farWho)?.Balance == w, 20, "the friend's wallet is what the host reckons"); Note($"{s}: friend's wallet {(_farNum.TryGetValue("wallet", out var w2) ? w2 : -1)}, host reckons {Friends.Host.AccountOf(_farWho)?.Balance}; rides {Floors.RidesGiven - given} given, {Floors.RidesRefused - refused} refused; {Now - t0:0} s"); }
                else for (double t = Now + 30, again = 0; Now < t && !_farHeard.Contains("sum " + s); ) { if (Now > again) { again = Now + 2.5; Say("wallet", Session.ToBet); } yield return null; }
                yield return Meet("sum " + s); _farNum.Clear();
            }
            if (!host) { Guest.Put(World.Spawn.Pos, Guest.Yaw); yield break; } Encounters.SetLevel(2); if (Floors.OtherFrames > 0) Check(Floors.OtherMs / Floors.OtherFrames <= 1, $"the second floor costs {Floors.OtherMs / Floors.OtherFrames:0.00} ms a picture (goal 1), worst {Floors.OtherWorst:0.0}, {Floors.OtherFrames} pictures"); foreach (string e in Encounters.Engine.Errors) Bad("encounters: " + e);
        }
        /// <summary>The friend rides alone, the host stays. Everybody sees the own floor, the eyes and people upstairs come and go with the friend.</summary>
        private static IEnumerator StepRide(bool host)
        {
            int Eyes() => GuestMob.Mob.Observers.Count(o => World.FloorOf((float)o.X) == 1); if (!host)
            {
                yield return Lift(2); if (Floors.Now != 2) { foreach (string w in new[] { "up", "seen", "down", "empty" }) yield return Meet("ride " + w); yield break; } Guest.StandBefore(Shareds(2)[0]); yield return Meet("ride up"); yield return Until(() => _farNum.ContainsKey("people"), 20, "the host counts the people"); int all = _farNum.TryGetValue("people", out var n) ? (int)n : 20; yield return Until(() => Seen(2) >= all * .8f, 30, $"I see the people of floor 2, {all} at the host"); Note($"I see {Seen(2)} people on my floor, {Seen(1)} on the other"); var t = Shareds(2); yield return Until(() => t.All(s => s.Net != null && s.Net.Index >= 0), 10, "all tables upstairs are shared"); Check(t.Count > 5, t.Count + " shared tables upstairs"); Check(SeesPlayer(1) && !SeesPlayer(2), "the host is drawn on floor 1"); yield return Picture("far_ride_upstairs"); yield return Meet("ride seen"); yield return Lift(1); Check(Shareds(1).All(s => s.Net != null && s.Net.Index >= 0), "the tables of the hall are still shared"); yield return Until(() => Seen(1) >= 15, 20, "I see the people of the hall"); yield return Meet("ride down"); yield return Rest(1); yield return Meet("ride empty"); yield break;
            }
            int before = Crowd.Everybody.Count, up = 0; yield return Meet("ride up"); Check(Book("up") == 2, "the book has the friend on floor 2"); Check(Floors.Now == 1 && Level(Guest.Feet) == 1, "the host stayed on floor 1"); yield return Until(() => { if (Crowd.OtherFloor == 2) Crowd.Elsewhere(() => up = Crowd.Everybody.Count(c => c.P.Go != null && Level(c.P.T.position) == 2)); return up >= 20; }, 60, "people come to floor 2"); yield return Rest(3); Crowd.Elsewhere(() => up = Crowd.Everybody.Count); Say("people", up); Check(Crowd.Everybody.Count >= before * .7f && Crowd.Everybody.All(c => c.P.Go == null || Level(c.P.T.position) == 1), $"my people stay on floor 1: {before} -> {Crowd.Everybody.Count}, upstairs {up}"); Check(Shareds(2).Count > 5 && Shareds(2).All(s => Friends.Host.Tables.Any(t => t.Id == s.Plot.id)), Shareds(2).Count + " tables of floor 2 at the host"); yield return Until(() => Eyes() > 0, 10, "the house has eyes upstairs"); yield return Until(() => SeesPlayer(2), 10, "the friend is drawn on floor 2"); yield return Picture("far_ride_host"); yield return Meet("ride seen");
            yield return Meet("ride down"); Check(Book("down") == 1, "the book has the friend on floor 1"); yield return Until(() => Crowd.OtherFloor == 0, 45, "the people upstairs go home"); Check(Eyes() == 0, "no eyes are left upstairs: " + Eyes()); yield return Meet("ride empty");
        }
        /// <summary>The host is put on another floor at once (a saved game, thrown out) in the moment in which the floor of a friend is being built, and again while its people come.</summary>
        private static IEnumerator StepJump(bool host)
        {
            if (!host)
            {
                yield return Meet("jump go"); yield return Lift(2); yield return Meet("jump up"); yield return Meet("jump one"); yield return Lift(1); yield return Meet("jump down"); yield return Meet("jump two"); yield return Lift(2); yield return Meet("jump up again"); yield return Meet("jump done");
                Check(Floors.Now == 2 && Shareds(2).All(s => s.Net != null && s.Net.Index >= 0), "I am still upstairs, all tables shared"); yield return Until(() => Seen(2) >= 15, 30, "I see people upstairs"); yield return Lift(1); yield return Meet("jump home"); yield break;
            }
            void Now2(string when) { double t = Time.realtimeSinceStartupAsDouble; Note("jump up now, " + when); Floors.Jump(2); Check(Floors.Now == 2 && !Floors.Building && !Floors.Peopling, $"jumped up {when}, {(Time.realtimeSinceStartupAsDouble - t) * 1000:0} ms"); }
            yield return Meet("jump go"); yield return Until(() => Floors.Building, 60, "the friend's floor is being built"); yield return null; yield return null; Now2("while it was built"); yield return Meet("jump up"); yield return Rest(2); Floors.Jump(1); yield return Rest(1);
            yield return Meet("jump one"); yield return Meet("jump down"); yield return Until(() => Floors.Peopling, 60, "the people upstairs go home"); Now2("while people went"); yield return Rest(1); Floors.Jump(1); yield return Until(() => Crowd.OtherFloor == 0 && !Floors.Peopling, 60, "nobody is upstairs");
            yield return Meet("jump two"); yield return Until(() => Floors.Peopling, 60, "people come upstairs"); yield return null; yield return null; Now2("while people came"); Check(Crowd.Everybody.Count >= 20, Crowd.Everybody.Count + " people around me"); yield return Meet("jump up again"); yield return Rest(1);
            Floors.Jump(1); yield return Rest(3); Check(Floors.Now == 1 && Book("jump") == 2, "I am back in the hall, the friend is upstairs"); yield return Meet("jump done"); yield return Meet("jump home");
        }
        /// <summary>Host and friend on two different upper floors, in every order. The people of the floor nobody is on go home, those of the other two stay.</summary>
        private static IEnumerator StepThird(bool host)
        {
            if (host) { var kind = new[] { Deed.Dinner, Deed.BribeTaken, Deed.GoodStory, Deed.FavourDone, Deed.GaveUpSeat, Deed.Drink, Deed.SmallTalk, Deed.Tip }; /* the same one again counts less and less */ for (int i = 0; i < 300 && GuestMob.Mob.Danger(_farWho) > 25; i++) { var one = kind[i % kind.Length]; GuestMob.Do(m => { m.Do(_farWho, one, 1); return 0; }); yield return Rest(.1f); } Check(GuestMob.Mob.Danger(_farWho) <= 35, $"the house has calmed down about the friend: {GuestMob.Mob.Danger(_farWho):0}, about me {GuestMob.Mob.Danger(Mayhem.Local):0}"); } yield return Meet("third calm"); /* after the step with the guard the lift is shut for a while: that is the rule */
            int n = 0; foreach (var (h, f) in new[] { (1, 6), (3, 4), (6, 6), (5, 2), (2, 3), (4, 4), (5, 5), (4, 1), (1, 1) })
            {
                string at = $"third {++n}"; if (host) { if (Floors.Now != h) yield return Lift(h); if (h > 1) Guest.StandBefore(Shareds(h)[0]); else Guest.Put(Vector3.zero, 180); } yield return Meet(at + " host"); if (!host) { if (Floors.Now != f) yield return Lift(f); if (f > 1) Guest.StandBefore(Shareds(f)[0]); else Guest.Put(Vector3.zero, 180); } yield return Meet(at + " both");
                if (host)
                {
                    Check(Book(at) == f, $"{at}: the book has the friend on floor {f}"); int other = 0; yield return Until(() => { other = 0; if (h != f) Crowd.AtFloor(new Vector3(-(f - 1) * World.Apart, 0, 0), () => other = Crowd.Everybody.Count(c => c.P.Go != null && Level(c.P.T.position) == f)); return h == f || other >= 15; }, 60, $"{at}: people on floor {f}"); Check(Crowd.Everybody.Count >= 15 && Crowd.Everybody.All(c => c.P.Go == null || Level(c.P.T.position) == h), $"{at}: {Crowd.Everybody.Count} people on my floor {h}, {other} on floor {f}");
                    yield return Until(() => Crowd.OtherFloors.All(x => x == f), 60, $"{at}: empty floors are left, still {string.Join(" ", Crowd.OtherFloors)}"); if (f != h && f > 1) Check(GuestMob.Mob.Observers.Any(o => World.FloorOf((float)o.X) == f - 1), $"{at}: eyes on floor {f}"); if (h > 1) Check((h == 6 ? Shareds(h).Count == 4 /* roulette, blackjack, baccarat, poker; faro and hold'em are only watched */ : Shareds(h).Count > 4) && Shareds(h).All(s => Friends.Host.Tables.Any(t => t.Id == s.Plot.id)), $"{at}: {Shareds(h).Count} shared tables on floor {h}");
                }
                else { yield return Until(() => Seen(f) >= 12, 60, $"{at}: I see people on floor {f}"); var t = Shareds(f); yield return Until(() => t.All(s => s.Net != null && s.Net.Index >= 0), 10, $"{at}: all tables of floor {f} are shared"); Check(SeesPlayer(h), $"{at}: the host is drawn on floor {h}"); if (n == 1) yield return Picture("far_third"); }
                yield return Meet(at + " done");
            }
        }
        /// <summary>One cabin: the host presses on the way up, the friend on the way down.</summary>
        private static IEnumerator StepBoth(bool host)
        {
            float z = host ? 1 : 2; Guest.Set(Floors.LiftAt(z), Floors.LiftYaw); yield return Meet("both in"); yield return Rest(1.5f); if (host) yield return Lift(2, z); else yield return Until(() => Floors.Now == 2 && !Floors.Riding, 90, "taken along by the host"); Check(Level(Guest.Feet) == 2 && Floors.Cabin(Guest.Feet), "both up: I am in the lift of floor 2"); yield return Meet("both up"); if (host) Check(Book("both up") == 2, "the friend is on floor 2 in the book"); yield return Until(() => SeesPlayer(2), 15, "I see the other one beside me"); if (host) Check(Crowd.Everybody.Count > 20 && Crowd.Everybody.All(c => c.P.Go == null || Level(c.P.T.position) == 2), Crowd.Everybody.Count + " people on our floor"); else yield return Until(() => Seen(2) >= 15, 20, "people upstairs for me"); yield return Picture("far_both_" + _role);
            Guest.Set(Floors.LiftAt(z), Floors.LiftYaw); yield return Meet("both back"); yield return Rest(1.5f); if (!host) yield return Lift(1, z); else yield return Until(() => Floors.Now == 1 && !Floors.Riding, 90, "taken along by the friend"); Check(Level(Guest.Feet) == 1 && Floors.Cabin(Guest.Feet), "both down: I am in the lift of the hall"); yield return Meet("both down"); if (host) Check(Book("both down") == 1, "the friend is on floor 1 in the book");
        }
        /// <summary>The friend plays upstairs, the host comes after.</summary>
        private static IEnumerator StepFollow(bool host)
        {
            if (host)
            {
                yield return Meet("follow plays"); var up = new List<Crowd.Member>(); yield return Until(() => { up.Clear(); Crowd.Elsewhere(() => up.AddRange(Crowd.Everybody)); return up.Count >= 20; }, 60, "people upstairs"); yield return Rest(2); up.Clear(); Crowd.Elsewhere(() => up.AddRange(Crowd.Everybody)); yield return Lift(2); int stay = up.Count(c => c.P.Go != null && Crowd.Everybody.Contains(c)); Check(stay >= up.Count * .7f, $"{stay} of {up.Count} people upstairs are still there after my ride"); yield return Until(() => SeesPlayer(2), 15, "I see the friend upstairs"); yield return Picture("far_follow_host"); yield return Meet("follow there"); yield return Meet("follow end"); Check(Book("follow") == 2, "the friend is on floor 2 in the book"); yield return Lift(1); yield return Meet("follow alone"); yield return Meet("follow home"); yield break;
            }
            yield return Lift(2); var s = Shareds(2).FirstOrDefault(x => x.Plot.kind == "roulette"); if (s != null) yield return SitDown(s); bool on = s?.Net?.MySeat != null, said = false; int most = 0, least = 999, r0 = _farRounds; double next = 0; string id = s?.Plot.id; if (!on) Bad("no chair at a roulette table upstairs");
            for (double t = Now + 150; on && Now < t && !(_farHeard.Contains("follow there") && _farRounds > r0);)
            {
                var me = s.Net.MySeat; if (Guest.At != s || me == null) { Bad("the friend lost the chair"); break; } var phase = s.Net.State.Phase; if (!s.Busy && phase <= TablePhase.Betting && me.Bets.Count == 0 && Now > next) { next = Now + 2; Friends.Me.Bet(id, 7, 0, 25); Friends.Me.ReadyUp(id); }
                if (!said && me.Bets.Count > 0) { said = true; most = Seen(2); Friends.Me.Chat("follow plays"); } if (said && !_farHeard.Contains("follow there")) { most = Math.Max(most, Seen(2)); if (most >= 20) least = Math.Min(least, Seen(2)); } yield return null;
            }
            yield return Meet("follow plays"); yield return Meet("follow there"); Check(_farRounds > r0, $"{_farRounds - r0} rounds went on while the host came, won or lost {_farWon}"); Check(least < 999 && least >= most * .7f, $"people of the friend's floor during the host's ride: {least} to {most}"); yield return Until(() => SeesPlayer(2), 15, "I see the host upstairs"); yield return Picture("far_follow_friend"); yield return GetUp(); yield return Meet("follow end");
            yield return Meet("follow alone"); yield return Until(() => Seen(2) >= most * .6f, 10, "the people stay with me when the host leaves"); yield return Lift(1); yield return Meet("follow home");
        }
        /// <summary>The cable is pulled in the middle of a ride, and once right after the question to the host.</summary>
        private static IEnumerator StepCut(bool host)
        {
            for (int i = 1; i < 3; i++)
            {
                string word = i == 1 ? "in the ride" : "right after asking"; if (host) { yield return Meet("cut " + i); int real = _farNum.TryGetValue("floor", out var f) ? (int)f : 0; Check(Book("cut " + i) == real, $"cut {word}: the friend stands on floor {real}, the book says {Floors.FloorOfFriend(_farWho)}"); if (i == 1) Check(real == 2, "the ride went on without the cable"); yield return Meet("cut end " + i); continue; }
                int to = i == 1 ? 2 : 1; Guest.Set(Floors.LiftAt(1.4f), Floors.LiftYaw); yield return Until(() => Floors.Rules.Why(to) == "", 30, "the lift is free"); yield return Rest(1.5f); Floors.Go(to); if (i == 1) { yield return Until(() => Floors.Riding, 10, "the ride begins"); yield return Rest(2.5f); } else yield return null; Cable(); yield return Rest(1); yield return Until(() => Friends.Me != null && Friends.Me.State == ClientState.In, 25, "back after a lost connection"); yield return Until(() => !Floors.Riding, 60, "the ride is over");
                yield return Rest(i == 1 ? 2 : 30); /* a ride that was given and never happened is put right after 25 s */ Check(Level(Guest.Feet) == Floors.Now, $"cut {word}: I stand on floor {Floors.Now}"); Say("floor", Floors.Now); yield return Meet("cut " + i); yield return Meet("cut end " + i);
            }
            if (!host) yield return Lift(1);
        }
        /// <summary>Above the highest bet: refused by the host, whatever the friend's screen would allow. No money moves.</summary>
        private static IEnumerator StepLimit(bool host)
        {
            for (int floor = 2; floor > 0; floor--)
            {
                if (host) { yield return Meet("limit " + floor); var a = Friends.Host.AccountOf(_farWho); Check(a != null && a.OnTables == 0, $"floor {floor}: nothing of the friend lies on a table"); yield return Meet("limit end " + floor); continue; }
                yield return Lift(floor); var s = Shareds(floor).First(x => x.Plot.kind == "roulette"); yield return SitDown(s); if (s.Net?.MySeat != null)
                {
                    string id = s.Plot.id, no = null; decimal most = Floors.BetLimit(s), had = Session.Balance, net = Friends.Me.Balance; Action<string> hear = x => no = x; yield return Until(() => s.Net.State.Phase <= TablePhase.Betting && !s.Busy, 60, "bets are open"); Friends.Me.Denied += hear; Friends.Me.Bet(id, 7, 0, most + 5); yield return Until(() => no != null, 6, "the host refuses " + (most + 5)); yield return Rest(1); Friends.Me.Denied -= hear;
                    Check(no != null && no.StartsWith("The highest bet here"), $"{id}, bet {most + 5}: \"{no}\""); Check((s.Net.MySeat?.Stake ?? 0) == 0 && Session.Balance == had && Friends.Me.Balance == net && Friends.Me.OnTables == 0, $"no money moved: wallet {had} -> {Session.Balance}, on tables {Friends.Me.OnTables}");
                    Friends.Me.Bet(id, 7, 0, most); yield return Until(() => (s.Net.MySeat?.Stake ?? 0) == most, 6, $"the highest bet itself, {most}, is taken"); Friends.Me.ClearBets(id); yield return Until(() => (s.Net.MySeat?.Stake ?? 1) == 0, 6, "taken back"); Check(Session.Balance == had, "the wallet is as before");
                }
                yield return GetUp(); yield return Meet("limit " + floor); yield return Meet("limit end " + floor);
            }
        }
        /// <summary>The friend becomes unwelcome upstairs: a guard comes and brings the friend down.</summary>
        private static IEnumerator StepGuard(bool host)
        {
            if (!host) { yield return Lift(2); Guest.StandBefore(Shareds(2)[0]); yield return Meet("guard up"); string way = ""; double tell = Now + 50; yield return Until(() => { if (Now > tell) { tell = Now + 25; Note("still upstairs: " + GuestMob.DownWhy); } Answer(); string d = GuestMob.DownNow; if (d != "" && !way.EndsWith(d)) { way += " " + d; } return Floors.Now == 1 && !Floors.Riding; }, 150, "brought down"); Check(way.Contains("walks") || way.Contains("rides"), "the guard:" + way); Check(Level(Guest.Feet) == 1, "I stand in the hall, at " + Guest.Feet); yield return Picture("far_guard_down"); /* and out on foot, long after the doors had time to shut (the playtest of 2026-12-27 ended behind them) */ yield return Rest(4); Guest.Set(Guest.Feet, Floors.LiftYaw); var from = Guest.Feet; var key = Keys.All.First(d => d.Act == Act.Forward).Now[0]; double end = Now + 8; Ui.RobotHeld.Add(key); while (Now < end && Vector3.Distance(from, Guest.Feet) < 3.4f) { Answer(); yield return null; } Ui.RobotHeld.Remove(key); Check(Vector3.Distance(from, Guest.Feet) >= 3.4f && !Floors.Inside, $"walks out of the lift: {Vector3.Distance(from, Guest.Feet):0.0} m, doors shut {Floors.DoorsShut}"); yield return Meet("guard down"); yield break; }
            yield return Meet("guard up"); int guards = 0; yield return Until(() => { if (Crowd.OtherFloor == 2) Crowd.Elsewhere(() => guards = Crowd.Everybody.Count(c => Crowd.JobOf(c) == "guard" && c.P.Go != null)); return guards > 0; }, 60, "a guard works upstairs"); yield return Rest(2); for (int i = 0; i < 200 && !GuestMob.Mob.MustGoDown(_farWho); i++) { GuestMob.Do(m => { m.Do(_farWho, Deed.Theft, .5); return 0; }); yield return Rest(.15f); }
            Check(GuestMob.Mob.MustGoDown(_farWho), $"the friend must go down, danger {GuestMob.Mob.Danger(_farWho):0}, hunted {GuestMob.Mob.HuntFor(_farWho) != null}"); bool came = false; yield return Until(() => { if (!came && GuestMob.At(_farWho, out var at)) Crowd.Elsewhere(() => came = Crowd.Everybody.Any(c => Crowd.JobOf(c) == "guard" && c.P.Go != null && (c.P.T.position - at).sqrMagnitude < 9)); return Floors.FloorOfFriend(_farWho) == 1; }, 150, "the book has the friend in the hall"); Check(came, "a guard came to the friend"); yield return Meet("guard down"); Check(Book("guard") == 1 && !GuestMob.Mob.MustGoDown(_farWho), "on floor 1 in every book");
        }
        /// <summary>One encounter for the friend: a joke, a bribe or a fight. The host starts it, the friend answers.</summary>
        private static IEnumerator StepTalk(bool host, string s)
        {
            if (host)
            {
                string id = s == "reply" || s == "page" ? "stool.mine" : s == "bribe" ? "queue.push" : "bump.drink"; int events = Encounters.FarEvents, replies = Encounters.FarReplies; decimal paid = Encounters.FarPaid, sent = GuestMob.FarSentSum, mine = Session.Balance - Purse.Total; bool on = false; double told = 0; yield return Meet(s + " here");
                yield return Until(() => { if (on) return true; if (GuestMob.Talks(_farWho) || !GuestMob.At(_farWho, out var at)) return false; var g = Crowd.Everybody.Where(c => Crowd.JobOf(c) == "guest" && c.P.Go != null && !c.Held && !c.P.Moving && (c.P.T.position - at).sqrMagnitude < 9).OrderBy(c => (c.P.T.position - at).sqrMagnitude).FirstOrDefault(); int who = g == null ? 0 : Encounters.IdOf(g.P); on = who != 0 && Encounters.FarForce(_farWho, id, who); if (!on && Now > told) { told = Now + 10; Note($"{id} not yet: friend at {at}, near {Crowd.Everybody.Count(c => c.P.Go != null && (c.P.T.position - at).sqrMagnitude < 9)}, of them guests who stand {Crowd.Everybody.Count(c => Crowd.JobOf(c) == "guest" && c.P.Go != null && !c.P.Moving && (c.P.T.position - at).sqrMagnitude < 9)}, held {Crowd.Everybody.Count(c => c.Held && c.P.Go != null && (c.P.T.position - at).sqrMagnitude < 9)}, person {who}, {Encounters.FarWhy(_farWho)}"); } return on; }, 60, id + " begins"); if (s == "page") { Friends.Me.Chat("page on"); yield return Rest(1); int e = Encounters.FarEvents; yield return Rest(14); /* longer than the first sentence */ Check(Encounters.FarEvents == e && Encounters.HoldsFriend(_farWho), $"the guest waits until the friend has read the page: {Encounters.FarEvents - e} events"); yield return Meet("page held"); } if (s == "fightwait" || s == "fightout") yield return Between(s); yield return Meet(s + " over"); yield return Until(() => !Encounters.HoldsFriend(_farWho), 60, "the encounter ends at the host");
                Check(Encounters.FarEvents > events && Encounters.FarReplies > replies, $"{id}: {Encounters.FarEvents - events} events sent, {Encounters.FarReplies - replies} answers heard"); decimal sum = Encounters.FarPaid - paid; _farNum.TryGetValue("paid", out var says); decimal all = GuestMob.FarSentSum - sent; /* a talk with the house may cost something at the same time */ Check(all == says && (s.StartsWith("fight") || (s == "bribe" ? sum < 0 : sum == 0)), $"{id}: the host moved {sum}, with talks of the house {all}, the friend booked {says}"); Check(Session.Balance - Purse.Total == mine, "the host's own money has nothing to do with it"); yield return Meet(s + " end"); yield break;
            }
            var say = new Queue<int>(s == "reply" || s == "page" ? new[] { 1 } : s == "bribe" ? new[] { 2 } : new[] { 2, 3 }); decimal had = Purse.Total; int answers = 0; bool fought = false; string last = ""; double place = 0, wait = 0, quiet = Now + 75; Beside(); place = Now + 8; yield return Rest(1); if (s == "page") GuestMob.TestCard(true); yield return Meet(s + " here"); if (s == "page") { for (double t = Now + 80, move = Now + 8; Now < t && !_farHeard.Contains("page held"); ) { if (Now > move && !_farHeard.Contains("page on")) { move = Now + 8; Beside(); } yield return null; } yield return Meet("page held"); GuestMob.TestCard(false); quiet = Now + 75; place = Now + 8; }
            for (double t = Now + 150; Now < t && Now < quiet;)
            {
                yield return null; if (GuestMob.Where != MobPlace.Floor && GuestMob.My.Talk == null) { double left = Now; yield return Until(() => !Encounters.Holds && !Encounters.Speaking, 8, "outside the fight is over for me"); Note($"after {Now - left:0.0} s outside"); yield return Rest(2); GuestMob.Do(m => m.Go(GuestMob.Me, MobPlace.Floor)); yield return Until(() => GuestMob.Where == MobPlace.Floor, 8, "back in the hall"); quiet = Now + 6; continue; } if (Answer()) { quiet = Now + (answers == 0 ? 75 : 6); continue; } /* the guest waits behind that talk */ bool any = Encounters.Holds || Encounters.Speaking; if (any) { quiet = Now + 6; last = Encounters.LastLine == "" ? last : Encounters.LastLine; } else if (answers == 0 && Now > place) { place = Now + 8; Beside(); } if (Now < wait) continue; /* nobody free stood there: somebody else */
                if (Encounters.Asking) { wait = Now + 1.5; if (answers == 0) yield return Picture("far_talk_" + s); Encounters.Act("reply", say.Count > 0 ? say.Dequeue() : 0); answers++; } else if (Encounters.Fighting) { if (!fought) yield return Picture("far_talk_box"); fought = true; wait = Now + .7; Encounters.Act("fight", R.Next(1, 3)); } else if (Encounters.Pressing) { wait = Now + 1; Encounters.Act("press"); }
            }
            Check(answers > 0 && !Encounters.Holds, $"{s}: {answers} answers given, the last words \"{last}\""); if (s.StartsWith("fight")) Check(fought, "it became a fight, and the fight ended"); yield return Rest(2); Say("paid", Purse.Total - had); yield return Meet(s + " over"); yield return Meet(s + " end");
        }
        /// <summary>Host: in the middle of the friend's fight the house talks to the friend, or the friend is suddenly outside.</summary>
        private static IEnumerator Between(string s)
        {
            float T() => Encounters.FarFight(_farWho); yield return Until(() => T() > 1, 40, "the fight runs"); if (T() < 0) yield break;
            if (s == "fightout") { var r = GuestMob.Do(m => m.Go(_farWho, MobPlace.CarPark)); Check(r.Ok, "the friend is outside: " + r.Message); yield return Until(() => !Encounters.HoldsFriend(_farWho), 10, "the fight ends without the friend"); yield break; }
            var q = GuestMob.Do(m => m.TalkTo(_farWho, "smoker")); Check(q.Ok, "somebody of the house talks to the friend: " + q.Message); yield return null; yield return null; float was = T(); double t0 = Now; float now = was; while (Now < t0 + 60 && GuestMob.Talks(_farWho)) { now = T(); yield return null; } Check(Now - t0 > .5 && now >= 0 && now - was < .3f, $"the talk took {Now - t0:0.0} s, the fight waited: {was:0.0} -> {now:0.0} s"); yield return Until(() => T() < 0, 30, "then the fight goes on to its end");
        }
        /// <summary>Beside a guest who stands still, face to face.</summary>
        private static void Beside()
        {
            foreach (var a in Actors.All.Where(a => !a.Player && a.P.Go != null && a.P.Pose == Pose.Stand && !a.P.Walking && a.P.Velocity.sqrMagnitude < .01f && Level(a.P.T.position) == Floors.Now && Person.Guests.Contains(a.P.Go.name)).OrderBy(a => R.Next()))
                for (int i = 0; i < 12; i++) { var c = a.P.T.position; var at = c + Quaternion.Euler(0, a.P.T.eulerAngles.y + (i + 1) / 2 * 30 * (i % 2 == 0 ? 1 : -1), 0) * Vector3.forward * 1.35f; at.y = 0; if (!World.Free(at)) continue; Guest.PlaceAt(at, Quaternion.LookRotation(c - at).eulerAngles.y); return; }
        }
    }
}
