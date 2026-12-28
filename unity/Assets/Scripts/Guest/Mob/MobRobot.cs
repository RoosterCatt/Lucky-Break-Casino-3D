using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Baccarat;
using Casino.Core.Blackjack;
using Casino.Core.Craps;
using Casino.Core.Roulette;
using Casino.Core.Slots;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;
using MobStage = Casino.Mob.Stage;

namespace Lbc
{
    /// <summary>"mob:pages-40": keys and mouse on every page of the mob, then 40 seconds at random. "mob:lucky-30": honest evenings with the real rules, 30 for each game, and what the house thought of the winners.</summary>
    public static partial class MobTest
    {
        private static int _good; private static readonly HashSet<string> _clicked = new HashSet<string>();
        private static void Is(bool ok, string what) { if (ok) _good++; Check(ok, what); }
        private static KeyCode K(Act a) => Keys.Of(a).Now[0];
        private static IEnumerator Press(Act a) { Ui.RobotKey = K(a); yield return null; Ui.RobotKey = KeyCode.None; yield return null; yield return null; }
        private static IEnumerator Click(string label) { yield return null; var b = GameRoot.Ui.Seen.FirstOrDefault(x => x.label.StartsWith(label) || x.label == GuestMob.Said(label)); if (b.label == null) { Is(false, $"no button \"{label}\" on {GuestMob.TestPage}; there are: " + string.Join(", ", GameRoot.Ui.Seen.Select(x => x.label))); yield break; } _clicked.Add(b.label); Ui.RobotMouse = b.at; yield return null; Ui.RobotClick = true; yield return null; Ui.RobotClick = false; Ui.RobotMouse = new Vector2(-999, -999); yield return null; }
        private static IEnumerator Wait(int frames) { for (int i = 0; i < frames; i++) yield return null; }
        private static void Page(string want, string how) => Is(GuestMob.TestPage == want, $"{how}: page is {GuestMob.TestPage}, not {want}");
        /// <summary>Answers a talk to its end, with keys and mouse in turn.</summary>
        private static IEnumerator Talks(string where, System.Random r)
        {
            int turn = 0; while (GuestMob.My.Talk != null && turn++ < 60)
            {
                yield return Wait(15); var t = GuestMob.My.Talk; if (t == null) break; string was = t.NodeId + t.Text; int n = GuestMob.Mob.Answers(GuestMob.Me).Count; Is(n > 0, "a talk without answers"); if (n == 0) yield break; int i = r.Next(Math.Min(4, n)); if (turn % 2 == 0) yield return Press(Act.Answer1 + i); else yield return Click(GuestMob.Said(GuestMob.Mob.Answers(GuestMob.Me)[i].Text));
                Is(GuestMob.My.Talk == null || GuestMob.My.Talk.NodeId + GuestMob.My.Talk.Text != was || GuestMob.My.Talk.NodeId == t.NodeId, where + ": the answer changed nothing");
            }
            Is(GuestMob.My.Talk == null, where + ": the talk does not end");
        }
        private static IEnumerator Pages(int seconds)
        {
            _good = 0; _clicked.Clear(); bool robot = Ui.Robot; Ui.Robot = true; Ui.RobotMouse = new Vector2(-999, -999); GuestMob.Clock = 0; var r = new System.Random(GameRoot.Seed);
            GuestMob.Demo("intro"); yield return Wait(3); Page("Intro", "start"); yield return Click("Free play"); Page("Floor", "Free play"); Is(!GuestMob.StoryOn, "free play started a story"); GuestMob.Demo("intro"); yield return Wait(3); yield return Click("Quiet house"); Is(!GuestMob.On && Session.Slot.Mob == "quiet" && GameObject.Find("Mob") == null, "Quiet house does not switch the mob off"); GuestMob.Change("full"); yield return Wait(3); Is(GuestMob.On, "the mob does not come back"); Page("Floor", "switched on again");
            yield return Press(Act.Journal); Page("Journal", "key"); yield return Press(Act.Menu); Page("Floor", "journal closed by key"); Is(!PauseMenu.IsOpen, "the key that closes the journal opens the menu"); yield return Press(Act.Journal); yield return Click("Close"); Page("Floor", "journal closed by mouse");
            GuestMob.Demo("word"); yield return Wait(3); Page("Word", "a quiet word"); yield return Press(Act.Menu); Page("Floor", "Good night"); yield return Press(Act.Word); Page("Word", "key"); decimal had = Purse.Balance; yield return Press(Act.Answer1); yield return Press(Act.Answer2); Is(Purse.Balance == had - 10, "the tip was " + (had - Purse.Balance)); yield return Press(Act.Answer3); Page("Word", "after three answers"); yield return Click("Envelope $200"); Is(GuestMob.Mob.Player(GuestMob.Me).Pocket == Purse.Balance, "envelope: books differ"); if (GuestMob.TestPage == "Word") yield return Click("Good night"); yield return Talks("after the envelope", r);
            GuestMob.Demo("park"); yield return Wait(3); Page("CarPark", "car park"); yield return Click("To your car"); yield return Talks("in the car", r); Page("Car", "to the car"); foreach (string part in Enum.GetNames(typeof(Part))) yield return Click(part); yield return Click("Hat"); int own = GuestMob.My.Wardrobe.Count; var buy = GameRoot.Ui.Seen.Where(b => b.label.StartsWith("Buy ")).ToList(); if (buy.Count > 0) { yield return Click(buy[0].label); Is(GuestMob.My.Wardrobe.Count == own + 1, "nothing was bought"); }
            yield return Click("Put on"); yield return Click("Change"); Is(GuestMob.My.Person.Look.At(Part.Hat) != null, "no hat after Change"); decimal boot = GuestMob.My.Boot, purse = Purse.Balance; yield return Click("In 100"); Is(GuestMob.My.Boot == boot + 100 && Purse.Balance == purse - 100, "In 100"); yield return Click("Out 100"); Is(GuestMob.My.Boot == boot && Purse.Balance == purse, "Out 100"); yield return Click("All in"); Is(Purse.Balance < 1, "All in"); yield return Click("All out"); Is(GuestMob.My.Boot < 1, "All out"); if (GameRoot.Ui.Seen.Any(b => b.label == "In bag")) { yield return Click("In bag"); yield return Click("To bag"); }
            yield return Press(Act.Menu); Page("CarPark", "Get out by key"); yield return Click("The smoker"); yield return Talks("smoker", r); if (GuestMob.Where == MobPlace.CarPark) { yield return Click("Go in"); yield return Talks("at the door", r); } Page("Floor", "Go in"); int worn = GuestMob.My.Person.Look.Items.Count; yield return Press(Act.Hat); int off = GuestMob.My.Person.Look.Items.Count; Is(off < worn, "hat key: off"); yield return Press(Act.Hat); Is(GuestMob.My.Person.Look.Items.Count > off, "hat key: on again");
            G.PutAt(GuestMob.Spots["washroom"], 0); yield return Wait(2); yield return Press(Act.Use); Page("Washroom", "key"); foreach (string part in new[] { "Glasses", "Hat", "Clothes" }) yield return Click(part); yield return Press(Act.Menu); Page("Floor", "back from the washroom");
            GuestMob.Demo("kitchen"); yield return Wait(3); Page("Kitchen", "kitchen"); yield return Click("Back to the floor"); Page("Floor", "back from the kitchen");
            foreach (bool seat in new[] { true, false }) { GuestMob.Demo("bar"); if (!seat) G.StandUp(); yield return Wait(2); double tipsy = GuestMob.My.Tipsy; GuestMob.TestDrink(); yield return Wait(2); yield return Press(seat ? Act.SeatAnswer1 : Act.Answer1); Is(GuestMob.My.Tipsy > tipsy, "Take the glass, " + (seat ? "seated" : "on foot")); GuestMob.TestDrink(); yield return Wait(2); tipsy = GuestMob.My.Tipsy; yield return Press(seat ? Act.SeatAnswer2 : Act.Answer2); Is(GuestMob.My.Tipsy <= tipsy, "No, thank you"); }
            for (int k = 0; k < 2; k++) { GuestMob.Demo("dinner"); yield return Wait(3); Is(GuestMob.My.InviteMinutes > 0, "no invitation"); yield return Press(k == 0 ? Act.SeatAnswer2 : Act.SeatAnswer1); Is(k == 0 ? GuestMob.My.Talk == null && GuestMob.My.InviteMinutes <= 0 : GuestMob.My.Talk != null, "answer to the invitation " + k); yield return Talks("dinner", r); }
            int tried = 0; for (int k = 0; k < 4; k++) { GuestMob.Demo("hunt"); GuestMob.TestTried = false; yield return Wait(20); Is(GuestMob.Hunted, "no hunt"); if (k < 2) { if (!GuestMob.TestWay) continue; tried++; yield return Press(Act.Answer1); } else { G.PutAt(GuestMob.Spots[k == 2 ? "side_door" : "laundry"], 0); yield return Wait(2); yield return Press(Act.Use); } Is(!GuestMob.Hunted || GuestMob.My.Talk != null || GuestMob.Where != MobPlace.Floor || GuestMob.TestTried, "way out " + k + " did nothing"); yield return Talks("way out", r); }
            for (int k = 0; k < 6; k++) { GuestMob.Demo("talk"); yield return Wait(3); Is(GuestMob.TestPage == "Talk", "caught, but the page is " + GuestMob.TestPage); yield return Talks("caught", r); }
            GuestMob.Demo("stone"); yield return Wait(8); Page("Stone", "headstone"); yield return Click("The next face"); Is(GuestMob.TestPage != "Stone", "the headstone stays"); yield return Talks("after the headstone", r);
            GuestMob.Demo("car"); yield return Wait(3); yield return Click("Drive home"); yield return Talks("driving home", r); if (GuestMob.Where == MobPlace.Home) { int evening = GuestMob.Mob.Evening; yield return Click("The next evening"); Is(GuestMob.Mob.Evening == evening + 1, "no next evening"); }
            GuestMob.Demo("park"); yield return Wait(3); yield return Click("Leave"); Is(GameRoot.Mode is MenuMode && !GuestMob.On, "Leave"); GameRoot.Go("GuestMode"); yield return Wait(3); Page("CarPark", "back from the menu"); Audit("all pages");
            string planned = $"ways out by number key {tried}, {_good} checks good, {_clicked.Count} different buttons"; int clicks = 0, left = 0; GuestMob.Clock = 30; string[] start = { "hunt", "talk", "park", "car", "kitchen", "word", "bar", "wash", "stone", "dinner", "journal" }; int frames = seconds * 30; var pages = new Dictionary<string, int>(); Act[] keys = { Act.Answer1, Act.Answer2, Act.Answer3, Act.Answer4, Act.SeatAnswer1, Act.SeatAnswer2, Act.Journal, Act.Hat, Act.Word, Act.Use, Act.Menu, Act.Confirm };
            for (int i = 0; i < frames; i++)
            {
                if (i % 150 == 0) { if (!(GameRoot.Mode is GuestMode)) GameRoot.Go("GuestMode"); if (G.At == null || G.At.CanLeave) GuestMob.Demo(start[i / 150 % start.Length]); } if (!(GameRoot.Mode is GuestMode)) { left++; GameRoot.Go("GuestMode"); } if (PauseMenu.IsOpen) PauseMenu.Close(); pages[GuestMob.TestPage] = pages.TryGetValue(GuestMob.TestPage, out int c) ? c + 1 : 1;
                Ui.RobotClick = false; Ui.RobotKey = KeyCode.None; if (i % 3 == 0 && GameRoot.Ui.Seen.Count > 0) Ui.RobotMouse = GameRoot.Ui.Seen[r.Next(GameRoot.Ui.Seen.Count)].at; else if (i % 3 == 1) { if (r.Next(4) == 0) Ui.RobotKey = K(keys[r.Next(keys.Length)]); else { Ui.RobotClick = true; clicks++; } } yield return null;
            }
            Ui.RobotClick = false; Ui.RobotKey = KeyCode.None; Ui.RobotMouse = new Vector2(-999, -999); if (!(GameRoot.Mode is GuestMode)) GameRoot.Go("GuestMode"); if (PauseMenu.IsOpen) PauseMenu.Close(); for (int i = 0; i < 3000 && G.At != null && !G.At.CanLeave; i++) { if (!G.At.Busy) G.At.AutoPlay(); yield return null; } G.StandUp(); Ui.Robot = robot; Debug.Log($"SOAK MOB PAGES: {planned}; at random {clicks} clicks, left for the menu {left} times, pictures per page: " + string.Join(", ", pages.Select(p => p.Key + " " + p.Value)));
        }

        // ---- old saves, loading, the setting

        private static IEnumerator Old()
        {
            _good = 0; GuestMob.Clock = 1; Encounters.SetLevel(0); var slot = Session.Slot; decimal money = Session.Balance;
            // a save from before the mob: no word of it in the file
            GameRoot.Go("MenuMode"); slot.State.Remove("mob"); slot.State.Remove("mob_told"); SaveFile.Flush(); slot.Pack().Write(slot.PathOf("auto")); SaveFile.Flush(); slot.Unpack(SaveFile.Read(slot.PathOf("auto"))); Is(!slot.State.Keys.Any(k => k.StartsWith("mob")), "the old save is not old"); GameRoot.Go("GuestMode"); yield return Wait(5); Page("Intro", "old save"); Is(GuestMob.On && Session.Balance == money && GuestMob.My.Pocket == money && GuestMob.My.Boot == 0, "old save: money"); Is(GuestMob.Mob.Danger(GuestMob.Me) == 0, "old save: danger");
            GuestMob.TestTold(); yield return Wait(3); G.SitAt(GameRoot.Stations.First(x => x.Plot.kind == "roulette")); Session.Round(10, 20); yield return Wait(10); Is(GuestMob.BooksEqual, "old save: first round"); G.StandUp(); yield return Wait(3);
            // going back to a quick save takes the car and the bar back as well
            Is(Saves.Save(slot, "quick") == "", "quick save"); money = Session.Balance; double bar = GuestMob.Mob.Danger(GuestMob.Me); GuestMob.Mob.Go(GuestMob.Me, MobPlace.CarPark); GuestMob.Mob.Go(GuestMob.Me, MobPlace.Car); while (GuestMob.My.Talk != null) GuestMob.TestAnswer(true); GuestMob.Do(m => m.ToBoot(GuestMob.Me, 300)); Is(GuestMob.My.Boot == 300 && Session.Balance == money - 300, "300 into the car"); while (GuestMob.My.Talk != null) GuestMob.TestAnswer(true); string no = Saves.Load(slot, "quick"); Is(no == "", "quick load: " + no); GuestMob.TestAdded += 300; /* loading brought them back */ yield return Wait(3); Is(Session.Balance == money && GuestMob.My.Boot == 0 && GuestMob.Where == MobPlace.Floor, $"after loading: wallet {Session.Balance} of {money}, car {GuestMob.My.Boot}, {GuestMob.Where}");
            // a file that cannot be read
            GameRoot.Go("MenuMode"); slot.State["mob"] = "{\"broken"; money = Session.Balance; GameRoot.Go("GuestMode"); yield return Wait(3); Is(GuestMob.On && Session.Balance == money && slot.State.TryGetValue("mob_broken", out var b) && b == "{\"broken", "broken text"); slot.State.Remove("mob_broken");
            // the setting in the middle of a hunt
            var w = Win(); while (w.MoveNext()) yield return null; G.StandUp(); yield return Wait(30); Is(GuestMob.Hunted && GuestMob.Suits > 0, "no hunt"); money = Session.Balance; int people = Crowd.Everybody.Count(); GuestMob.Change("quiet"); yield return Wait(5); Is(!GuestMob.On && slot.Mob == "quiet" && GuestMob.Limit == decimal.MaxValue && GameObject.Find("Mob") == null && GuestMob.Suits == 0 && Session.Balance == money, "Quiet house in a hunt"); Is(Saves.WhyNoWayBack(slot) == "", "Quiet house: loading is still forbidden"); GameRoot.Go("MenuMode"); yield return null; SaveFile.Flush(); slot.Unpack(SaveFile.Read(slot.PathOf("auto"))); GameRoot.Go("GuestMode"); yield return Wait(60); Is(!GuestMob.On && slot.Mob == "quiet" && Session.Balance == money, "Quiet house after loading");
            GuestMob.Change("light"); yield return Wait(3); Is(GuestMob.On && GuestMob.Mob.Temper == HouseTemper.Light && GuestMob.Hunted, "the hunt does not wait"); GuestMob.Change("full"); yield return Wait(3); Is(GuestMob.Mob.Temper == HouseTemper.Normal, "full"); for (int i = 0; i < 5 && GuestMob.Hunted; i++) { GuestMob.TestClose(); GuestMob.Change("full"); yield return Wait(3); Is(GuestMob.Hunted, "caught while loading by somebody who is not there yet"); } float t = 0; while (GuestMob.Hunted && t < 150) { t += Time.captureDeltaTime; yield return null; } Is(!GuestMob.Hunted, "the hunt never ends"); while (GuestMob.My.Talk != null) { GuestMob.TestAnswer(false); yield return null; } GuestMob.TestHome(); Debug.Log($"SOAK MOB OLD: {_good} checks good");
        }

        // ---- two copies over 127.0.0.1: quick.ps1 -Net "host,mob,90;join,mob,75"

        public static bool NetOn; private static Vector3? _show; private static int _frame, _hunts, _talks, _wait, _shown; private static bool _was;
        public static void NetStart() { NetOn = true; GuestMob.TestOn = true; GuestMob.Clock = 3; }
        /// <summary>One picture of the play loop. The host wins on paper only (the wallet is not touched), is hunted and caught again and again; the friend goes and looks at the suits. True: take a picture now.</summary>
        public static bool Net(bool host)
        {
            if (!NetOn || !(GameRoot.Mode is GuestMode)) return false; if (_frame++ == 0 && !host) Friends.Me.Chatted += (who, t) => { if (!t.StartsWith("suit ")) return; var v = t.Substring(5).Split('/'); _show = new Vector3(int.Parse(v[0]) / 100f, 0, int.Parse(v[1]) / 100f); _wait = 0; };
            if (!host) { if (GuestMob.On && GuestMob.Mob.Far == null) Check(false, "the friend has a mob of his own, not a mirror"); if (GuestMob.On && GuestMob.My.Talk != null && _frame % 20 == 0) GuestMob.TestAnswer(false); if (_show == null || G.At != null && !G.At.CanLeave) return false; if (_wait++ == 0) { G.StandUp(); var p = _show.Value + new Vector3(0, 0, -3); G.PutAt(World.ZoneAt(p) != null ? p : _show.Value, 0); G.LookAt(_show.Value + Vector3.up * 1.2f); } if (_wait < 14) return false; _show = null; return _shown++ < 4; }
            if (!GuestMob.On) { Check(false, "the host has no mob"); NetOn = false; return false; } bool now = GuestMob.Hunted; if (now && !_was) { _hunts++; _wait = 0; } _was = now; if (now && G.At != null && G.At.CanLeave) G.StandUp(); if (now && ++_wait == 60 && GuestMob.Suits > 0) { var s = GuestMob.SuitAt; Friends.Me.Chat($"suit {(int)(s.x * 100)}/{(int)(s.z * 100)}"); return true; }
            if (GuestMob.My.Talk != null) { if (_frame % 20 == 0) { _talks++; GuestMob.TestAnswer(false); } } else if (GuestMob.Where != MobPlace.Floor || GuestMob.TestPage != "Floor") { if (_frame % 60 == 0) GuestMob.TestHome(); }
            else if (!now && _frame > 150 && _frame % 3 == 0 && G.At != null) GuestMob.TestPaper(_frame % 6 == 0); if (_frame % 30 == 0) Check(GuestMob.Where != MobPlace.Floor || G.At != null && !G.At.CanLeave || GuestMob.BooksEqual || GuestMob.TestSync(), "books differ"); return false;
        }
        public static void NetReport() { if (!NetOn) return; Debug.Log($"SOAK NET mob: on here: {GuestMob.On}, {_hunts} hunts, {_talks} answers, {_shown} looks at the suits, the mob moved {Purse.Total}, {Bad} wrong"); foreach (string l in MobClock.Report().Split('\n')) if (GuestMob.On) Debug.Log("SOAK NET " + l.Substring(5)); }

        // ---- honest evenings with the real rules, fast

        private sealed class Tables
        {
            private readonly IRng _r; private readonly Shoe _shoe = new Shoe(6, 78); private readonly BaccaratGame _bac; private double _running; public Tables(IRng r) { _r = r; _bac = new BaccaratGame(r, 8, 60); }
            public (decimal stake, decimal back, double? count) Play(string game, decimal bet)
            {
                switch (game)
                {
                    case "red": return (bet, RouletteTable.Settle(GuestMob.Wheel(new List<RouletteBet> { RouletteBet.Red(bet) }), RouletteWheel.Spin(_r)).TotalReturned, null);
                    case "numbers": { var l = new List<RouletteBet>(); decimal one = Math.Max(1, Math.Floor(bet / 5)); foreach (int n in new[] { 7, 11, 17, 23, 32 }) l.Add(RouletteBet.StraightUp(n, one)); return (one * 5, RouletteTable.Settle(GuestMob.Wheel(l), RouletteWheel.Spin(_r)).TotalReturned, null); }
                    case "baccarat": return (bet, BaccaratMath.Returned(_r.NextDouble() < .5 ? BaccaratBet.Player : BaccaratBet.Banker, _bac.PlayCoup().Outcome, bet), null);
                    case "craps": { var t = new CrapsTable(); t.PlaceBet(CrapsBetType.PassLine, bet); decimal s = 0, b = 0; while (s == 0) { var x = t.Roll(DiceRoll.Roll(_r)); s += x.TotalStaked; b += x.TotalReturned; } return (s, b, null); }
                    case "slot": { var m = SlotCatalog.All[_r.Next(0, SlotCatalog.All.Count)]; decimal unit = m.TotalBet(m.Denominations[0], 1); return (bet, Math.Round(SlotEngine.Spin(m, _r, m.Denominations[0], 1).TotalWin / unit * bet, 2), null); }
                    default:
                        if (_shoe.ShouldShuffleForNewRound) { _shoe.Shuffle(_r); _running = 0; } double count = _running / (_shoe.Remaining / 52.0); var g = new BlackjackGame(BlackjackRules.VegasClassic, _shoe, _r); g.Start(new[] { bet }); if (g.InsuranceOffered) g.TakeInsurance(false);
                        while (g.Phase == BlackjackPhase.PlayerActions) { var h = g.CurrentHand; int up = BlackjackHand.BlackjackValue(g.DealerUpcard), total = h.Total; var o = g.ActionOptions(); bool hit = h.IsSoft ? total <= 17 : total <= 11 || total <= 16 && up >= 7; g.Act(!h.IsSoft && (total == 11 || total == 10 && up < 10) && o.Contains(BlackjackAction.Double) ? BlackjackAction.Double : hit ? BlackjackAction.Hit : BlackjackAction.Stand); }
                        var done = g.Settle(); void See(Casino.Core.Poker.Card c) { int v = BlackjackHand.BlackjackValue(c); _running += v <= 6 ? 1 : v >= 10 ? -1 : 0; } foreach (var h in g.Hands) foreach (var c in h.Cards) See(c); foreach (var c in g.Dealer.Cards) See(c); return (done.TotalStaked, done.TotalReturned, count);
                }
            }
        }
        /// <summary>Every evening has 45 minutes, four rounds a minute. The guest is human: the usual bet is 10, sometimes double, more after a win, and the table is changed now and then.</summary>
        private static IEnumerator Lucky(int evenings)
        {
            GuestMob.Clock = 0; Time.captureDeltaTime = .1f; Encounters.SetLevel(0); int known = 0; var all = new List<(string game, decimal net, decimal most, MobStage top, double bar, bool talk)>(); int seed = GameRoot.Seed * 1000; foreach (string game in new[] { "blackjack", "red", "numbers", "baccarat", "craps", "slot" }) for (int e = 0; e < evenings; e++)
            {
                /* every third guest is lively: runs, bets five times as much on a whim, and often gets up right after a win. Three evenings with the same face, then a new one */ bool lively = e % 3 == 1; if (e % 3 == 0) GuestMob.TestFresh(); else { G.StandUp(); GuestMob.TestHome(); if (GuestMob.Mob.Danger(GuestMob.Me) >= 5) known++; } var rng = new SeededRng(++seed); var t = new Tables(rng); string kind = game == "red" || game == "numbers" ? "roulette" : game; var tables = GameRoot.Stations.Where(x => x.Plot.kind == kind).ToList(); int at = 0; G.StandUp(); G.SitAt(tables[0]); decimal net = 0, most = 0, bet = 10, usual = e % 6 > 3 ? 50 : 10; var top = MobStage.Nobody; double bar = 0; bool won = false, talk = false; Fill();
                for (int i = 0; i < 180; i++)
                {
                    Fill(); bet = usual * (lively && rng.NextDouble() < .04 ? 5 : rng.NextDouble() < .15 || won && rng.NextDouble() < .3 ? 2 : 1); if (lively && i % 45 == 20) GuestMob.Did(Deed.Running); if (i > 0 && (i % 60 == 0 || lively && won && rng.NextDouble() < .1)) { G.StandUp(); G.SitAt(tables[++at % tables.Count]); } var (s, b, count) = t.Play(game, bet); if (count.HasValue) GuestMob.Opening(bet, count.Value, false); Session.Round(s, b); won = b > s; net += b - s; most = Math.Max(most, net); GuestMob.Pass(.25);
                    var st = GuestMob.Mob.StageOf(GuestMob.Me); if (st > top) top = st; bar = Math.Max(bar, GuestMob.Mob.Danger(GuestMob.Me)); if (GuestMob.Hunted) break; if (GuestMob.My.Talk != null) { talk = true; for (int k = 0; k < 60 && GuestMob.My.Talk != null; k++) GuestMob.TestAnswer(true); if (GuestMob.Where != MobPlace.Floor) break; } if (i % 6 == 0) yield return null;
                }
                all.Add((game, net / usual, most / usual, top, bar, talk));
            }
            G.StandUp(); GuestMob.TestFresh(); string Line(string name, List<(string game, decimal net, decimal most, MobStage top, double bar, bool talk)> l) => l.Count == 0 ? name + ": none" : $"{name}: {l.Count} evenings, bar on average {l.Average(x => x.bar):0}, highest {l.Max(x => x.bar):0}; noticed {l.Count(x => x.top >= MobStage.Noticed)}, watched {l.Count(x => x.top >= MobStage.Watched)}, pressed {l.Count(x => x.top >= MobStage.Pressed)}, hunted {l.Count(x => x.top >= MobStage.Hunted)}, best result +{l.Max(x => x.net):0} bets";
            Debug.Log("SOAK MOB LUCKY " + Line("all", all) + $"; began {known} evenings with 5 or more on the bar"); Debug.Log("SOAK MOB LUCKY " + Line("lost money", all.Where(x => x.net <= 0).ToList())); Debug.Log("SOAK MOB LUCKY " + Line("went home ahead", all.Where(x => x.net > 0).ToList())); Debug.Log("SOAK MOB LUCKY " + Line("20 bets ahead or more", all.Where(x => x.net >= 20).ToList())); foreach (var g in all.GroupBy(x => x.game)) Debug.Log("SOAK MOB LUCKY " + Line(g.Key + ", ahead", g.Where(x => x.net > 0).ToList()));
            Debug.Log("SOAK MOB LUCKY highest bars: " + string.Join("; ", all.OrderByDescending(x => x.bar).Take(10).Select(x => $"{x.game} {x.bar:0} {x.top} ({x.net:+0;-0} bets, at most {x.most:+0;-0})"))); Check(all.Where(x => x.net > 0).All(x => x.top < MobStage.Hunted), "an honest winner was hunted");
        }
    }

    public static partial class GuestMob
    {
        internal static bool TestTried; internal static bool TestWay => _ways.Exists(w => w.Here && w.Can); internal static decimal TestAdded;
        /// <summary>What is on the screen now, in one word.</summary>
        internal static void TestCard(bool open) => _card = open ? Card.Journal : Card.None;
        internal static string TestPage => !On ? "off" : _card != Card.None ? _card.ToString() : My.Talk != null ? "Talk" : _word != null ? "Word" : Where.ToString();
        internal static void TestPaper(bool win) { var m = Mob; m.Round(Me, new RoundSeen { Game = Game.Roulette, PlotId = _sat, Stake = 100, Returned = win ? 3600 : 0 }); m.SetPocket(Me, Wallet); }
        internal static bool TestSync() { Mob.SetPocket(Me, Wallet); return BooksEqual; }
        internal static void TestTold() { _slot.State["mob_told"] = "1"; _card = Card.None; }
        internal static void TestDrink() { _offer = Offer.Drink; _offerT = 12; }
        /// <summary>A new mob that knows nobody.</summary>
        internal static void TestFresh() { bool on = On; Stop(); Session.Slot.State.Remove("mob"); Session.Slot.State["mob_told"] = "1"; if (on) Begin(); }
    }
}
