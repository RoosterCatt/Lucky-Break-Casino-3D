using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>What a first evening over a real line brought up, step by step with a host and a friend: tools\quick.ps1 -Net "host,far:mend,1;join,far:mend,1" (or one of the steps).</summary>
    public static partial class NetTest
    {
        private static readonly string[] MendSteps = { "mendsee", "mendsign", "mendpage", "mendempty", "mendloan", "mendway", "mendgift", "mendgone" }; private const BindingFlags MendInside = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        private static decimal Hash(string s) { uint h = 2166136261; foreach (char c in s) h = (h ^ c) * 16777619; return h; }
        /// <summary>Everything simple that the rules of a game say about themselves.</summary>
        private static string Rules(Station s)
        {
            object g = s.GetType().GetField("_game", MendInside)?.GetValue(s); if (g == null) return ""; string T(object v) => v == null ? "-" : v is string x ? x : v is IEnumerable e ? "[" + string.Join(",", e.Cast<object>().Select(T)) + "]" : v is IFormattable f ? f.ToString(null, System.Globalization.CultureInfo.InvariantCulture) : v.ToString();
            return string.Join(" ", g.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0 && p.Name != "Rng").OrderBy(p => p.Name).Select(p => p.Name + "=" + T(p.GetValue(g))));
        }
        /// <summary>The cards of the game. At Ultimate guests of the house sit beside the player with closed cards of their own, others on every computer: only the open ones count there.</summary>
        private static string Cards_(Station s) => string.Join(" ", Watched.Look(s).Split(' ').Where(c => s.Plot.kind != "ultimate" && s.Plot.kind != "threecard" && s.Plot.kind != "paigow" && s.Plot.kind != "war" && s.Plot.kind != "faro" || c.EndsWith("u")));
        private static void Beside_(Station s, float x, float z) { var at = s.Root.TransformPoint(new Vector3(x, 0, z)); at.y = 0; Guest.PutAt(at, 0); Guest.LookAt(s.Root.position + Vector3.up * .85f); }

        private static IEnumerator See(bool play, string kind, bool late)
        {
            string at = kind + (late ? " late" : "") + (play == Friends.Hosting ? " 1" : " 2") /* a word counts only once for Meet */; var s = GameRoot.Stations.First(x => x.Plot.kind == kind && World.FloorOf(x.Plot.Pos.x) + 1 == Floors.Now); if (play)
            {
                Guest.StandBefore(s); yield return Rest(.5f); Guest.SitAt(s, 0); yield return Until(() => Guest.At == s, 5, "a chair at " + s.Plot.id); yield return Rest(1); yield return Meet(at + " sits"); decimal had = Session.Balance; int r0 = s.Rounds, steps = 0;
                for (double t = Now + 240, next = 0; Now < t && Guest.At == s && (s.Rounds == r0 || s.Busy);) { if (!s.Busy && Now > next) { s.AutoPlay(); steps++; next = Now + .6; } if (steps == 6 && kind != "slot" || kind == "slot" && s.Busy && steps == 1) { steps++; yield return Picture("see_" + at + "_player"); if (late) yield return Meet(at + " middle"); } yield return null; }
                Check(s.Rounds > r0, "a round at " + s.Plot.id); yield return Rest(1); Note(at + " " + Rules(s)); for (int i = 0; i < 2; i++) { Say("look", Hash(Rules(s) + (kind == "slot" ? "" : Cards_(s)))); Say("net", Session.Balance - had); yield return Rest(1.3f); } Note(at + " look " + Cards_(s)); yield return Meet(at + " seen"); yield return GetUp(); yield return Meet(at + " up"); yield break;
            }
            decimal mine = Session.Balance; int rounds = s.Rounds; _farNum.Remove("look"); _farNum.Remove("net"); if (late) Guest.PutAt(new Vector3(0, 0, -17), 0); else { Beside_(s, .75f, -1.75f); yield return Rest(1); yield return Cost(at + ", empty table"); } yield return Meet(at + " sits"); if (late) { yield return Meet(at + " middle"); Beside_(s, .75f, -1.75f); }
            yield return Until(() => s.Far, 60, "I see the game of my friend at " + s.Plot.id); if (kind == "slot") yield return Rest(1.2f); else yield return Until(() => Watched.StepsOf(s) >= (kind == "ultimate" || kind == "threecard" || kind == "sicbo" || kind == "paigow" || kind == "war" || kind == "faro" ? 1 : late ? 5 : 4) || _farNum.ContainsKey("net"), 120, "some steps"); yield return Picture("see_" + at + "_watcher"); if (!late) yield return Cost(at + ", game of my friend" + (s.Far ? "" : " (already over)"));
            yield return Until(() => _farNum.ContainsKey("look") && _farNum.ContainsKey("net"), 240, "the round of my friend is over"); double from = Now; decimal? won = null; string look = ""; while (Now < from + 9) { won = won ?? Watched.WonBy(_farWho == 0 ? Friends.Me.Players.First(p => p.Id != Friends.Me.Id).Id : _farWho); look = Rules(s) + (kind == "slot" ? "" : Cards_(s)); if (won.HasValue && Hash(look) == _farNum["look"]) break; yield return null; }
            Check(won == _farNum["net"], $"{at}: my friend won {_farNum["net"]}, I saw {won}"); if (kind != "slot") Check(Hash(look) == _farNum["look"], at + ": the same cards and numbers on both screens: " + look); yield return Picture("see_" + at + "_end"); Beside_(s, 1.25f, -.95f); yield return Rest(.7f); yield return Picture("see_" + at + "_close"); Beside_(s, .75f, -1.75f); Check(Session.Balance == mine && s.Rounds == rounds && s.OnTable == 0 && s.Risk == 0, at + ": no money of mine is in it");
            yield return Meet(at + " seen"); yield return Meet(at + " up"); yield return Until(() => !s.Far, 5, "the table is clean again"); yield return null; /* cards are gone at the end of the picture */ if (kind != "slot") Check(Cards_(s) == "", at + ": no cards are left: " + Cards_(s));
        }
        private static IEnumerator Cost(string what)
        {
            int cap = Application.targetFrameRate, sync = QualitySettings.vSyncCount; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; yield return Rest(.5f); var ms = new System.Collections.Generic.List<float>(); for (double end = Now + 3; Now < end;) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000); } Application.targetFrameRate = cap; QualitySettings.vSyncCount = sync; ms.Sort(); Note($"COST {what}: {ms[ms.Count / 2]:0.00} ms a picture in the middle, {ms[ms.Count * 95 / 100]:0.00} the slow ones, {ms.Count} pictures");
        }
        private static void Money_(decimal d) => Purse.Give(Session.Wallet, d - Session.Balance);
        private static decimal Own_ => Session.Balance + TeamPot.Mine - Session.Debt;

        private static IEnumerator StepMend(bool host, string s)
        {
            GuestMob.NoCard(); yield return Meet(s + " go"); int other = Friends.Me.Players.First(p => p.Id != Friends.Me.Id).Id; switch (s)
            {
                case "mendnew": foreach (var (kind, floor) in new[] { ("sicbo", 3), ("paigow", 4) }) { Floors.Jump(floor); yield return Rest(2); yield return Meet("new up " + floor); yield return See(!host, kind, false); yield return See(host, kind, false); } break;
                case "mendwar": { int floor = World.Plots.Any(p => p.kind == "war") ? Floors.Now : 5; if (floor != Floors.Now) Floors.Jump(floor); yield return Rest(2); yield return Meet("war up"); Games.War.TestTie = true; yield return See(!host, "war", false); yield return See(host, "war", false); } break;
                case "mendfaro": { int floor = World.Plots.Any(p => p.kind == "faro") ? Floors.Now : 6; if (floor != Floors.Now) Floors.Jump(floor); yield return Rest(2); yield return Meet("faro up"); Games.Faro.TestHigh = true; yield return See(!host, "faro", false); yield return See(host, "faro", false); } break;
                case "mendthree": Floors.Jump(2); yield return Rest(2); yield return Meet("three up"); /* the table stands on floor 2 */ yield return See(!host, "threecard", false); yield return See(host, "threecard", false); break;
                case "mendsee": foreach (string kind in new[] { "scoundrel", "pazaak", "ultimate", "slot" }) yield return See(!host, kind, false); yield return See(host, "scoundrel", true); yield return See(host, "pazaak", true); break;
                case "mendsign":
                    {
                        var t = Table("roulette"); if (!host) yield return Rest(2); /* not both for the same chair */ yield return SitDown(t); if (host) Friends.Me.Bet(t.Plot.id, 7, 0, 25); yield return Meet("sign sits"); yield return Until(() => t.Net.State.Phase <= TablePhase.Betting && !t.Busy, 60, "bets are open"); if (!host) { yield return Rest(1); yield return Picture("sign_own"); yield return Goal_(); yield return Picture("sign_long"); } yield return Meet("sign own"); if (host) Friends.Me.ClearBets(t.Plot.id); yield return GetUp(); yield return Meet("sign up");
                        Money_(2000); if (host) TeamPot.Switch(true); yield return PutIn(500); if (!host) yield return Rest(2); yield return SitDown(t); yield return Meet("sign sits 2"); if (host) Friends.Me.Bet(t.Plot.id, 7, 0, 25); yield return Until(() => t.Net.State.Phase <= TablePhase.Betting && !t.Busy, 60, "bets are open"); if (!host) { yield return Rest(2); yield return Goal_(); yield return Picture("sign_pot"); } yield return Meet("sign pot"); if (host) Friends.Me.ClearBets(t.Plot.id); yield return GetUp(); if (host) { yield return Rest(1); TeamPot.Switch(false); } yield return Until(() => !TeamPot.In, 30, "the pot is off");
                    } break;
                case "mendpage":
                    Money_(host ? 1500 : 14.8m); if (host) { TeamPot.Switch(true); yield return PutIn(1500); TeamPot.Carry(0); } yield return Meet("page host in"); if (!host) { yield return Rest(1); yield return Page("page_1_first"); yield return Press(KeyCode.Alpha3); yield return Press(KeyCode.Alpha1); yield return Until(() => TeamPot.In && TeamPot.Page.Of(Friends.Me.Id) != null, 10, "keys 3 and 1: all of my 14.80 is in"); yield return Rest(1.5f); yield return Picture("page_2_in"); for (int i = 0; i < 4; i++) { yield return Rest(1); yield return Press(KeyCode.Alpha1 + i); decimal would = TeamPot.Would(i); yield return Rest(3); Check(Math.Abs(TeamPot.Hand - would) <= Math.Max(1, would * .25m), $"choice {i + 1}: the page says {would}, I carry {TeamPot.Hand}"); } Check(TeamPot.Hand >= 1300, "14.80 put in, and I play with " + TeamPot.Hand); yield return Picture("page_3_all"); yield return NoPage(); } yield return Meet("page all");
                    if (host) { yield return Page("page_4_host"); yield return NoPage(); TeamPot.Switch(false); } yield return Until(() => !TeamPot.In && !TeamPot.Page.On, 40, "everybody is paid"); yield return Rest(1); Check(Session.Balance == (host ? 1500 : 14.8m), "everybody has the own money again: " + Session.Balance); break;
                case "mendempty": // anyone can join, also with an empty wallet
                    Money_(host ? 1500 : 0); if (host) { TeamPot.Switch(true); yield return PutIn(1500); TeamPot.Carry(0); } yield return Meet("empty host in"); if (!host)
                    {
                        yield return Until(() => TeamPot.Page.On && TeamPot.Wait == "", 20, "I can join"); yield return Rest(1); yield return Page("empty_1_page"); yield return Press(KeyCode.Alpha1); yield return Until(() => TeamPot.In && TeamPot.Page.Of(Friends.Me.Id) != null && TeamPot.Hand > 0, 10, "the key 1: I am in and carry chips"); yield return Rest(1.5f); yield return Picture("empty_2_in"); yield return NoPage(); Check(Session.Balance == 0 && TeamPot.Mine == 0 && TeamPot.Hand >= 700, $"wallet {Session.Balance}, my part {TeamPot.Mine}, I play with {TeamPot.Hand}");
                        yield return Alone("slot", 3); Check(Session.Balance == 0, "nothing went into my own wallet"); yield return Until(() => TeamPot.Wait == "" && GuestMob.Calm, 60, "I may leave"); Check(TeamPot.Leave(), "I leave"); yield return Until(() => !TeamPot.In, 25, "I am out"); Check(Session.Balance == 0, "and take nothing with me: " + Session.Balance);
                    }
                    yield return Meet("empty out"); if (host) { decimal worth = TeamPot.Desk.Pot.Worth; Check(!TeamPot.Desk.Pot.Has(_farWho) && TeamPot.Desk.Pot.PartOf(1) == worth && TeamPot.Desk.Pot.Balanced && TeamPot.Desk.Wrong == 0, $"all of the pot is mine again: {TeamPot.Desk.Pot.PartOf(1)} of {worth}"); TeamPot.Switch(false); yield return Until(() => !TeamPot.In && !TeamPot.Page.On, 40, "it is off"); Check(Session.Balance == worth, $"everything is in my wallet: {Session.Balance} of {worth}"); } else yield return Until(() => !TeamPot.Page.On, 40, "it is off"); yield return Meet("empty over"); break;
                case "mendloan":
                    {
                        Money_(host ? 1000 : .6m); if (host) { TeamPot.Switch(true); yield return PutIn(1000); } yield return Meet("loan pot"); if (host) { yield return Meet("loan done"); TeamPot.Switch(false); yield return Until(() => !TeamPot.In, 40, "paid"); Check(Session.Balance == 1000, "the host has the same: " + Session.Balance); break; }
                        yield return Until(() => TeamPot.Page.On && TeamPot.Wait == "", 20, "I can put in"); Check(TeamPot.Join(.6m), "60 cents into the pot"); yield return Until(() => TeamPot.Page.Of(Friends.Me.Id) != null, 10, "they are in"); yield return Rest(1); decimal own = Own_; Check(own == .6m && Session.CanBorrow, $"the house lends to somebody with {own}, all of it in the pot");
                        var t = Table("roulette"); yield return SitDown(t); yield return Rest(3); yield return Picture("loan_1_ask"); decimal purse = Purse.Total; yield return Press(KeyCode.B); yield return Rest(1); purse = Purse.Total - purse; decimal lent = Session.Debt; Check(lent > 0 && Session.Balance == lent && Own_ == own, $"borrowed at the table: wallet {Session.Balance}, debt {lent}, own {Own_}"); Check(!Session.CanBorrow, "no second loan");
                        yield return Rest(1.5f); yield return Picture("loan_2_put"); yield return Until(() => TeamPot.Wait == "", 20, "I can put in"); Ui.Robot = true; Ui.RobotMouse = new Vector2(-999, -999); Ui.RobotKey = KeyCode.B; while (Session.Balance > 0) yield return null; bool hidden = Session.CanBorrow; Ui.RobotKey = KeyCode.None; Ui.Robot = false; Check(!hidden, "no loan while the money is on its way into the pot");
                        yield return Until(() => Session.ToBet >= lent, 15, "I can bet " + lent); Check(Own_ == own, "nothing was won by it: " + Own_); yield return GetUp(); Cable(); bool never = true; for (double e = Now + 4; Now < e;) { never &= !Session.CanBorrow; yield return null; } Check(never, "no loan while the line is broken"); yield return Until(() => Friends.Me.State == ClientState.In, 25, "back"); yield return Rest(1); yield return Meet("loan done"); yield return Until(() => !TeamPot.In, 40, "paid"); Check(Session.Balance - Session.Debt == .6m, $"home with {Session.Balance}, debt {Session.Debt}"); Session.Wallet.SettleDebtOnLeave(); _farWon -= purse; /* that part of the loan went through the purse, paying back does not */ break;
                    }
                case "mendway":
                    {
                        var t = GameRoot.Stations.First(x => x.Plot.kind == "poker" && World.FloorOf(x.Plot.Pos.x) + 1 == Floors.Now); if (!host) { Money_(2000); Guest.StandBefore(t); yield return Rest(.5f); Guest.SitAt(t, 0); yield return Rest(2); }
                        yield return Meet("way sits"); if (host) { var a = Actors.Of(other); var chair = new Vector3(a.F.At.X, 0, a.F.At.Z); var to = t.Root.position - chair; to.y = 0; Guest.Set(chair + to.normalized * .4f + new Vector3(to.z, 0, -to.x).normalized * .3f, 0); } yield return Rest(3); yield return Meet("way stands"); if (!host) { yield return Picture("way_before_me"); Check(!Actors.Of(other).P.Go.activeSelf, "my friend in front of my eyes is not drawn"); }
                        yield return Meet("way seen"); if (host) Guest.Set(t.Root.TransformPoint(new Vector3(1.2f, 0, 2f)), 180); yield return Rest(3); yield return Meet("way behind"); if (!host) { yield return Picture("way_behind"); Check(Actors.Of(other).P.Go.activeSelf, "on the other side of the table he is drawn"); yield return GetUp(); } yield return Meet("way end"); break;
                    }
                case "mendgift":
                    {
                        Money_(host ? 300 : 500.55m); decimal mine = Session.Balance, own = HouseRules.OwnMoney; yield return Meet("gift money"); yield return Rest(1); IEnumerator Quiet_() { yield return Until(() => Friends.Me.State == ClientState.In && Gifts.Quiet, 60, "all is answered"); yield return Rest(2.5f); }
                        IEnumerator Sum_(string at, decimal here) { yield return Quiet_(); Check(Session.Balance == here, $"{at}: I have {Session.Balance}, expected {here}"); string left = "sum" + at.Replace(" ", ""); if (!host) for (double e = Now + 60; Now < e && !_farHeard.Contains(at);) { Say(left, Session.Balance); yield return Rest(2.5f); } else { yield return Until(() => _farNum.ContainsKey(left), 60, "the friend's sum"); decimal has = _farNum.TryGetValue(left, out var l) ? l : -1; Check(has + Session.Balance == 800.55m, $"{at}: together {has + Session.Balance}"); } yield return Meet(at); }
                        if (!host) { Check(Gifts.Can == 500.55m && Gifts.Give(other, 200.5m), "200.50 for the host"); Check(!Gifts.Give(other, 200), "not two at once"); } yield return Rest(2); yield return Meet("gift 1"); yield return Sum_("gift one way", host ? 500.5m : 300.05m); if (host) Check(HouseRules.OwnMoney == own, $"a gift is not own money for the floors: {own} -> {HouseRules.OwnMoney}");
                        if (host) Check(Gifts.Give(other, 200.5m), "and back"); yield return Rest(2); yield return Meet("gift 2"); yield return Sum_("gift back", mine); Check(HouseRules.OwnMoney == own, "own money as before: " + HouseRules.OwnMoney);
                        // the line breaks at every word, before and after it: the friend gives, then the friend receives
                        foreach (string at in new[] { ">a", "+a", "<y", "=y", ">c", "+c", "<k", "=k", "<r", "=r", ">r", "+r", "<g", "=g", ">k", "+k" })
                        {
                            bool gives = ">a+a<y=y>c+c<k=k".Contains(at) == !host, cut = false; string name = "cut " + at; yield return Meet(name); decimal had = Session.Balance; if (!host) Gifts.Cut = m => { if (cut || m != at) return false; cut = true; Cable(); return true; };
                            if (gives) { yield return Rest(1.5f); /* the other one gets the cut ready */ Check(Gifts.Give(other, 10), name + ": " + Gifts.Wait); yield return Rest(.5f); yield return Quiet_(); decimal gone = had - Session.Balance; Check(gone == 0 || gone == 10, $"{name}: {gone} given"); /* the host drops chat that comes too fast: say it until it is heard */ for (double e = Now + 60; Now < e && !_farHeard.Contains(name + " end");) { Say("left" + name.Replace(" ", ""), Session.Balance); yield return Rest(2.5f); } }
                            else { string left = "left" + name.Replace(" ", ""); yield return Until(() => _farNum.ContainsKey(left), 60, "the giver is done"); decimal has = _farNum.TryGetValue(left, out var l) ? l : -1, came = Session.Balance - had; Check((came == 0 || came == 10) && has + Session.Balance == 800.55m, $"{name}: {came} arrived, together {has + Session.Balance}"); }
                            if (!host) { Check(cut, name + ": the line was cut there"); Gifts.Cut = null; } yield return Meet(name + " end");
                        }
                        if (!host) { decimal was = Session.Balance, before = Session.Balance - Purse.Total; PauseMenu.Show(); yield return Rest(.7f); yield return Picture("gift_page"); PauseMenu.Close(); yield return Rest(.5f); Money_(0); Check(Session.Borrow() && Gifts.Can == 0 && !Gifts.Give(other, 50), "borrowed money stays here: " + Gifts.Wait); PauseMenu.Show(); yield return Rest(.7f); yield return Picture("gift_borrowed"); PauseMenu.Close(); Money_(Session.Debt); Session.Wallet.SettleDebtOnLeave(); Money_(was); _farWon += Session.Balance - Purse.Total - before; /* the loan, there and back past the purse */ } yield return Meet("gift end"); break;
                    }
                case "mendgone": // the friend goes home in the middle of a gift and comes back later as a new player
                    {
                        Money_(host ? 300 : 500); yield return Meet("gone money"); int k = 0; foreach (string at in new[] { ">c", "<g", ">k" })
                        {
                            string name = "gone " + at; bool gives = (at == ">c") == !host; other = Friends.Me.Players.First(p => p.Id != Friends.Me.Id).Id; decimal had = Session.Balance; yield return Meet(name); bool lost = false; if (!host) Gifts.Cut = m => { if (m == at) lost = true; return m == at; };
                            yield return Rest(1.5f); if (gives) Check(Gifts.Give(other, 30), name + ": 30 given " + Gifts.Wait); if (!host)
                            {
                                yield return Until(() => lost, 20, "the word " + at + " is lost"); yield return null; Friends.Stop(); GameRoot.Go("MenuMode"); Gifts.Cut = null; yield return Rest(2); Check(Session.Balance == had + (at == ">c" ? -30 : at == "<g" ? 0 : 30) && Gifts.Waiting == (at == ">c" ? 30 : 0), $"{name}: at home with {Session.Balance}, on the way {Gifts.Waiting}");
                                if (at == ">c") { typeof(Gifts).GetField("_way", MendInside).SetValue(null, null); Check(Gifts.Waiting == 30, "the save knows it too: " + Gifts.Waiting); string file = Session.Slot.PathOf("auto"); yield return Until(() => System.IO.File.Exists(file) && System.IO.File.ReadAllText(file).Contains("giftsent"), 5, "it is written on the disk"); }
                                Friends.Join("127.0.0.1", int.Parse(GameRoot.Arg("-netport")), "secret", "Vance", 0); yield return Until(() => GuestMob.On && Friends.Me.State == ClientState.In, 60, "in again"); Ears(); _farHeard.Clear(); _farPassed.Clear(); 
                            }
                            else
                            {
                                yield return Until(() => Friends.Me.Players.All(p => p.Id != other), 60, "the friend is gone"); yield return Rest(1); Check(Session.Balance == had - (at == ">c" ? 0 : 30) && Gifts.Waiting == (at == ">c" ? 0 : 30), $"{name}: alone with {Session.Balance}, on the way {Gifts.Waiting}"); if (at == "<g") { PauseMenu.Show(); yield return Rest(.7f); yield return Picture("gift_waits"); PauseMenu.Close(); }
                                yield return Until(() => Friends.Me.Players.Any(p => p.Id != Friends.Me.Id), 90, "the friend is back"); _farWho = Friends.Me.Players.First(p => p.Id != Friends.Me.Id).Id; _farHeard.Clear(); _farPassed.Clear(); yield return Until(() => GuestMob.Mob.Players.Any(p => p.Number == _farWho), 30, "the friend is in the story");
                            }
                            k++; yield return Meet(name + " back"); yield return Until(() => Gifts.Quiet, 30, "nothing is on the way any more"); yield return Rest(4); decimal want = host ? (k == 1 ? 330 : k == 2 ? 300 : 270) : k == 1 ? 470 : k == 2 ? 500 : 530; Check(Session.Balance == want, $"{name}: after coming back I have {Session.Balance}, right is {want}"); yield return Meet(name + " end");
                        }
                        break;
                    }
            }
            yield return Rest(1);
        }
        /// <summary>The quest line as long as the longest one of the story.</summary>
        private static IEnumerator Goal_() { float bare = TeamPot.In ? 212 : 160; int n = 0; for (int i = 0; i < 200 && n < 4; i++) { LongGoal(); yield return null; n = GuestMob.Below > bare + 30 ? n + 1 : 0; } LongGoal(); Check(n == 4, "the quest line is there, the sign begins at " + GuestMob.Below); }
        private static void LongGoal() { var tale = typeof(GuestMob).GetProperty("Tale", MendInside).GetValue(null); tale.GetType().GetProperty("On").SetValue(tale, true); typeof(GuestMob).GetField("_goal", MendInside).SetValue(null, new GuestMob.Aim3 { Text = "Meet Coco at the bar and give her $2,000  (take the lift)" }); }
    }
}
