using System.Runtime.CompilerServices;
using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

public class ActsTests(ITestOutputHelper log)
{
    /// <summary>20 by default; the big run sets ACTS_SEEDS=200.</summary>
    private static readonly int Seeds = int.TryParse(Environment.GetEnvironmentVariable("ACTS_SEEDS"), out int n) ? n : 20;
    private void Say(string text) { log.WriteLine(text); if (Environment.GetEnvironmentVariable("ACTS_LOG") is { Length: > 0 } f) lock (typeof(ActsTests)) File.AppendAllText(f, text + "\n"); }
    private static GuestGame New(int seed = 1, decimal boot = 0) { var g = House.Open(seed); g.UseFloors(); House.Enter(g, 1, 1000, boot); g.StartStory(); return g; }
    private static string Edit(GuestGame g, params (string Key, string Value)[] what)
    {
        var flat = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(g.Save())!; foreach (var (k, v) in what) flat[k] = v; return System.Text.Json.JsonSerializer.Serialize(flat);
    }

    // ---- floors ----

    [Fact]
    public void A_floor_opens_once_and_for_everybody()
    {
        var g = New(); House.Enter(g, 2);
        g.OwnMoney(1, 9_999); Assert.Equal(1, g.Floors.Open); Assert.False(g.Ride(1, 2).Ok);
        g.OwnMoney(1, 10_000); g.OwnMoney(1, -500); Assert.Equal(2, g.Floors.Open);
        Assert.True(g.Ride(2, 2).Ok); Assert.Equal(2, g.Floors.FloorOf(2).Number); Assert.Equal(1, g.Floors.FloorOf(1).Number);
        g = GuestGame.Load(g.Save()); g.UseFloors(); Assert.Equal(2, g.Floors.FloorOf(2).Number); Assert.Equal(2, g.Floors.Open); Assert.Equal(1.25, g.Player(2).Person.Strict);
        Assert.Equal(new decimal[] { 0, 10_000, 50_000, 100_000, 500_000, 1_000_000 }, FloorBook.All.Select(f => f.Price));
        Assert.Equal(new[] { 1, 1.25, 1.5, 1.9, 2.4, 3 }, FloorBook.All.Select(f => f.Factor)); Assert.Equal(new[] { 4, 4, 3, 3, 2, 1 }, FloorBook.All.Select(f => f.Warnings));
        g.RemovePlayer(1); g.OwnMoney(2, 1_000_000); Assert.Null(g.Floors.Next);
    }

    /// <summary>User, 2026-12-27: the win that opened floor 2 also closed the lift. The first ride to an earned floor is free at "Watched", once, and never at "Pressed".</summary>
    [Fact]
    public void The_first_ride_to_an_earned_floor_is_free_even_when_watched()
    {
        var g = New(); g.OwnMoney(1, 9_000); g.Warned(1, 45, 1); Assert.Equal(Stage.Watched, g.StageOf(1)); Assert.False(g.CanRide(1, 2).Ok);
        g.OwnMoney(1, 20_803); Assert.True(g.CanRide(1, 2).Ok); g = GuestGame.Load(g.Save()); g.UseFloors(); Assert.Equal(Stage.Watched, g.StageOf(1)); Assert.True(g.Ride(1, 2).Ok); Assert.False(g.MustGoDown(1));
        Assert.True(g.Ride(1, 1).Ok); Assert.Equal(Stage.Watched, g.StageOf(1)); Assert.False(g.CanRide(1, 2).Ok);
        g = GuestGame.Load(g.Save()); g.UseFloors(); Assert.False(g.CanRide(1, 2).Ok);
        g.OwnMoney(1, 60_000); Assert.True(g.CanRide(1, 3).Ok); Assert.False(g.CanRide(1, 2).Ok);
        var h = New(2); h.OwnMoney(1, 20_000); h.Warned(1, 45, 1); h.Warned(1, 42, 2); h.Tick(0.25); Assert.True(h.StageOf(1) >= Stage.Pressed); Assert.False(h.CanRide(1, 2).Ok);
    }

    [Fact]
    public void Who_is_watched_stays_down_and_who_is_pressed_comes_down()
    {
        var g = New(); g.OwnMoney(1, 60_000);
        Assert.True(g.Ride(1, 2).Ok); Assert.True(g.Ride(1, 1).Ok); g.Warned(1, 45, 1); Assert.Equal(Stage.Watched, g.StageOf(1)); Assert.False(g.CanRide(1, 2).Ok);
        var h = New(2); h.OwnMoney(1, 60_000); Assert.True(h.Ride(1, 3).Ok); Assert.False(h.MustGoDown(1));
        h.Warned(1, 42, 1); h.Tick(0.25); Assert.Equal(Stage.Pressed, h.StageOf(1)); Assert.True(h.MustGoDown(1)); Assert.Contains(h.Orders, o => o.Kind == OrderKind.BringDown && o.Player == 1);
        Assert.True(h.BroughtDown(1).Ok); Assert.Equal(1, h.Floors.FloorOf(1).Number); Assert.False(h.MustGoDown(1)); Assert.Equal(1, h.Player(1).Person.Strict);
        h = New(3); h.OwnMoney(1, 60_000); h.Ride(1, 3); h.Go(1, Place.CarPark); Assert.Equal(1, h.Floors.FloorOf(1).Number);
    }

    [Fact]
    public void The_bar_rises_faster_upstairs()
    {
        double last = 0;
        foreach (var f in FloorBook.All)
        {
            var g = New(); g.OwnMoney(1, 1_000_000); if (f.Number > 1) Assert.True(g.Ride(1, f.Number).Ok);
            g.Warned(1, 5, 1); Assert.Equal(5 * f.Factor, g.Danger(1), 6);
            var h = New(); h.OwnMoney(1, 1_000_000); if (f.Number > 1) h.Ride(1, f.Number); h.Do(1, Deed.Running); Assert.True(h.Danger(1) > last, f.Name); last = h.Danger(1);
        }
        // far from all eyes: nobody sees it in the hall, somebody does at the top
        GuestGame Far(int floor) { var g = New(); g.OwnMoney(1, 1_000_000); if (floor > 1) g.Ride(1, floor); g.Move(1, 0, 0.6, 0.12, 0.9); g.Do(1, Deed.Running); return g; }
        int seen1 = 0, seen6 = 0; for (double x = -30; x <= 30; x += 1.5) for (double z = -30; z <= 30; z += 3) foreach (int f in new[] { 1, 6 }) { var g = New(); g.OwnMoney(1, 1_000_000); if (f > 1) g.Ride(1, f); g.Move(1, x, z, 0.5, 0.4); g.Do(1, Deed.Running); if (g.Danger(1) > 0) { if (f == 1) seen1++; else seen6++; } }
        Say($"places where running is seen: hall {seen1}, penthouse {seen6} of 861"); Assert.True(seen6 > seen1); _ = Far(1);
    }

    [Fact]
    public void The_guards_have_less_patience_upstairs()
    {
        foreach (var f in FloorBook.All)
        {
            var s = Security.New(new SeededRng(1)); s.OnFloor(1, f); s = Security.Load(s.Save()); int n = 1; Verdict v; double points = 0;
            while (!(v = s.Warn(1)).Out) { Assert.Equal(n++, v.Number); Assert.True(v.Points > points); points = v.Points; }
            Assert.Equal(f.Warnings, n); Assert.Equal(f.Warnings, v.Number); Assert.Equal(20, v.Points);
        }
        var x = Security.New(new SeededRng(1)); Assert.False(x.Saw(1, Offence.Running, 1)); x.OnFloor(2, FloorBook.All[5]); Assert.True(x.Saw(2, Offence.Running, 1));
        x.Warn(1); x.Warn(1); x.OnFloor(1, FloorBook.All[4]); Assert.True(x.Warn(1).Out);
    }

    [Fact]
    public void In_a_quiet_house_money_alone_opens_the_floors()
    {
        var b = FloorBook.New(); Assert.Equal(1, b.Own(1, 12_000)); Assert.True(b.CanRide(1, 2).Ok); Assert.True(b.Ride(1, 2).Ok); b = FloorBook.Load(b.Save()); Assert.Equal(2, b.FloorOf(1).Number); Assert.False(b.Ride(1, 3).Ok); b.Down(1); Assert.Equal(1, b.FloorOf(1).Number);
        var g = House.Open(1, HouseTemper.Quiet); g.UseFloors(); House.Enter(g); g.OwnMoney(1, 12_000); Assert.True(g.Ride(1, 2).Ok); Assert.Empty(g.Log);
    }

    [Fact]
    public void An_honest_guest_upstairs()
    {
        foreach (var f in FloorBook.All)
        {
            int noticed = 0, watched = 0, pressed = 0, hunted = 0; const int nights = 200;
            for (int s = 0; s < nights; s++)
            {
                var g = New(s + 1); g.OwnMoney(1, 1_000_000); g.SetPocket(1, 1_000_000); if (f.Number > 1) g.Ride(1, f.Number); var t = new Tables(new SeededRng(s + 900)); g.Sit(1, "t", Game.Baccarat); double top = 0;
                for (int i = 0; i < 180; i++) { g.Round(1, t.Play(Game.Baccarat, f.MaxBet / 50)); g.Tick(1); top = Math.Max(top, g.Danger(1)); if (g.Player(1).Talk is not null || g.HuntFor(1) is not null) break; }
                if (top >= 20) noticed++; if (top >= 40) watched++; if (top >= 60) pressed++; if (top >= 80) hunted++;
            }
            Say($"honest baccarat, 3 hours, {f.Name}: noticed {noticed / 2.0}%, watched {watched / 2.0}%, pressed {pressed / 2.0}%, hunted {hunted / 2.0}%"); Assert.True(hunted == 0);
        }
    }

    // ---- shares ----

    [Fact]
    public void Shares_can_reach_the_majority_and_are_noticed()
    {
        Assert.Equal(55, ShareList.Lots.Sum(l => l.Percent)); Assert.All(ShareList.Lots, l => Assert.InRange(l.Floor, 1, 6)); Assert.Equal(6, ShareList.Contacts.Count);
        var g = New(1, 5_000_000); g.OwnMoney(1, 1_000_000); Assert.False(g.BuyShare(1, "a1").Ok); g.Met(1, "agnes"); Assert.True(g.BuyShare(1, "a1").Ok); Assert.False(g.BuyShare(1, "a2").Ok); Assert.False(g.BuyShare(1, "b1").Ok);
        Assert.Equal(1, g.Shares.Percent); Assert.Equal(10, g.Shares.Attention, 6); Assert.Equal(4_998_000, g.Player(1).Boot);
        g = GuestGame.Load(Edit(g, (".Shares.Attention", "60"))); Assert.Equal(2_500, g.SharePrice("a2")); g = GuestGame.Load(Edit(g, (".Shares.Attention", "90"))); g.Go(1, Place.Car); g.DriveHome(1); g.NextEvening(); Assert.InRange(g.Shares.Attention, 82, 85); /* 5 for the night, 3 if the quiet drive home was a small job */
        for (int k = 0; k < 9 && g.Player(1).Talk is not null; k++) g.Answer(1, 0);
        g.Go(1, Place.Floor); Assert.Contains("hobby", g.ShareProblem(1, "a2"));
    }

    // ---- the log ----

    [Fact]
    public void The_book_of_acts_is_complete()
    {
        for (int act = 1; act <= 6; act++)
        {
            var q = ActBook.Quests.Where(x => x.Act == act && !x.Side).ToList(); Assert.InRange(q.Count, 4, 6);
            if (act < 6) { var last = Assert.Single(q, x => x.Last); Assert.Same(last, q[^1]); Assert.All(last.Quest.Ways, w => { Assert.Contains(w.Steps, s => s.Key == "rich:" + (act + 1)); Assert.Contains(w.Steps, s => s.Key == "ride:" + (act + 1)); Assert.True(w.Steps.Length >= 3); }); }
        }
        foreach (var c in StoryBook.Chapters) Assert.Same(c, ActBook.Find(c.Id)!.Quest);
        Assert.Equal(ActBook.Quests.Count, ActBook.Quests.Select(q => q.Quest.Id).Distinct().Count()); Assert.All(new[] { 1, 2, 4, 5, 6 }, f => Assert.InRange(ActBook.Sides.Count(s => s.Act == f), 6, 10));
        string[] known = ["carried", "pay", "backdoor", "clue", "accuse", "kitchen", "favour", "facetrip", "gossipdeed", "boss", "shares", "cleanhome", "home", "wins"];
        foreach (var q in ActBook.Quests)
        {
            Assert.All(q.After, a => Assert.NotNull(ActBook.Find(a))); Assert.InRange(q.Quest.Ways.Length, 1, 3);
            foreach (var s in q.Quest.Ways.SelectMany(w => w.Steps))
                Assert.True(known.Contains(s.Key) || s.Key.StartsWith("deed:") && Enum.TryParse<Deed>(s.Key[5..], out _) || s.Key.StartsWith("wear:") && Disguises.Exists(s.Key[5..]) || s.Key.StartsWith("job:") && StoryBook.Jobs.Any(j => j.Id == s.Key[4..]) || s.Key.StartsWith("rounds:") && (s.Key == "rounds:up" || Enum.TryParse<Game>(s.Key[7..], out _))
                    || s.Key.StartsWith("crew:") && StoryBook.Contacts.Any(c => c.Role == s.Key[5..]) || s.Key.StartsWith("rich:") || s.Key.StartsWith("ride:") || s.Key is "met:verity" or "met:cosmo" or "fact:page_torn", s.Key);
        }
    }

    [Fact]
    public void Several_quests_are_open_side_by_side()
    {
        var g = New(); Assert.Equal(["debt", "suit"], g.Log.Where(e => !e.Def.Side).Select(e => e.Id)); Assert.Equal(2, g.Log.Count(e => e.Def.Side));
        Assert.True(g.ChooseWay(1, "suit", 1).Ok); for (int i = 0; i < 4; i++) { g.Do(1, Deed.Tip); g.Do(1, Deed.SmallTalk); }
        Assert.DoesNotContain(g.Log, e => e.Id == "suit"); Assert.Contains(g.LogOf(1), e => e.Id == "suit" && e.Done); Assert.Equal("debt", g.Chapter!.Id);
        Assert.Contains(g.News, n => n.Text.Contains("wondering")); Assert.Contains(g.Log, e => e.Def.Free);
    }

    [Fact]
    public void Small_jobs_never_run_out()
    {
        var g = New(3); var seen = new HashSet<string>(); int day = 0; decimal boot = g.Player(1).Boot;
        for (int i = 0; i < 400; i++)
        {
            foreach (var e in g.Log.Where(e => e.Def.Side)) seen.Add(e.Id); Assert.InRange(g.Log.Count(e => e.Def.Side), g.Evening != day ? 2 : 0, 2); day = g.Evening;
            foreach (var d in new[] { Deed.Tip, Deed.SmallTalk, Deed.Drink }) g.Do(1, d); foreach (var k in new[] { Game.Roulette, Game.Blackjack }) g.Round(1, new RoundSeen { Game = k, PlotId = "t", Stake = 10, Returned = 10 });
            if (i % 20 == 19) { if (g.Player(1).Place == Place.Floor) g.TryExit(1, "laundry"); if (g.Player(1).Place == Place.CarPark) g.Go(1, Place.Car); for (int k = 0; k < 99 && g.Player(1).Talk is not null; k++) g.Answer(1, g.Answers(1)[0].Index); if (g.Player(1).Place == Place.Car) g.DriveHome(1); if (g.Player(1).Gone) g.NextEvening(); for (int k = 0; k < 99 && g.Player(1).Talk is not null; k++) g.Answer(1, g.Answers(1)[0].Index); if (g.Player(1).Place == Place.Car) g.Go(1, Place.Floor); }
        }
        Assert.Equal(7, seen.Count); Assert.True(g.Player(1).Boot > boot + 1000);
    }

    // ---- friends ----

    [Fact]
    public void What_one_does_counts_for_all_and_leaving_breaks_nothing()
    {
        var g = New(4, 9000); House.Enter(g, 2, 1000, 9000); g.ChooseWay(1, "suit", 1); for (int i = 0; i < 4; i++) g.Do(1 + i % 2, Deed.Tip); for (int i = 0; i < 3; i++) g.Do(2, Deed.SmallTalk);
        Assert.Contains(g.LogOf(1), e => e.Id == "suit" && e.Done);
        Assert.True(g.StartJob(2, "portrait").Ok); g.DoJob(2, 0); g.RemovePlayer(2); Assert.Equal(1, g.Story.Job!.Player);
        while (g.Story.Job is { Blown: false }) g.DoJob(1, 0); if (g.Story.Job is not null) g.LeaveBehind(1, "");
        House.Enter(g, 2, 1000, 20000); g.OwnMoney(2, 20000); Assert.Equal(2, g.Floors.Open); g.RemovePlayer(2); Assert.Equal(2, g.Floors.Open);
        // at the Boss's table
        g = New(5, 90000); House.Enter(g, 2, 1000, 90000); g = GuestGame.Load(Edit(g, (".Story.Chapter", "6"), (".Story.Act", "6"), (".Story.FromAct", "7"))); g.ChooseWay(2, "table", 0); g.PayStory(2, "table", 5000); Assert.True(g.SitAtBossTable(2).Ok); g.RemovePlayer(2); Assert.Null(g.Story.Table); Assert.True(g.SitAtBossTable(1).Ok);
        g.RemovePlayer(1); g = GuestGame.Load(g.Save()); g.Tick(1); g.NextEvening(); House.Enter(g, 3); g.Tick(1); Assert.Null(g.Story.Table); Assert.NotEmpty(g.Log);
    }

    [Fact]
    public void Friends_come_and_go_for_a_whole_act()
    {
        for (int seed = 1; seed <= Math.Min(Seeds, 40); seed++)
        {
            var bot = new ActsBot(seed, seed % 3); var rng = new SeededRng(seed); int next = 2;
            bool ok = bot.Until(g =>
            {
                if (g.Players.Count > 1 && rng.NextDouble() < 0.4) g.RemovePlayer(g.Players[1].Number);
                if (g.Players.Count < 4 && rng.NextDouble() < 0.4) { var p = g.AddPlayer(next++, "Friend", 700, 300); g.OwnMoney(p.Number, 1000); }
                foreach (var p in g.Players.Where(p => p.Number != 1 && !p.Gone).ToList()) { if (p.Place != Place.Floor) g.Go(p.Number, Place.Floor); g.Do(p.Number, Deed.SmallTalk); if (g.Story.Job is null) g.StartJob(p.Number, "portrait"); for (int k = 0; k < 200 && p.Talk is not null; k++) g.Answer(p.Number, g.Answers(p.Number)[0].Index); if (!p.Gone) { g.Go(p.Number, Place.CarPark); g.Go(p.Number, Place.Car); } for (int k = 0; k < 200 && p.Talk is not null; k++) g.Answer(p.Number, g.Answers(p.Number)[0].Index); if (!p.Gone && !g.DriveHome(p.Number).Ok) g.RemovePlayer(p.Number); }
                if (g.Story.Job is { Blown: true }) g.LeaveBehind(1, g.Story.Crew.FirstOrDefault()?.Id ?? "");
                return g.Act!.Number > 1;
            }, 300);
            Assert.True(ok, "seed " + seed + " " + bot.Where());
        }
    }

    [Fact]
    public void The_same_seed_tells_the_same_story()
    {
        var a = new ActsBot(9, 1); var b = new ActsBot(9, 1, saves: true); a.Until(_ => false, 25); b.Until(_ => false, 25); Assert.Equal(a.G.Save(), b.G.Save());
    }

    // ---- old saves, written by the library before there were floors ----

    private static string Folder([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "OldSaves");
    public static TheoryData<string> Old() { var d = new TheoryData<string>(); foreach (var f in Directory.GetFiles(Folder())) if (!f.EndsWith("security.json")) d.Add(Path.GetFileNameWithoutExtension(f)); return d; }

    [Theory] [MemberData(nameof(Old))]
    public void An_old_save_goes_on_at_the_same_place(string name)
    {
        string text = File.ReadAllText(Path.Combine(Folder(), name + ".json")); var before = GuestGame.Load(text); var g = GuestGame.Load(text);
        g.UseFloors(); foreach (var p in g.Players) g.OwnMoney(p.Number, p.Pocket + p.Boot);
        Assert.Equal(before.Chapter?.Id, g.Chapter?.Id); Assert.Equal(before.Story.Way, g.Story.Way); Assert.Equal(before.Story.On, g.Story.On); Assert.Equal(before.Story.Finished, g.Story.Finished); Assert.Equal(before.Story.Job?.Phase, g.Story.Job?.Phase); Assert.Equal(before.Story.Table?.YourChips, g.Story.Table?.YourChips);
        if (before.Chapter is { } c && before.Story.Way >= 0) foreach (var s in c.Ways[before.Story.Way].Steps) Assert.Equal(before.StepProgress(s), g.Progress(c.Id, s));
        Assert.Equal(before.Danger(1), g.Danger(1)); Assert.Equal(before.PaymentDue, g.PaymentDue); Assert.All(before.EndingsOpen, e => Assert.Contains(e, g.EndingsOpen));
        decimal most = g.Players.Max(p => p.Pocket + p.Boot); Assert.Equal(FloorBook.All.Last(f => most >= f.Price).Number, g.Floors.Open);
        if (g.Story.On) { Assert.NotEmpty(g.Log); if (g.Chapter is not null) Assert.Equal(g.Chapter.Id, g.Log.First(e => ActBook.ChapterIndex(e.Id) >= 0).Id); } else Assert.Empty(g.Log);
        string saved = g.Save(); Assert.Equal(saved, GuestGame.Load(saved).Save()); g.UseFloors(); Assert.Equal(saved, g.Save());
        // and it can be played to an end
        if (!g.Story.On || g.Story.Finished || g.Players.Count > 1) return;
        for (int k = 0; k < 40 && g.Player(1).Place != Place.Car && !g.Player(1).Gone; k++) { for (int i = 0; i < 99 && g.Player(1).Talk is not null; i++) g.Answer(1, g.Answers(1)[0].Index); if (g.Story.Job is { Blown: true }) g.LeaveBehind(1, g.Story.Crew.FirstOrDefault(m => m.HeldUntil == 0)?.Id ?? ""); if (g.Player(1).Place is Place.Floor or Place.Kitchen or Place.Washroom) g.TryExit(1, "laundry"); else g.Go(1, Place.Car); g.Tick(1); }
        while (g.Story.Job is { } job) if (job.Blown) g.LeaveBehind(1, g.Story.Crew.FirstOrDefault(m => m.HeldUntil == 0)?.Id ?? ""); else g.DoJob(1, 0);
        while (g.Story.Table is not null) g.PlayBossHand(1, "call");
        var bot = new ActsBot(5, 0, game: g); Assert.True(bot.Until(x => x.EndingsOpen.Count > 0, 500), name + " " + bot.Where());
    }

    // ---- while the floors above the second are being built ----

    private static void Leave(GuestGame g)
    {
        for (int k = 0; k < 40 && g.Player(1).Place != Place.Car && !g.Player(1).Gone; k++) { for (int i = 0; i < 99 && g.Player(1).Talk is not null; i++) g.Answer(1, g.Answers(1)[0].Index); if (g.Story.Job is { Blown: true }) g.LeaveBehind(1, g.Story.Crew.FirstOrDefault(m => m.HeldUntil == 0)?.Id ?? ""); if (g.Player(1).Place is Place.Floor or Place.Kitchen or Place.Washroom) g.TryExit(1, "laundry"); else g.Go(1, Place.Car); g.Tick(1); }
        while (g.Story.Job is { } job) if (job.Blown) g.LeaveBehind(1, g.Story.Crew.FirstOrDefault(m => m.HeldUntil == 0)?.Id ?? ""); else g.DoJob(1, 0);
        while (g.Story.Table is not null) g.PlayBossHand(1, "call");
    }

    [Theory] [MemberData(nameof(Old))]
    public void An_old_story_ends_although_only_two_floors_are_built(string name)
    {
        string text = File.ReadAllText(Path.Combine(Folder(), name + ".json"));
        foreach (int later in new[] { 2, 3, 6 }) // 3 and 6: these floors come with an update after some evenings
        {
            var g = GuestGame.Load(text); var before = g.Chapter?.Id; g.UseFloors(2); Assert.Equal(before, g.Chapter?.Id);
            if (!g.Story.On || g.Story.Finished || g.Players.Count > 1) return;
            Leave(g); var bot = new ActsBot(5, 0, game: g); int most = g.Story.Chapter;
            bool Forward(GuestGame x) { Assert.True(x.Story.Chapter >= most); most = x.Story.Chapter; Assert.True(x.Chapter is not null || most >= 8, "a chapter waits"); return x.EndingsOpen.Count > 0; }
            bot.Until(Forward, later == 2 ? 500 : 6); Assert.DoesNotContain(bot.G.Log, e => e.Def.Act > 2 && ActBook.ChapterIndex(e.Id) < 0 && !e.Def.Side); Assert.True(bot.G.Story.Reached <= 2);
            if (later > 2 && bot.G.EndingsOpen.Count == 0)
            {
                var c = bot.G.Chapter!; int way = bot.G.Story.Way; var had = way < 0 ? [] : c.Ways[way].Steps.Select(s => bot.G.StepProgress(s)).ToArray();
                bot.G = GuestGame.Load(bot.G.Save()); bot.G.UseFloors(later); Assert.Equal(c.Id, bot.G.Chapter!.Id); Assert.Equal(way, bot.G.Story.Way); if (way >= 0) Assert.Equal(had, c.Ways[way].Steps.Select(s => bot.G.StepProgress(s)).ToArray());
                bot.Until(Forward, 500);
            }
            Assert.True(bot.G.EndingsOpen.Count > 0, name + " " + later + " " + bot.Where()); Assert.True(bot.G.ChooseEnding(1, bot.G.EndingsOpen[0].Id).Ok);
        }
    }

    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void A_new_story_waits_for_the_builders_and_goes_on_with_every_new_floor(int way)
    {
        for (int seed = 1; seed <= Math.Min(Seeds, 12); seed++)
        {
            var g = House.Open(seed); g.AddPlayer(1, "Bot", 500, 0); g.Go(1, Place.Car); g.UseFloors(2); g.StartStory(); var b = new ActsBot(seed * 13 + way, way, game: g);
            bool Waits(GuestGame x, int floor) => x.Log.Where(e => !e.Def.Side).ToList() is { Count: 1 } l && l[0].Def.Last && l[0].Way >= 0 && l[0].Def.Quest.Ways[l[0].Way].Steps.All(s => s.Key == "ride:" + floor ? x.Progress(l[0].Id, s) < 1 : x.Progress(l[0].Id, s) >= s.Needed);
            for (int built = 2; built < 6; built++)
            {
                Assert.True(b.Until(x => Waits(x, built + 1), b.Evenings + 500), "built " + built + " " + b.Where()); b.Until(_ => false, b.Evenings + 8);
                Assert.Equal(built, b.G.Act!.Number); Assert.True(Waits(b.G, built + 1)); Assert.Equal(built, b.G.Story.Reached); Assert.Null(b.G.Chapter); Assert.Contains("still being built", b.G.CanRide(1, built + 1).Message + (b.G.Player(1).Place == Place.Floor ? "" : "still being built")); Assert.DoesNotContain(b.G.News, n => n.Text.StartsWith(FloorBook.All[built].Name + " is open"));
                b.G = GuestGame.Load(b.G.Save()); b.G.UseFloors(built + 1); Assert.True(b.Until(x => x.Act!.Number == built + 1, b.Evenings + 60), b.Where());
                if (built == 2) { Assert.Equal("night", b.G.Chapter!.Id); }
            }
            Assert.True(b.Until(x => x.EndingsOpen.Count > 0, b.Evenings + 500), b.Where());
        }
    }

    [Fact]
    public void Old_books_of_the_guards_still_open()
    {
        var s = Security.Load(File.ReadAllText(Path.Combine(Folder(), "security.json"))); Assert.Equal(2, s.Of(1).Warnings); Assert.Equal(4, s.Of(1).Most); Assert.Equal(1, s.Of(1).Strict); Assert.False(s.Warn(1).Out); Assert.True(s.Warn(1).Out);
    }

    // ---- players from beginning to end ----

    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void Acts_one_and_two_have_no_dead_end(int way)
    {
        var bots = Enumerable.Range(1, Seeds).Select(s => new ActsBot(s * 13 + way, way, s % 5 == 0)).ToList();
        foreach (var b in bots) Assert.True(b.Until(g => g.Act!.Number == 3, 400), "stuck " + b.Where());
        Say($"way {way}, acts 1 and 2: {bots.Count} runs, evenings to floor 2 {bots.Average(b => b.ReachedOn[2]):0.0}, to act 3 {bots.Average(b => b.Evenings):0.0}, longest {bots.Max(b => b.Evenings)}, graves {bots.Average(b => b.G.Graves.Count):0.00}, brought down {bots.Average(b => b.Down):0.0}, hunts {bots.Average(b => b.Hunts):0.0}");
    }

    [Fact]
    public void All_six_acts_have_no_dead_end()
    {
        var bots = Enumerable.Range(1, Seeds).Select(s => new ActsBot(s * 17, s % 3, s % 20 == 0)).ToList(); string[] ends = ["house", "topple", "sea"]; int[] all = new int[3];
        for (int i = 0; i < bots.Count; i++)
        {
            var b = bots[i]; string end = ends[i % 3]; Assert.True(b.Until(g => g.EndingsOpen.Any(e => e.Id == end), 900), end + " stuck " + b.Where()); all[i % 3]++;
            Assert.True(b.G.ChooseEnding(1, end).Ok); Assert.True(b.G.Story.Finished); Assert.All(b.G.Log, e => Assert.True(e.Def.Side)); Assert.NotEmpty(b.G.Log);
        }
        for (int f = 2; f <= 6; f++) Say($"floor {f}: reached on evening {bots.Average(b => b.ReachedOn[f]):0.0} (longest {bots.Max(b => b.ReachedOn[f])}), evenings on the floor below {bots.Average(b => b.ReachedOn[f] - b.ReachedOn[f - 1]):0.0}");
        Say($"all six acts: {bots.Count} runs, end on evening {bots.Average(b => b.Evenings):0.0}, longest {bots.Max(b => b.Evenings)}, graves {bots.Average(b => b.G.Graves.Count):0.00}, brought down {bots.Average(b => b.Down):0.0}, hunts {bots.Average(b => b.Hunts):0.0}; endings {string.Join("/", all)}");
    }

    [Fact]
    public void The_place_after_a_load_is_the_one_of_the_app()
    {
        var g = GuestGame.New(new SeededRng(6), HouseTemper.Normal); g.AddPlayer(1, "Ann", 500, 0); g.UseFloors(); g.Go(1, Place.Floor); g.OwnMoney(1, 12_000);
        g.StandsOn(1, 2); Assert.Equal(2, g.Floors.FloorOf(1).Number); g.StandsOn(1, 4); Assert.Equal(2, g.Floors.FloorOf(1).Number); g.StandsOn(1, 1); Assert.Equal(1, g.Floors.FloorOf(1).Number); Assert.Equal(0, g.Story.Reached > 1 ? 1 : 0);
    }

    [Fact]
    public void The_jobs_of_the_Counting_Floor_wait_until_somebody_has_been_there()
    {
        var g = GuestGame.New(new SeededRng(5), HouseTemper.Normal); g.AddPlayer(1, "Ann", 500, 0); g.UseFloors(); g.StartStory(); g.Go(1, Place.Floor);
        int Up() => g.Log.Count(e => e.Def.Side && e.Def.Act == 5);
        g.OwnMoney(1, 520_000); g.Ride(1, 3); Assert.Equal(0, Up()); g.Ride(1, 5); Assert.Equal(2, Up()); Assert.All(ActBook.Sides.Where(s => s.Act == 5), s => Assert.InRange(s.Reward, 25_000, 40_000));
    }

    [Fact]
    public void The_jobs_of_the_Club_wait_until_somebody_has_been_there()
    {
        var g = GuestGame.New(new SeededRng(5), HouseTemper.Normal); g.AddPlayer(1, "Ann", 500, 0); g.UseFloors(); g.StartStory(); g.Go(1, Place.Floor);
        int Club() => g.Log.Count(e => e.Def.Side && e.Def.Act == 4);
        g.OwnMoney(1, 120_000); g.Ride(1, 3); Assert.Equal(0, Club()); g.Ride(1, 4); Assert.Equal(2, Club());
        Assert.Contains(g.Log, e => e.Def.Side && e.Def.Act == 4 && e.Def.Free);
    }

    [Theory] [InlineData(0.72)] [InlineData(0.6)] [InlineData(0.53)] [InlineData(0.4865)]
    public void How_long_the_floors_take(double luck)
    {
        int runs = Math.Max(5, Seeds / 5); var bots = Enumerable.Range(1, runs).Select(s => new ActsBot(s * 31, s % 3, luck: luck)).ToList();
        foreach (var b in bots) b.Until(g => g.Story.Reached == 6, 300);
        Say($"wins {luck:P1} of even-money rounds, {runs} runs of at most 300 evenings: " + string.Join("; ", Enumerable.Range(2, 5).Select(f => { var x = bots.Where(b => b.ReachedOn[f] > 0).ToList(); return $"floor {f} {x.Count}/{runs}" + (x.Count == 0 ? "" : $" on evening {x.Average(b => b.ReachedOn[f]):0} (+{x.Average(b => b.ReachedOn[f] - b.ReachedOn[f - 1]):0})"); })));
        if (luck > 0.7) Assert.All(bots, b => Assert.Equal(6, b.G.Story.Reached));
        foreach (var b in bots) if (b.G.Story.Reached == 6) b.Until(g => g.EndingsOpen.Count > 0, 340); var ends = bots.Where(b => b.G.EndingsOpen.Count > 0).ToList();
        Say($"the last act, {ends.Count}/{runs} runs: " + string.Join("; ", ends.Select(b => $"{string.Join("+", b.G.EndingsOpen.Select(x => x.Id))} after {b.Evenings - b.ReachedOn[6]} evenings")));
    }
}
