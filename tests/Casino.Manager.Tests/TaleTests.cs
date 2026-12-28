using System.Text.RegularExpressions;
using Xunit.Abstractions;

namespace Casino.Manager.Tests;

public class TaleTests(ITestOutputHelper log)
{
    private static readonly DecisionKind[] Tales = Enum.GetValues<DecisionKind>().Where(k => k > DecisionKind.BigMarker).ToArray();
    public static TheoryData<DecisionKind> Kinds() => new(Tales);

    /// <summary>A house on its tenth evening, with everybody a tale may need.</summary>
    private static readonly Lazy<string> Evening = new(() =>
    {
        var g = Strategies.NewGame(12);
        for (int day = 1; day <= 9; day++) { Strategies.PlayDay(g, Style.Sensible); g.StartNextDay(); }
        Strategies.Morning(g, Style.Sensible);
        g.OpenDoors();
        g.Tick(500);
        var s = g.StateForTest;
        s.Decision = null;
        s.Stories.Clear();
        s.CardsWanted = 0; // nothing else comes up by itself
        foreach (var m in s.Staff) m.Mood = 60;
        return g.Save();
    });

    /// <summary>Walks through every answer of every step, with four different hidden truths, and checks texts, money and what is left behind.</summary>
    [Theory, MemberData(nameof(Kinds))]
    public void Every_way_through_every_tale_works(DecisionKind kind)
    {
        var texts = new SortedSet<string>(StringComparer.Ordinal);
        int ends = 0, deepest = 0;
        foreach (double truth in new[] { 0.1, 0.4, 0.62, 0.9 })
        {
            var g = ManagerGame.Load(Evening.Value, Strategies.Plan);
            // A table and a machine that lose today, for the tales about them.
            g.StateForTest.Plots.Find(p => p.DealerId != 0 && p.Kind != GameKind.Poker)!.Today.Win = -400;
            g.StateForTest.Plots.Find(p => p.IsRunning && p.Kind == GameKind.Slot)!.Today.Win = -400;
            for (int i = 0; i < 480 && !g.Begin(kind); i++) { g.Tick(1); if (g.PendingDecision is not null) g.Decide(0); }
            Assert.Equal(kind, g.PendingDecision?.Kind);
            g.PendingDecision!.Story!.Truth = truth;
            Walk(g, 0);
        }
        log.WriteLine($"{ends} endings, {deepest + 1} cards deep");
        foreach (var t in texts) log.WriteLine(t);

        void Walk(ManagerGame g, int depth)
        {
            deepest = Math.Max(deepest, depth);
            Assert.True(depth < 5);
            var d = g.PendingDecision!;
            Assert.InRange(d.Options.Count, 2, 3);
            Assert.InRange(d.Title.Length, 3, 28);
            Assert.InRange(d.Text.Length, 20, 175); // three lines on the card
            Assert.True(Regex.Matches(Regex.Replace(d.Text, "\"[^\"]*\"", "x").Replace("Mr.", "Mr").Replace("Mrs.", "Mrs"), @"(?<! [A-Z])[.!?](\s|$)").Count <= 2, d.Text);
            texts.Add($"[{d.Step}] {d.Title} | {d.Text}");
            string saved = ManagerGame.Load(g.Save(), Strategies.Plan).Save(); // loading works the shown costs out again
            for (int option = 0; option < d.Options.Count; option++)
            {
                var o = d.Options[option];
                Assert.InRange(o.Text.Length, 2, 58);
                Assert.InRange(o.Hint.Length, 2, 90);
                texts.Add($"[{d.Step}] {option + 1}: {o.Text} ({o.Hint}) respect {o.Respect}, law {o.Law}");
                var h = ManagerGame.Load(saved, Strategies.Plan);
                Assert.Equal(saved, h.Save()); // the card and its tale are plain data
                decimal cash = h.Finance.Cash;
                double stars = h.Reputation;
                var r = h.Decide(option);
                Assert.True(r.Ok && r.Message.Length > 5);
                Assert.Equal((o.Respect, o.Law), (r.Respect, r.Law));
                texts.Add($"[{d.Step}] {option + 1} -> {r.Message}");
                Assert.InRange(h.Finance.Cash, cash - Math.Max(300, cash * 0.13m), cash + Math.Max(300, cash * 0.13m));
                Assert.InRange(h.Reputation - stars, -0.06, 0.06);
                Assert.Equal(h.Finance.StartCash + h.Finance.Total.CashChange, h.Finance.Cash);
                Follow(h, kind, depth);
            }
        }

        void Follow(ManagerGame h, DecisionKind k, int depth)
        {
            if (h.StateForTest.Stories.Find(s => s.Kind == k) is not { } next) { ends++; Close(h); return; }
            // The days in between are skipped; people of the first evening have gone.
            next.Due = 0;
            h.StateForTest.QuietMinutes = 0;
            int news = h.News.Count > 0 ? h.News.Count : 0;
            decimal cash = h.Finance.Cash;
            var heard = new List<string>();
            h.NewsAdded += n => heard.Add(n.Text);
            for (int i = 0; i < 3 && h.StateForTest.Stories.Contains(next); i++) h.Tick(1);
            Assert.DoesNotContain(next, h.StateForTest.Stories.Where(s => s.Due == 0));
            if (h.PendingDecision is { } d && d.Kind == k) { Walk(h, depth + 1); return; }
            Assert.NotEmpty(heard); // a quiet ending says so
            foreach (var t in heard.Where(t => t.Length > 60)) texts.Add($"[{next.Step}] news: {t}");
            ends++;
            Close(h);
        }

        static void Close(ManagerGame h)
        {
            h.Tick(2000);
            Assert.Equal(GamePhase.Closed, h.Phase);
            Assert.Empty(h.Guests);
            Assert.All(h.Incidents, i => Assert.True(i.Lasting));
            Assert.Equal(h.Finance.StartCash + h.Finance.Total.CashChange, h.Finance.Cash);
        }
    }

    /// <summary>Twelve houses, 30 days: how many cards a day, how often the same one, how soon every tale has been seen.</summary>
    [Fact]
    public void Cards_come_one_to_three_a_day_and_not_twice_in_eight_days()
    {
        var perDay = new int[12];
        var seen = new SortedDictionary<DecisionKind, int>();
        int days = 0, talesInTen = 0, chains = 0, asLastTime = 0;
        decimal direct = 0;
        for (int seed = 100; seed < 112; seed++)
        {
            var g = Strategies.NewGame(seed);
            var last = new Dictionary<(DecisionKind, int), int>();
            var ids = new HashSet<int>();
            var open = new HashSet<int>();
            g.IncidentStarted += i => { Assert.True(ids.Add(i.Id)); open.Add(i.Id); Assert.True(i.Text.Length > 3); };
            g.IncidentEnded += id => Assert.True(open.Remove(id));
            g.CardAnswered += a => { if (a.CardId == 0) asLastTime++; if (a.Kind > DecisionKind.BigMarker) direct += a.Money; };
            for (int day = 1; day <= 30 && g.Phase != GamePhase.Lost; day++, days++)
            {
                Strategies.Morning(g, Style.Sensible);
                g.OpenDoors();
                int today = 0;
                while (g.Phase == GamePhase.Open)
                {
                    g.Tick(0.5);
                    if (g.PendingDecision is not { } d) continue;
                    today++;
                    if (last.TryGetValue((d.Kind, d.Step), out int before)) Assert.True(day - before >= 8, $"{d.Kind} step {d.Step} on day {before} and {day}");
                    last[(d.Kind, d.Step)] = day;
                    if (day == 1 && d.Kind > DecisionKind.BigMarker) Assert.Contains(d.Kind, new[] { DecisionKind.HouseCat, DecisionKind.OldChip, DecisionKind.Birthday });
                    seen[d.Kind] = seen.GetValueOrDefault(d.Kind) + (d.Step == 0 ? 1 : 0);
                    if (d.Step > 0) chains++;
                    if (day <= 10 && d.Kind > DecisionKind.BigMarker && d.Step == 0) talesInTen++;
                    Strategies.Answer(g, Style.Sensible);
                }
                perDay[Math.Min(11, today)]++;
                Assert.Equal(open.OrderBy(x => x), g.Incidents.Select(i => i.Id).OrderBy(x => x));
                g.StartNextDay();
            }
        }
        double mean = perDay.Select((n, i) => n * i).Sum() / (double)days;
        log.WriteLine($"{mean:0.00} cards a day; days with 0, 1, 2.. cards: {string.Join(" ", perDay)}; {talesInTen / 12.0:0.0} different tales in the first ten days; "
            + $"{chains} later steps; {asLastTime / (double)days:0.0} a day done as last time; {direct / 12:0} $ booked by answers to tales in 30 days");
        log.WriteLine(string.Join(", ", seen.Select(s => $"{s.Key} {s.Value}")));
        Assert.InRange(mean, 1.3, 2.7);
        Assert.True(perDay[1] + perDay[2] + perDay[3] > days * 0.75);
        Assert.All(Tales, t => Assert.Contains(t, seen.Keys));
    }
}

public class OldSaveTests(ITestOutputHelper log)
{
    /// <summary>The two saves were written on 2026-12-24 by the version before the tales, one with an open card.</summary>
    [Theory, InlineData("save-2026-12-24-card.json"), InlineData("save-2026-12-24-morning.json")]
    public void Saves_from_before_the_tales_load_and_go_on(string file)
    {
        string old = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "saves", file));
        Assert.DoesNotContain("Stories", old);
        var g = ManagerGame.Load(old, Strategies.Plan);
        Assert.Contains($"\"Finance.Cash\":\"{g.Finance.Cash.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"", old.Replace("\".Finance", "\"Finance"));
        Assert.Equal(file.Contains("card"), g.PendingDecision is not null);
        Assert.Empty(g.Incidents);
        Assert.Equal(0m, g.LastReport!.Money[EntryKind.Family]);
        Assert.Equal(g.Save(), ManagerGame.Load(g.Save(), Strategies.Plan).Save());
        int tales = 0;
        for (int day = 0; day < 8; day++)
        {
            if (g.Phase == GamePhase.Preparing) { Strategies.Morning(g, Style.Sensible); g.OpenDoors(); }
            while (g.Phase == GamePhase.Open)
            {
                if (g.PendingDecision?.Kind > DecisionKind.BigMarker) tales++;
                Strategies.Answer(g, Style.Sensible);
                g.Tick(0.5);
            }
            Assert.Equal(g.Finance.StartCash + g.Finance.Total.CashChange, g.Finance.Cash);
            g.StartNextDay();
        }
        log.WriteLine($"{file}: on day {g.Day} with {g.Finance.Cash:0}, {tales} tale cards since");
        Assert.True(tales > 2);
    }

    [Fact]
    public void Plots_that_are_new_in_the_building_are_for_sale_in_an_old_save()
    {
        var small = Strategies.Plan with { Plots = Strategies.Plan.Plots.Take(20).ToList() };
        var g = ManagerGame.Load(ManagerGame.New(small, new Casino.Core.SeededRng(1)).Save(), Strategies.Plan);
        Assert.Equal(Strategies.Plan.Plots.Count, g.Plots.Count);
        Assert.True(g.BuyGame(Strategies.Plan.Plots.Last(p => p.Kind == GameKind.Slot).Id).Ok);
    }
}

public class HookTests
{
    private static ManagerGame Open()
    {
        var g = Strategies.NewGame(6);
        Strategies.Setup(g);
        g.OpenDoors();
        g.Tick(400);
        while (g.PendingDecision is not null) g.Decide(0);
        return g;
    }

    [Fact]
    public void The_news_says_who_decided()
    {
        var g = Open();
        CardAnswer? heard = null;
        g.CardAnswered += a => heard = a;
        g.StateForTest.QuietMinutes = 0;
        Assert.True(g.Ask(DecisionKind.FlowerVan));
        var card = g.PendingDecision!;
        var r = g.Decide(0, "Robin");
        Assert.Equal((2, -1), (r.Respect, r.Law));
        Assert.Equal((2, -1), (g.RespectSum, g.LawSum));
        Assert.Equal((card.Id, "Robin", 0, -card.Amount), (heard!.CardId, heard.By, heard.Option, heard.Money));
        Assert.StartsWith("Robin decides: ", g.News[^1].Text);
    }

    [Fact]
    public void Another_library_can_book_stop_and_send_away()
    {
        var g = Open();
        decimal cash = g.Finance.Cash;
        g.BookExtra(EntryKind.Family, -500, "An envelope leaves the house.");
        Assert.Equal(cash - 500, g.Finance.Cash);
        decimal costs = g.Finance.FixedCostsToday;
        g.SetDailyExtra("scout", "Scout", -100);
        g.SetDailyExtra("scout", "Scout", -150);
        Assert.Equal(costs + 150, g.Finance.FixedCostsToday);

        var guest = g.Guests.First(x => x.State == GuestState.Playing);
        var p = g.Plot(guest.TargetPlotId!)!;
        Assert.True(g.StopGame(p.Id, "Watched").Ok);
        Assert.Equal((false, "Watched"), (p.IsRunning, p.ClosedReason));
        g.Tick(5);
        Assert.All(p.Seats, s => Assert.Equal(0, s));
        g = ManagerGame.Load(g.Save(), Strategies.Plan);
        p = g.Plot(p.Id)!;
        Assert.Equal("Watched", p.ClosedReason);
        Assert.True(g.ResumeGame(p.Id).Ok);
        Assert.Equal("", p.ClosedReason);
        g.StopGame(p.Id, "Short", 30);
        g.Tick(31);
        Assert.NotEqual("Short", p.ClosedReason);

        var other = g.Guests.First(x => x.State is not (GuestState.Leaving or GuestState.ThrownOut));
        Assert.True(g.SendAway(other.Id, politely: false).Ok);
        Assert.Equal(GuestState.ThrownOut, other.State);
        Assert.False(g.SendAway(other.Id, politely: false).Ok);

        while (g.Phase == GamePhase.Open) { g.Tick(1); Strategies.Answer(g, Style.Sensible); }
        Assert.Equal(-650m, g.LastReport!.Money[EntryKind.Family]);
        Assert.Equal(g.Finance.StartCash + g.Finance.Total.CashChange, g.Finance.Cash);
    }
}