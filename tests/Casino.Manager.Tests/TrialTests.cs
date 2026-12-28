using System.Diagnostics;
using Xunit.Abstractions;

namespace Casino.Manager.Tests;

/// <summary>30 days, many houses, three owners. In every test run 6 houses each. Measuring runs with many houses: artifacts/ownerrules/trial.sh.</summary>
public class TrialTests(ITestOutputHelper log)
{
    private static readonly int Houses = int.TryParse(Environment.GetEnvironmentVariable("LBC_HOUSES"), out int n) ? n : 6;

    private static readonly int From = int.TryParse(Environment.GetEnvironmentVariable("LBC_FROM"), out int n) ? n : 0;

    /// <summary>Only for measuring: LBC_PLAY="Attentive Hard", houses LBC_FROM and up, one line for each house into LBC_LINES.</summary>
    [Fact]
    public void Measuring_run()
    {
        if (Environment.GetEnvironmentVariable("LBC_PLAY")?.Split(' ') is not [var owner, var difficulty]) return;
        var all = Play(Enum.Parse<Owner>(owner), 30, Enum.Parse<Difficulty>(difficulty));
        File.AppendAllLines(Environment.GetEnvironmentVariable("LBC_LINES")!, all.Select((t, i) => FormattableString.Invariant(
            $"{owner};{difficulty};{From + i};{t.Days.Count};{t.Days[^1].Level};{t.Days[^1].Stars:0.00};{t.Days[^1].Cash:0};{t.ProfitSum:0};{t.Days.TakeLast(10).Average(d => d.Profit):0};{t.Worth:0};{t.WorthWithThings:0};{t.Lowest:0};{t.G.Phase == GamePhase.Lost};{t.ShortDays};{t.OfferedWaysOut};{t.G.Reports.Min(x => x.Profit):0};{t.G.Reports.Take(7).Sum(x => x.Profit):0}")));
    }

    private List<Trial> Play(Owner kind, int days = 30, Difficulty difficulty = Difficulty.Normal)
    {
        var watch = Stopwatch.StartNew();
        var all = new Trial[Houses];
        Parallel.For(0, Houses, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => all[i] = new Trial(kind, 1000 + From + i, difficulty).Run(days));
        Write($"{kind}, {difficulty}, {Houses} houses, {watch.Elapsed.TotalSeconds:0} s");
        foreach (int day in new[] { 1, 2, 3, 5, 7, 10, 14, 20, 25, 30 })
        {
            var on = all.Where(t => t.Days.Count >= day).ToList();
            if (on.Count == 0) break;
            var d = on.Select(t => t.Days[day - 1]).ToList();
            Write($"  day {day,2}: level {d.Average(x => x.Level):0.0} ({d.Min(x => x.Level)}-{d.Max(x => x.Level)}), stars {d.Average(x => x.Stars):0.00}, cash {d.Average(x => x.Cash):0} ({d.Min(x => x.Cash):0} to {d.Max(x => x.Cash):0}), "
                + $"loan {d.Average(x => x.Loan):0}, profit {d.Average(x => x.Profit):0} ({d.Min(x => x.Profit):0} to {d.Max(x => x.Profit):0}), visitors {d.Average(x => x.Visitors):0}, open {on.Count}");
        }
        Write($"  profit of all days {all.Average(t => t.ProfitSum):0} (in profit {all.Count(t => t.ProfitSum > 0)} of {Houses}), worth {all.Average(t => t.Worth):0}, with things {all.Average(t => t.WorthWithThings):0}; "
            + $"lowest cash {all.Min(t => t.Lowest):0}, below zero in {all.Count(t => t.Lowest < 0)}; short on {all.Sum(t => t.ShortDays)} days, way out offered on {all.Sum(t => t.OfferedWaysOut)}; lost {all.Count(t => t.G.Phase == GamePhase.Lost)}");
        var k = Enum.GetValues<EntryKind>();
        Write("  books: " + string.Join(", ", k.Select(e => (e, v: all.Average(t => t.G.Finance.Total[e]))).Where(x => x.v != 0).Select(x => $"{x.e} {x.v:0}")));
        Write("  campaigns: " + string.Join(", ", all.SelectMany(t => t.G.PastCampaigns).GroupBy(c => c.Kind).Select(c => $"{c.Key} x{c.Count()} guests {c.Average(x => x.Guests):0} left {c.Average(x => x.Left):0} cost {c.Average(x => x.Paid + x.VoucherCost):0}")));
        foreach (var t in all) foreach (var r in t.G.Reports) if (r.Profit < -9_000) Write($"  bad day {r.Day}: profit {r.Profit:0}, wins {r.Money[EntryKind.GameWin]:0}, cash {r.CashBefore:0} to {r.CashAfter:0}, {string.Join(", ", r.Money.HouseLines.Select(l => $"{l.Name} {l.Amount:0}"))}: " + string.Join(" | ", t.G.News.Where(n => n.Day == r.Day && n.Kind != NewsKind.Staff).Select(n => $"{n.Time} {n.Text}").Take(Houses == 1 ? 40 : 0)));
        Write($"  points a day at the end {all.Average(t => t.G.LastReport!.PointsEarned):0}, rooms " + string.Join(", ", all[0].G.Rooms.Where(r => r.Style != 30).Select(r => $"{r.Area} {r.Style}")));
        return all.ToList();
    }

    private void Write(string text)
    {
        log.WriteLine(text);
        if (Environment.GetEnvironmentVariable("LBC_TRIAL") is { } file) lock (typeof(TrialTests)) File.AppendAllText(file, text + "\n");
    }

    [Fact]
    public void Attentive_owners_reach_level_10_to_14_and_earn_money()
    {
        var all = Play(Owner.Attentive);
        Assert.InRange(all.Average(t => t.Days[^1].Level), 10, 14);
        Assert.True(all.Count(t => t.ProfitSum > 0) >= all.Count * 0.9);
        Assert.DoesNotContain(all, t => t.G.Phase == GamePhase.Lost);
    }

    [Fact]
    public void Owners_who_do_nothing_do_not()
    {
        var all = Play(Owner.Nothing);
        Assert.True(all.Average(t => t.Days[^1].Level) < 9);
        Assert.True(all.Average(t => t.Days.TakeLast(10).Average(d => d.Profit)) < 0);
    }

    [Fact]
    public void Careless_owners_get_into_trouble_but_always_have_a_way_out()
    {
        var all = Play(Owner.Careless);
        Assert.All(all, t => Assert.True(t.Days[0].Cash > -500, $"day 1 ends with {t.Days[0].Cash}"));
        Assert.True(all.Average(t => t.Days[^1].Level) < 10);
        Assert.True(all.Sum(t => t.OfferedWaysOut) >= all.Sum(t => t.ShortDays) * 0.95);
    }
}
