using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>"mob:story-0" to "mob:story-3": the whole story through the real pages, each number another way and another ending. Only the luck at the table is made up (100 a round, 72 of 100 won), and clothes are put on without the mouse.</summary>
    public static partial class MobTest
    {
        private static double _secs; private static int _clicks, _saved; private static GuestGame Lib => GuestMob.Mob; private static MobPlayer P => GuestMob.My;
        private static readonly List<string> _trail = new List<string>(), _keysDone = new List<string>();
        /// <summary>Everything of the story that must be the same after loading.</summary>
        private static string Print()
        {
            var s = Lib.Story; var c = Lib.Chapter; return string.Join("|", Lib.Evening, s.On, s.Chapter, s.Way, s.Hideout, s.Earned, P.Boot, Session.Balance, c == null || s.Way < 0 ? "" : string.Join(",", c.Ways[s.Way].Steps.Select(x => Lib.StepProgress(x).ToString("0.###"))), string.Join(",", s.Crew.Select(m => m.Id + m.Loyalty.ToString("0.#") + m.HeldUntil)), string.Join(",", s.Clues), string.Join(",", s.WrongNames), string.Join(",", s.JobsDone), s.Job == null ? "" : s.Job.Id + s.Job.Phase + s.Job.Trouble + s.Job.Blown, s.Table == null ? "" : s.Table.YourChips + "/" + s.Table.HisChips + "/" + string.Join(",", s.Table.Yours) + s.Table.Tell, P.Favour?.Id + P.Favour?.Progress, string.Join(",", P.Person.Look.Items.Select(i => i.Id)), P.Place);
        }
        private static IEnumerator Reload(string when) { if (GuestMob.Hunted || P.Talk != null) yield break; yield return Close(); string a = Print(); GameRoot.Go("MenuMode"); yield return null; SaveFile.Flush(); var back = new SaveSlot { Kind = "guest", Id = Session.Slot.Id }; back.Unpack(SaveFile.Read(Session.Slot.PathOf("auto"))); Session.Slot.State["mob"] = back.State["mob"]; Is(back.State.ContainsKey("story"), "no progress in the save list"); GameRoot.Go("GuestMode"); yield return Wait(4); string b = Print(); Is(a == b, when + ": loading changed\n" + a + "\n" + b); _saved++; }
        private static IEnumerator Close() { for (int i = 0; i < 6 && GuestMob.TestPage != "Floor" && GuestMob.Where == MobPlace.Floor && P.Talk == null; i++) { Ui.RobotKey = K(Act.Menu); yield return null; Ui.RobotKey = KeyCode.None; yield return Wait(2); } }
        private static bool Has(string label) => GameRoot.Ui.Seen.Any(x => x.label.StartsWith(label));
        private static IEnumerator Hit(string label) { _clicks++; yield return Click(label); }
        private static IEnumerator Speak() { for (int n = 0; n < 80 && P.Talk != null; n++) { for (float t = 0; t < .6f; t += Time.captureDeltaTime) yield return null; if (P.Talk == null) break; var l = Lib.Answers(GuestMob.Me); int Rank(TalkOption o) => _bread && P.Talk.ScriptId == "otis" && Bread.Any(o.Text.Contains) || P.Talk.ScriptId == "passenger" && (o.Text.Contains("Adjust the mirror") || o.Text.Contains("Page nothing")) ? -1 : o.Hint == "" || o.Hint == "sounds good" ? 0 : o.Hint == "may work" ? 1 : 2; var a = l.OrderBy(Rank).ThenBy(o => o.Tone == Tone.Pay ? 1 : 0).First(); yield return Hit(a.Text); yield return null; } Is(P.Talk == null, "a talk does not end"); }
        /// <summary>On foot along the real paths; hunted on the way, the robot goes for the nearest way out.</summary>
        private static IEnumerator Walk(Vector3 to, float stop = 1.1f)
        {
            yield return Close(); G.StandUp(); bool ran = GuestMob.Hunted; var way = World.Path(G.Place, to); Is(way != null, $"no path to {to}"); if (way == null) yield break; int at = 0; while (at < way.Count && GuestMob.Where == MobPlace.Floor && P.Talk == null && (G.Place - to).magnitude > stop && GuestMob.Hunted == ran && GuestMob.TestPage == "Floor") { var d = way[at] - G.Place; d.y = 0; float step = 2.4f * Time.captureDeltaTime; if (d.magnitude < step + .05f) { G.PutAt(way[at], G.Yaw); at++; continue; } _secs += Time.captureDeltaTime; G.PutAt(G.Place + d.normalized * step, Quaternion.LookRotation(d).eulerAngles.y); yield return null; }
            var look = to - G.Place; if (look.sqrMagnitude > .01f) G.PutAt(G.Place, Quaternion.LookRotation(new Vector3(look.x, 0, look.z)).eulerAngles.y);
        }
        private static IEnumerator Meet(string id) { if (id == "host") id = GuestMob.TestHost; for (int i = 0; i < 4 && GuestMob.Where == MobPlace.Floor && !GuestMob.Hunted && P.Talk == null; i++) { var at = GuestMob.TestFigure(id); if (at == null) { yield return Wait(12); continue; } yield return Walk(at.Value, 1.4f); yield return Wait(3); yield return Press(Act.Use); yield return Wait(2); if (GuestMob.TestPage == "Story" && GuestMob.TestLeaf == "Person " + id) yield break; if (i == 3) Debug.Log($"SOAK MOB STORY nobody answers: {id}, {GuestMob.TestNear(id)}"); yield return Close(); } }
        private static IEnumerator Out()
        {
            for (int n = 0; n < 12 && GuestMob.Where == MobPlace.Floor; n++) { yield return Speak(); if (GuestMob.Where != MobPlace.Floor) break; string e = new[] { "side_door", "laundry", "flowers" }[(n + Lib.Evening) % 3]; yield return Walk(GuestMob.Spots[e], .9f); yield return Wait(2); yield return Speak(); if (GuestMob.Where != MobPlace.Floor) break; if ((G.Place - GuestMob.Spots[e]).magnitude > 1.4f) continue; yield return Press(Act.Use); yield return Wait(3); yield return Speak(); }
            if (GuestMob.Where == MobPlace.BackRoom || GuestMob.Where == MobPlace.Road) { yield return Speak(); if (Has("Go on")) yield return Hit("Go on"); }
        }
        private static IEnumerator Jobs(int way)
        {
            bool saved = false;
            for (int guard = 0; guard < 12 && Lib.Story.Job != null && !GuestMob.Hunted && P.Talk == null && GuestMob.Where == MobPlace.Floor; guard++)
            {
                if (Lib.Story.Job.Blown) { _blew = true; _trail.Add("a job went wrong"); yield return Wait(4); var free = Lib.Story.Crew.FirstOrDefault(m => m.HeldUntil == 0); yield return Hit(way == 1 || free == null ? "I stay" : free.Who.Name + " stays"); Is(Lib.Story.Job == null, "nobody stayed behind"); if (way == 1) Is(P.TimesCaught > 0, "stayed behind, but was not caught"); yield return Wait(2); yield return Speak(); yield break; }
                yield return Wait(20); var goal = GuestMob.Goal; if (goal?.At == null) { Is(false, "a job without a place: " + goal?.Text); yield break; } int phase = Lib.Story.Job.Phase, trouble = Lib.Story.Job.Trouble; yield return Walk(goal.At.Value, .8f); yield return Wait(3); yield return Press(Act.Use); yield return Wait(2); if (GuestMob.TestLeaf != "Job") { yield return Close(); continue; } if (phase == 1 && !saved) { saved = true; yield return Close(); yield return Reload("in a job"); continue; }
                var o = Lib.Story.Job.Def.Phases[phase].Options; bool worst = (way == 3 || way == 1) && !_blew; /* stories 1 and 3 let their first jobs go wrong on purpose */ int best = Enumerable.Range(0, o.Length).OrderByDescending(k => worst ? -Lib.JobChance(k) : Lib.JobChance(k)).First(); Is(Has(o[best].Text), "the option is not on the page"); yield return Hit(o[best].Text); for (float t = 0; t < 2; t += Time.captureDeltaTime) yield return null; yield return Wait(2); yield return Press(Act.Menu); yield return Wait(3); Audit("job"); _secs += 12;
            }
        }
        private static IEnumerator Boss()
        {
            bool saved = false; for (int n = 0; n < 200 && Lib.Story.Table != null; n++)
            {
                yield return Wait(1); if (Has("Look at the cards")) { yield return Hit("Look at the cards"); yield return Wait(1); } if (Has("Next hand")) { yield return Hit("Next hand"); yield return Wait(1); } var t = Lib.Story.Table; if (!saved && t.Hand == 3) { saved = true; yield return Reload("at the Boss's table"); yield return Meet("host"); if (!Has("Back to the table")) { Is(false, "no way back to the Boss's table"); yield break; } yield return Hit("Back to the table"); yield return Wait(1); t = Lib.Story.Table; }
                bool good = t.Yours.GroupBy(c => c / 4).Any(g => g.Count() > 1); string move = t.HeRaised ? (t.Tell.Contains("ear") ? "Raise" : good ? "Call" : "Fold") : good ? "Raise" : "Call"; yield return Hit(move); _secs += 15; yield return Wait(1);
            }
            if (Has("Stand up")) yield return Hit("Stand up"); yield return Wait(2);
        }
        /// <summary>What the open steps ask for tonight.</summary>
        private static IEnumerator Work(int way)
        {
            for (int guard = 0; guard < 6 && GuestMob.Where == MobPlace.Floor && !GuestMob.Hunted && P.Talk == null; guard++)
            {
                yield return Close(); var c = Lib.Chapter; if (c == null) yield break; int ch = Lib.Story.Chapter; if (Lib.Story.Job != null) { yield return Jobs(way); yield break; }
                if (Lib.Story.Way < 0) { yield return Meet("host"); if (GuestMob.TestLeaf != "Person " + GuestMob.TestHost) yield break; int w = way % c.Ways.Length; if (_stuck > 9) w = (w + 1) % c.Ways.Length; yield return Hit(c.Ways[w].Name); yield return Wait(2); if (Lib.Story.Chapter == ch && Lib.Story.Way >= 0) { yield return Close(); yield return Reload("chapter " + c.Id); } continue; }
                var open = c.Ways[Lib.Story.Way].Steps.Where(s => Lib.StepProgress(s) < s.Needed).Select(s => s.Key).ToList(); bool did = false;
                if (_stuck == 10 && c.Ways.Length > 1 && way != 2) { _stuck++; yield return Meet("host"); if (Has("Another way")) { yield return Hit("Another way"); yield return Wait(1); yield return Hit(c.Ways[(Lib.Story.Way + 1) % c.Ways.Length].Name); yield return Wait(1); _trail.Add("way changed in " + c.Id + " with " + string.Join(", ", c.Ways[(Lib.Story.Way + c.Ways.Length - 1) % c.Ways.Length].Steps.Select(s => s.Key + " " + Lib.StepProgress(s).ToString("0")))); } continue; }
                if (open.Contains("pay") && P.Boot >= 300 || open.Contains("boss") && Lib.PaymentDue == 0 || open.Contains("favour") && P.Favour == null || open.Any(k => k.StartsWith("job:"))) { yield return Meet("host"); if (GuestMob.TestLeaf != "Person " + GuestMob.TestHost) yield break; if (Has("Pay $")) { yield return Hit("Pay $"); did = true; } else if (Has("Sit down") || Has("Back to the table")) { yield return Hit(Has("Sit down") ? "Sit down" : "Back to the table"); yield return Boss(); did = true; } else if (Has("Ask for a job")) { yield return Hit("Ask for a job"); did = true; } else if (Has("The plan") && (Lib.Story.Crew.Count(m => m.HeldUntil == 0) >= 2 || _stuck > 6)) { yield return Hit("The plan"); yield return Wait(1); if (Has("Do it")) { yield return Hit("Do it"); yield return Wait(1); yield return Jobs(way); did = true; } } yield return Close(); }
                else if (open.Contains("accuse") && !open.Contains("clue") && Lib.Story.Clues.Count >= 3) { int who = Enumerable.Range(0, 6).First(i => GuestMob.Fits(i) && !Lib.Story.WrongNames.Contains(i)); yield return Meet(who == 0 ? "name0" : "name" + who); if (Has("Say: it was you")) { yield return Hit("Say: it was you"); did = true; } yield return Close(); }
                else if (P.Favour?.Id == "bag" && !_bagged) { _bagged = true; yield return Walk(GuestMob.Spots["bag"], .8f); yield return Wait(2); yield return Press(Act.Use); yield return Wait(2); yield return Speak(); }
                else if (open.Contains("fact:page_torn") && _stuck > 1 && !_asked) { /* into the black book: a brawl, reported like a real one */ _asked = true; for (int i = 0; i < 3 && !GuestMob.Hunted && P.Talk == null; i++) { GuestMob.Did(Deed.Fight, 1, 0); yield return Wait(8); } did = true; }
                else if (open.Contains("clue") && !_asked) { _asked = true; yield return Meet("name2"); if (Has("Ask about")) yield return Hit("Ask about"); yield return Close(); did = true; }
                else if (open.Contains("kitchen")) { yield return Walk(GuestMob.Spots["kitchen"], .8f); yield return Wait(2); yield return Press(Act.Use); yield return Wait(3); if (GuestMob.Where == MobPlace.Kitchen && Has("Back to the floor")) yield return Hit("Back to the floor"); yield return Wait(2); did = true; }
                else if (open.Any(k => k.StartsWith("crew:"))) { string role = open.First(k => k.StartsWith("crew:")).Substring(5); var man = StoryBook.Contacts.First(x => x.Role == role); if (P.Boot >= man.Price) { yield return Meet(man.Id); if (Has("Hire for")) yield return Hit("Hire for"); yield return Close(); did = true; } }
                yield return null; if (Lib.Story.Chapter != ch) { _keysDone.Add(c.Id); _trail.Add($"{c.Id} (evening {Lib.Evening})"); _stuck = 0; } if (!did) yield break;
            }
        }
        private static int _stuck; private static bool _asked, _bread, _bagged, _blew;
        /// <summary>What a player says who listens to the quiet man in the back room.</summary>
        private static readonly string[] Bread = { "needs ten more minutes", "Open a bakery", "Keep the walnuts", "I was frightened", "What do you like, Otis" };
        /// <summary>The honest way to the fourth ending: win and brawl until they come, stand still, and talk. Nothing is written into the save.</summary>
        private static IEnumerator Listen()
        {
            yield return Close(); int met = 0, was = P.TimesCaught, from = Lib.Evening; for (int e = 0; e < 60 && !P.Knows("otis_bakery"); e++)
            {
                if (GuestMob.Where != MobPlace.Floor) GuestMob.TestHome(); var w = Win(); while (w.MoveNext() && !P.Knows("otis_bakery")) yield return null; if (!GuestMob.Hunted) continue; G.StandUp(); for (float t = 0; t < 150 && GuestMob.Hunted; t += Time.captureDeltaTime) yield return null; yield return Wait(3); if (P.Talk?.ScriptId == "otis") met++; yield return Speak(); Audit("listening " + e); if (GuestMob.TestPage == "Stone") { for (float t = 0; t < 7; t += .1f) yield return null; yield return Hit("The next face"); yield return Wait(2); } GuestMob.TestHome(); yield return Wait(3);
            }
            Is(P.Knows("otis_bakery"), "nobody told him about the bakery"); Debug.Log($"SOAK MOB STORY bread: known {P.Knows("otis_bakery")}, evenings {from} to {Lib.Evening}, caught {P.TimesCaught - was} times more, {met} of them by Otis; endings open: {string.Join(", ", Lib.EndingsOpen.Select(x => x.Id))}"); if (GuestMob.Where != MobPlace.Floor) GuestMob.TestHome(); yield return Reload("after listening");
        }
        /// <summary>"mob:story-39": what the story costs at 60 pictures a second, with a crew of two: walking, at a table, on the pages.</summary>
        private static IEnumerator Cost()
        {
            GuestMob.Do(m => m.ChooseWay(GuestMob.Me, 0)); yield return Wait(30); Time.captureDeltaTime = 1 / 60f; void Say(string what) { foreach (string l in MobClock.Report().Split('\n').Take(2)) Debug.Log("SOAK COST story " + what + ": " + l.Replace("SOAK COST ", "")); } MobClock.Report();
            foreach (string s in new[] { "laundry", "coats", "side_door", "main_door", "flowers" }) yield return Walk(GuestMob.Spots[s], 2.5f); Say("walking"); G.SitAt(GameRoot.Stations.First(x => x.Plot.kind == "roulette")); yield return Wait(1800); Say("at a table"); G.StandUp(); yield return Meet("host"); yield return Wait(600); Say("page of a person"); yield return Close(); yield return Press(Act.Journal); yield return Wait(600); Say("journal"); yield return Close();
        }
        private static IEnumerator Story(int way)
        {
            int from = way / 10; way %= 10; /* story-61: from chapter 7 on, way 1; quick look at one part */
            Ui.Robot = true; Encounters.SetLevel(0); _secs = 0; _clicks = 0; _saved = 0; _good = 0; _trail.Clear(); _keysDone.Clear(); _stuck = 0; _bread = way == 3; _blew = false; Time.captureDeltaTime = .1f; GuestMob.Clock = 1; Session.Slot.State.Remove("stories"); var rng = new System.Random(40 + way); GuestMob.Demo("intro"); yield return Wait(3); yield return Hit("The story"); yield return Wait(3); Is(GuestMob.StoryOn, "the story did not start"); GuestMob.TestOld(); yield return Wait(3); /* a story from before the floors: eight chapters in one go, with two floors built */ if (from > 0) { GuestMob.TestSkip(from); yield return Wait(3); } int rounds = 0, chapter = 0; _booked = 0; var seenSteps = new HashSet<string>(); _start = Session.Balance - Session.Debt - GuestMob.TestAdded; _purse = Purse.Total;
            if (way == 9) { yield return Cost(); Ui.Robot = false; yield break; }
            double luck = double.TryParse(Environment.GetEnvironmentVariable("LBC_LUCK"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var l0) ? l0 : .72; /* .4865 = the real odds of an even bet at the roulette */
            string[] looks = { "grey_suit", "cardigan+wig_grey+glasses_thick", "tweed+moustache+flat_cap", "overalls+cap" };
            for (int e = 0; e < 110 && !Lib.Story.Finished && _stuck < 26; e++)
            {
                _asked = _bagged = false; yield return Speak(); if (Lib.Story.Chapter != chapter) { chapter = Lib.Story.Chapter; _stuck = 0; _trail.Add($"to chapter {chapter + 1} (evening {Lib.Evening}, {(_secs + _clicks * 6) / 60:0} min)"); Debug.Log("SOAK MOB STORY " + _trail[_trail.Count - 1]); } else _stuck++;
                if (GuestMob.Where == MobPlace.Washroom) { yield return Hit("Back to the floor"); yield return Wait(2); }
                if (GuestMob.Where == MobPlace.Floor)
                {
                    yield return Work(way); if (GuestMob.Where == MobPlace.Floor && P.Talk == null && !GuestMob.Hunted && Lib.Chapter != null && Lib.Story.Chapter > 0 && Lib.Story.Crew.Count < 3) foreach (var id in new[] { "coco", "lena", "hodge", "ida", "mervyn", "quill", "bert", "miles" }) { var man = StoryBook.Contacts.First(x => x.Id == id); if (GuestMob.TestFigure(id) == null || Lib.Story.Crew.Any(m => m.Id == id || m.Who.Role == man.Role) || P.Boot < man.Price + 400) continue; yield return Meet(id); if (Has("Hire for")) { yield return Hit("Hire for"); _trail.Add("hired " + id); } yield return Close(); break; }
                    if (GuestMob.Where == MobPlace.Floor && P.Talk == null && !GuestMob.Hunted && Lib.Chapter != null) for (int k = 0; k < 3; k++) { var who = Crowd.Everybody.Where(g => !g.Held && g.P.Go != null && !g.P.Walking && Crowd.JobOf(g) == "guest" && World.Free(g.P.T.position + g.P.T.forward * .9f)).OrderBy(g => (g.P.T.position - G.Place).sqrMagnitude).Skip(k).FirstOrDefault(); if (who == null) break; yield return Walk(who.P.T.position + who.P.T.forward * .9f, .3f); if (P.Talk != null || GuestMob.Hunted) break; var d = who.P.T.position - G.Place; G.PutAt(G.Place, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); yield return Wait(2); yield return Press(Act.Talk); for (float t = 0; t < 3; t += .1f) yield return null; if (Encounters.Holds) yield return Press(Act.Menu); yield return Wait(5); }
                    if (GuestMob.Where == MobPlace.Floor && P.Talk == null && !GuestMob.Hunted && Lib.Chapter != null) { G.SitAt(GameRoot.Stations.First(x => x.Plot.kind == "roulette")); int want = Lib.Chapter.Id == "night" ? 16 : 12; int bet = Math.Max(100, Math.Min(500, (int)(P.Boot / 2000) * 100)); if (Session.Balance < bet * 3) bet = 100; for (int i = 0; i < want && !GuestMob.Hunted && P.Talk == null && GuestMob.Where == MobPlace.Floor; i++) { if (Session.Balance < bet) break; Session.Round(bet, rng.NextDouble() < luck ? bet * 2 : 0); GuestMob.Pass(1); rounds++; _secs += 60; yield return Wait(2); } if (P.Favour?.Id == "drinks" || P.Favour?.Id == "cheer") for (int i = 0; i < 4; i++) GuestMob.Pass(1); }
                    if (Lib.Story.Finished) break; if (GuestMob.TestLeaf == "End" || Lib.EndingsOpen.Count > 0 && GuestMob.Where == MobPlace.Floor) { yield return Close(); if (way == 3 && !P.Knows("otis_bakery")) yield return Listen(); yield return Wait(6); if (GuestMob.TestLeaf != "End") { yield return Press(Act.Journal); yield return Wait(1); if (Has("Decide")) yield return Hit("Decide"); yield return Wait(1); } yield return Hit(StoryBook.Endings[way % 4].Name); yield return Wait(2); Is(Lib.Story.Finished && Lib.Story.Ending == StoryBook.Endings[way % 4].Id, "the ending did not come"); break; }
                    G.StandUp(); yield return Out();
                }
                yield return Speak(); Audit("evening " + Lib.Evening); if (GuestMob.Where == MobPlace.BackRoom || GuestMob.Where == MobPlace.Road) { yield return Wait(2); if (Has("Go on")) yield return Hit("Go on"); } if (GuestMob.TestPage == "Stone") { for (float t = 0; t < 7; t += .1f) yield return null; yield return Hit("The next face"); yield return Wait(2); _trail.Add("buried"); }
                if (GuestMob.Where == MobPlace.CarPark && !P.Gone) { var driver = StoryBook.Contacts.First(x => x.Id == "gwen"); if (Has("Hire $") && P.Boot > driver.Price + 500 && Lib.Story.Crew.Count < 4) { yield return Hit("Hire $"); _trail.Add("hired a driver"); } if (e % 5 == 1 && Has("To the safe house")) { yield return Hit("To the safe house"); yield return Wait(2); yield return Speak(); if (GuestMob.Where == MobPlace.Home) { if (Lib.Story.Hideout < 4 && Has("Buy for") && P.Boot > GuestGame.HideoutPrices[Lib.Story.Hideout + 1] * 2) yield return Hit("Buy for"); yield return Wait(1); yield return Hit("Back to the casino"); yield return Wait(2); } yield return Speak(); } if (GuestMob.Where == MobPlace.CarPark) { yield return Hit("To your car"); yield return Wait(2); yield return Speak(); } }
                if (GuestMob.Where == MobPlace.Car && !P.Gone) { if (Session.Balance >= 1) yield return Hit("All in"); yield return Wait(1); yield return Hit("Drive home"); yield return Wait(2); yield return Speak(); }
                if (GuestMob.TestPage == "Home" || P.Gone) { yield return Wait(1); if (Has("The next evening")) yield return Hit("The next evening"); else { yield return Speak(); GuestMob.TestNext(); } yield return Wait(2); yield return Speak(); }
                if (GuestMob.Where == MobPlace.Car && !P.Gone)
                {
                    var c = Lib.Chapter; string need = c != null && Lib.Story.Way >= 0 && c.Ways[Lib.Story.Way].Steps.Any(s => s.Key == "wear:waiter_jacket" && Lib.StepProgress(s) < 1) ? "waiter_jacket" : looks[Lib.Evening % 4]; if (P.Favour?.Id == "singer") need = "gold_jacket"; var set = need.Split('+').Where(i => Disguises.Exists(i)).ToList(); foreach (var i in set) if (!P.Wardrobe.Contains(i)) GuestMob.Do(m => m.Buy(GuestMob.Me, i)); set = set.Where(i => P.Wardrobe.Contains(i)).ToList(); if (!set.Any(i => Disguises.Item(i).Part == Part.Clothes)) set.Add("own_clothes"); GuestMob.Do(m => m.Dress(GuestMob.Me, set)); yield return Wait(1);
                    for (int k = 0; k < 2 && P.Boot >= 4000 && Session.Balance < 1200; k++) yield return Hit("Out 500"); for (int k = 0; k < 4 && Session.Balance < 400 && P.Boot >= 100; k++) yield return Hit("Out 100"); yield return Hit("Get out"); yield return Wait(2); yield return Speak(); if (GuestMob.Where == MobPlace.CarPark && !P.Gone) yield return Hit("Go in"); yield return Wait(4); if (P.Boot + Session.Balance < 300) { Session.Wallet.ApplyRound(0, 1000); _start += 1000; Lib.SetPocket(GuestMob.Me, Session.Balance); _trail.Add("got 1000"); }
                }
                foreach (var s in Lib.Chapter != null && Lib.Story.Way >= 0 ? Lib.Chapter.Ways[Lib.Story.Way].Steps : new StepDef[0]) if (Lib.StepProgress(s) >= s.Needed) seenSteps.Add(Lib.Chapter.Id + ":" + s.Key);
            }
            Is(Lib.Story.Finished, $"not finished: chapter {Lib.Chapter?.Id} way {Lib.Story.Way}, boot {P.Boot}, evening {Lib.Evening}, {GuestMob.TestPage}"); double all = _secs + _clicks * 6; Debug.Log($"SOAK MOB STORY {way}: luck {luck}, finished {Lib.Story.Finished} \"{Lib.Story.Ending}\" in {Lib.Evening} evenings, about {all / 60:0} real minutes ({rounds} rounds, {_clicks} clicks), loaded {_saved} times, {_good} checks good, caught {P.TimesCaught}, headstones {Lib.Graves.Count}, jobs {string.Join(",", Lib.Story.JobsDone)}, crew {Lib.Story.Crew.Count}"); Debug.Log("SOAK MOB STORY way: " + string.Join("; ", _trail));
            if (Lib.Story.Finished) { Is(Has("A new story"), "no way to begin again"); decimal money = Session.Balance + P.Boot; yield return Hit("A new story"); yield return Wait(4); Is(GuestMob.StoryOn && Lib.Story.Chapter == 0 && !Lib.Story.Finished && Session.Balance + P.Boot == money, "starting again changed the money or did not start"); Is(Session.Slot.State.TryGetValue("stories", out var done) && done.Contains("|"), "the finished story is not in the list"); } Ui.Robot = false;
        }
    }

    public static partial class GuestMob
    {
        internal static string TestLeaf => _card != Card.Story ? "" : _page == Leaf.Person ? "Person " + _by?.R.Id : _page.ToString(); internal static string TestHost => _mob.Chapter == null ? "" : Hosts[_mob.Chapter.Id].Id;
        /// <summary>The one who has the word in this chapter answers to "host" whatever his own number is.</summary>
        internal static Vector3? TestFigure(string id) { if (id == "host" && _mob.Chapter != null) id = Hosts[_mob.Chapter.Id].Id; var f = FigureOf(id); return f?.M.P.Go == null ? (Vector3?)null : f.M.P.T.position; }
        internal static void TestNext() => Next();
        internal static string TestNear(string id) { var f = FigureOf(id == "host" ? TestHost : id); return $"page {TestPage} {TestLeaf}, evening {_mob.Evening}, chapter {Tale.Chapter}, me {_mode.Place} turned {_mode.Yaw:0}, seated {_mode.At != null}, encounter {Encounters.Holds}, panel {_mode.PanelOpen}, hunted {Hunted}, pause {PauseMenu.IsOpen}, near {_nearStory}, " + (f == null ? "nobody there" : $"stands {f.M.P.T.position}, walks {f.M.P.Walking}") + "; others " + string.Join(" ", _actors.Where(a => a.M.P.Go != null && (a.M.P.T.position - _mode.Place).magnitude < 3).Select(a => a.R.Id)); }
        /// <summary>As if this story had begun before there were floors.</summary>
        internal static void TestOld() { _slot.State["mob"] = Mob.Save().Replace("\".FloorsOn\":\"True\"", "\".FloorsOn\":\"False\""); TestLoad(); }
        internal static void TestLoad() { Stop(false); Begin(); }
        /// <summary>A chapter belongs to an act, too.</summary>
        private static string TestAct(string j, int chapter) => System.Text.RegularExpressions.Regex.Replace(j, "\"\\.Story\\.Act\":\"\\d+\"", "\".Story.Act\":\"" + (chapter >= StoryBook.Chapters.Count ? 6 : ActBook.Find(StoryBook.Chapters[chapter].Id).Act) + "\"");
        /// <summary>A story at the given chapter, for pictures: the state is written into the text of the save.</summary>
        private static void TestChapter(int chapter, int way, decimal boot) { StartStory(); string j = Mob.Save(); j = System.Text.RegularExpressions.Regex.Replace(j, "\"\\.Story\\.Chapter\":\"\\d+\"", "\".Story.Chapter\":\"" + chapter + "\""); _slot.State["mob"] = TestAct(j, chapter); TestLoad(); Do(m => m.Go(Me, MobPlace.CarPark)); Do(m => m.Go(Me, MobPlace.Car)); if (Wallet < boot) { Session.Wallet.ApplyRound(0, boot); TestAdded += boot; Mob.SetPocket(Me, Wallet); } Do(m => m.ToBoot(Me, boot)); Do(m => m.Go(Me, MobPlace.CarPark)); Do(m => m.Go(Me, MobPlace.Floor)); if (way >= 0) Act1(m => m.ChooseWay(Me, way)); Hud.Quiet(); while (My.Talk != null) TestAnswer(true); TestCast(); }
        internal static void TestSkip(int chapter) { string j = System.Text.RegularExpressions.Regex.Replace(Mob.Save(), "\"\\.Story\\.Chapter\":\"\\d+\"", "\".Story.Chapter\":\"" + chapter + "\""); _slot.State["mob"] = TestAct(j, chapter); TestLoad(); Do(m => m.Go(Me, MobPlace.CarPark)); Do(m => m.Go(Me, MobPlace.Car)); Session.Wallet.ApplyRound(0, 9000); TestAdded += 9000; Mob.SetPocket(Me, Wallet); Do(m => m.ToBoot(Me, 9000)); Do(m => m.Go(Me, MobPlace.CarPark)); Do(m => m.Go(Me, MobPlace.Floor)); foreach (var i in new[] { "coco", "lena" }) Do(m => m.Hire(Me, i)); Hud.Quiet(); }
        private static void TestCast() { StoryCast(); while (_actors.Count < _want.Count) Enter(_want.First(r => _actors.All(f => f.R != r))); }
        private static void TestMeet(string id) { TestCast(); var f = FigureOf(id); if (f == null) { Debug.LogError("FAILED story picture: nobody called " + id); return; } var at = Crowd.Beside(f.At, f.M.P.T.eulerAngles.y, 1.5f, f.M) ?? f.At; _mode.PutAt(at, 0); Turn(f.M.P); _mode.LookAt(f.M.P.HeadAt); Stage.Cam.transform.position = _mode.Place + Vector3.up * 1.66f; Stage.Cam.transform.LookAt(f.M.P.HeadAt - Vector3.up * .55f); _by = f; Open(Leaf.Person); }
        private static bool DemoStory(string what)
        {
            if (!what.StartsWith("s_")) return false; int way = 0; void Crew(params string[] ids) { foreach (var i in ids) Do(m => m.Hire(Me, i)); StoryCast(); while (_actors.Count < _want.Count) Enter(_want.First(r => _actors.All(f => f.R != r))); } switch (what.Substring(2))
            {
                case "start": StartStory(); TestMeet("name0"); break; case "steps": TestChapter(0, 0, 1200); TestMeet("name0"); break; case "goal": TestChapter(0, 0, 1200); _mode.PutAt(new Vector3(14.5f, 0, 1), 20); _goal = FindGoal(); break; case "suspect": TestChapter(1, way, 3000); Did(Deed.Questions); TestMeet("name5"); break; case "names": TestChapter(1, way, 3000); _card = Card.Journal; _tab = 0; break; case "hire": TestChapter(3, 1, 5000); TestMeet("quill"); break; case "crew": TestChapter(3, 0, 5000); Crew("coco", "lena", "hodge"); TestMeet("coco"); break;
                case "jobs": TestChapter(3, 0, 5000); Crew("coco", "lena"); Open(Leaf.Jobs); break; case "job": case "result": case "blown": TestChapter(3, 0, 5000); Crew("coco", "lena", "hodge"); Act1(m => m.StartJob(Me, "blackbook")); _goal = FindGoal(); _mode.PutAt(_goal.At.Value, 90); Open(Leaf.Job); if (what == "s_result") { Act1(m => m.DoJob(Me, 0)); _jobLine = Tale.Job.LastText; _jobOk = Tale.Job.Trouble == 0; _scene = .9f; } if (what == "s_blown") { _slot.State["mob"] = Mob.Save().Replace("\".Story.Job.Blown\":\"False\"", "\".Story.Job.Blown\":\"True\""); TestLoad(); if (!(Tale.Job?.Blown ?? false)) Debug.LogError("FAILED story picture: no job went wrong"); Open(Leaf.Blown); } break;
                case "table": case "hand": TestChapter(6, 0, 6000); Act1(m => m.PayStory(Me, 5000)); Act1(m => m.SitAtBossTable(Me)); Open(Leaf.Table); if (what == "s_hand") { var t = Tale.Table; _shownHand = new Shown { Mine = t.Yours.ToList(), Open = t.HisOpenCard }; _shownHand.Text = Act1(m => m.PlayBossHand(Me, "call")).Message; if (t.HisShown.Count == 5) _shownHand.His = t.HisShown.ToList(); } break; case "end": TestChapter(8, -1, 60000); Open(Leaf.End); break; case "sea": case "chair": case "giveback": TestChapter(8, -1, 60000); End(what.Substring(2)); break;
                case "bakery": { TestChapter(8, -1, 60000); End("sea"); string j = Mob.Save().Replace("\".Story.Ending\":\"sea\"", "\".Story.Ending\":\"bakery\""); _slot.State["mob"] = j; TestLoad(); var e = StoryBook.Endings.First(k => k.Id == "bakery"); _slot.State["stories"] = _slot.State["stories"].Replace(StoryBook.Endings[0].Name, e.Name); _ended = e.Text; Open(Leaf.Over); break; }
                case "journal": case "people": case "pieces": TestChapter(3, 0, 5000); Crew("coco", "lena"); _card = Card.Journal; _tab = what == "s_people" ? 1 : what == "s_pieces" ? 3 : 0; break; case "park": TestChapter(3, 0, 5000); Do(m => m.Go(Me, MobPlace.CarPark)); break; case "house": case "house4": TestChapter(3, 0, 40000); Crew("coco", "lena", "ida"); if (what == "s_house4") for (int i = 0; i < 4; i++) Do(m => m.ImproveHideout(Me)); Do(m => m.Go(Me, MobPlace.CarPark)); Do(m => m.Go(Me, MobPlace.Car)); Do(m => m.Go(Me, MobPlace.Home)); break;
                case "map": TestChapter(3, 0, 5000); Crew("coco", "lena"); _goal = FindGoal(); _mode.Demo("map"); break;
            }
            return true;
        }
    }
}
