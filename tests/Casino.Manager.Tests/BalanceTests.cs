using Xunit.Abstractions;

namespace Casino.Manager.Tests;

/// <summary>30 days with three simple owners and several seeds. The parts run side by side, one class each.</summary>
public abstract class BalanceRun(ITestOutputHelper log)
{
    public sealed record Line(int Seed, double[] Stars, decimal[] Cash, decimal[] Loan, decimal[] Profit, double[] Visitors, bool Lost, Dictionary<EntryKind, decimal> Books);

    protected static Line Play(Style style, int seed, int days = 30, Difficulty difficulty = Difficulty.Normal)
    {
        var g = Strategies.NewGame(seed, difficulty);
        for (int day = 1; day <= days; day++)
        {
            Strategies.PlayDay(g, style);
            if (g.Phase == GamePhase.Lost) break;
            if (day < days) g.StartNextDay();
        }
        var r = g.Reports;
        return new Line(seed, r.Select(x => x.StarsAfter).ToArray(), r.Select(x => x.CashAfter).ToArray(), r.Select(x => x.LoanAfter).ToArray(),
            r.Select(x => x.Profit).ToArray(), r.Select(x => (double)x.Visitors).ToArray(), g.Phase == GamePhase.Lost,
            Enum.GetValues<EntryKind>().ToDictionary(k => k, k => r.Sum(x => x.Money[k])));
    }

    protected void Write(string text) => log.WriteLine(text);

    protected List<Line> Report(string name, IEnumerable<Line> source)
    {
        var lines = source.ToList();
        foreach (int day in new[] { 1, 3, 5, 7, 10, 15, 20, 25, 30 })
        {
            var alive = lines.Where(l => l.Stars.Length >= day).ToList();
            if (alive.Count == 0) break;
            int d = day - 1, from = Math.Max(0, day - 5);
            log.WriteLine($"{name} day {day,2}: stars {alive.Average(l => l.Stars[d]):0.00} ({alive.Min(l => l.Stars[d]):0.0}-{alive.Max(l => l.Stars[d]):0.0}), cash {alive.Average(l => l.Cash[d]):0} "
                + $"({alive.Min(l => l.Cash[d]):0} to {alive.Max(l => l.Cash[d]):0}), loan {alive.Average(l => l.Loan[d]):0}, profit a day {alive.Average(l => l.Profit[from..day].Average()):0}, "
                + $"visitors {alive.Average(l => l.Visitors[from..day].Average()):0}, still open {alive.Count}/{lines.Count}");
        }
        return lines;
    }
}

/// <summary>The short check in every test run: two seeds for each owner.</summary>
public class SensibleBalance(ITestOutputHelper log) : BalanceRun(log)
{
    [Fact]
    public void Reaches_about_three_stars_and_pays_off_much_of_the_loan()
    {
        var lines = Report("sensible", Enumerable.Range(1, 2).Select(s => Play(Style.Sensible, s)));
        Assert.All(lines, l => Assert.False(l.Lost));
        Assert.InRange(lines.Average(l => l.Stars[^1]), 2.7, 4.0);
        Assert.True(lines.Average(l => l.Loan[^1]) < 35_000);
    }
}

public class GreedyBalance(ITestOutputHelper log) : BalanceRun(log)
{
    [Fact]
    public void Stays_a_two_star_house()
    {
        var lines = Report("greedy", Enumerable.Range(1, 2).Select(s => Play(Style.Greedy, s)));
        Assert.True(lines.Average(l => l.Stars[^1]) < 2.6);
    }
}

public class NothingBalance(ITestOutputHelper log) : BalanceRun(log)
{
    [Fact]
    public void Slowly_loses()
    {
        var lines = Report("nothing", Enumerable.Range(1, 2).Select(s => Play(Style.DoesNothing, s)));
        Assert.True(lines.Average(l => l.Profit[^10..].Average()) < 0);
    }
}

// ---- The long sweep: 24 seeds for each owner in parts that run side by side. dotnet test -p:Long=true --filter Category=Long ----

public abstract class LongSweep(ITestOutputHelper log) : BalanceRun(log)
{
    private static readonly Dictionary<Style, List<Line>> Done = [];

    protected void Part(Style style, int part)
    {
        var lines = Enumerable.Range(100 + part * 12, 12).Select(s => Play(style, s)).ToList();
        lock (Done)
        {
            if (!Done.TryGetValue(style, out var all)) Done[style] = all = [];
            all.AddRange(lines);
            if (all.Count < 24) return;
            Report(style.ToString(), all);
            decimal early = all.Average(l => l.Profit.Take(7).Average()), late = all.Average(l => l.Profit.Skip(23).DefaultIfEmpty(0).Average());
            Write($"{style}: profit a day {early:0} on days 1-7, {late:0} on days 24-30; lost {all.Count(l => l.Lost)} of {all.Count}");
            var sums = all.Select(l => (double)l.Profit.Sum()).ToList();
            double mean = sums.Average(), error = Math.Sqrt(sums.Sum(x => (x - mean) * (x - mean)) / (sums.Count - 1) / sums.Count);
            Write($"{style}: profit of all days together {mean:0} +- {error:0} a house; cash minus loan at the end {all.Average(l => l.Cash[^1] - l.Loan[^1]):0}");
            Write($"{style} books: " + string.Join(", ", Enum.GetValues<EntryKind>().Select(k => $"{k} {all.Average(l => l.Books[k]):0}")));
            if (style == Style.Sensible) { Assert.InRange(all.Average(l => l.Stars[^1]), 2.7, 3.8); Assert.True(all.Count(l => l.Lost) <= 1); Assert.True(late > early); }
            if (style == Style.DoesNothing) Assert.True(late < 0);
            if (style == Style.Greedy) Assert.True(all.Average(l => l.Stars[^1]) < 2.6);
        }
    }
}

/// <summary>24 seeds leave an error of about $7,000 on the profit of 30 days. To compare two versions, use this one with 96.</summary>
[Trait("Category", "Long")]
public class SweepWide(ITestOutputHelper log) : BalanceRun(log)
{
    [Fact]
    public void Run()
    {
        var all = new Line[96];
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => all[i] = Play(Style.Sensible, 200 + i));
        var sums = all.Select(l => (double)l.Profit.Sum()).ToList();
        double mean = sums.Average(), error = Math.Sqrt(sums.Sum(x => (x - mean) * (x - mean)) / (sums.Count - 1) / sums.Count);
        Write($"Sensible, 96 houses: profit of 30 days {mean:0} +- {error:0}; day 30: stars {all.Average(l => l.Stars[^1]):0.00}, cash {all.Average(l => l.Cash[^1]):0}, loan {all.Average(l => l.Loan[^1]):0}; lost {all.Count(l => l.Lost)}");
        Assert.InRange(all.Average(l => l.Stars[^1]), 2.9, 3.7);
        Assert.True(all.Count(l => l.Lost) <= 3);
    }
}

[Trait("Category", "Long")] public class SweepSensible0(ITestOutputHelper log) : LongSweep(log) { [Fact] public void Run() => Part(Style.Sensible, 0); }
[Trait("Category", "Long")] public class SweepSensible1(ITestOutputHelper log) : LongSweep(log) { [Fact] public void Run() => Part(Style.Sensible, 1); }
[Trait("Category", "Long")] public class SweepGreedy0(ITestOutputHelper log) : LongSweep(log) { [Fact] public void Run() => Part(Style.Greedy, 0); }
[Trait("Category", "Long")] public class SweepGreedy1(ITestOutputHelper log) : LongSweep(log) { [Fact] public void Run() => Part(Style.Greedy, 1); }
[Trait("Category", "Long")] public class SweepGenerous0(ITestOutputHelper log) : LongSweep(log) { [Fact] public void Run() => Part(Style.Generous, 0); }
[Trait("Category", "Long")] public class SweepGenerous1(ITestOutputHelper log) : LongSweep(log) { [Fact] public void Run() => Part(Style.Generous, 1); }
[Trait("Category", "Long")] public class SweepNothing0(ITestOutputHelper log) : LongSweep(log) { [Fact] public void Run() => Part(Style.DoesNothing, 0); }
[Trait("Category", "Long")] public class SweepNothing1(ITestOutputHelper log) : LongSweep(log) { [Fact] public void Run() => Part(Style.DoesNothing, 1); }
