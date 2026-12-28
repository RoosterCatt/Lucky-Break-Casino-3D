using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

public class StoryTests(ITestOutputHelper log)
{
    /// <summary>Plays the campaign like a stubborn person: does what the step asks, sleeps, tries again. Money comes from "wins".</summary>
    private static (bool Done, int Evenings, int Graves, int Wrong) Campaign(int seed, int way, bool saves)
    {
        var g = House.Open(seed);
        g.AddPlayer(1, "Bot", 500, 3000);
        g.Go(1, Place.Car);
        Assert.True(g.StartStory().Ok);
        var rng = new SeededRng(seed + 5);
        int wrong = 0; string trail = "";
        void Talk() { for (int i = 0; i < 200 && g.Player(1).Talk is not null; i++) { var a = g.Answers(1); g.Answer(1, a.OrderBy(x => x.Hint is "" or "sounds good" ? 0 : x.Hint == "may work" ? 1 : 2).ThenBy(x => x.Tone is Tone.Pay ? 1 : 0).First().Index); } }
        for (int e = 1; e < 150; e++)
        {
            var p = g.Player(1);
            Talk();
            trail += (g.Chapter?.Id ?? "end") + " ";
            if (saves) g = GuestGame.Load(g.Save());
            p = g.Player(1);
            if (g.EndingsOpen.Count > 0) { Assert.True(g.ChooseEnding(1, g.EndingsOpen[rng.Next(0, g.EndingsOpen.Count)].Id).Ok); if (seed % 13 == way && seed < 60) System.IO.File.AppendAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "trail.txt"), way + ": " + string.Join(", ", trail.Split(new[]{(char)32}, StringSplitOptions.RemoveEmptyEntries).GroupBy(x => x).Select(x => x.Key + " " + x.Count())) + "\n"); return (true, e, g.Graves.Count, wrong); }
            if (!p.Gone && g.Chapter is { } c)
            {
                if (g.Story.Way < 0) g.ChooseWay(1, way % c.Ways.Length);
                if (g.PaymentDue > 0 && p.Boot > 200) g.PayStory(1, Math.Min(p.Boot - 200, g.PaymentDue));
                if (g.Story.Crew.Count < 3) foreach (string id in new[] { "gwen", "hodge", "coco", "lena" }) if (g.Story.Crew.All(m => m.Id != id) && p.Boot > 1500) { g.Hire(1, id); break; }
                foreach (string key in g.Story.Way < 0 || g.Chapter is null ? [] : g.Chapter.Ways[g.Story.Way].Steps.Where(s => g.StepProgress(s) < s.Needed).Select(s => s.Key).ToList())
                {
                    if (p.Gone) break;
                    if (key.StartsWith("job:") && g.StartJob(1, key[4..]).Ok)
                    {
                        while (g.Story.Job is { } job)
                        {
                            if (saves) { g = GuestGame.Load(g.Save()); p = g.Player(1); }
                            if (g.Story.Job!.Blown) { g.LeaveBehind(1, g.Story.Crew.FirstOrDefault(m => m.HeldUntil == 0)?.Id ?? ""); Talk(); }
                            else g.DoJob(1, Enumerable.Range(0, job.Def.Phases[job.Phase].Options.Length).OrderByDescending(g.JobChance).First());
                        }
                    }
                    else if (key == "accuse")
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            bool fits = g.Story.Clues.All(clue => { for (int k = 0; k < 4; k++) for (int v = 0; v < 2; v++) if (StoryBook.Clues[k][v] == clue) return GuestGame.Trait(i, k) == v; return false; });
                            if (!fits || g.Story.WrongNames.Contains(i)) continue;
                            if (!g.Accuse(1, i).Ok) wrong += g.Story.WrongNames.Contains(i) ? 1 : 0;
                            break;
                        }
                    }
                    else if (key == "favour" && p.Favour is null) g.AskForFavour(1, "cheer");
                    else if (key == "boss" && g.SitAtBossTable(1).Ok) while (g.Story.Table is not null) { if (saves) { g = GuestGame.Load(g.Save()); p = g.Player(1); } var t = g.Story.Table!; g.PlayBossHand(1, t.HeRaised ? (t.Tell.Contains("ear") ? "raise" : HandOk(t) ? "call" : "fold") : HandOk(t) ? "raise" : "call"); }
                    else if (key == "fact:page_torn") { g.TalkTo(1, "passenger"); while (g.Player(1).Talk is not null) { var a = g.Answers(1); g.Answer(1, a[rng.Next(0, a.Count)].Index); } }
                    else if (key == "wear:waiter_jacket" && !p.Wardrobe.Contains("waiter_jacket")) { var buy = g.Buy(1, "waiter_jacket"); Assert.True(buy.Ok, buy.Message + p.Place + p.Boot); }
                    Talk();
                }
            }
            p = g.Player(1);
            // An evening: in, win something, talk, and out by the kitchen.
            if (!p.Gone && p.Place == Place.Car)
            {
                string[][] looks = [["grey_suit", "glasses_wire"], ["cardigan", "wig_grey", "glasses_thick", "shuffle"], ["tweed", "moustache", "flat_cap", "wig_curls"], ["overalls", "cap", "shaved", "tool_box"]];
                if (g.Chapter?.Id == "night") { var look = looks[e % 4]; foreach (string item in look) g.Buy(1, item); if (look.All(p.Wardrobe.Contains)) Assert.True(g.Dress(1, look).Ok); }
                else if (p.Wardrobe.Contains("waiter_jacket")) g.Dress(1, ["waiter_jacket"]); else g.Dress(1, [rng.NextDouble() < 0.5 ? "own_clothes" : p.Wardrobe[rng.Next(0, p.Wardrobe.Count)] is var id && Disguises.Item(id).Part == Part.Clothes ? id : "own_clothes"]);
                foreach (string item in new[] { "grey_suit", "cardigan", "tweed" }) if (!p.Wardrobe.Contains(item) && p.Boot > 1000) { g.Buy(1, item); break; }
                if (p.Pocket < 400 && p.Boot >= 400) g.FromBoot(1, 400);
                g.Go(1, Place.Floor); g.Move(1, 0, 0.6);
                g.Sit(1, "roulette", Game.Roulette);
                for (int i = 0; i < 12 && p.Talk is null; i++) { g.Round(1, new RoundSeen { Game = Game.Roulette, PlotId = "roulette", Stake = 100, Returned = rng.NextDouble() < 0.72 ? 200 : 0 }); g.Tick(1); }
                for (int i = 0; i < 4; i++) { Talk(); g.Do(1, Deed.SmallTalk); g.Tick(1); }
                g.Tick(5); g.Stand(1); Talk();
                if (p.Place == Place.Floor && g.HuntFor(1) is null) { g.Go(1, Place.Kitchen); }
                for (int i = 0; i < 25 && p.Place is not (Place.CarPark or Place.Home); i++) { g.TryExit(1, Exits.All.Where(x => x.Id != "main_door" && x.Outside && g.ExitProblem(1, x.Id) == "").OrderByDescending(x => g.ExitChance(1, x.Id)).First().Id); Talk(); g.Tick(1); Talk(); }
                if (!p.Gone) { g.Go(1, Place.Car); Talk(); }
            }
            if (!p.Gone) Assert.True(g.DriveHome(1).Ok, p.Place.ToString());
            Assert.True(g.NextEvening().Ok);
        }
        Assert.Fail(trail[..Math.Min(1500, trail.Length)] + $"chapter {g.Chapter?.Id} way {g.Story.Way} boot {g.Player(1).Boot} wears {string.Join(",", g.Player(1).Person.Look.Items.Select(i => i.Id + i.Wear.ToString("0")))} owns {string.Join(",", g.Player(1).Wardrobe)} files {g.Eye.Files.Count} mine {g.Player(1).Person.DossierId} out {g.Story.FacesOut.Count} graves {g.Graves.Count}: " + string.Join("; ", g.Chapter!.Ways[Math.Max(0, g.Story.Way)].Steps.Select(s => s.Key + " " + g.StepProgress(s))) + " | " + string.Join(" / ", g.News.TakeLast(6).Select(n => n.Text)));
        return (false, 150, g.Graves.Count, wrong);
    }

    private static bool HandOk(BossTable t) => t.Yours.GroupBy(c => c / 4).Any(x => x.Count() > 1);

    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void The_campaign_has_no_dead_end(int way)
    {
        const int runs = 25;
        double evenings = 0, graves = 0; int wrong = 0;
        for (int s = 1; s <= runs; s++)
        {
            var r = Campaign(s * 13 + way, way, s % 5 == 0);
            Assert.True(r.Done, "stuck, seed " + s);
            evenings += r.Evenings / (double)runs; graves += r.Graves / (double)runs; wrong += r.Wrong;
        }
        log.WriteLine($"way {way}: {evenings:0.0} evenings to the end, {graves:0.00} graves, wrong names {wrong}");
    }

    [Fact]
    public void Four_clues_always_point_at_one_person()
    {
        for (int a = 0; a < 6; a++) for (int b = a + 1; b < 6; b++) Assert.Contains(Enumerable.Range(0, 4), k => GuestGame.Trait(a, k) != GuestGame.Trait(b, k));
    }

    [Fact]
    public void His_cards_can_be_seen_after_a_hand_that_was_shown()
    {
        var g = House.Open(3); g.AddPlayer(1, "Bot", 0, 90000); g.StartStory();
        var flat = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(g.Save())!;
        flat[".Story.Chapter"] = "6"; g = GuestGame.Load(System.Text.Json.JsonSerializer.Serialize(flat));
        g.ChooseWay(1, 0); g.PayStory(1, 5000); g.SitAtBossTable(1);
        int open = g.Story.Table!.HisOpenCard; g.PlayBossHand(1, "call");
        Assert.Equal(5, g.Story.Table!.HisShown.Count); Assert.Equal(open, g.Story.Table.HisShown[0]);
        g = GuestGame.Load(g.Save()); Assert.Equal(5, g.Story.Table!.HisShown.Count);
        g.PlayBossHand(1, "fold"); Assert.Empty(g.Story.Table!.HisShown);
    }

    private static GuestGame At(int chapter, int seed)
    {
        var g = House.Open(seed); g.AddPlayer(1, "Bot", 0, 90000); g.StartStory();
        var flat = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(g.Save())!;
        flat[".Story.Chapter"] = chapter.ToString(); return GuestGame.Load(System.Text.Json.JsonSerializer.Serialize(flat));
    }

    [Fact]
    public void The_chair_at_the_Boss_table_gets_cheaper_for_who_cannot_pay()
    {
        var g = At(6, 3); g.ChooseWay(1, 0); var due = new List<decimal>();
        for (int i = 0; i < 8; i++) { if (i == 5) g = GuestGame.Load(g.Save()); var p = g.Player(1); if (p.Place != Place.Car) g.Go(1, Place.Car); for (int k = 0; k < 9 && p.Talk is not null; k++) g.Answer(1, 0); g.DriveHome(1); Assert.True(g.NextEvening().Ok); due.Add(g.PaymentDue); }
        Assert.Equal(new decimal[] { 5000, 5000, 5000, 4000, 3000, 2000, 1000, 0 }, due);
        Assert.True(g.SitAtBossTable(1).Ok);
    }

    [Fact]
    public void Who_loses_to_the_Boss_pays_half_for_the_next_chair()
    {
        for (int s = 1; s < 40; s++)
        {
            var g = At(6, s); g.ChooseWay(1, 0); g.PayStory(1, 5000); g.SitAtBossTable(1);
            while (g.Story.Table is not null) g.PlayBossHand(1, "fold");
            Assert.Equal(2500, g.PaymentDue); Assert.False(g.SitAtBossTable(1).Ok); g.PayStory(1, 2500); Assert.True(g.SitAtBossTable(1).Ok);
        }
    }

    [Fact]
    public void The_visitor_in_the_car_comes_back_while_the_chapter_asks_for_her()
    {
        var g = At(3, 5); g.ChooseWay(1, 2); int met = 0;
        void Talk() // twice she is sent away, then comes the money
        {
            bool her = g.Player(1).Talk?.ScriptId == "passenger"; if (her) met++;
            for (int k = 0; k < 60 && g.Player(1).Talk is not null; k++) { var a = g.Answers(1); g.Answer(1, ((her ? a.FirstOrDefault(x => met < 3 ? x.Tone == Tone.Rude || x.Text.Contains("No, thank") : x.Text.Contains("Adjust the mirror") || x.Text.Contains("Page nothing")) : null) ?? a[0]).Index); }
        }
        for (int e = 0; e < 20 && g.Story.Chapter == 3; e++)
        {
            Talk(); var p = g.Player(1);
            if (!p.Gone)
            {
                if (p.Place == Place.Car) { g.Go(1, Place.CarPark); g.Go(1, Place.Floor); }
                for (int i = 0; i < 30 && p.Place == Place.Floor && !(g.Eye.File(p.Person.DossierId) is { InBlackBook: true }); i++) { g.Do(1, Deed.Fight, 2); g.Tick(.2); Talk(); }
                for (int i = 0; i < 40 && p.Place is not (Place.CarPark or Place.Home); i++) { g.TryExit(1, "laundry"); Talk(); g.Tick(1); Talk(); }
                if (p.Place == Place.CarPark) { g.Go(1, Place.Car); Talk(); }
                if (!p.Gone) g.DriveHome(1);
            }
            g.NextEvening();
        }
        log.WriteLine($"met her {met} times, chapter {g.Story.Chapter}"); Assert.True(met >= 3); Assert.Equal(4, g.Story.Chapter); // without money on her third visit the promise may need one more
    }

    [Fact]
    public void The_road_to_the_last_ending_exists()
    {
        double nights = 0; const int runs = 20;
        for (int s = 1; s <= runs; s++)
        {
            var g = At(8, s); int caught = 0; Assert.Equal(3, g.EndingsOpen.Count);
            void Talk() { for (int k = 0; k < 80 && g.Player(1).Talk is { } t; k++) { var a = g.Answers(1); g.Answer(1, ((t.ScriptId == "otis" ? a.FirstOrDefault(x => x.Text.Contains("Open a bakery") || x.Text.Contains("needs ten more minutes") || x.Text.Contains("Keep the walnuts") || x.Text.Contains("I was frightened") || x.Text.Contains("What do you like, Otis")) : null) ?? a[0]).Index); } }
            int e = 0; for (; e < 150 && !g.Player(1).Knows("otis_bakery"); e++)
            {
                Talk(); var p = g.Player(1); if (!p.Gone && p.Place == Place.Car) { g.Go(1, Place.CarPark); Talk(); g.Go(1, Place.Floor); }
                for (int i = 0; i < 80 && p.Place == Place.Floor && g.HuntFor(1) is null; i++) { g.Do(1, Deed.Fight, 2); g.Tick(.2); if (p.Talk is not null) break; }
                if (g.HuntFor(1) is not null) { g.Caught(1); caught++; } Talk();
                for (int i = 0; i < 40 && p.Place is not (Place.CarPark or Place.Home or Place.Car); i++) { if (p.Place == Place.Floor && g.HuntFor(1) is null) g.Go(1, Place.CarPark); else g.TryExit(1, "laundry"); Talk(); g.Tick(1); Talk(); }
                if (p.Place == Place.CarPark) { g.Go(1, Place.Car); Talk(); } if (!p.Gone) g.DriveHome(1); g.NextEvening();
            }
            Assert.True(g.Player(1).Knows("otis_bakery"), "never, seed " + s); Assert.Equal(4, g.EndingsOpen.Count); Assert.True(g.ChooseEnding(1, "bakery").Ok); nights += e / (double)runs;
        }
        log.WriteLine($"the last ending after {nights:0.0} evenings of trying"); System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "last.txt"), nights.ToString("0.0")); Assert.True(nights < 20);
    }

    [Fact]
    public void Who_stays_behind_is_caught()
    {
        int blown = 0;
        for (int s = 1; s < 30; s++)
        {
            var g = At(5, s); g.ChooseWay(1, 0); g.Go(1, Place.Floor); Assert.True(g.StartJob(1, "wool").Ok);
            while (g.Story.Job is { Blown: false } j) g.DoJob(1, Enumerable.Range(0, j.Def.Phases[j.Phase].Options.Length).OrderBy(g.JobChance).First());
            if (g.Story.Job is null) continue;
            blown++; g.Go(1, Place.Floor); Assert.True(g.LeaveBehind(1, "").Ok); Assert.Equal(1, g.Player(1).TimesCaught); Assert.NotNull(g.Player(1).Talk); Assert.Equal(Place.BackRoom, g.Player(1).Place);
        }
        Assert.True(blown > 3);
    }

    [Fact]
    public void Knowing_the_tell_decides_the_table()
    {
        double Wins(bool knows)
        {
            int won = 0;
            for (int s = 0; s < 300; s++)
            {
                var g = House.Open(s + 1);
                g.AddPlayer(1, "Bot", 0, 90000); g.StartStory();
                var flat = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(g.Save())!;
                flat[".Story.Chapter"] = "6"; g = GuestGame.Load(System.Text.Json.JsonSerializer.Serialize(flat));
                g.ChooseWay(1, 0); g.PayStory(1, 5000);
                Assert.True(g.SitAtBossTable(1).Ok);
                while (g.Story.Table is { } t) g.PlayBossHand(1, !t.HeRaised ? HandOk(t) ? "raise" : "call" : knows && t.Tell.Contains("ear") ? "raise" : HandOk(t) && !knows || t.Yours.GroupBy(c => c / 4).Any(x => x.Count() > 1 && x.Key > 10) ? "call" : "fold");
                if (g.Story.Chapter == 7) won++;
            }
            return won / 300.0;
        }
        double with = Wins(true), without = Wins(false);
        log.WriteLine($"beat him: {with:P0} with the tell, {without:P0} without");
        Assert.True(with > without + 0.1);
        Assert.InRange(without, 0.15, 0.6);
    }
}
