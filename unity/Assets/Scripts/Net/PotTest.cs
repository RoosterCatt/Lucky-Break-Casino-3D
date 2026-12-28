using System;
using System.Collections;
using System.IO;
using System.Linq;
using Casino.Mob;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>Shared money, step by step with a host and a friend: artifacts\team\q.sh -Net "host,far:pot,1;join,far:pot,1". After every step the wallets of both and the pot are
    /// compared with what the games, the shops and the guards booked. The pot's own books are not asked for that. quiet house: pot steps with "calm" at the end of the seconds, see PotQuiet.</summary>
    public static partial class NetTest
    {
        private static readonly string[] PotSteps = { "potown", "potswitch", "potjoin", "potfloor", "potplay", "potcut", "potcaught", "potquiet", "potleave", "potoff", "potgone" }; private static decimal _potWon, _teamStart, _potPurse, _potMoved, _potLost; private static bool _potOver;
        /// <summary>6,000 each: nobody can open floor 2 alone.</summary>
        private static bool PotMoney(string[] steps) { if (steps.Length == 0 || !steps[0].StartsWith("pot")) return false; Purse.Give(Session.Wallet, 6000 - Session.Balance); return true; }
        private static IEnumerator Press(KeyCode k) { Ui.Robot = true; Ui.RobotMouse = new Vector2(-999, -999); Ui.RobotKey = k; yield return null; Ui.RobotKey = KeyCode.None; yield return null; yield return null; Ui.Robot = false; }
        private static IEnumerator Page(string picture) { yield return Press(KeyCode.O); Check(PauseMenu.IsOpen, "the key O opens the page"); yield return Rest(.7f); if (picture != "") yield return Picture(picture); }
        private static IEnumerator NoPage() { yield return Press(KeyCode.Escape); Check(!PauseMenu.IsOpen, "Escape closes it"); }
        /// <summary>Everything of mine that the pot does not explain must be 0 change: wallet less rounds with my own money, less what shops, guards and tips booked. Rounds with team chips and what guards took of them are added, the host adds the pot.</summary>
        private static decimal MySum => Session.Balance - (_farWon + _potWon) - (Purse.Total - _potPurse - (TeamPot.Moved - _potMoved)) + (TeamPot.Lost - _potLost);
        private static decimal OwnBook => Session.Balance - _farWon - (Purse.Total - _potPurse);
        private static decimal _ownStart;
        private static IEnumerator PotSum(bool host, string at)
        {
            yield return Meet(at + " sum"); if (OwnBook != _ownStart) Bad($"{at}: my own wallet {Session.Balance} does not fit its books, {OwnBook} instead of {_ownStart}"); if (!host) { for (double t = Now + 60, again = 0; Now < t && !_farHeard.Contains(at + " counted");) { if (Now > again) { again = Now + 1.2; Say("team", MySum); } yield return null; } yield return Meet(at + " counted"); yield break; }
            decimal Sum() { var p = TeamPot.Desk.Pot; return MySum + (_farNum.TryGetValue("team", out var f) ? f : -1) + p.Worth + p.Bets.Sum(b => b.Claims.Sum(c => c.Stake)); } _farNum.Remove("team"); double from = Now; while (Now < from + 25 && (!_farNum.ContainsKey("team") || Sum() != _teamStart)) yield return null;
            Check(Sum() == _teamStart, $"{at}: all the money of the team {Sum()}, expected {_teamStart} (my wallet {Session.Balance}, pot {TeamPot.Desk.Pot.Worth} with {TeamPot.Desk.Pot.Free} free, after {Now - from:0.0} s)"); Check(TeamPot.Desk.Pot.Balanced && TeamPot.Desk.Wrong == 0, "the books of the pot are right"); yield return Meet(at + " counted"); _farNum.Remove("team");
        }
        private static Station Table(string kind) => Shareds(Floors.Now).First(s => s.Plot.kind == kind);
        /// <summary>Rounds at a table for all, with a bet as big as told.</summary>
        private static IEnumerator Shared_(string kind, decimal stake, int rounds, Func<bool> stop = null, string sat = "")
        {
            var s = Table(kind); yield return SitDown(s); if (sat != "") yield return Meet(sat); int r0 = _farRounds; double next = 0; string id = s.Plot.id; decimal before = Session.Balance, hand = TeamPot.Hand;
            for (double t = Now + 200; Now < t && _farRounds < r0 + rounds && !(stop?.Invoke() ?? false);) { var me = s.Net?.MySeat; if (Guest.At != s || me == null) { Bad("lost the chair at " + id); yield break; } if (s.Net.State != null && !s.Busy && s.Net.State.Phase <= TablePhase.Betting && me.Bets.Count == 0 && Now > next) { next = Now + 2; Friends.Me.Bet(id, kind == "roulette" ? 7 : 0, 0, stake); Friends.Me.ReadyUp(id); } yield return null; }
            Note($"{id}: {_farRounds - r0} rounds of {stake}, chips in the hand {hand} -> {TeamPot.Hand}, own wallet {before} -> {Session.Balance}"); if (stop == null) Check(_farRounds >= r0 + rounds, rounds + " rounds at " + id);
        }
        /// <summary>Rounds at a machine or a table for one.</summary>
        private static IEnumerator Alone(string kind, int rounds) { var s = GameRoot.Stations.First(x => x.Plot.kind == kind && x.Net == null && World.FloorOf(x.Plot.Pos.x) + 1 == Floors.Now && !Friends.Owned(x)); Guest.StandBefore(s); yield return Rest(.5f); Guest.SitAt(s, 0); yield return Rest(1); int r0 = s.Rounds; decimal before = Session.Balance, hand = TeamPot.Hand; for (double t = Now + 200; Now < t && Guest.At == s && s.Rounds < r0 + rounds;) { if (!s.Busy) s.AutoPlay(); yield return null; } Note($"{s.Plot.id}: {s.Rounds - r0} rounds, chips in the hand {hand} -> {TeamPot.Hand}, own wallet {before} -> {Session.Balance}"); Check(s.Rounds >= r0 + rounds, rounds + " rounds at " + s.Plot.id); yield return GetUp(); }
        private static IEnumerator PutIn(decimal amount) { yield return Until(() => TeamPot.Page.On && TeamPot.Wait == "" && !TeamPot.In, 20, "I can put money in"); decimal had = Session.Balance; Check(TeamPot.Join(amount) && Session.Balance == had - amount, $"put in {amount}, wallet {had} -> {Session.Balance}"); yield return Until(() => TeamPot.Page.Of(Friends.Me.Id) != null && TeamPot.Hand > 0, 10, "I carry chips"); Note($"I carry {TeamPot.Hand} of {TeamPot.Page.Worth}"); }

        private static IEnumerator StepPot(bool host, string s)
        {
            if (_teamStart == 0) { _potPurse = Purse.Total; _potMoved = TeamPot.Moved; _potWon = 0; _farWon = 0; _potLost = TeamPot.Lost; _ownStart = Session.Balance; if (host) { yield return Until(() => _farNum.ContainsKey("first"), 20, "the friend's money"); _teamStart = Session.Balance + _farNum["first"]; Note("the team owns " + _teamStart); } else { Say("first", Session.Balance); _teamStart = 1; } GuestMob.NoCard(); yield return Meet("pot first"); }
            if (s != "potown" && s != "potswitch" && s != "potjoin" && !TeamPot.Page.On) { if (host) TeamPot.Switch(true); yield return PutIn(Math.Min(host ? 4000 : 3000, Math.Floor(Session.Balance))); }
            decimal wallet = Session.Balance; switch (s)
            {
                case "potown": // without the pot: a round of a friend is booked once. Before this change the host sent the same win or loss a second time.
                    { decimal won = _farWon, booked = Purse.Total; if (host) yield return Meet("pot chair"); yield return Shared_("roulette", host ? 10 : 25, 2, null, host ? "" : "pot chair"); yield return GetUp(); yield return Rest(3); Check(Purse.Total == booked && Session.Balance - wallet == _farWon - won, $"with my own money: rounds {_farWon - won}, wallet {Session.Balance - wallet}, booked beside them {Purse.Total - booked}"); PotMoney(PotSteps); } break;
                case "potswitch":
                    Check(!TeamPot.Page.On && !TeamPot.In, "it starts off"); if (!host)
                    {
                        Check(!TeamPot.Switch(true).Ok, "a friend can not switch it"); yield return Page("pot_friend_off"); yield return NoPage(); var t = Table("roulette"); yield return SitDown(t); yield return Until(() => t.Net.State.Phase <= TablePhase.Betting && !t.Busy, 60, "bets are open"); Friends.Me.Bet(t.Plot.id, 7, 0, 25); yield return Until(() => (t.Net.MySeat?.Stake ?? 0) == 25, 6, "my bet lies"); yield return Meet("pot lies"); yield return Meet("pot refused"); Friends.Me.ClearBets(t.Plot.id); yield return GetUp(); yield return Rest(1); yield return Meet("pot clean"); yield return Until(() => TeamPot.Page.On, 10, "I see that it is on"); Check(Session.ToBet == Session.Balance, "I still play with my own money");
                    }
                    else { yield return Meet("pot lies"); var r = TeamPot.Switch(true); Check(!r.Ok && !TeamPot.Desk.On, "refused while a bet lies: " + r.Message); yield return Meet("pot refused"); yield return Meet("pot clean"); yield return Page("pot_host_off"); yield return Press(KeyCode.Alpha1); Check(TeamPot.Desk.On, "the key 1 on the page switches it on"); yield return NoPage(); } break;
                case "potjoin":
                    if (host) { yield return Page("pot_host_join"); yield return Press(KeyCode.Alpha3); yield return Press(KeyCode.Alpha1); yield return Until(() => TeamPot.In && TeamPot.Hand > 0, 10, "keys 3 and 1 put everything in"); yield return NoPage(); Check(Session.Balance == 0, "my wallet is empty: " + Session.Balance); } else yield return PutIn(5000); yield return Meet("pot both"); yield return Rest(3);
                    Check(TeamPot.Page.Worth == 11000 && TeamPot.Page.Rows.Count == 2, $"the pot has {TeamPot.Page.Worth} of {TeamPot.Page.Rows.Count} players"); Check(TeamPot.Hand == (host ? 6000 : 5000) && Session.ToBet == TeamPot.Hand, "I play with my part, " + TeamPot.Hand); Check(Friends.Me.Balance == TeamPot.Hand, "the tables know it: " + Friends.Me.Balance); if (host) Check(TeamPot.OwnOf(_farWho) == 1000, "the friend's own wallet is known: " + TeamPot.OwnOf(_farWho)); yield return Page("pot_" + _role + "_in"); yield return NoPage(); Check(Session.Slot.State.ContainsKey("pot_home"), "my part stands in my save"); yield return Picture("pot_" + _role + "_floor"); break;
                case "potfloor": if (host) { Check(HouseRules.Highest < 10000, "nobody alone has earned floor 2: " + HouseRules.Highest); yield return Meet("pot up"); Check(Book("pot") == 2, "the friend is upstairs"); } else { yield return Lift(2); Check(Floors.Now == 2, "the pot opened floor 2"); yield return Meet("pot up"); } break;
                case "potplay":
                    if (!host) { yield return Shared_("roulette", 100, 3); yield return Picture("pot_table"); yield return GetUp(); yield return Alone("ultimate", 4); yield return Alone("slot", 6); } else { yield return Alone("slot", 6); yield return Shared_("roulette", 200, 2); yield return GetUp(); }
                    Check(Session.Balance == wallet, "no round touched my own wallet"); yield return Meet("pot played"); break;
                case "potcut":
                    if (host) { yield return Meet("pot chair 2"); yield return Shared_("roulette", 50, 99, () => _farHeard.Contains("pot back")); yield return GetUp(); yield return Meet("pot back"); break; }
                    { var t = Table("roulette"); yield return SitDown(t); yield return Meet("pot chair 2"); yield return Until(() => t.Net.State.Phase <= TablePhase.Betting && !t.Busy, 60, "bets are open"); int r0 = _farRounds; Friends.Me.Bet(t.Plot.id, 7, 0, 300); yield return Until(() => (t.Net.MySeat?.Stake ?? 0) == 300, 6, "my bet lies"); Friends.Me.ReadyUp(t.Plot.id); yield return Until(() => t.Busy, 60, "the ball rolls"); Cable(); yield return Rest(1); yield return Until(() => Friends.Me.State == ClientState.In, 25, "back after a lost connection"); yield return Until(() => _farRounds > r0, 40, "the round is booked"); yield return Rest(3); Check(_farRounds == r0 + 1, "booked once: " + (_farRounds - r0)); yield return GetUp(); yield return Meet("pot back"); } break;
                case "potcaught":
                    if (host)
                    {
                        decimal worth = TeamPot.Desk.Pot.Worth, carries = TeamPot.Desk.Pot.HandOf(_farWho); int was = GuestMob.CaughtOf(_farWho); for (int i = 0; i < 200 && GuestMob.Mob.HuntFor(_farWho) == null && GuestMob.Mob.Player(_farWho).Talk == null; i++) { GuestMob.Do(m => { m.Do(_farWho, Deed.Theft, 1); return 0; }); yield return Rest(.15f); } GuestMob.Do(m => { m.Caught(_farWho); return 0; });
                        Check(GuestMob.CaughtOf(_farWho) > was, "the friend is caught"); yield return Until(() => TeamPot.Desk.Pot.HandOf(_farWho) == 0, 20, "the chips are taken"); Check(TeamPot.Desk.Pot.Worth == worth - carries && carries > 0, $"the pot lost the {carries} in the hand and nothing else: {worth} -> {TeamPot.Desk.Pot.Worth}"); yield return Meet("pot taken"); yield return Meet("pot talked");
                    }
                    else { decimal carries = TeamPot.Hand; yield return Until(() => TeamPot.Lost - _potLost > 0, 90, "they take my chips"); Check(TeamPot.Lost - _potLost == carries, $"they took {TeamPot.Lost - _potLost} of {carries}"); yield return Picture("pot_caught"); yield return Meet("pot taken"); for (double t = Now + 90; Now < t && (GuestMob.My.Talk != null || GuestMob.Hunted);) { Answer(); yield return null; } for (int i = 0; i < 20 && GuestMob.Where != Casino.Mob.Place.Floor; i++) { GuestMob.Do(m => m.Go(GuestMob.Me, Casino.Mob.Place.Floor)); yield return Rest(2); if (GuestMob.My.Talk != null) Answer(); } yield return Meet("pot talked"); } break;
                case "potquiet": // the mob is switched off and on again: the pot goes on, and an old arrest does not count twice
                    if (!host && Session.Balance >= 200) { yield return To(Casino.Mob.Place.Car); GuestMob.Do(m => m.ToBoot(GuestMob.Me, 200)); yield return Until(() => GuestMob.My.Boot >= 200, 8, "200 in the boot"); yield return To(Casino.Mob.Place.Floor); }
                    yield return Meet("pot boot"); decimal boot0 = host ? 0 : GuestMob.My.Boot; wallet = Session.Balance; /* without the mob there is no car: what lies in it comes home */
                    if (host) GuestMob.Change("quiet"); else GuestMob.TestQuiet(true); yield return Until(() => !GuestMob.On, 20, "the house is quiet"); yield return Until(() => TeamPot.Hand > 0, 20, "I carry chips again"); if (host) yield return Alone("slot", 3); else { yield return Shared_("roulette", 20, 1); yield return GetUp(); } yield return Meet("pot quiet"); if (host) GuestMob.Change("free"); else { yield return Rest(1); GuestMob.TestQuiet(false); } yield return Until(() => GuestMob.On, 30, "the mob is back"); GuestMob.NoCard(); decimal lost0 = TeamPot.Lost; yield return Rest(5); Check(TeamPot.Lost == lost0 && TeamPot.Hand > 0, "nobody took my chips: " + TeamPot.Hand); Check(Session.Balance == wallet + boot0, $"my own wallet: {wallet} and {boot0} from the car, now {Session.Balance}"); Check(host || GuestMob.My.Boot == 0, "the car is empty, no money twice"); break;
                case "potleave":
                    if (!host) { var row = TeamPot.Page.Of(Friends.Me.Id); decimal part = row?.Part ?? 0, had = Session.Balance; yield return Until(() => TeamPot.Wait == "" && GuestMob.Calm, 60, "I may leave"); Check(TeamPot.Leave(), "I leave the pot"); yield return Until(() => !TeamPot.In, 25, "I am out"); Check(Math.Abs(Session.Balance - had - part) <= .01m, $"my part {part} is in my wallet: {had} -> {Session.Balance}"); Check(Session.ToBet == Session.Balance, "I play with my own money again"); yield return Meet("pot left"); } else { yield return Meet("pot left"); Check(!TeamPot.Desk.Pot.Has(_farWho) && TeamPot.In, "the friend is out, I am not"); } break;
                case "potoff":
                    if (!host) { yield return PutIn(Math.Min(400, Math.Floor(Session.Balance))); yield return Page("pot_friend_again"); yield return NoPage(); yield return Meet("pot again"); yield return Until(() => !TeamPot.Page.On && !TeamPot.In, 30, "it is off, and I am paid"); } else { yield return Meet("pot again"); yield return Rest(2); decimal mine = TeamPot.Page.Of(1).Part, had = Session.Balance; var r = TeamPot.Switch(false); Check(r.Ok, "switched off: " + r.Message); yield return Until(() => !TeamPot.Desk.On, 30, "everybody is paid"); yield return Rest(1); Check(Math.Abs(Session.Balance - had - mine) <= .01m && TeamPot.Desk.Pot.Worth == 0, $"my part {mine} is in my wallet: {had} -> {Session.Balance}"); } Check(!Session.Slot.State.ContainsKey("pot_home"), "nothing of the pot is left in my save"); break;
                case "potgone": case "pothome": yield return Gone(host, s == "pothome"); yield break;
            }
            yield return Rest(2); yield return PotSum(host, s); if (s == "potfloor" || s == "potplay" && !host) { if (Floors.Now != 1) yield return Lift(1); }
        }

        /// <summary>The line of the friend breaks in the middle of a round and never comes back.</summary>
        private static IEnumerator Gone(bool host, bool home)
        {
            string file = Path.Combine(GameRoot.Arg("-out"), "pot_gone.txt"); if (host && File.Exists(file)) File.Delete(file); yield return Meet("pot last"); for (int i = 0; i < 3 && !host; i++) { yield return Rest(1.5f); Friends.Me.Chat("pot last"); } yield return Rest(1); _potOver = true;
            if (!host && home) { decimal had = Session.Balance, part = TeamPot.Page.Of(Friends.Me.Id).Part; Friends.Stop(); GameRoot.Go("MenuMode"); yield return Rest(1); Check(Session.Balance == had + part, $"went home by the menu with my part {part}: {had} -> {Session.Balance}"); File.WriteAllText(file, MySum.ToString(System.Globalization.CultureInfo.InvariantCulture)); GameRoot.Go("GuestMode"); yield return Rest(1); yield break; }
            if (!host)
            {
                var t = Table("roulette"); yield return SitDown(t); yield return Until(() => t.Net.State.Phase <= TablePhase.Betting && !t.Busy, 60, "bets are open"); Friends.Me.Bet(t.Plot.id, 7, 0, 50); yield return Until(() => (t.Net.MySeat?.Stake ?? 0) == 50, 6, "my bet lies"); decimal carry = TeamPot.Hand; typeof(NetClient).GetField("_port", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(Friends.Me, 9); Friends.Me.ReadyUp(t.Plot.id); yield return Until(() => t.Busy, 60, "the ball rolls"); Cable(); decimal lost = 0; bool seen = false;
                yield return Until(() => { if (!seen && Friends.Me?.State == ClientState.Lost) seen = true; lost = TeamPot.Lost; return !Friends.On; }, 100, "the friend gives up"); yield return Rest(1); Check(seen && !TeamPot.Active, "the game together is over"); Check(OwnBook == _ownStart, "my wallet fits its books"); File.WriteAllText(file, MySum.ToString(System.Globalization.CultureInfo.InvariantCulture)); Note($"I carried {carry}, home with {Session.Balance}"); yield return Rest(1); yield break;
            }
            yield return Until(() => Friends.Me.Players.Count == 1, 120, "the friend is given up"); yield return Until(() => File.Exists(file), 60, "the friend has counted"); yield return Rest(.5f); decimal f = decimal.Parse(File.ReadAllText(file), System.Globalization.CultureInfo.InvariantCulture), sum = MySum + f + TeamPot.Desk.Pot.Worth; Check(sum == _teamStart, $"gone for good: all the money of the team {sum}, expected {_teamStart} (pot {TeamPot.Desk.Pot.Worth})"); Check(!TeamPot.Desk.Pot.Has(_farWho) && TeamPot.Desk.Wrong == 0, "the friend is not in the pot any more"); yield return Picture("pot_after"); 
            // and the host goes home as well
            Friends.Stop(); GameRoot.Go("MenuMode"); yield return Rest(1); Check(MySum + f == _teamStart, $"the host went home with {Session.Balance}: all the money {MySum + f}"); GameRoot.Go("GuestMode"); yield return Rest(2);
        }
    }
}
