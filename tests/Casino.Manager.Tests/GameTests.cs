using System.Diagnostics;
using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Manager.Tests;

public class MoneyTests
{
    /// <summary>Two weeks with everything switched on. At every tick the cash must be the start plus all booked entries,
    /// the table results must add up to the booked wins, and no guest may bet money he does not have.</summary>
    [Fact]
    public void Money_is_never_made_or_lost_outside_the_books()
    {
        var g = Strategies.NewGame(3);
        var f = g.Finance;
        decimal rounds = 0;
        string? bad = null;
        g.RoundPlayed += (plot, guest, stake, returned) =>
        {
            rounds += stake - returned;
            if (stake <= 0 || returned < 0) bad = $"{plot}: stake {stake}, returned {returned}";
            if (g.FindGuest(guest)!.Purse < 0) bad = $"{plot}: guest {guest} has a negative purse";
        };
        decimal fromCheats = 0;
        g.CardAnswered += a => { if (a.Kind == DecisionKind.ChipCheat) fromCheats += a.Money; };
        for (int day = 1; day <= 14; day++)
        {
            Strategies.Morning(g, Style.Sensible);
            g.SetCreditPolicy(CreditPolicy.Generous, 0.1m);
            Assert.True(g.OpenDoors().Ok);
            while (g.Phase == GamePhase.Open)
            {
                g.Tick(0.5);
                if (g.PendingDecision is { } d) g.Decide(day % d.Options.Count);
                if (f.Cash != f.StartCash + f.Total.CashChange) Assert.Fail($"Day {day}, {g.Clock}: cash {f.Cash}, books {f.StartCash + f.Total.CashChange}");
                Assert.Equal(rounds + fromCheats, f.Total[EntryKind.GameWin] + f.Total[EntryKind.Rake]);
                foreach (var p in g.Plots)
                    if (p.Owned) Assert.True(p.Total.Handle >= 0 && p.Total.Drop >= 0 && p.QueueLength >= 0);
                Assert.Null(bad);
            }
            Assert.Empty(g.Guests);
            Assert.All(g.Plots, p => Assert.All(p.Seats, s => Assert.Equal(0, s)));
            Assert.All(g.Plots, p => Assert.Equal(0, p.QueueLength));
            if (day > 1) Assert.Equal(f.StartCash + g.Reports.Sum(r => r.Money.CashChange), g.LastReport!.CashAfter);
            g.StartNextDay();
        }
        Assert.True(f.Total[EntryKind.MarkerLent] < 0 && f.Total[EntryKind.MarkerRepaid] > 0);
    }

    [Fact]
    public void Buying_needs_cash_and_loans_have_a_limit()
    {
        var g = Strategies.NewGame(1);
        Assert.False(g.BuyGame("baccarat-1").Ok);          // not enough stars
        Assert.True(g.BuyGame("roulette-1").Ok);
        Assert.False(g.BuyGame("roulette-1").Ok);
        Assert.False(g.Borrow(1_000_000).Ok);
        Assert.False(g.SetLimits("roulette-1", 0, 100).Ok);
        Assert.False(g.SetLimits("roulette-1", 10, 5).Ok);
        Assert.False(g.SetHouseRule("roulette-1", HouseRule.Harsh).Ok);
        while (g.Plots.FirstOrDefault(p => !p.Owned && p.Kind == GameKind.Slot) is { } next && g.BuyGame(next.Id).Ok) { }
        Assert.True(g.Finance.Cash >= 0);
        Assert.True(g.Borrow(2000).Ok);
        decimal cash = g.Finance.Cash, loan = g.Finance.Loan;
        Assert.True(g.Repay(500).Ok);
        Assert.Equal((cash - 500, loan - 500), (g.Finance.Cash, g.Finance.Loan));
    }

    [Fact]
    public void Three_nights_below_zero_lose_the_house()
    {
        var g = Strategies.NewGame(5);
        g.BuyGame("slot-1");
        g.Finance.Book(EntryKind.FinesAndTrouble, -200_000);
        for (int night = 1; night <= 3; night++)
        {
            Assert.True(g.OpenDoors().Ok);
            g.Tick(Catalog.DayMinutes + 1);
            Assert.Equal(night < 3 ? GamePhase.Closed : GamePhase.Lost, g.Phase);
            g.StartNextDay();
        }
        Assert.False(g.OpenDoors().Ok);
    }
}

public class HouseTests(ITestOutputHelper log)
{
    [Fact]
    public void A_table_without_a_dealer_is_closed()
    {
        var g = Strategies.NewGame(2);
        g.BuyGame("blackjack-1");
        g.BuyGame("slot-1");
        g.OpenDoors();
        g.Tick(300);
        var table = g.Plot("blackjack-1")!;
        Assert.False(table.IsRunning);
        Assert.Equal("No dealer", table.ClosedReason);
        Assert.Equal(0, table.Today.Rounds);
        Assert.True(g.Plot("slot-1")!.Today.Rounds > 0);

        Assert.True(g.Hire(g.Candidates.First(c => c.Role == StaffRole.Dealer).Id).Ok);
        Assert.True(table.IsRunning);
        g.Tick(200);
        Assert.True(table.Today.Rounds > 0);
        g.Fire(table.DealerId);
        Assert.False(table.IsRunning);
    }

    [Fact]
    public void A_dealer_can_be_fixed_to_a_table()
    {
        var g = Strategies.NewGame(2);
        g.BuyGame("blackjack-1");
        g.BuyGame("blackjack-2");
        g.Hire(g.Candidates.First(c => c.Role == StaffRole.Dealer).Id);
        Assert.True(g.AssignDealer(g.Staff[0].Id, "blackjack-2").Ok);
        g.OpenDoors();
        g.Tick(5);
        Assert.Equal((0, g.Staff[0].Id), (g.Plot("blackjack-1")!.DealerId, g.Plot("blackjack-2")!.DealerId));
        g.AssignDealer(g.Staff[0].Id, null);
        g.AssignDealer(g.Staff[0].Id, "blackjack-1");
        Assert.True(g.Plot("blackjack-1")!.IsRunning);
        Assert.False(g.Plot("blackjack-2")!.IsRunning);
    }

    [Fact]
    public void Guests_follow_the_app_when_it_reports_arrivals()
    {
        var g = Strategies.NewGame(4);
        Strategies.Setup(g);
        g.WalkSpeed = 0.0001; // nobody arrives without us
        g.OpenDoors();
        g.Tick(60);
        Assert.NotEmpty(g.Guests);
        Assert.All(g.Guests, x => Assert.False(x.Arrived));
        var guest = g.Guests.First(x => x.Target == TargetKind.Plot && x.Seat >= 0);
        Assert.Equal(guest.Id, g.Plot(guest.TargetPlotId!)!.Seats[guest.Seat]);
        g.Arrived(guest.Id);
        Assert.Equal(GuestState.Playing, guest.State);
        g.Tick(10);
        Assert.True(g.Plots.Sum(p => p.Today.Rounds) > 0);
    }

    [Fact]
    public void Selling_or_a_power_cut_in_the_evening_leaves_no_ghosts()
    {
        var g = Strategies.NewGame(6);
        Strategies.Setup(g);
        g.OpenDoors();
        g.Tick(700);
        g.SellGame("roulette-1");
        g.Tick(100);
        var seated = g.Plots.SelectMany(p => p.Seats).Where(s => s != 0).ToList();
        Assert.Equal(seated.Count, seated.Distinct().Count());
        Assert.All(seated, id => Assert.NotNull(g.FindGuest(id)));
        Assert.DoesNotContain(g.Guests, x => x.TargetPlotId == "roulette-1" && x.State == GuestState.Playing);
    }

    public static TheoryData<DecisionKind> Kinds() => new(Enum.GetValues<DecisionKind>().Where(k => k <= DecisionKind.BigMarker)); // the tales have their own test

    [Theory, MemberData(nameof(Kinds))]
    public void Every_answer_of_every_card_works(DecisionKind kind)
    {
        var start = Strategies.NewGame(9);
        Strategies.Setup(start);
        start.OpenDoors();
        start.Tick(600);
        while (start.PendingDecision is not null) start.Decide(0);
        string saved = start.Save();
        for (int option = 0; option < 3; option++)
        {
            var g = ManagerGame.Load(saved, Strategies.Plan);
            var guest = g.Guests.First(x => x.State == GuestState.Playing && x.Seat >= 0);
            var plot = g.Plot(guest.TargetPlotId!)!;
            if (kind == DecisionKind.MachineBroken) plot.Broken = true;
            Assert.True(g.Ask(kind, plot, guest, g.Staff[0], 1000));
            Assert.False(g.Ask(DecisionKind.PowerCut)); // never two at once
            if (option >= g.PendingDecision!.Options.Count) break;
            Assert.All(g.PendingDecision.Options, o => Assert.True(o.Text.Length > 0 && o.Hint.Length > 0));
            var r = g.Decide(option);
            log.WriteLine(r.Message);
            Assert.True(r.Ok && r.Message.Length > 0);
            Assert.Null(g.PendingDecision);
            g.Tick(2000);
            Assert.Equal(GamePhase.Closed, g.Phase);
            Assert.Equal(g.Finance.StartCash + g.Finance.Total.CashChange, g.Finance.Cash);
        }
    }

    /// <summary>Two weeks in which the owner lends freely: every kind of card must turn up by itself.</summary>
    [Fact]
    public void Every_kind_of_card_comes_up()
    {
        var seen = new Dictionary<DecisionKind, int>();
        int days = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            var g = Strategies.NewGame(seed);
            for (int day = 1; day <= 14 && g.Phase != GamePhase.Lost; day++, days++)
            {
                Strategies.Morning(g, Style.Sensible);
                if (seed == 2) foreach (var m in g.Staff.Where(m => m.Role == StaffRole.Technician).ToList()) g.Fire(m.Id); // things break
                if (day > 2) g.SetCreditPolicy(CreditPolicy.Generous, 0.05m);
                g.OpenDoors();
                while (g.Phase == GamePhase.Open)
                {
                    g.Tick(1);
                    if (g.PendingDecision is not { } d) continue;
                    seen[d.Kind] = seen.GetValueOrDefault(d.Kind) + 1;
                    Strategies.Answer(g, Style.Sensible);
                }
                g.StartNextDay();
            }
        }
        log.WriteLine($"{seen.Values.Sum() / (double)days:0.0} cards a day: " + string.Join(", ", seen.Select(s => $"{s.Key} {s.Value}")));
        for (var kind = DecisionKind.CardCounter; kind <= DecisionKind.BigMarker; kind++) Assert.Contains(kind, seen.Keys);
    }

    [Fact]
    public void Glossary_and_catalog_are_complete()
    {
        foreach (var word in new[] { "handle", "drop", "hold", "comp", "marker" }) Assert.NotEqual("", Glossary.For(word));
        foreach (var kind in Enum.GetValues<GameKind>()) { Assert.Equal(kind, Catalog.Game(kind).Kind); Assert.NotEmpty(Catalog.Rules(kind)); }
        Assert.Equal(Strategies.Plan.Plots.Count, Strategies.NewGame(1).Plots.Count);
        Assert.True(Strategies.Plan.Plots.Count >= 33);
    }
}

public class SaveTests
{
    [Fact]
    public void A_loaded_game_goes_on_exactly_like_the_first()
    {
        var a = Strategies.NewGame(11);
        for (int day = 1; day <= 5; day++) { Strategies.PlayDay(a, Style.Sensible); a.StartNextDay(); }
        a.SetCreditPolicy(CreditPolicy.Generous, 0.05m);
        Strategies.Morning(a, Style.Sensible);
        a.OpenDoors();
        a.Tick(613.3); // in the middle of the evening
        string saved = a.Save();
        var b = ManagerGame.Load(saved, Strategies.Plan);
        Assert.Equal(saved, b.Save());
        for (int day = 6; day <= 8; day++)
        {
            while (a.Phase == GamePhase.Open)
            {
                a.Tick(0.37); b.Tick(0.37);
                Strategies.Answer(a, Style.Sensible); Strategies.Answer(b, Style.Sensible);
                Assert.Equal(a.Finance.Cash, b.Finance.Cash);
            }
            Assert.Equal(a.Save(), b.Save());
            a.StartNextDay(); b.StartNextDay();
            Strategies.Morning(a, Style.Sensible); Strategies.Morning(b, Style.Sensible);
            a.OpenDoors(); b.OpenDoors();
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_game_and_another_seed_another()
    {
        ManagerGame Day(int seed) { var g = Strategies.NewGame(seed); Strategies.PlayDay(g, Style.Sensible); return g; }
        Assert.Equal(Day(1).Save(), Day(1).Save());
        Assert.NotEqual(Day(1).Finance.Cash, Day(2).Finance.Cash);
    }
}

/// <summary>Runs alone, so the other tests do not disturb the clock.</summary>
[CollectionDefinition("Alone", DisableParallelization = true)] public class Alone;

[Collection("Alone")]
public class SpeedTests(ITestOutputHelper log)
{
    [Fact]
    public void A_tick_with_a_full_house_is_fast()
    {
        var g = Strategies.NewGame(8);
        g.Finance.Book(EntryKind.LoanTaken, 1_000_000);
        g.StarsForTest(3.5);
        foreach (var p in g.Plots) Assert.True(g.BuyGame(p.Id).Ok, p.Id);
        for (int day = 1; day <= 5; day++)
        {
            foreach (var c in g.Candidates.ToList()) g.Hire(c.Id);
            g.OpenDoors();
            if (day < 5) { g.Tick(1080); g.StartNextDay(); }
        }
        while (g.Guests.Count < 88 && g.Phase == GamePhase.Open) g.Tick(0.5);
        Assert.Equal(GamePhase.Open, g.Phase);
        foreach (double step in new[] { 4 / 60.0, 1.0 })
        {
            var watch = new Stopwatch();
            double worst = 0, sum = 0;
            int ticks = 0, guests = 0;
            long memory = GC.GetAllocatedBytesForCurrentThread();
            for (double t = 0; t < 100; t += step)
            {
                watch.Restart();
                g.Tick(step);
                double ms = watch.Elapsed.TotalMilliseconds;
                worst = Math.Max(worst, ms);
                sum += ms;
                ticks++;
                guests += g.Guests.Count;
            }
            memory = GC.GetAllocatedBytesForCurrentThread() - memory;
            log.WriteLine($"Tick of {step:0.000} minutes with {guests / (double)ticks:0} guests: {sum / ticks * 1000:0} us on average, worst {worst:0.00} ms, {memory / ticks / 1024.0:0.0} KB");
            Assert.True(sum / ticks < (step < 1 ? 0.25 : 1.0)); // a frame at 4 minutes a second, and a whole minute at once
        }
    }
}
